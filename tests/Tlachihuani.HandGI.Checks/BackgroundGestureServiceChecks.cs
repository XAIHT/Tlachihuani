// Tlachihuani — Angela López Mendoza · XAIHT
// Real service message loop and report transport, with synthetic inference only. No camera/model startup.
using System.Diagnostics;
using System.Reflection;
using HandGI.App;
using HandGI.Core.Audio;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Util;
using HandGI.Core.Vision;
using Tlachihuani.Windows;

internal static class BackgroundGestureServiceChecks
{
    internal static int Run(string destination)
    {
        string output = Path.GetFullPath(destination);
        string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        Require(!output.Equals(profile, StringComparison.OrdinalIgnoreCase) &&
            !output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase),
            "Background checks require a destination outside Windows user profiles.");
        Directory.CreateDirectory(output);
        string isolated = Path.Combine(output, "background-service-" + Guid.NewGuid().ToString("N"));
        string? previousRoot = Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", isolated);
        Exception? failure = null;
        int passed = 0;
        var thread = new Thread(() =>
        {
            HandGIService? service = null;
            AppController? app = null;
            GestureEngine? engine = null;
            ReportPublisher? publisher = null;
            Form? target = null;
            try
            {
                Require(Path.GetFullPath(AppPaths.DataRoot).Equals(Path.Combine(isolated, "HandGI"), StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFullPath(HandGIEndpoint.Folder).Equals(Path.Combine(isolated, "HandGI"), StringComparison.OrdinalIgnoreCase),
                    "Product paths were initialized before test isolation; use this check's separate process route.");
                SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
                var ui = SynchronizationContext.Current!;
                target = new Form
                {
                    Text = "HandGI background service — owned Close target",
                    StartPosition = FormStartPosition.CenterScreen, Size = new Size(580, 340),
                    BackColor = Color.FromArgb(28, 35, 46)
                };
                target.Controls.Add(new Label
                {
                    Dock = DockStyle.Fill, ForeColor = Color.White, TextAlign = ContentAlignment.MiddleCenter,
                    Text = "Camera OFF — synthetic hand reports\n\nThe real service must close only this owned window\nafter the HandGI settings window has closed."
                });
                nint ownedHandle = target.Handle;
                var actions = WindowGestureActions.CreateForOwnedTestWindow(ownedHandle);
                File.WriteAllText(AppPaths.SettingsFile, """{ "ShowOsd": false }""");
                app = new AppController(new HandGiLog(null), actions);
                Check(app.Settings.ShowGestureBanner && !app.Settings.ShowOsd,
                    "Existing settings default the gesture banner on independently of the volume display.");
                var sequence = new GestureStateMachine { TimeWindowSeconds = 5 };
                var start = sequence.AddState(GestureHandCondition.Indifferent, "Open hand", 0, 0);
                start.IsFinish = false;
                var finish = sequence.AddState(GestureHandCondition.Indifferent, "Closed fist", 0, 1);
                finish.IsFinish = true;
                sequence.Connect(start.Id, finish.Id);
                var definition = new GestureDefinition
                {
                    Name = "Background Close", Enabled = true, Action = GestureDesktopAction.CloseWindow,
                    MinimumConfidence = .51f, Sequence = sequence
                };
                app.GestureLibrary.Upsert(definition);
                app.Settings.StartArmed = true;
                service = (HandGIService)typeof(HandGIService)
                    .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, null,
                        [typeof(AppController), typeof(string), typeof(bool), typeof(bool)], null)!
                    .Invoke([app, null, true, false]);
                Check(!service.HandControlOn && app.Engine is null,
                    "Camera-off startup reports paused despite a saved StartArmed preference.");
                service.SetHandControl(false, "camera-off deferred pause check");
                Check(!service.HandControlOn && app.Engine is null,
                    "Pause before engine creation overrides StartArmed without starting a camera.");
                service.SetHandControl(true, "camera-off deferred arm check");
                Check(service.HandControlOn && app.Engine is null,
                    "Arm before engine creation records the latest intent without starting a camera.");
                service.StopCameraAsync().GetAwaiter().GetResult();
                Check(!service.HandControlOn && app.Engine is null,
                    "Explicit Stop clears a deferred Arm without creating an engine or camera.");
                service.SetHandControl(false, "camera-off deferred final pause check");
                engine = new GestureEngine([], [], null!, new ForbiddenVolume(), new QuietLog());
                engine.Armed = app.Settings.StartArmed;
                // The host checks both State and IsRunning. This never-started marker does not run
                // a worker. It is cleared before shutdown; no camera, tracker or model is created.
                Set(engine, "_state", EngineState.Running);
                Set(engine, "_thread", new Thread(() => { }));
                typeof(AppController).GetProperty(nameof(AppController.Engine))!.SetValue(app, engine);
                typeof(HandGIService).GetMethod("ApplyPendingHandControl", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(service, null);
                Check(!engine.Armed && !service.HandControlOn,
                    "The pending Pause wins over the startup preference when the engine becomes available.");
                service.SetHandControl(true, "camera-off existing engine check");
                typeof(HandGIService).GetMethod("ApplyPendingHandControl", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(service, null);
                Check(engine.Armed, "A consumed startup intent cannot overwrite a later explicit Arm.");
                service.SetHandControl(false, "camera-off initial paused fixture");
                publisher = new ReportPublisher(engine);
                int requests = 0, completions = 0;
                WindowActionResult? dispatched = null;
                bool closed = false;
                target.FormClosing += (_, _) => requests++;
                target.FormClosed += (_, _) => closed = true;
                app.GestureFeedbackChanged += () =>
                {
                    if (app.GestureFeedback.Completion?.GestureId == definition.Id)
                    { completions++; dispatched = app.WindowActions.LastResult; }
                };
                ui.Post(async _ =>
                {
                    try
                    {
                        target.Show();
                        typeof(HandGIService).GetMethod("Show", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                            .Invoke(service, ["signs"]);
                        await Until(() => Field(service, "settings") is Form { Visible: true } && engine.PreviewWanted && app.LatestGestureFrame is not null,
                            "Settings did not show with preview requested.");
                        Check(app.LatestGestureFrame is not null, "The service consumes synthetic reports while settings are open.");
                        var settings = (SettingsForm)Field(service, "settings")!;
                        settings.ShowPage("camera");
                        var bannerOption = (CheckBox)Field(settings, "showGestureBanner")!;
                        var hud = (GestureOsd)Field(service, "gestureOsd")!;
                        await Until(() => hud.Visible && hud.CurrentLiveFeedback?.CameraRunning == true,
                            "The enabled banner did not show synthetic live reports.");
                        Check(bannerOption.Visible && bannerOption.Checked, "HandGI's Camera settings expose the enabled FPS banner.");
                        var sign = new GestureEvent(GestureEventKind.Started, 0, "Thumb up", GestureAction.None,
                            "", 0, true, 0, DateTime.Now);
                        app.NotifyStaticGesture(sign);
                        Check(hud.CurrentNotification?.Name == sign.ClassName, "A sign result reaches the enabled banner.");

                        bannerOption.Checked = false;
                        Check(!hud.Visible && hud.CurrentNotification is null && hud.CurrentLiveFeedback is null &&
                            !AppSettings.Load(app.Log).ShowGestureBanner && !app.Settings.ShowOsd,
                            "Turning the banner off hides and clears it immediately and saves the choice.");
                        app.NotifyStaticGesture(sign);
                        long hiddenAt = app.LatestGestureFrame!.Sequence;
                        await Until(() => app.LatestGestureFrame?.Sequence > hiddenAt + 5,
                            "Turning the banner off stopped hand observations.");
                        Check(!hud.Visible && hud.CurrentNotification is null && hud.CurrentLiveFeedback is null,
                            "Fresh hand observations and sign results keep the disabled banner hidden.");
                        bannerOption.Checked = true;
                        Check(hud.Visible && hud.CurrentLiveFeedback?.CameraRunning == true && hud.CurrentNotification is null &&
                            AppSettings.Load(app.Log).ShowGestureBanner && !app.Settings.ShowOsd,
                            "Re-enabling shows current live feedback immediately without replaying the old notice or changing volume settings.");
                        settings.Close();
                        await Until(() => Field(service, "settings") is null && !engine.PreviewWanted,
                            "Closing settings failed to disable only the preview.");
                        Check(settings.IsDisposed && !app.IsClosed && !app.GesturePracticeVisible &&
                            ((System.Windows.Forms.Timer)Field(service, "pump")!).Enabled,
                            "Closing settings leaves the real service pump alive without Practice or settings.");
                        Check(UserProcessRecord.Read(HandGIEndpoint.RecordPath)?.Pid == Environment.ProcessId,
                            "Closing settings preserves this isolated service's owned process record.");
                        DesktopChecks.TakeForeground(target);
                        service.SetHandControl(true, "camera-off background check");
                        long before = app.LatestGestureFrame?.Sequence ?? 0;
                        await Until(() => app.LatestGestureFrame?.Sequence > before,
                            "The real service stopped consuming reports after settings closed.");
                        Check(!engine.PreviewWanted && service.HandControlOn && !engine.SuppressActions,
                            "Background control remains armed while camera-preview rendering is off.");
                        publisher.RightSign = "Open hand";
                        await Until(() => app.GestureFeedback.MatchCount == 1 && app.GestureFeedback.GestureId == definition.Id,
                            "The background service never confirmed the opening stage. " + app.GestureStatus);
                        Check(requests == 0, "The opening stage alone does not close the owned target.");
                        publisher.RightSign = "Closed fist";
                        await Until(() => closed, "The background service did not close its owned target. " + app.GestureStatus);
                        publisher.RightSign = null;
                        Check(completions == 1 && requests == 1 && dispatched is { Success: true } &&
                            dispatched.Target?.Handle == ownedHandle,
                            "The report-driven service completes Close once and closes only the exact owned target.");
                        var notification = (GestureOsd)Field(service, "gestureOsd")!;
                        Check(notification.Visible && notification.CurrentNotification is
                            { Name: "Background Close", Kind: GestureNotificationKind.Success } displayed &&
                            displayed.TargetHandle == ownedHandle && !app.Settings.ShowOsd,
                            "The recognized Close shows feedback after dispatch even when the volume display preference is off.");
                        // Live tracking must remain visible after the transient action
                        // result expires, even with every settings window closed.
                        await Task.Delay(GestureOsd.DisplayMilliseconds + 300);
                        before = app.LatestGestureFrame?.Sequence ?? 0;
                        await Task.Delay(700);
                        Check(!app.IsClosed && !engine.PreviewWanted && notification.Visible &&
                            app.LatestGestureFrame?.Sequence > before,
                            "The service keeps consuming reports and displaying live feedback after settings and the target close.");
                        // How long a finished frame waits for the window thread: with the 33 ms timer alone,
                        // and with the report event that AppController connects when it creates its engine.
                        var timerOnly = await Waits();
                        engine.ReportPublished += () => ((Action?)Field(app, "GestureReportReady"))?.Invoke();
                        var atOnce = await Waits();
                        Check(atOnce.Mean < timerOnly.Mean / 2,
                            $"A camera frame is used when it is read: it waits {atOnce.Mean:0.0} ms (longest {atOnce.Longest:0.0}, {atOnce.Shared} of 80 read together), " +
                            $"and waited {timerOnly.Mean:0.0} ms (longest {timerOnly.Longest:0.0}, {timerOnly.Shared} of 80) with the timer alone.");
                        async Task<(double Mean, double Longest, int Shared)> Waits()
                        {
                            var waits = new List<double>();
                            int shared = 0;
                            long last = app.LatestGestureFrame!.Sequence;
                            void Seen()
                            {
                                long now = QpcClock.Now100ns(), newest = app.LatestGestureFrame!.Sequence;
                                if (newest - last > 1) shared += (int)(newest - last);
                                for (; last < newest; last++) waits.Add((now - publisher.PublishedAt(last + 1)) / 10_000d);
                            }
                            app.GestureFeedbackChanged += Seen;
                            await Until(() => waits.Count >= 80, "The service stopped reading camera frames.");
                            app.GestureFeedbackChanged -= Seen;
                            return (waits.Average(), waits.Max(), shared);
                        }
                        Check(Field(engine, "_camera") is null && Field(engine, "_tracker") is null &&
                            !((Thread)Field(engine, "_thread")!).IsAlive,
                            "No capture, inference worker, GPU tracker or camera was started.");
                    }
                    catch (Exception error) { failure = error; }
                    finally
                    {
                        publisher.Dispose();
                        Set(engine, "_thread", null);
                        Set(engine, "_state", EngineState.Stopped);
                        service.ExitThread();
                    }
                }, null);
                Application.Run(service);
                Require(app.IsClosed && !File.Exists(HandGIEndpoint.RecordPath),
                    "Stopping the isolated service did not close its controller and clear its own record.");
                if (failure is null) Check(true, "Service shutdown clears only the isolated record and stops the owned message loop.");
            }
            catch (Exception error) { failure ??= error; }
            finally
            {
                publisher?.Dispose();
                if (engine is not null) { Set(engine, "_thread", null); Set(engine, "_state", EngineState.Stopped); }
                if (service is not null && app?.IsClosed != true) service.ExitThread();
                app?.Shutdown();
                service?.Dispose();
                target?.Dispose();
            }
        }) { IsBackground = true, Name = "HandGI background service check" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(35)))
        {
            // This route runs in its own check process. Do not restore global paths beneath
            // an unresponsive background fixture, or let its cleanup touch installed state.
            Console.Error.WriteLine("FAIL: background service check exceeded 35 seconds; end this isolated check process.");
            return 1;
        }
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", previousRoot);
        string result = failure is null
            ? $"PASS {passed} background service checks. Synthetic reports; camera never started.\n"
            : "FAIL background service checks: " + failure + Environment.NewLine;
        File.WriteAllText(Path.Combine(output, "background-service-result.txt"), result);
        Console.WriteLine(result);
        return failure is null ? 0 : 1;

        void Check(bool condition, string message)
        {
            Require(condition, message); passed++;
            Console.WriteLine("PASS " + message);
            File.AppendAllText(Path.Combine(output, "background-service-checks.txt"), "PASS " + message + Environment.NewLine);
        }
    }

    private static async Task Until(Func<bool> condition, string problem, TimeSpan? timeout = null)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            if (elapsed.Elapsed > (timeout ?? TimeSpan.FromSeconds(5))) throw new InvalidOperationException(problem);
            await Task.Delay(20);
        }
    }

    private sealed class ReportPublisher : IDisposable
    {
        private readonly GestureEngine engine;
        private readonly object gate = new();
        private readonly System.Threading.Timer timer;
        private string? rightSign;
        private bool stopped;
        private long sequence;
        private readonly long[] published = new long[8192];
        internal long PublishedAt(long report) => Volatile.Read(ref published[report % published.Length]);
        internal string? RightSign { get => Volatile.Read(ref rightSign); set => Volatile.Write(ref rightSign, value); }
        internal ReportPublisher(GestureEngine engine)
        {
            this.engine = engine;
            timer = new System.Threading.Timer(_ => Publish(), null, 0, 25);
        }
        private void Publish()
        {
            lock (gate)
            {
                if (stopped) return;
                var report = new FrameReport
                {
                    Sequence = ++sequence, Timestamp100ns = QpcClock.Now100ns(),
                    Width = 640, Height = 480, Mirror = true, When = DateTime.Now, Fps = 40
                };
                if (RightSign is string sign)
                {
                    var observation = new HandObservation { HasHand = true, TrackId = 2, Presence = .99f, Handedness = .99f };
                    observation.Ready[sign == "Open hand" ? 4 : 3] = .95f;
                    report.RightHand.Set(observation, 640, 480);
                    report.HasHand = true;
                }
                Volatile.Write(ref published[sequence % published.Length], QpcClock.Now100ns());
                engine.PublishReport(report);
            }
        }
        public void Dispose()
        {
            lock (gate) stopped = true;
            timer.Dispose();
        }
    }

    private sealed class ForbiddenVolume : IVolumeSink
    {
        public float Level => .5f;
        public bool Muted => false;
        public void SetLevel(float level) => throw new InvalidOperationException("Background checks must not change audio.");
        public void ToggleMute() => throw new InvalidOperationException("Background checks must not change audio.");
        public event Action<float, bool>? Changed { add { } remove { } }
    }
    private sealed class QuietLog : ILog { public void Write(LogLevel level, string message) { } }
    private static object? Field(object target, string name)
        => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(target);
    private static void Set(object target, string name, object? value)
        => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(target, value);
    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
