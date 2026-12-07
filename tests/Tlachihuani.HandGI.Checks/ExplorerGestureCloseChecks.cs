// Tlachihuani — Angela López Mendoza · XAIHT
// Resident-service verification with synthetic reports and one new, empty File Explorer window.
// No camera/model startup. Never adopt an existing Explorer HWND/tab or terminate Explorer.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using HandGI.App;
using HandGI.Core.Audio;
using HandGI.Core.Engine;
using HandGI.Core.Util;
using HandGI.Core.Vision;
using Tlachihuani.Windows;

internal static class ExplorerGestureCloseChecks
{
    internal static int Run(string destination, string? recordedFrames = null)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        string output = Path.GetFullPath(destination);
        OutsideProfiles(output);
        var clip = recordedFrames is null ? null : VideoClip.Read(recordedFrames);
        Require(!Directory.Exists(output) || !Directory.EnumerateFileSystemEntries(output).Any(),
            "Use a fresh evidence directory for the Explorer check.");
        Directory.CreateDirectory(output);
        string folder = Path.Combine(output, "HandGI-empty-Explorer-" + Guid.NewGuid().ToString("N"));
        string isolated = Path.Combine(output, "handgi-user");
        string scratch = Path.Combine(output, "scratch");
        Directory.CreateDirectory(folder);
        Directory.CreateDirectory(scratch);
        string? previousRoot = Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", isolated);
        Exception? failure = null;
        int passed = 0;
        bool closedByGesture = false, closedByCleanup = false;
        using var lines = new BlockingCollection<string>(100);
        var writer = new Thread(() =>
        {
            try { foreach (string line in lines.GetConsumingEnumerable()) Console.WriteLine(line); }
            catch (ObjectDisposedException) { }
        }) { IsBackground = true, Name = "HandGI Explorer check console output" };
        writer.Start();

        var thread = new Thread(() =>
        {
            HandGIService? service = null;
            AppController? app = null;
            GestureEngine? engine = null;
            ReportPublisher? publisher = null;
            ExplorerWindow? ownedWindow = null;
            Dictionary<nint, ExplorerWindow> existing = [];
            try
            {
                Require(Path.GetFullPath(AppPaths.DataRoot).Equals(Path.Combine(isolated, "HandGI"), StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFullPath(HandGIEndpoint.Folder).Equals(Path.Combine(isolated, "HandGI"), StringComparison.OrdinalIgnoreCase),
                    "Product paths were initialized before isolation; run the Explorer route in a separate process.");
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                var ui = SynchronizationContext.Current!;
                Phase("Snapshotting existing Explorer windows before launching the empty test folder");
                existing = ExplorerWindows();
                SaveWindows("explorer-before.json", existing.Values);
                var launch = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"))
                {
                    UseShellExecute = false, CreateNoWindow = false, WindowStyle = ProcessWindowStyle.Normal,
                    WorkingDirectory = output, Arguments = "/n,/separate,\"" + folder + "\""
                };
                launch.Environment["TEMP"] = scratch;
                launch.Environment["TMP"] = scratch;
                using (var launcher = Process.Start(launch))
                    Require(launcher is not null, "File Explorer did not start.");
                // Explorer can hand its request to an existing shell process. Adopt only a new
                // HWND whose Shell location is our exact unique empty folder, never the PID alone.
                var opening = Stopwatch.StartNew();
                while (ownedWindow is null && opening.Elapsed < TimeSpan.FromSeconds(20))
                {
                    Application.DoEvents();
                    var windows = ExplorerWindows();
                    var atFolder = windows.Values.Where(window => window.Locations.Any(location => SameFolder(location, folder))).ToArray();
                    Require(!atFolder.Any(window => existing.ContainsKey(window.Handle)),
                        "Explorer reused an existing HWND/tab. Refusing to close it; every existing window is preserved.");
                    var candidates = atFolder.Where(window => !existing.ContainsKey(window.Handle) && IsWindowVisible(window.Handle)).ToArray();
                    Require(candidates.Length <= 1, "More than one new Explorer window shows the test folder; no window will be adopted.");
                    ownedWindow = candidates.SingleOrDefault();
                    if (ownedWindow is null) Thread.Sleep(40);
                }
                Require(ownedWindow is not null, "No fresh Explorer HWND opened at the unique test folder. No existing window was targeted.");
                var verified = ownedWindow!;
                Require(verified.Locations.Length == 1 && SameFolder(verified.Locations[0], folder),
                    "The new Explorer HWND has other locations/tabs. Refusing to close it.");
                SaveWindows("explorer-owned.json", [verified]);
                Check(SameWindow(verified) && !existing.ContainsKey(verified.Handle) && !Directory.EnumerateFileSystemEntries(folder).Any(),
                    "The target is a new Explorer HWND at this check's unique empty folder.");
                var target = new WindowTarget(verified.Handle, verified.ProcessId, verified.StartUtcTicks,
                    Title(verified.Handle), "explorer", verified.ClassName);
                var actions = WindowGestureActions.CreateForVerifiedExternalTestWindow(target);
                app = new AppController(new HandGiLog(null), actions);
                app.Settings.ShowOsd = false;
                var definition = clip?.ImportedGesture ?? FixedClose(clip is null ? 1 : 1.5);
                var sequence = definition.Sequence;
                var start = sequence.States.Single(state => state.Id == sequence.StartStateId);
                definition.Enabled = true; // This clone is written only to the new isolated service library.
                app.GestureLibrary.Upsert(definition);
                engine = new GestureEngine([], [], null!, new ForbiddenVolume(), new QuietLog());
                Set(engine, "_state", EngineState.Running);
                Set(engine, "_thread", new Thread(() => { })); // Never started; no capture or inference worker.
                typeof(AppController).GetProperty(nameof(AppController.Engine))!.SetValue(app, engine);
                service = (HandGIService)typeof(HandGIService).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance,
                    null, [typeof(AppController), typeof(string), typeof(bool), typeof(bool)], null)!.Invoke([app, null, true, false]);
                publisher = new ReportPublisher(engine);
                int completions = 0;
                WindowActionResult? dispatched = null;
                long origin = 0;
                var consumed = new List<ReplayObservation>();
                app.GestureFeedbackChanged += () =>
                {
                    if (origin != 0 && consumed.Count < (clip?.Frames.Length ?? 100) && app.LatestGestureFrame is { } frame)
                    {
                        var feedback = app.GestureFeedback;
                        consumed.Add(new(frame.Sequence, (frame.Timestamp100ns - origin) / 10_000d,
                            (QpcClock.Now100ns() - origin) / 10_000d, frame.Right.Sign, frame.Right.Confidence,
                            feedback.MatchCount, feedback.Status.ToString(), feedback.RemainingMilliseconds, service.HandControlOn,
                            GetForegroundWindow().ToInt64(), feedback.Completion is not null));
                    }
                    if (app.GestureFeedback.Completion?.GestureId != definition.Id) return;
                    completions++;
                    dispatched = app.WindowActions.LastResult;
                };
                ui.Post(async _ =>
                {
                    try
                    {
                        Phase("Opening and closing the normal HandGI settings window");
                        service.Show("signs");
                        await Until(() => Field(service, "settings") is Form { Visible: true } && engine.PreviewWanted && app.LatestGestureFrame is not null,
                            "Settings did not open or the real service pump did not consume reports.");
                        var settings = (Form)Field(service, "settings")!;
                        settings.Close();
                        await Until(() => Field(service, "settings") is null && !engine.PreviewWanted,
                            "Closing settings did not release only the preview.");
                        Check(settings.IsDisposed && !app.IsClosed && !app.GesturePracticeVisible &&
                            ((System.Windows.Forms.Timer)Field(service, "pump")!).Enabled &&
                            UserProcessRecord.Read(HandGIEndpoint.RecordPath)?.Pid == Environment.ProcessId,
                            "The normal settings window closes while the resident service and its isolated process record remain alive.");
                        Phase("Activating only the newly verified Explorer window");
                        await Until(() =>
                        {
                            Require(SameOwnedFolder(verified, folder), "The new Explorer target changed identity or location before activation.");
                            TakeForeground(verified.Handle);
                            return GetForegroundWindow() == verified.Handle;
                        }, "Windows did not activate the dedicated Explorer window.");
                        service.SetHandControl(true, "camera-off Explorer background check");
                        long before = app.LatestGestureFrame?.Sequence ?? 0;
                        await Until(() => app.LatestGestureFrame?.Sequence > before,
                            "The resident service stopped receiving reports with its settings closed.");
                        Check(service.HandControlOn && !engine.SuppressActions && !engine.PreviewWanted,
                            "Hand control is armed with Practice and settings closed and preview rendering off.");
                        var hud = (GestureOsd)Field(service, "gestureOsd")!;
                        CaptureWindow(verified.Handle, Path.Combine(output, "explorer-before-close.png"));
                        bool videoHudSuccess = false;
                        decimal? videoCloseSeconds = null;
                        if (clip is not null)
                        {
                            bool replayed = false;
                            for (int attempt = 1; attempt <= 3 && !replayed; attempt++)
                            {
                                Require(completions == 0 && dispatched is null,
                                    "Cannot restart a replay once any Close has been dispatched.");
                                if (attempt > 1)
                                {
                                    origin = 0;
                                    consumed.Clear();
                                    service.SetHandControl(false, "reset interrupted camera-off Explorer replay");
                                    publisher.Resume(null);
                                    before = app.LatestGestureFrame?.Sequence ?? 0;
                                    await Until(() => app.LatestGestureFrame?.Sequence > before && !service.HandControlOn,
                                        "The resident service did not consume the paused neutral frame.");
                                    service.SetHandControl(true, "restart camera-off Explorer replay");
                                    before = app.LatestGestureFrame!.Sequence;
                                    await Until(() => app.LatestGestureFrame?.Sequence > before && service.HandControlOn &&
                                        app.GestureFeedback.CurrentStateId is null && app.GestureFeedback.RemainingMilliseconds is null,
                                        "The recognizer did not reset to its first stage before replay.");
                                }
                                Phase($"Video attempt {attempt}/3: verifying a stable foreground on the disposable Explorer window");
                                Require(SameOwnedFolder(verified, folder), "The dedicated Explorer location or identity changed before playback.");
                                TakeForeground(verified.Handle);
                                var settling = Stopwatch.StartNew();
                                while (GetForegroundWindow() == verified.Handle && settling.ElapsedMilliseconds < 500)
                                    await Task.Delay(25);
                                if (GetForegroundWindow() != verified.Handle)
                                {
                                    Phase($"Video attempt {attempt}: Explorer lost foreground before playback; no input was sent.");
                                    continue;
                                }
                                Require(SameOwnedFolder(verified, folder), "The dedicated Explorer folder changed during foreground verification.");
                                origin = publisher.BeginStepping();
                                bool palmHud = false, lostFocus = false;
                                foreach (var sample in clip.Frames)
                                {
                                    long capture = checked(origin + sample.Elapsed100ns);
                                    int wait = (int)Math.Ceiling((capture - QpcClock.Now100ns()) / 10_000d);
                                    if (wait > 0) await Task.Delay(wait);
                                    if (completions == 0)
                                    {
                                        Require(SameWindow(verified), "The dedicated Explorer HWND changed identity during video replay.");
                                        if (GetForegroundWindow() != verified.Handle)
                                        {
                                            lostFocus = true;
                                            Phase($"Video attempt {attempt}: foreground changed before frame {sample.Frame} " +
                                                $"at {sample.SourceSeconds}s; discarding the attempt without input.");
                                            File.WriteAllText(Path.Combine(output, $"aborted-attempt-{attempt}.json"), JsonSerializer.Serialize(consumed, Json));
                                            break;
                                        }
                                        if (app.GestureFeedback.MatchCount == 1 && sample.Right.Sign == "Closed fist")
                                            Require(SameOwnedFolder(verified, folder), "The dedicated Explorer location or tabs changed before Close.");
                                    }
                                    var ack = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                                    void Consumed() { if (app.LatestGestureFrame?.Timestamp100ns == capture) ack.TrySetResult(); }
                                    app.GestureFeedbackChanged += Consumed;
                                    try
                                    {
                                        long published = publisher.PublishRecorded(sample, clip.Format, capture);
                                        await ack.Task.WaitAsync(TimeSpan.FromSeconds(2));
                                        var actual = app.LatestGestureFrame!;
                                        Require(actual.Sequence == published && actual.Timestamp100ns == capture &&
                                            actual.Mirror == clip.Format.PreviewMirror && actual.HandPresenceUncertain == sample.HasUnassignedHand,
                                            $"Frame {sample.Frame} header mismatch: expected sequence/time/mirror/uncertain " +
                                            $"{published}/{capture}/{clip.Format.PreviewMirror}/{sample.HasUnassignedHand}; got " +
                                            $"{actual.Sequence}/{actual.Timestamp100ns}/{actual.Mirror}/{actual.HandPresenceUncertain}.");
                                        sample.Left.VerifySample(sample.Frame, "left", actual.Left);
                                        sample.Right.VerifySample(sample.Frame, "right", actual.Right);
                                    }
                                    finally { app.GestureFeedbackChanged -= Consumed; }
                                    if (!palmHud && completions == 0 && hud.Visible &&
                                        hud.CurrentLiveFeedback is { CameraRunning: true, FramesFresh: true, Frame.Right.Sign: "Open hand" })
                                    {
                                        palmHud = true;
                                        CaptureWindow(hud.Handle, Path.Combine(output, "live-open-hand.png"));
                                    }
                                    if (app.GestureFeedback.Completion is { } match)
                                    {
                                        Require(completions == 1 && match.GestureId == definition.Id && match.Action == GestureDesktopAction.CloseWindow &&
                                            sample.SourceSeconds >= clip.Label.Start && sample.SourceSeconds <= clip.Label.End &&
                                            sample.Right.Sign == "Closed fist" && sample.Right.Confidence >= definition.MinimumConfidence &&
                                            match.RightTrackId == sample.Right.TrackId && dispatched is { Success: true } &&
                                            dispatched.Target?.Handle == verified.Handle, $"Unexpected video Close at {sample.SourceSeconds}s.");
                                        videoCloseSeconds = sample.SourceSeconds;
                                        videoHudSuccess = hud.Visible && hud.CurrentNotification is { Kind: GestureNotificationKind.Success } n &&
                                            n.Name == definition.Name && n.TargetHandle == verified.Handle;
                                        Require(videoHudSuccess, "The resident HUD did not report video Close on the dedicated Explorer window.");
                                        CaptureWindow(hud.Handle, Path.Combine(output, "live-close-result.png"));
                                    }
                                }
                                if (lostFocus) continue;
                                Check(palmHud && videoCloseSeconds.HasValue && completions == 1 && consumed.Count == clip.Frames.Length,
                                    "All recorded frames reached the resident service, the HUD showed the palm, and exactly one Close matched the annotated fist.");
                                replayed = true;
                            }
                            Require(replayed, "Explorer repeatedly lost foreground before any input; three bounded attempts are exhausted.");
                        }
                        else
                        {
                            // Verify the nonactivating HUD and take its screenshot before starting the
                            // timed gesture. The raw label is visible at .509 but cannot acquire at .51.
                            publisher.Resume("Open hand", .509f);
                            await Until(() => hud.Visible && hud.CurrentLiveFeedback is
                                { CameraRunning: true, FramesFresh: true, Frame.Right.Sign: "Open hand", Frame.Right.Confidence: .509f },
                                "The resident service did not display the raw palm before its gesture threshold.");
                            Check(completions == 0 && app.GestureFeedback.MatchCount == 0 && app.GestureFeedback.RemainingMilliseconds is null &&
                                IsWindow(verified.Handle) && GetForegroundWindow() == verified.Handle && hud.CurrentNotification is null && !app.Settings.ShowOsd,
                                "Live raw-sign feedback is visible before any completion and does not steal Explorer focus, even with volume OSD off.");
                            CaptureWindow(hud.Handle, Path.Combine(output, "live-open-hand.png"));
                            var live = hud.CurrentLiveFeedback!;
                            long palmSequence = live.Frame!.Sequence;
                            Require(SameOwnedFolder(verified, folder) && GetForegroundWindow() == verified.Handle,
                                "The exact disposable Explorer HWND must be active before the timed Close replay.");
                            Phase("Replaying one 20 FPS Open hand to Closed fist sequence with the real resident service and a 1 s deadline");
                            origin = publisher.BeginStepping();
                            var scores = new (int OffsetMs, float Confidence)[] {
                                (0, .61f), (50, .53f), (100, .53f), (150, .53f),
                                (200, .509f), (250, .53f), (300, .57f)
                            };
                            // No uninterrupted above-threshold run reaches 200 ms. Publish each report
                            // once and wait for that sequence to be consumed before exposing the next.
                            async Task Deliver(string sign, int offset, float confidence)
                            {
                                long capture = origin + offset * 10_000L;
                                int wait = (int)Math.Ceiling((capture - QpcClock.Now100ns()) / 10_000d);
                                if (wait > 0) await Task.Delay(wait);
                                long reportNumber = publisher.PublishStep(sign, capture, confidence);
                                await Until(() => app.LatestGestureFrame?.Sequence == reportNumber,
                                    $"The resident service missed the {offset} ms {sign} report.");
                                var observed = app.LatestGestureFrame!;
                                Require(observed.Timestamp100ns == capture && observed.Right.Sign == sign &&
                                    observed.Right.TrackId == 2 && observed.Right.Confidence == confidence,
                                    $"The consumed {offset} ms {sign} report differs from the published observation.");
                            }
                            foreach (var (offset, confidence) in scores)
                            {
                                await Deliver("Open hand", offset, confidence);
                                if (offset == 200) Require(app.GestureFeedback.MatchCount == 0 && completions == 0,
                                    "The below-threshold observation must never lock the palm by itself.");
                            }
                            Check(app.GestureFeedback.MatchCount == 1 && app.GestureFeedback.GestureId == definition.Id,
                                "The resident recognizer locks a 200 ms opening palm across a simulated 50.9% confidence dip at a 51% minimum.");
                            foreach (int offset in new[] { 350, 400, 450, 500 }) await Deliver("Closed fist", offset, .90f);
                            Require(SameOwnedFolder(verified, folder) && GetForegroundWindow() == verified.Handle,
                                "The exact disposable Explorer HWND must still be active immediately before completing Close.");
                            await Deliver("Closed fist", 550, .90f);
                            File.WriteAllText(Path.Combine(output, "live-open-hand.json"), JsonSerializer.Serialize(new
                            {
                                live.StateText, live.HandsText, live.ProgressText, live.FrameAgeMilliseconds,
                                ForegroundHandle = verified.Handle.ToInt64(), Sequence = palmSequence, HandTrack = 2,
                                MinimumConfidence = definition.MinimumConfidence, HoldMilliseconds = start.RightHoldMilliseconds,
                                WindowSeconds = sequence.TimeWindowSeconds, SyntheticReports = true,
                                ConsumedPalm = scores.Select(point => new { point.OffsetMs, point.Confidence })
                            }, Json));
                        }
                        Require(completions == 1 && dispatched is { Success: true } && dispatched.Target?.Handle == verified.Handle,
                            "The resident recognizer did not complete and dispatch Close to the verified Explorer HWND.");
                        await Until(() => !IsWindow(verified.Handle),
                            "Windows accepted the Close request but the dedicated Explorer HWND did not close.");
                        closedByGesture = true;
                        publisher.Resume(null);
                        Check(completions == 1 && dispatched is { Success: true } && dispatched.Target?.Handle == verified.Handle &&
                            dispatched.Message.Contains("Alt+F4", StringComparison.OrdinalIgnoreCase),
                            "One completed sequence sent Alt+F4 through the real action path and the dedicated Explorer HWND closed.");
                        Check(videoHudSuccess || (hud.Visible && hud.CurrentNotification is { Kind: GestureNotificationKind.Success } result &&
                            result.Name == definition.Name && result.TargetHandle == verified.Handle),
                            "The compact live HUD reports the recognized gesture and its actual Explorer target.");
                        if (clip is null) CaptureWindow(hud.Handle, Path.Combine(output, "live-close-result.png"));
                        var completedAction = dispatched!;
                        var completedTarget = completedAction.Target!;
                        File.WriteAllText(Path.Combine(output, "close-dispatch.json"), JsonSerializer.Serialize(new
                        {
                            SyntheticReports = clip is null, RecordedFrames = clip?.Frames.Length, SourceCloseSeconds = videoCloseSeconds,
                            ExpectedWindow = clip?.Label, definition.Name, sequence.TimeWindowSeconds, sequence.WaitWhileOpeningPoseHeld,
                            CameraStarted = false, SettingsClosed = settings.IsDisposed,
                            Completions = completions, completedAction.Success, completedAction.Message,
                            TargetHandle = completedTarget.Handle.ToInt64(), completedTarget.ProcessId,
                            app.WindowActions.LastTargetDiagnostic,
                            ClosedByGesture = closedByGesture, ClosedByCleanup = closedByCleanup
                        }, Json));
                        await Until(() => hud.CurrentNotification is null,
                            "The completion line did not expire.", TimeSpan.FromSeconds(8));
                        before = app.LatestGestureFrame?.Sequence ?? 0;
                        await Task.Delay(400);
                        Check(hud.Visible && hud.CurrentLiveFeedback is { CameraRunning: true, FramesFresh: true } &&
                            app.LatestGestureFrame?.Sequence > before && !app.IsClosed && !engine.PreviewWanted,
                            "Live feedback and report consumption continue after the gesture result expires and every settings window is closed.");
                        Check(Field(engine, "_camera") is null && Field(engine, "_tracker") is null &&
                            !((Thread)Field(engine, "_thread")!).IsAlive,
                            "No camera, model, tracker or inference worker was started.");
                        var after = ExplorerWindows();
                        SaveWindows("explorer-after.json", after.Values);
                        Check(ExistingUnchanged(existing, after), "All pre-existing Explorer HWNDs, process identities and shell locations remain unchanged.");
                    }
                    catch (Exception error)
                    {
                        var last = consumed.LastOrDefault();
                        failure = new InvalidOperationException($"{error.Message} At failure: reports={consumed.Count}, " +
                            $"last={last}, gestureStatus={app.GestureStatus}, completions={completions}, " +
                            $"dispatch={dispatched?.Message ?? "none"}, target={app.WindowActions.LastTargetDiagnostic ?? "none"}, " +
                            $"foreground=0x{GetForegroundWindow():X}, expected=0x{verified.Handle:X}.", error);
                    }
                    finally
                    {
                        try { File.WriteAllText(Path.Combine(output, "consumed-reports.json"), JsonSerializer.Serialize(consumed, Json)); }
                        catch (IOException error) { failure ??= error; }
                        publisher.Dispose();
                        Set(engine, "_thread", null);
                        Set(engine, "_state", EngineState.Stopped);
                        service.ExitThread();
                    }
                }, null);
                Application.Run(service);
                Require(app.IsClosed && !File.Exists(HandGIEndpoint.RecordPath),
                    "The isolated service did not clear its own process record on shutdown.");
                if (failure is null) Check(true, "The isolated service shuts down cleanly without touching installed HandGI state.");
            }
            catch (Exception error) { failure ??= error; }
            finally
            {
                publisher?.Dispose();
                if (engine is not null) { Set(engine, "_thread", null); Set(engine, "_state", EngineState.Stopped); }
                if (service is not null && app?.IsClosed != true) service.ExitThread();
                app?.Shutdown();
                service?.Dispose();
                // Cleanup is explicitly separate evidence, never counted as gesture success.
                // The shell process may contain unrelated windows: it is never terminated.
                if (ownedWindow is { } owned && !existing.ContainsKey(owned.Handle))
                {
                    try
                    {
                        if (SameOwnedFolder(owned, folder))
                        {
                            PostMessageW(owned.Handle, 0x0010, 0, 0);
                            closedByCleanup = true;
                        }
                    }
                    catch (Exception error) { failure ??= error; }
                }
            }
        }) { IsBackground = true, Name = "HandGI resident Explorer close check" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(60)))
        {
            string timeout = "FAIL: Explorer verification exceeded 60 seconds. No Explorer process is eligible for termination. End only this isolated checks process.";
            File.WriteAllText(Path.Combine(output, "explorer-close-result.txt"), timeout);
            lines.TryAdd(timeout);
            // Do not restore process-global paths underneath an unresponsive fixture.
            lines.CompleteAdding();
            return 1;
        }
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", previousRoot);
        string summary = failure is null
            ? $"PASS {passed} resident Explorer checks. {(clip is null ? "Synthetic" : "Recorded video")} hand reports; real Alt+F4; camera never started.\n"
            : "FAIL resident Explorer checks: " + failure + Environment.NewLine;
        summary += $"Closed by gesture: {closedByGesture}; cleanup close requested: {closedByCleanup}.\n";
        File.WriteAllText(Path.Combine(output, "explorer-close-result.txt"), summary);
        lines.TryAdd(summary);
        lines.CompleteAdding();
        writer.Join(250); // A selected console must not stall fixture shutdown.
        return failure is null ? 0 : 1;

        void Phase(string phase)
        {
            File.WriteAllText(Path.Combine(output, "current-phase.txt"), DateTimeOffset.Now.ToString("O") + " " + phase);
            File.AppendAllText(Path.Combine(output, "progress.log"), phase + Environment.NewLine);
            lines.TryAdd(phase);
        }
        void Check(bool condition, string message)
        {
            Require(condition, message);
            passed++;
            File.AppendAllText(Path.Combine(output, "explorer-checks.txt"), "PASS " + message + Environment.NewLine);
            lines.TryAdd("PASS " + message);
        }
        void SaveWindows(string name, IEnumerable<ExplorerWindow> windows) => File.WriteAllText(Path.Combine(output, name),
            JsonSerializer.Serialize(windows.Select(window => new
            {
                Handle = window.Handle.ToInt64(), window.ProcessId, window.StartUtcTicks, window.ClassName, window.Locations
            }), Json));
    }

    private sealed record ExplorerWindow(nint Handle, int ProcessId, long StartUtcTicks, string ClassName, string[] Locations);
    private static GestureDefinition FixedClose(double seconds)
    {
        var sequence = new GestureStateMachine { TimeWindowSeconds = seconds };
        var start = sequence.AddState(GestureHandCondition.Indifferent, "Open hand", 0, 0);
        start.IsFinish = false;
        start.RightHoldMilliseconds = 200;
        var finish = sequence.AddState(GestureHandCondition.Indifferent, "Closed fist", 0, 1);
        finish.IsFinish = true;
        finish.RightHoldMilliseconds = 200;
        sequence.Connect(start.Id, finish.Id);
        return new() { Name = "Explorer Close", Action = GestureDesktopAction.CloseWindow, MinimumConfidence = .51f, Sequence = sequence };
    }
    // Read the final hand observations written by GestureVideoReplayChecks. In particular, a
    // fused open-palm score is already part of this observation; do not infer a new label
    // from its raw model probabilities. Ignore all precomputed Runtime decisions in the file.
    private sealed record VideoHand(bool Seen, long TrackId, string? Sign, float Confidence, float CenterX, float CenterY,
        float RawHandedness, float Presence, float[] Scores, float OpenPalmGeometrySupport, float[] LandmarksXYZ)
    {
        internal GestureHandSample AsSample() => new(Seen, TrackId, Sign, Confidence, CenterX, CenterY)
            { LandmarkCorroborated = OpenPalmGeometrySupport > 0 };
        internal void VerifySample(int frame, string side, GestureHandSample actual)
        {
            var expected = AsSample();
            if (actual != expected)
                throw new InvalidDataException($"Frame {frame}, {side} hand changed: expected {expected} " +
                    $"(landmark-corroborated={expected.LandmarkCorroborated}), got {actual} (landmark-corroborated={actual.LandmarkCorroborated}).");
        }
        internal void CopyTo(HandFrame hand)
        {
            hand.HasHand = Seen; hand.TrackId = TrackId; hand.SignName = Sign; hand.Confidence = Confidence;
            hand.CenterX = CenterX; hand.CenterY = CenterY; hand.Presence = Presence;
            hand.HandednessConfidence = Seen ? Math.Max(RawHandedness, 1 - RawHandedness) : 0;
            hand.OpenPalmGeometrySupport = OpenPalmGeometrySupport;
            Scores.CopyTo(hand.Ready, 0); LandmarksXYZ.CopyTo(hand.Landmarks, 0);
        }
    }
    private sealed record VideoFrame(int Frame, decimal SourceSeconds, long Elapsed100ns, VideoHand Left, VideoHand Right,
        bool HasUnassignedHand, bool PrimarySeen);
    private sealed record ExportDescription(string Name, string Action, string? ExportFile, Guid StartStateId);
    private sealed record VideoFormat(int Width, int Height, int FrameCount, bool PreviewMirror, string? RequiredSide,
        string? OtherSide, float ConfidenceMinimum, int? OpenHandHoldMs, int? ClosedFistHoldMs, double TimeWindowSeconds,
        bool WaitWhileOpeningPoseHeld = false, ExportDescription? Gesture = null);
    private sealed record VideoLabel(decimal Start, decimal End);
    private sealed record VideoClip(VideoFrame[] Frames, VideoFormat Format, VideoLabel Label, GestureDefinition? ImportedGesture)
    {
        internal static VideoClip Read(string path)
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(path))!;
            var format = JsonSerializer.Deserialize<VideoFormat>(File.ReadAllText(Path.Combine(directory, "summary.json")));
            Require(format is { Width: > 0, Height: > 0, ConfidenceMinimum: .51f, TimeWindowSeconds: 1.5 },
                "The recorded Explorer test requires the validated 51%, 1.5 s Close configuration.");
            GestureDefinition? imported = null;
            if (format!.Gesture is { ExportFile: not null } export)
            {
                var library = new GestureLibrary(Path.Combine(directory, "imported-gesture.library.json"));
                imported = library.Items.SingleOrDefault();
                Require(imported is { Action: GestureDesktopAction.CloseWindow } && imported.Name == export.Name &&
                    export.Action == nameof(GestureDesktopAction.CloseWindow) && imported.MinimumConfidence == format.ConfidenceMinimum &&
                    imported.Sequence.TimeWindowSeconds == format.TimeWindowSeconds &&
                    imported.Sequence.WaitWhileOpeningPoseHeld == format.WaitWhileOpeningPoseHeld &&
                    imported.Sequence.StartStateId == export.StartStateId && GestureLibrary.ValidateDefinition(imported) is null,
                    "The checksummed imported Close preset does not match the video inference summary.");
                var graph = imported!.Sequence;
                var first = graph.States.Single(state => state.Id == graph.StartStateId);
                Require(graph.States.Count == 2 && graph.Transitions.Count == 1 && !first.IsFinish && first.RightSign == "Open hand" &&
                    graph.States.Any(state => state.IsFinish && state.RightSign == "Closed fist" &&
                        graph.Transitions[0].From == first.Id && graph.Transitions[0].To == state.Id) &&
                    graph.States.All(state => state.LeftSign == "Indifferent" && state.RightHoldMilliseconds == 200),
                    "The imported preset must contain a right-hand opening palm and closing fist with 200 ms holds.");
            }
            else Require(format is { RequiredSide: "Right", OtherSide: "Indifferent", OpenHandHoldMs: 200,
                ClosedFistHoldMs: 200, WaitWhileOpeningPoseHeld: false }, "Unsupported fixed Close replay configuration.");
            var labels = JsonSerializer.Deserialize<VideoLabel[]>(File.ReadAllText(Path.Combine(directory, "expected.json")));
            Require(labels is { Length: 1 } && labels[0].Start <= labels[0].End,
                "The recorded Explorer test needs one annotated Close window in expected.json.");
            var frames = File.ReadLines(path).Select(line => JsonSerializer.Deserialize<VideoFrame>(line)
                ?? throw new InvalidDataException("Invalid video observation.")).ToArray();
            Require(frames.Length > 0 && frames.Length == format!.FrameCount && frames[0].Elapsed100ns == 0,
                "The video observation count or initial timestamp does not match its summary.");
            for (int i = 0; i < frames.Length; i++)
            {
                var frame = frames[i];
                Require(frame.Frame == i && (i == 0 || frame.Elapsed100ns > frames[i - 1].Elapsed100ns) &&
                    Math.Abs((frame.SourceSeconds - frames[0].SourceSeconds) * 10_000_000m - frame.Elapsed100ns) <= 1,
                    $"Video frame {i} has inconsistent presentation timestamps.");
                foreach (var hand in new[] { frame.Left, frame.Right })
                    Require(hand is not null && hand.Scores.Length == HandGraphs.ReadyCount &&
                        hand.LandmarksXYZ.Length == (hand.Seen ? HandGraphs.LandmarkCount * 3 : 0) &&
                        (!hand.Seen || GestureRuntime.ValidTrack(hand.AsSample())) && hand.Confidence is >= 0 and <= 1,
                        $"Video frame {i} has an invalid hand observation.");
            }
            return new(frames, format, labels![0], imported);
        }
    }
    private sealed record ReplayObservation(long Sequence, double CaptureMs, double ReceivedMs, string? RightSign,
        float Confidence, int Stages, string Status, long? RemainingMs, bool Armed, long ForegroundHwnd, bool Completed);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private static Dictionary<nint, ExplorerWindow> ExplorerWindows()
    {
        var locations = new Dictionary<nint, List<string>>();
        object? shell = null, windows = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", throwOnError: true)!);
            windows = ((dynamic)shell!).Windows();
            int count = ((dynamic)windows).Count;
            for (int index = 0; index < count; index++)
            {
                object? item = null;
                try
                {
                    item = ((dynamic)windows).Item(index);
                    if (item is null) continue;
                    nint handle = new(Convert.ToInt64(((dynamic)item).HWND));
                    if (!IsWindow(handle) || !IsExplorerClass(ClassName(handle))) continue;
                    string location = Convert.ToString(((dynamic)item).LocationURL) ?? "";
                    if (!locations.TryGetValue(handle, out var values)) locations.Add(handle, values = []);
                    values.Add(location);
                }
                finally { if (item is not null && Marshal.IsComObject(item)) Marshal.ReleaseComObject(item); }
            }
        }
        finally
        {
            if (windows is not null && Marshal.IsComObject(windows)) Marshal.ReleaseComObject(windows);
            if (shell is not null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
        }
        var result = new Dictionary<nint, ExplorerWindow>();
        Exception? failure = null;
        EnumWindows((handle, _) =>
        {
            try
            {
                string name = ClassName(handle);
                if (!IsExplorerClass(name)) return true;
                GetWindowThreadProcessId(handle, out uint processId);
                using var process = Process.GetProcessById(checked((int)processId));
                if (!process.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase)) return true;
                result.Add(handle, new(handle, process.Id, process.StartTime.ToUniversalTime().Ticks, name,
                    locations.TryGetValue(handle, out var values) ? values.Order(StringComparer.Ordinal).ToArray() : []));
            }
            catch (Exception error) { failure = error; return false; }
            return true;
        }, 0);
        if (failure is not null) throw new InvalidOperationException("Could not verify Explorer window identities.", failure);
        return result;
    }

    private static bool SameWindow(ExplorerWindow window)
    {
        if (!IsWindow(window.Handle) || ClassName(window.Handle) != window.ClassName) return false;
        GetWindowThreadProcessId(window.Handle, out uint processId);
        if (processId != window.ProcessId) return false;
        try
        {
            using var process = Process.GetProcessById(window.ProcessId);
            return process.StartTime.ToUniversalTime().Ticks == window.StartUtcTicks;
        }
        catch (ArgumentException) { return false; }
    }

    private static bool SameOwnedFolder(ExplorerWindow window, string folder) => SameWindow(window) &&
        ExplorerWindows().TryGetValue(window.Handle, out var current) && current.Locations.Length == 1 && SameFolder(current.Locations[0], folder);

    private static bool ExistingUnchanged(Dictionary<nint, ExplorerWindow> before, Dictionary<nint, ExplorerWindow> after)
        => before.All(pair => after.TryGetValue(pair.Key, out var current) &&
            current.ProcessId == pair.Value.ProcessId && current.StartUtcTicks == pair.Value.StartUtcTicks &&
            current.ClassName == pair.Value.ClassName && current.Locations.SequenceEqual(pair.Value.Locations, StringComparer.Ordinal));

    private static bool SameFolder(string location, string folder) => Uri.TryCreate(location, UriKind.Absolute, out var uri) && uri.IsFile &&
        Path.GetFullPath(uri.LocalPath).TrimEnd(Path.DirectorySeparatorChar).Equals(folder.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    private static bool IsExplorerClass(string name) => name is "CabinetWClass" or "ExploreWClass";
    private static void OutsideProfiles(string output)
    {
        string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        string profiles = Directory.GetParent(profile)?.FullName ?? profile;
        Require(!output.Equals(profiles, StringComparison.OrdinalIgnoreCase) &&
            !output.StartsWith(profiles + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase),
            "Explorer verification evidence and scratch must remain outside Windows user profiles.");
    }
    private static void TakeForeground(nint window)
    {
        if (GetForegroundWindow() == window) return;
        uint foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out _), currentThread = GetCurrentThreadId();
        bool attached = foregroundThread != 0 && foregroundThread != currentThread && AttachThreadInput(currentThread, foregroundThread, true);
        try { ShowWindow(window, 9); BringWindowToTop(window); SetForegroundWindow(window); }
        finally { if (attached) AttachThreadInput(currentThread, foregroundThread, false); }
    }
    private static void CaptureWindow(nint window, string file)
    {
        using var bitmap = CaptureBitmap(window);
        bitmap.Save(file, System.Drawing.Imaging.ImageFormat.Png);
    }
    private static Bitmap CaptureBitmap(nint window)
    {
        NativeRectangle bounds = default;
        Require(IsWindowVisible(window) && GetWindowRect(window, out bounds), "Cannot capture the visible verification window.");
        Require(bounds.Right > bounds.Left && bounds.Bottom > bounds.Top, "The verification window has invalid bounds.");
        var bitmap = new Bitmap(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
        try
        {
            using var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bitmap.Size);
            return bitmap;
        }
        catch { bitmap.Dispose(); throw; }
    }
    private static async Task Until(Func<bool> condition, string problem, TimeSpan? timeout = null)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            if (elapsed.Elapsed > (timeout ?? TimeSpan.FromSeconds(6))) throw new InvalidOperationException(problem);
            await Task.Delay(25);
        }
    }
    private sealed class ReportPublisher : IDisposable
    {
        private readonly GestureEngine engine;
        private readonly object gate = new();
        private readonly System.Threading.Timer timer;
        private string? rightSign;
        private float rightConfidence = .90f;
        private bool stepping;
        private bool stopped;
        private long sequence;
        internal ReportPublisher(GestureEngine engine)
        {
            this.engine = engine;
            timer = new System.Threading.Timer(_ =>
            {
                lock (gate)
                    if (!stopped && !stepping) Publish(rightSign, rightConfidence, QpcClock.Now100ns());
            }, null, 0, 25);
        }
        internal long BeginStepping()
        {
            lock (gate) { stepping = true; return QpcClock.Now100ns(); }
        }
        internal long PublishStep(string sign, long captured, float confidence)
        {
            lock (gate) return Publish(sign, confidence, captured);
        }
        internal long PublishRecorded(VideoFrame sample, VideoFormat format, long captured)
        {
            lock (gate)
            {
                var report = new FrameReport { Sequence = ++sequence, Timestamp100ns = captured, Width = format.Width,
                    Height = format.Height, Mirror = format.PreviewMirror, HandPresenceUncertain = sample.HasUnassignedHand,
                    HasHand = sample.PrimarySeen, When = DateTime.Now };
                sample.Left.CopyTo(report.LeftHand); sample.Right.CopyTo(report.RightHand);
                engine.PublishReport(report);
                return sequence;
            }
        }
        internal void Resume(string? sign, float confidence = .90f)
        {
            lock (gate) { rightSign = sign; rightConfidence = confidence; stepping = false; }
        }
        private long Publish(string? sign, float confidence, long captured)
        {
            var report = new FrameReport
            {
                Sequence = ++sequence, Timestamp100ns = captured,
                Width = 640, Height = 480, Mirror = true, When = DateTime.Now, Fps = stepping ? 20 : 40
            };
            if (sign is not null)
            {
                var observation = new HandObservation { HasHand = true, TrackId = 2, Presence = .99f, Handedness = .99f };
                observation.Ready[0] = 1 - confidence;
                observation.Ready[sign == "Open hand" ? 4 : 3] = confidence;
                report.RightHand.Set(observation, 640, 480);
                report.HasHand = true;
            }
            engine.PublishReport(report);
            return sequence;
        }
        public void Dispose() { lock (gate) stopped = true; timer.Dispose(); }
    }
    private sealed class ForbiddenVolume : IVolumeSink
    {
        public float Level => .5f;
        public bool Muted => false;
        public void SetLevel(float level) => throw new InvalidOperationException("Explorer checks must not change audio.");
        public void ToggleMute() => throw new InvalidOperationException("Explorer checks must not change audio.");
        public event Action<float, bool>? Changed { add { } remove { } }
    }
    private sealed class QuietLog : ILog { public void Write(LogLevel level, string message) { } }
    private static object? Field(object target, string name) => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target);
    private static void Set(object target, string name, object? value) => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(target, value);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static string Title(nint window) { var text = new StringBuilder(1024); GetWindowTextW(window, text, text.Capacity); return text.ToString(); }
    private static string ClassName(nint window) { var text = new StringBuilder(256); GetClassNameW(window, text, text.Capacity); return text.ToString(); }
    private delegate bool EnumWindow(nint window, nint parameter);
    [StructLayout(LayoutKind.Sequential)] private struct NativeRectangle { internal int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindow callback, nint parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out NativeRectangle rectangle);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(nint window);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint attach, uint attachTo, bool join);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(nint window, StringBuilder text, int length);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint window, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);
}
