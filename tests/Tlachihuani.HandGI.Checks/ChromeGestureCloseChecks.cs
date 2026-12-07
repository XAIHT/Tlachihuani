// Tlachihuani — Angela López Mendoza · XAIHT
// Visible external Chrome verification. Synthetic hand observations; camera never created.
// Only the exact browser process/window launched with this check's fresh profile may be closed.
using System.Diagnostics;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using HandGI.App;
using HandGI.Core.Util;
using Tlachihuani.Windows;

internal static class ChromeGestureCloseChecks
{
    internal static int Run(string destination, string chromeExecutable)
    {
        // Keep GetWindowRect and CopyFromScreen in physical pixels on scaled displays.
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        string output = Path.GetFullPath(destination);
        OutsideProfiles(output);
        string executable = Path.GetFullPath(chromeExecutable);
        if (!File.Exists(executable) || !Path.GetFileName(executable).Equals("chrome.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Supply the installed Google Chrome executable.", nameof(chromeExecutable));
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new InvalidOperationException("Use a fresh evidence directory for the Chrome close check.");
        Directory.CreateDirectory(output);
        string? originalUserDirectory = Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", Path.Combine(output, "handgi-user"));
        int exitCode = 1;
        using var cancellation = new CancellationTokenSource();
        using var consoleLines = new BlockingCollection<string>(100);
        var consoleWriter = new Thread(() =>
        {
            try { foreach (string line in consoleLines.GetConsumingEnumerable()) Console.WriteLine(line); }
            catch (ObjectDisposedException) { }
        }) { IsBackground = true, Name = "HandGI Chrome check console output" };
        consoleWriter.Start();
        void Output(string line)
        {
            File.AppendAllText(Path.Combine(output, "progress.log"), line + Environment.NewLine);
            consoleLines.TryAdd(line); // Console QuickEdit must not block the UI or timeout handling.
        }
        void Phase(string phase) => File.WriteAllText(Path.Combine(output, "current-phase.txt"), DateTimeOffset.Now.ToString("O") + " " + phase);
        var thread = new Thread(() =>
        {
            using var window = new Form
            {
                Text = "HandGI — real Chrome close verification · camera OFF",
                StartPosition = FormStartPosition.CenterScreen, Size = new Size(820, 430),
                BackColor = Color.FromArgb(28, 35, 46), ForeColor = Color.White
            };
            var status = new Label
            {
                Dock = DockStyle.Fill, Padding = new Padding(32), TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 15),
                Text = "Opening a separate Chrome window.\n\nCamera OFF. Your existing Chrome tabs are outside this check."
            };
            window.Controls.Add(status);
            bool finished = false;
            window.FormClosing += (_, args) => { if (!finished) { args.Cancel = true; cancellation.Cancel(); } };
            window.Shown += async (_, _) =>
            {
                Process? browser = null;
                ProcessIdentity? owned = null;
                AppController? app = null;
                GestureOsd? gestureOsd = null;
                nint browserWindow = 0;
                WindowTarget? target = null;
                FileStream? chromeOutput = null, chromeError = null;
                Task? chromeOutputDrain = null, chromeErrorDrain = null;
                using var drainCancellation = new CancellationTokenSource();
                var existing = new Dictionary<nint, (int Pid, long Created)>();
                var reports = new List<object>();
                string failure = "";
                bool gestureClosedWindow = false, cleanupClosedWindow = false;
                int checks = 0;
                var watchdog = Task.Run(async () =>
                {
                    var elapsed = Stopwatch.StartNew();
                    while (!Volatile.Read(ref finished) && !cancellation.IsCancellationRequested &&
                        !File.Exists(Path.Combine(output, "cancel-check")) && elapsed.Elapsed < TimeSpan.FromMinutes(2))
                        await Task.Delay(250);
                    if (Volatile.Read(ref finished)) return;
                    string reason = elapsed.Elapsed >= TimeSpan.FromMinutes(2) ? "Overall Chrome verification timeout." : "Chrome verification cancellation requested.";
                    File.WriteAllText(Path.Combine(output, "watchdog.txt"), reason);
                    cancellation.Cancel();
                    // Normal cancellation is handled on the UI thread, including owned-process cleanup.
                    await Task.Delay(15_000);
                    if (Volatile.Read(ref finished)) return;
                    var stoppedOwned = Interlocked.Exchange(ref owned, null);
                    try { if (stoppedOwned is not null && !stoppedOwned.HasExited) stoppedOwned.Terminate(1); }
                    catch (Exception error) { File.AppendAllText(Path.Combine(output, "watchdog.txt"), Environment.NewLine + error); }
                    finally { stoppedOwned?.Dispose(); }
                    File.WriteAllText(Path.Combine(output, "chrome-close-result.txt"), "FAIL: " + reason + " Only the owned Chrome process was eligible for cleanup; the checks process remains available for controlled recovery.");
                });
                try
                {
                    Phase("Reading pre-existing Chrome window identities");
                    existing = ChromeWindows();
                    string marker = "HandGI Chrome check " + Guid.NewGuid().ToString("N");
                    string profile = Path.Combine(output, "chrome-profile");
                    string scratch = Path.Combine(output, "scratch");
                    Directory.CreateDirectory(profile); Directory.CreateDirectory(scratch);
                    string page = Path.Combine(output, "chrome-close-check.html");
                    File.WriteAllText(page, "<!doctype html><html><head><meta charset=\"utf-8\"><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'\"><title>" + marker +
                        "</title><style>body{background:#1c232e;color:#eef5fa;font:24px 'Segoe UI',sans-serif;padding:70px}h1{color:#69d6ca}p{max-width:850px;line-height:1.6}</style></head>" +
                        "<body><h1>HandGI · Close window verification</h1><p>This is a separate Chrome window with a fresh test profile.</p>" +
                        "<p>1. Practice must recognize the gesture and keep this window open.<br>2. Armed hand control must close this exact window.</p>" +
                        "<p>Camera OFF · Synthetic Open hand → Closed fist observations.<br>Your existing Chrome tabs are not part of this check.</p></body></html>");
                    var start = new ProcessStartInfo(executable)
                    {
                        UseShellExecute = false, CreateNoWindow = false, WindowStyle = ProcessWindowStyle.Normal,
                        WorkingDirectory = output, RedirectStandardOutput = true, RedirectStandardError = true
                    };
                    start.Environment["TEMP"] = scratch; start.Environment["TMP"] = scratch;
                    foreach (string argument in new[] { "--user-data-dir=" + profile, "--no-first-run", "--no-default-browser-check",
                        "--disable-background-mode", "--disable-sync", "--new-window", "--window-size=1100,760", new Uri(page).AbsoluteUri })
                        start.ArgumentList.Add(argument);
                    chromeOutput = new FileStream(Path.Combine(output, "chrome-stdout.log"), FileMode.CreateNew,
                        FileAccess.Write, FileShare.ReadWrite, 4096, useAsync: true);
                    chromeError = new FileStream(Path.Combine(output, "chrome-stderr.log"), FileMode.CreateNew,
                        FileAccess.Write, FileShare.ReadWrite, 4096, useAsync: true);
                    browser = Process.Start(start) ?? throw new InvalidOperationException("Chrome did not start.");
                    // Chrome emits nonfatal diagnostics on stderr. Never let those inherit the
                    // foreground PowerShell pipeline, where ErrorAction=Stop can abort the harness.
                    // Start both drains before any process/window wait so neither pipe can fill.
                    chromeOutputDrain = browser.StandardOutput.BaseStream.CopyToAsync(chromeOutput, drainCancellation.Token);
                    chromeErrorDrain = browser.StandardError.BaseStream.CopyToAsync(chromeError, drainCancellation.Token);
                    owned = ProcessIdentity.Open(browser.Id, terminate: true);
                    File.WriteAllText(Path.Combine(output, "owned-process.json"), JsonSerializer.Serialize(new
                    { owned.Id, owned.CreationTime, owned.ImagePath }, Json));
                    Check(UserProcessRecord.SamePath(owned.ImagePath, executable), "The owned process runs the requested Chrome executable");
                    await WaitUntil(() =>
                    {
                        Phase("Reading owned Chrome process exit state");
                        if (owned.HasExited) throw new InvalidOperationException("The owned Chrome launcher exited before its window appeared. No unrelated Chrome process will be adopted.");
                        Phase("Enumerating windows of the owned Chrome process");
                        browserWindow = FindWindow(owned.Id, marker);
                        Phase("Chrome window enumeration returned 0x" + browserWindow.ToString("X"));
                        return browserWindow != 0;
                    }, 30_000, "Waiting for the visible, owned Chrome window", cancellation.Token);
                    Phase("Reading Chrome process metadata and exact marker title");
                    browser.Refresh();
                    target = new WindowTarget(browserWindow, owned.Id, browser.StartTime.ToUniversalTime().Ticks,
                        Title(browserWindow), browser.ProcessName, ClassName(browserWindow));
                    Check(target.Title == marker || target.Title == marker + " - Google Chrome",
                        "The exact Chrome title identifies this check's local marker page");
                    Check(!existing.ContainsKey(browserWindow) && SameOwnedWindow(), "The Chrome HWND and process identity belong only to this new check");
                    var actions = WindowGestureActions.CreateForVerifiedExternalTestWindow(target);
                    app = new AppController(new HandGiLog(null), actions);
                    gestureOsd = new GestureOsd();
                    app.GestureNotificationReady += gestureOsd.ShowNotification;
                    Check(app.Engine is null, "Constructing the real coordinator did not create a camera engine");
                    var graph = new GestureStateMachine();
                    var open = graph.AddState(GestureHandCondition.Indifferent, "Open hand", 0, 0);
                    var fist = graph.AddState(GestureHandCondition.Indifferent, "Closed fist", 0, 120);
                    open.IsFinish = false; fist.IsFinish = true; graph.Connect(open.Id, fist.Id);
                    var definition = new GestureDefinition
                    {
                        Name = "Close isolated Chrome", Enabled = true, Action = GestureDesktopAction.CloseWindow,
                        MinimumConfidence = .55f, Sequence = graph
                    };
                    app.GestureLibrary.Upsert(definition);
                    long sequence = 0;
                    await FocusChrome();
                    await Task.Delay(5000, cancellation.Token);
                    Check(GetForegroundWindow() == browserWindow && SameOwnedWindow(), "The disposable Chrome window is visibly foreground before replay");
                    Capture(browserWindow, "01-chrome-before.png");
                    status.Text = "Practice: Open hand → Closed fist.\n\nThe separate Chrome window must remain open.";
                    app.BeginGesturePractice(definition.Id);
                    app.SetGestureArmed(false);
                    await Hold("Open hand", armed: false);
                    await Hold("Closed fist", armed: false);
                    Check(app.PracticeFeedback.Completion?.GestureId == definition.Id, "Practice reaches READY through the production coordinator");
                    await Task.Delay(300, cancellation.Token);
                    Check(SameOwnedWindow(), "Practice READY leaves the real Chrome window open");
                    Check(gestureOsd.Visible && gestureOsd.CurrentNotification is { Kind: GestureNotificationKind.Practice } &&
                        GetForegroundWindow() == browserWindow, "Practice notification is visible without taking focus from Chrome");
                    Capture(browserWindow, "02-practice-ready-chrome-open.png");
                    Capture(gestureOsd.Handle, "02-practice-notification.png");
                    await Task.Delay(5000, cancellation.Token);
                    app.EndGesturePractice();
                    app.SetGestureArmed(true);
                    status.Text = "Armed hand control: Open hand → Closed fist.\n\nOnly the verified Chrome window may receive Close.";
                    await FocusChrome();
                    await Hold("Open hand", armed: true);
                    Check(app.GestureFeedback.MatchCount == 1 && app.GestureFeedback.Completion is null,
                        "The real coordinator locks the first stage without closing Chrome");
                    await Hold("Closed fist", armed: true);
                    Check(app.GestureFeedback.Completion?.GestureId == definition.Id, "Armed replay completes the configured Close gesture");
                    var action = app.WindowActions.LastResult;
                    File.WriteAllText(Path.Combine(output, "dispatch-result.json"), JsonSerializer.Serialize(new
                    {
                        action.Success, action.Message, TargetHandle = action.Target?.Handle.ToInt64(),
                        ProcessId = action.Target?.ProcessId, ProcessStartUtcTicks = action.Target?.ProcessStartUtcTicks,
                        ExpectedHandle = browserWindow.ToInt64(),
                        ExpectedPid = owned.Id, CoordinatorStatus = app.GestureStatus, CameraEngineCreated = app.Engine is not null,
                        TargetDiagnostic = app.WindowActions.LastTargetDiagnostic
                    }, Json));
                    if (!action.Success)
                    {
                        if (SameOwnedWindow()) Capture(browserWindow, "03-close-rejected-chrome-open.png");
                        throw new InvalidOperationException("Gesture recognized, but production dispatch failed: " + action.Message);
                    }
                    Check(action.Target is { } dispatched && dispatched.Handle == browserWindow && dispatched.ProcessId == owned.Id &&
                        dispatched.ProcessStartUtcTicks == target.ProcessStartUtcTicks,
                        "Production dispatch sent Close only to the verified external Chrome identity");
                    await WaitUntil(() => !IsWindow(browserWindow), 10_000, "Waiting for Chrome to honor its normal close request", cancellation.Token);
                    gestureClosedWindow = true;
                    Check(!IsWindow(browserWindow), "The real Chrome HWND disappears after the gesture action, before cleanup");
                    Check(gestureOsd.Visible && gestureOsd.CurrentNotification is { Kind: GestureNotificationKind.Success } notification &&
                        notification.TargetHandle == browserWindow && GetForegroundWindow() != gestureOsd.Handle,
                        "Close result notification remains visible without becoming the foreground target");
                    await Task.Delay(150, cancellation.Token);
                    Capture(gestureOsd.Handle, "03-close-notification.png");
                    Check(app.Engine is null, "The complete external-window replay kept the camera engine absent");
                    CheckExistingWindows();
                    status.Text = "PASS — Chrome closed through HandGI.\n\nPractice kept it open. Armed gesture dispatch closed it.\nCamera stayed OFF. Existing Chrome windows remain intact.";
                    DesktopChecks.TakeForeground(window);
                    await Task.Delay(300, cancellation.Token);
                    Capture(window.Handle, "04-after-gesture-chrome-closed.png");
                    await Task.Delay(5000, cancellation.Token);
                    exitCode = 0;

                    async Task Hold(string sign, bool armed)
                    {
                        Feed(sign, armed);
                        await Task.Delay(220, cancellation.Token);
                        Feed(sign, armed);
                    }
                    void Feed(string sign, bool armed)
                    {
                        cancellation.Token.ThrowIfCancellationRequested();
                        if (armed) CheckTargetBeforeFrame();
                        long time = QpcClock.Now100ns();
                        var absent = new GestureHandSample(false, 0, null, 0, 0, 0);
                        var hand = new GestureHandSample(true, 73, sign, .95f, .65f, .5f);
                        var frame = new GestureFrame(++sequence, time / 10_000, absent, hand, PreciseTimestamp100ns: time);
                        app!.ProcessGestureFrame(frame, time / 10_000, armed, time);
                        reports.Add(new
                        {
                            frame.Sequence, frame.Timestamp100ns, Sign = sign, Armed = armed, app.GestureStatus,
                            Status = app.GestureFeedback.Status.ToString(), app.GestureFeedback.MatchCount,
                            Completed = app.GestureFeedback.Completion is not null,
                            PracticeCompleted = app.PracticeFeedback.Completion is not null,
                            Action = app.WindowActions.LastResult.Message,
                            TargetDiagnostic = app.WindowActions.LastTargetDiagnostic
                        });
                        Output($"Chrome replay {sequence}: {sign}; armed={armed}; {app.GestureStatus}");
                    }
                    void CheckTargetBeforeFrame()
                    {
                        if (!SameOwnedWindow() || GetForegroundWindow() != browserWindow)
                            throw new InvalidOperationException("The owned Chrome window lost foreground or identity. Replay stopped without redirecting its target.");
                    }
                    async Task FocusChrome()
                    {
                        var activation = Stopwatch.StartNew();
                        while (activation.ElapsedMilliseconds < 5000)
                        {
                            cancellation.Token.ThrowIfCancellationRequested();
                            if (!SameOwnedWindow()) throw new InvalidOperationException("The verified Chrome window is no longer available.");
                            nint before = GetForegroundWindow();
                            uint foregroundThread = GetWindowThreadProcessId(before, out _);
                            uint currentThread = GetCurrentThreadId();
                            bool attached = false, requested = false;
                            try
                            {
                                // Same bounded test-only input-queue attachment used by
                                // DesktopChecks.TakeForeground. Only the verified Chrome HWND
                                // receives activation; no keystrokes or unrelated window changes.
                                attached = foregroundThread != 0 && foregroundThread != currentThread &&
                                    AttachThreadInput(currentThread, foregroundThread, true);
                                if (!SameOwnedWindow()) throw new InvalidOperationException("Chrome identity changed before activation.");
                                ShowWindow(browserWindow, 9);
                                BringWindowToTop(browserWindow);
                                requested = SetForegroundWindow(browserWindow);
                            }
                            finally { if (attached) AttachThreadInput(currentThread, foregroundThread, false); }
                            await Task.Delay(100, cancellation.Token);
                            nint actual = GetForegroundWindow();
                            GetWindowThreadProcessId(actual, out uint actualPid);
                            File.AppendAllText(Path.Combine(output, "chrome-activation.jsonl"), JsonSerializer.Serialize(new
                            {
                                AtUtc = DateTimeOffset.UtcNow, ExpectedWindow = browserWindow.ToInt64(), ExpectedPid = owned?.Id,
                                ForegroundBefore = before.ToInt64(), ActualForeground = actual.ToInt64(), ActualPid = actualPid,
                                ActualClass = actual == 0 ? "" : ClassName(actual),
                                ActualTitleLength = actual == 0 ? 0 : Title(actual).Length,
                                AttachedInputQueues = attached, ForegroundRequestAccepted = requested
                            }) + Environment.NewLine);
                            Phase("Chrome activation: expected 0x" + browserWindow.ToString("X") + "; observed 0x" + actual.ToString("X"));
                            if (actual == browserWindow && IsWindowVisible(browserWindow) && SameOwnedWindow()) return;
                        }
                        nint refused = GetForegroundWindow();
                        GetWindowThreadProcessId(refused, out uint refusedPid);
                        throw new TimeoutException($"The verified Chrome window could not become foreground. Expected HWND 0x{browserWindow:X}; actual HWND 0x{refused:X}, PID {refusedPid}, class '{ClassName(refused)}'. See chrome-activation.jsonl. No gesture was dispatched.");
                    }
                }
                catch (Exception error)
                {
                    failure = error.ToString();
                    Output("FAIL external Chrome gesture: " + failure);
                    status.Text = "Chrome close verification failed.\n\n" + error.Message + "\n\nCamera OFF. The exact failure is saved with the replay evidence.";
                    DesktopChecks.TakeForeground(window);
                    Capture(window.Handle, "failure.png");
                    await Task.Delay(5000);
                }
                finally
                {
                    if (app is not null && gestureOsd is not null) app.GestureNotificationReady -= gestureOsd.ShowNotification;
                    gestureOsd?.Dispose();
                    app?.SetGestureArmed(false);
                    app?.Shutdown();
                    // Cleanup is not gesture evidence. Never identify or terminate a process by name.
                    if (owned is not null && !owned.HasExited)
                    {
                        if (SameOwnedWindow())
                        {
                            cleanupClosedWindow = PostMessageW(browserWindow, 0x0010, 0, 0);
                            await WaitForOwnedExit(owned, 5000);
                        }
                        if (!owned.HasExited) { owned.Terminate(1); await WaitForOwnedExit(owned, 3000); }
                    }
                    var drains = new[] { chromeOutputDrain, chromeErrorDrain }.OfType<Task>().ToArray();
                    try { await Task.WhenAll(drains).WaitAsync(TimeSpan.FromSeconds(2)); }
                    catch (TimeoutException) { drainCancellation.Cancel(); }
                    catch (OperationCanceledException) { }
                    catch (IOException error) { File.AppendAllText(Path.Combine(output, "progress.log"), "Chrome stream drain: " + error + Environment.NewLine); }
                    finally
                    {
                        drainCancellation.Cancel();
                        try { await Task.WhenAll(drains).WaitAsync(TimeSpan.FromSeconds(1)); }
                        catch (Exception error) when (error is OperationCanceledException or TimeoutException or IOException or ObjectDisposedException) { }
                        if (chromeOutput is not null) await chromeOutput.DisposeAsync();
                        if (chromeError is not null) await chromeError.DisposeAsync();
                    }
                    try { CheckExistingWindows(); }
                    catch (Exception error) { failure += "\n" + error; exitCode = 1; }
                    File.WriteAllText(Path.Combine(output, "frame-replay.json"), JsonSerializer.Serialize(reports, Json));
                    File.WriteAllText(Path.Combine(output, "chrome-close-evidence.json"), JsonSerializer.Serialize(new
                    {
                        Status = exitCode == 0 ? "PASS" : "FAIL", Checks = checks, ChromeExecutable = executable,
                        OwnedPid = owned?.Id, OwnedCreationTime = owned?.CreationTime, Window = browserWindow.ToInt64(),
                        TargetStartUtcTicks = target?.ProcessStartUtcTicks, WindowClass = target?.WindowClass,
                        GestureClosedWindow = gestureClosedWindow, CleanupCloseRequested = cleanupClosedWindow,
                        ExistingChromeWindows = existing.Count, CameraStarted = false,
                        ObservationSource = "Synthetic right Open hand / Closed fist through the real AppController coordinator",
                        Failure = failure
                    }, Json));
                    File.WriteAllText(Path.Combine(output, "chrome-close-result.txt"), exitCode == 0
                        ? $"PASS: {checks} external Chrome assertions; Practice preserves Chrome, armed production dispatch closes only the owned HWND. Camera OFF.\n"
                        : "FAIL: " + failure);
                    owned?.Dispose(); browser?.Dispose();
                    Volatile.Write(ref finished, true); window.Close();
                }

                bool SameOwnedWindow()
                {
                    if (owned is null || owned.HasExited || browserWindow == 0 || !IsWindow(browserWindow)) return false;
                    GetWindowThreadProcessId(browserWindow, out uint pid);
                    if (pid != owned.Id) return false;
                    using var current = ProcessIdentity.Open(checked((int)pid));
                    return current.CreationTime == owned.CreationTime && UserProcessRecord.SamePath(current.ImagePath, executable) &&
                        (target is null || ClassName(browserWindow) == target.WindowClass && Title(browserWindow) == target.Title);
                }
                void CheckExistingWindows()
                {
                    foreach (var pair in existing)
                    {
                        if (!IsWindow(pair.Key)) throw new InvalidOperationException("A pre-existing Chrome window disappeared during the check.");
                        GetWindowThreadProcessId(pair.Key, out uint pid);
                        using var current = ProcessIdentity.Open(checked((int)pid));
                        if (pid != pair.Value.Pid || current.CreationTime != pair.Value.Created)
                            throw new InvalidOperationException("A pre-existing Chrome HWND changed identity during the check.");
                    }
                }
                void Check(bool condition, string description)
                {
                    if (!condition) throw new InvalidOperationException(description);
                    checks++;
                    File.AppendAllText(Path.Combine(output, "chrome-close-checks.txt"), "PASS " + description + Environment.NewLine);
                    Phase("PASS " + description);
                    Output("PASS " + description);
                }
                void Capture(nint handle, string name)
                {
                    if (!IsWindowVisible(handle) || !GetWindowRect(handle, out var rectangle))
                        throw new InvalidOperationException("Cannot capture the visible verification window.");
                    var bounds = Rectangle.Intersect(Rectangle.FromLTRB(rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Bottom), SystemInformation.VirtualScreen);
                    if (bounds.Width <= 0 || bounds.Height <= 0) throw new InvalidOperationException("Verification window is outside the visible desktop.");
                    using var bitmap = new Bitmap(bounds.Width, bounds.Height);
                    using (var graphics = Graphics.FromImage(bitmap)) graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                    bitmap.Save(Path.Combine(output, name), System.Drawing.Imaging.ImageFormat.Png);
                }
            };
            Application.Run(window);
        });
        thread.SetApartmentState(ApartmentState.STA);
        try { thread.Start(); thread.Join(); }
        finally
        {
            consoleLines.CompleteAdding();
            consoleWriter.Join(500);
            Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", originalUserDirectory);
        }
        return exitCode;
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private static async Task WaitUntil(Func<bool> ready, int milliseconds, string message, CancellationToken cancellationToken = default)
    {
        var clock = Stopwatch.StartNew();
        while (!ready())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (clock.ElapsedMilliseconds >= milliseconds) throw new TimeoutException(message);
            await Task.Delay(50, cancellationToken);
        }
    }
    private static async Task WaitForOwnedExit(ProcessIdentity identity, int milliseconds)
    {
        var clock = Stopwatch.StartNew();
        while (!identity.HasExited && clock.ElapsedMilliseconds < milliseconds) await Task.Delay(50);
    }
    private static void OutsideProfiles(string path)
    {
        string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        foreach (string blocked in new[] { profile, Path.GetDirectoryName(profile)!, Path.Combine(Path.GetPathRoot(profile)!, "Users") })
            if (path.Equals(blocked, StringComparison.OrdinalIgnoreCase) || path.StartsWith(blocked.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Chrome profiles and evidence must stay outside Windows user profiles.");
        for (DirectoryInfo? directory = new DirectoryInfo(path); directory is not null; directory = directory.Parent)
            if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("Do not place browser verification through a directory reparse point.");
    }
    private static Dictionary<nint, (int Pid, long Created)> ChromeWindows()
    {
        var result = new Dictionary<nint, (int, long)>();
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || !ClassName(window).StartsWith("Chrome_WidgetWin", StringComparison.Ordinal)) return true;
            GetWindowThreadProcessId(window, out uint pid);
            using var identity = ProcessIdentity.Open(checked((int)pid));
            if (Path.GetFileName(identity.ImagePath).Equals("chrome.exe", StringComparison.OrdinalIgnoreCase))
                result.Add(window, (checked((int)pid), identity.CreationTime));
            return true;
        }, 0);
        return result;
    }
    private static nint FindWindow(int processId, string marker)
    {
        nint found = 0;
        EnumWindows((window, _) =>
        {
            GetWindowThreadProcessId(window, out uint pid);
            if (pid == processId && IsWindowVisible(window) && GetAncestor(window, 2) == window && Title(window).Contains(marker, StringComparison.Ordinal))
                found = window;
            return true;
        }, 0);
        return found;
    }
    private static string Title(nint window) { var text = new StringBuilder(1024); GetWindowTextW(window, text, text.Capacity); return text.ToString(); }
    private static string ClassName(nint window) { var text = new StringBuilder(256); GetClassNameW(window, text, text.Capacity); return text.ToString(); }
    private delegate bool EnumWindow(nint window, nint parameter);
    [StructLayout(LayoutKind.Sequential)] private struct NativeRectangle { internal int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindow callback, nint parameter);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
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
