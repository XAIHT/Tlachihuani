// Tlachihuani — Angela López Mendoza · XAIHT
// Camera-off notification checks. Native Close is confined to the check's own window.
using HandGI.App;
using HandGI.Core.Gestures;
using HandGI.Core.Util;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class GestureNotificationChecks
{
    internal static int Run(string output)
    {
        output = Path.GetFullPath(output);
        string profiles = Directory.GetParent(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!.FullName;
        if (output.Equals(profiles, StringComparison.OrdinalIgnoreCase) ||
            output.StartsWith(profiles + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Notification checks need output outside Windows user profiles.");
        Directory.CreateDirectory(output);
        string? previousData = Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", Path.Combine(output, "user-data"));
        Exception? failure = null;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        var thread = new Thread(() =>
        {
            using var window = new Form { Text = "HandGI notification check — camera OFF", Size = new Size(660, 400),
                StartPosition = FormStartPosition.CenterScreen };
            window.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                Text = "Camera OFF\n\nGesture notifications must never take focus.\nThis owned window cancels Close, like an unsaved-work prompt." });
            using var other = new Form { Text = "HandGI notification scope check — camera OFF", Size = new Size(580, 320),
                StartPosition = FormStartPosition.CenterScreen };
            using var hud = new GestureOsd();
            AppController? app = null;
            bool cleanup = false;
            int closeRequests = 0;
            window.FormClosing += (_, args) => { closeRequests++; args.Cancel = !cleanup; };
            window.Shown += async (_, _) =>
            {
                try
                {
                    other.Show();
                    DesktopChecks.TakeForeground(window);
                    app = new AppController(new HandGiLog(null), WindowGestureActions.CreateForOwnedTestWindow(window.Handle));
                    app.Settings.ShowOsd = false;
                    var notices = new List<GestureNotification>();
                    app.GestureNotificationReady += notice => { notices.Add(notice); hud.ShowNotification(notice); };
                    var definition = GestureRuntimeChecks.Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
                    definition.Name = "Close my active window";
                    definition.Action = GestureDesktopAction.CloseWindow;
                    app.GestureLibrary.Upsert(definition);
                    app.SetGestureArmed(true);
                    Replay(app, 1, 1000, armed: true);
                    await Task.Delay(150);
                    Require(notices.Count == 1 && notices[0].Kind == GestureNotificationKind.Success &&
                        notices[0].Name == definition.Name && notices[0].Message == app.WindowActions.LastResult.Message && closeRequests == 1,
                        "A recognized live gesture did not notify its actual Close result exactly once.");
                    nint hudHandle = hud.Handle;
                    Require(hud.Visible && GetForegroundWindow() == window.Handle && !app.Settings.ShowOsd,
                        "The notification stole focus or depended on the optional volume display.");
                    Capture(hud, output, "live-close-request.png");
                    Console.WriteLine("PASS live completion shows its name and actual action result with the volume meter disabled and camera off");
                    Console.WriteLine("PASS notification leaves the real target foreground after its normal Close cancellation");

                    long extended = GetWindowLongPtrW(hudHandle, -20).ToInt64();
                    Require((extended & (0x08000000 | 0x80 | 0x20 | 0x80000)) == (0x08000000 | 0x80 | 0x20 | 0x80000) && !hud.ShowInTaskbar &&
                        GetLayeredWindowAttributes(hudHandle, out _, out byte alpha, out uint layerFlags) && alpha == 255 && (layerFlags & 0x2) != 0 &&
                        SendMessageW(hudHandle, 0x0021, 0, 0) == 3 && SendMessageW(hudHandle, 0x0084, 0, 0) == -1,
                        "The HUD was activatable, clickable, or visible in the taskbar.");
                    Console.WriteLine("PASS notification uses native no-activate and click-through behavior");

                    app.ProcessGestureFrame(GestureRuntimeChecks.Frame(5, 1501, "Thumb up", "Closed fist"), 1501, armed: true);
                    Require(notices.Count == 1 && closeRequests == 1, "A held completed pose repeated a notification or Close.");
                    Require(app.CurrentLiveFeedback?.ProgressText.Contains("Relax or change your hands", StringComparison.Ordinal) == true,
                        "Live feedback hid the completed pose's release guidance behind its stage count.");
                    Console.WriteLine("PASS repeated completed frames cannot repeat the notification or native action");

                    app.GestureLibrary.Upsert(definition);
                    DesktopChecks.TakeForeground(other);
                    Replay(app, 10, 3000, armed: true);
                    await Task.Delay(100);
                    Require(notices.Count == 2 && notices[^1].Kind == GestureNotificationKind.Failure &&
                        notices[^1].Message == app.WindowActions.LastResult.Message && notices[^1].Message.Contains("owned test windows", StringComparison.Ordinal) &&
                        hud.Handle == hudHandle && GetForegroundWindow() == other.Handle && !other.IsDisposed && closeRequests == 1,
                        "Denied action feedback was missing, inaccurate, or changed another window.");
                    Capture(hud, output, "action-refused.png");
                    Console.WriteLine("PASS recognized but refused action reports its exact reason without stealing focus");

                    app.GestureLibrary.Upsert(definition);
                    app.SetGestureArmed(false);
                    Replay(app, 20, 5000, armed: false);
                    Require(notices.Count == 3 && notices[^1].Kind == GestureNotificationKind.Paused &&
                        notices[^1].Message.Contains("No action was performed", StringComparison.Ordinal) && closeRequests == 1,
                        "Paused recognition was hidden or presented as a real action.");
                    Capture(hud, output, "paused-recognition.png");
                    Console.WriteLine("PASS paused completion explicitly reports recognition with no action");

                    app.GestureLibrary.SetEnabled(definition.Id, false);
                    using (app.SuspendGestureActions())
                    {
                        app.BeginGesturePractice(definition.Id);
                        Replay(app, 30, 7000, armed: false);
                        Require(notices.Count == 4 && notices[^1].Kind == GestureNotificationKind.Practice &&
                            notices[^1].Message.Contains("no real window action", StringComparison.Ordinal) &&
                            app.GestureLibrary.Get(definition.Id)?.Enabled == false && closeRequests == 1,
                            "Practice READY for a disabled gesture did not produce explicit practice-only feedback.");
                        Capture(hud, output, "practice-recognition.png");
                        app.NotifyStaticGesture(Static(GestureEventKind.Started, dry: true));
                        Require(notices.Count == 4, "Incidental volume signs replaced the selected practice completion feedback.");
                        app.EndGesturePractice();
                    }
                    Console.WriteLine("PASS disabled-gesture Practice completion is visible and clearly simulated without enabling or dispatching it");

                    // Static signs may have no action; incomplete sequence definitions
                    // correctly cannot be enabled in the saved gesture library.
                    app.NotifyStaticGesture(Static(GestureEventKind.Started, dry: false) with { Action = GestureAction.None });
                    Require(notices.Count == 5 && notices[^1].Kind == GestureNotificationKind.Success &&
                        notices[^1].Message.Contains("No action is assigned", StringComparison.Ordinal),
                        "A completed gesture with no assigned action had no notification.");
                    Console.WriteLine("PASS recognized static signs with no assigned action still report recognition");

                    int beforeStatic = notices.Count;
                    app.NotifyStaticGesture(Static(GestureEventKind.Started, dry: true));
                    for (int i = 0; i < 30; i++) app.NotifyStaticGesture(Static(GestureEventKind.Action, dry: true));
                    Require(notices.Count == beforeStatic + 1 && notices[^1].Kind == GestureNotificationKind.Paused,
                        "Paused static recognition was missing or repeated action events spammed notifications.");
                    app.NotifyStaticGesture(Static(GestureEventKind.Ended, dry: true));
                    app.NotifyStaticGesture(Static(GestureEventKind.Started, dry: false));
                    app.NotifyStaticGesture(Static(GestureEventKind.Action, dry: false));
                    int afterFirstAction = notices.Count;
                    for (int i = 0; i < 30; i++) app.NotifyStaticGesture(Static(GestureEventKind.Action, dry: false));
                    Require(notices.Count == afterFirstAction && notices[^1].Message.Contains("Sound action requested", StringComparison.Ordinal),
                        "Static action feedback hid its result or repeated on every volume-repeat event.");
                    Capture(hud, output, "static-recognition.png");
                    Console.WriteLine("PASS static signs notify even with the meter off, while held-volume repeats are coalesced");

                    Require(hud.Handle == hudHandle && Application.OpenForms.OfType<GestureOsd>().Count() == 1 && app.Engine is null &&
                        GetForegroundWindow() == other.Handle, "Notifications created extra windows, activated the HUD, or opened the camera engine.");
                    await Task.Delay(GestureOsd.DisplayMilliseconds + 300);
                    Require(!hud.Visible && GetForegroundWindow() == other.Handle, "The notification did not expire or changed foreground focus on expiry.");
                    // Live observations must be visible before any gesture completes. This is
                    // the user's diagnostic view when a pose is uncertain or a sequence stalls.
                    app.GestureLibrary.Upsert(definition);
                    var liveSnapshots = new List<GestureLiveFeedback>();
                    app.GestureLiveFeedbackReady += value => { liveSnapshots.Add(value); hud.ShowLiveFeedback(value); };
                    int priorNotices = notices.Count;
                    await Task.Delay(120);
                    var seen = GestureRuntimeChecks.Frame(100, 20_000) with
                    {
                        Left = new GestureHandSample(true, 1, "Open hand", .72f, .4f, .5f) { LandmarkCorroborated = true },
                        Right = new GestureHandSample(true, 2, "Closed fist", .88f, .6f, .5f)
                    };
                    app.ProcessGestureFrame(seen, 20_000, armed: false);
                    await Task.Delay(120);
                    Require(hud.Visible && hud.CurrentLiveFeedback is { CameraRunning: true, FramesFresh: true, Armed: false } liveHands &&
                        liveHands.HandsText.Contains("Open hand", StringComparison.Ordinal) &&
                        liveHands.HandsText.Contains("72", StringComparison.Ordinal) &&
                        liveHands.HandsText.Contains("Closed fist", StringComparison.Ordinal) &&
                        liveHands.HandsText.Split("shape + model", StringSplitOptions.None).Length == 2 &&
                        liveHands.EnabledGestures == 1 && notices.Count == priorNotices && GetForegroundWindow() == other.Handle,
                        "Raw hand signs were invisible before completion, mislabeled, or stole focus.");
                    Require(hud.Height <= 70 * hud.DeviceDpi / 96 && hud.Width <= 640 * hud.DeviceDpi / 96,
                        "Live feedback is still a large banner instead of a compact three-line display.");
                    Capture(hud, output, "live-hands-before-completion.png");
                    Console.WriteLine("PASS compact live feedback shows both hands and confidence before completion without focus changes");

                    var uncertain = seen with { Sequence = 101, TimestampMilliseconds = 20_100, HandPresenceUncertain = true,
                        Right = seen.Right with { Sign = null, Confidence = 0 } };
                    app.ProcessGestureFrame(uncertain, 20_100, armed: false);
                    await Task.Delay(120);
                    Require(hud.CurrentLiveFeedback!.HandsText.Contains("unknown sign", StringComparison.Ordinal) &&
                        hud.CurrentLiveFeedback.HandsText.Contains("tracking uncertain", StringComparison.Ordinal),
                        "Unknown or uncertain hand observations disappeared from live feedback.");
                    Capture(hud, output, "live-unknown-sign.png");
                    var absent = uncertain with { Sequence = 102, TimestampMilliseconds = 20_200, HandPresenceUncertain = false,
                        Left = new GestureHandSample(false, 0, null, 0, 0, 0), Right = new GestureHandSample(false, 0, null, 0, 0, 0) };
                    app.ProcessGestureFrame(absent, 20_200, armed: false);
                    await Task.Delay(120);
                    Require(hud.CurrentLiveFeedback!.HandsText.Contains("L: no hand", StringComparison.Ordinal) &&
                        hud.CurrentLiveFeedback.HandsText.Contains("R: no hand", StringComparison.Ordinal),
                        "No-hand observations left an old pose displayed as current.");
                    Capture(hud, output, "live-no-hands.png");
                    Console.WriteLine("PASS live feedback distinguishes unknown signs, uncertain tracking and no hands without a completed gesture");

                    app.ProcessGestureFrame(absent with { Sequence = 103, TimestampMilliseconds = 20_300 }, 21_000, armed: false);
                    await Task.Delay(120);
                    Require(hud.CurrentLiveFeedback is { CameraRunning: true, FramesFresh: false } stale &&
                        stale.StateText.Contains("stopped", StringComparison.Ordinal), "Old camera frames still appeared live.");
                    Capture(hud, output, "live-stalled.png");
                    await Task.Delay(GestureOsd.DisplayMilliseconds + 300);
                    Require(hud.Visible && hud.CurrentNotification is null,
                        $"Live feedback after expiry: visible={hud.Visible}, notice={hud.CurrentNotification?.Name}, camera={hud.CurrentLiveFeedback?.CameraRunning}.");
                    Require(GetForegroundWindow() == other.Handle,
                        $"Focus changed during the live feedback check: expected 0x{other.Handle:X}, foreground 0x{GetForegroundWindow():X}, HUD 0x{hudHandle:X}.");
                    app.PumpGestures(); // No engine exists: this must report camera off, without starting it.
                    await Task.Delay(150);
                    Require(hud.CurrentLiveFeedback is { CameraRunning: false } stopped && stopped.StateText == "Camera off" && app.Engine is null,
                        "Camera-off pumping retained old hands or opened the camera.");
                    Capture(hud, output, "live-camera-off.png");
                    await Task.Delay(GestureOsd.DisplayMilliseconds + 300);
                    Require(!hud.Visible, "Camera-off status never expired.");
                    Console.WriteLine("PASS stalled feedback stays visible and camera-off status clears old hands without starting capture");
                    await GestureBannerLayoutChecks.Run(hud, other, liveSnapshots.First(s => s.FramesFresh), output);
                    hud.Dispose();
                    Require(!IsWindow(hudHandle), "Disposing notifications left a native overlay behind.");
                    Console.WriteLine("PASS one reusable overlay expires and disposes cleanly without camera access or focus changes");
                    File.WriteAllText(Path.Combine(output, "notification-result.txt"), "PASS: Camera OFF; actual owned-window Close and focus retention checked.\n");
                }
                catch (Exception error) { failure = error; Console.WriteLine("FAIL gesture notifications: " + error); }
                finally
                {
                    app?.Shutdown();
                    cleanup = true;
                    if (!other.IsDisposed) other.Close();
                    if (!window.IsDisposed) window.Close();
                }
            };
            Application.Run(window);
        });
        thread.SetApartmentState(ApartmentState.STA);
        try { thread.Start(); thread.Join(); }
        finally { Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", previousData); }
        return failure is null ? 0 : 1;
    }

    private static void Replay(AppController app, long sequence, long time, bool armed)
    {
        app.ProcessGestureFrame(GestureRuntimeChecks.Frame(sequence, time), time, armed);
        app.ProcessGestureFrame(GestureRuntimeChecks.Frame(sequence + 1, time + 200), time + 200, armed);
        app.ProcessGestureFrame(GestureRuntimeChecks.Frame(sequence + 2, time + 201, "Thumb up", "Closed fist"), time + 201, armed);
        app.ProcessGestureFrame(GestureRuntimeChecks.Frame(sequence + 3, time + 401, "Thumb up", "Closed fist"), time + 401, armed);
    }

    private static GestureEvent Static(GestureEventKind kind, bool dry) => new(kind, 0, "Thumb up", GestureAction.VolumeUp,
        "+8% → 48%", .48f, dry, 0, DateTime.Now);
    private static void Capture(Form form, string output, string name)
    {
        form.Refresh();
        using var image = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size));
        image.Save(Path.Combine(output, name), ImageFormat.Png);
    }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetLayeredWindowAttributes(nint window, out uint colorKey, out byte alpha, out uint flags);
    [DllImport("user32.dll")] private static extern nint SendMessageW(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindow(nint window);
}
