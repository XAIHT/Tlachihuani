// Tlachihuani — Angela López Mendoza · XAIHT
// Native operations target only this check's exact, verified WinForms handles. Never opens a camera.
using HandGI.App;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

internal static class WindowGestureActionChecks
{
    internal static int Run()
    {
        int result = 1;
        var thread = new Thread(() =>
        {
            using var window = new Form
            {
                Text = "HandGI gesture actions — owned verification window",
                StartPosition = FormStartPosition.CenterScreen,
                Size = new Size(560, 360),
                MinimumSize = new Size(280, 180),
                BackColor = Color.FromArgb(28, 35, 46)
            };
            window.Controls.Add(new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White,
                Text = "Camera OFF\n\nVerifying gestures on this test window only.\nMaximize · Minimize · Restore · Move · Normal close"
            });
            using var other = new Form
            {
                Text = "HandGI active-window check — owned window B",
                StartPosition = FormStartPosition.CenterScreen,
                Size = new Size(500, 300),
                BackColor = Color.FromArgb(35, 46, 58)
            };
            other.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Color.White, Text = "Camera OFF\n\nOnly this test's owned windows receive test actions.\nThis window becomes active before Close completes." });
            bool allowClose = false;
            bool allowOtherClose = false;
            int closeRequests = 0;
            int otherCloseRequests = 0;
            window.FormClosing += (_, args) => { closeRequests++; if (!allowClose) args.Cancel = true; };
            other.FormClosing += (_, args) => { otherCloseRequests++; if (!allowOtherClose) args.Cancel = true; };
            window.Shown += async (_, _) =>
            {
                try
                {
                    VerifyCloseKeyPlans();
                    Console.WriteLine("PASS Alt+F4 input layout, held modifiers and partial-send recovery preserve keyboard state without repeating Close");
                    other.Show();
                    DesktopChecks.TakeForeground(window);
                    await Task.Delay(100);
                    var actions = WindowGestureActions.CreateForOwnedTestWindows(window.Handle, other.Handle);
                    var target = ReadTarget(actions, window.Handle) ?? throw new InvalidOperationException("Owned window identity could not be read.");
                    Require(!ValidTarget(actions, target with { ProcessStartUtcTicks = target.ProcessStartUtcTicks + 1 }),
                        "A stale process identity was accepted.");
                    Console.WriteLine("PASS ordinary same-process windows remain eligible and process identity is verified");

                    var confined = WindowGestureActions.CreateForOwnedTestWindow(window.Handle);
                    DesktopChecks.TakeForeground(other);
                    Require(!confined.Execute(Completion(GestureDesktopAction.CloseWindow), GestureRuntimeChecks.Frame(1, 1000), true).Success,
                        "A check dispatched to a foreground window outside its exact allowlist.");
                    Require(!confined.Execute(Completion(GestureDesktopAction.OpenStart), GestureRuntimeChecks.Frame(1, 1000), true).Success,
                        "An owned-window check was allowed to inject global Start input.");
                    await Task.Delay(60);
                    Require(otherCloseRequests == 0, "Allowlist rejection still posted Close.");
                    DesktopChecks.TakeForeground(window);
                    Console.WriteLine("PASS owned-window executor refuses every non-allowlisted target and global Start input");

                    var original = window.Bounds;
                    var frame = GestureRuntimeChecks.Frame(1, 1000);
                    var practice = Completion(GestureDesktopAction.CloseWindow);
                    actions.Execute(practice, frame, actionsAllowed: false);
                    await Task.Delay(100);
                    Require(closeRequests == 0 && window.Bounds == original, "Practice changed a real window.");
                    Console.WriteLine("PASS practice suppresses native actions");

                    var invalid = Completion(GestureDesktopAction.CloseWindow);
                    var rejected = actions.Execute(invalid, frame with { Left = frame.Left with { TrackId = 99 } }, true);
                    await Task.Delay(60);
                    Require(!rejected.Success && closeRequests == 0, "A stale completion closed the window after its tracked hand changed.");
                    Console.WriteLine("PASS completion identities are checked again before native dispatch");

                    var maximize = Completion(GestureDesktopAction.MaximizeWindow);
                    Execute(actions, maximize, frame);
                    await Task.Delay(180);
                    Require(window.WindowState == FormWindowState.Maximized, "Window did not maximize.");
                    Require(!actions.Execute(maximize, frame, true).Success, "A completion token executed twice.");
                    Console.WriteLine("PASS native maximize and token deduplication");

                    Execute(actions, Completion(GestureDesktopAction.RestoreWindow), frame);
                    await Task.Delay(180);
                    Require(window.WindowState == FormWindowState.Normal, "Window did not restore.");
                    Console.WriteLine("PASS native restore");

                    Execute(actions, Completion(GestureDesktopAction.MinimizeWindow), frame);
                    await Task.Delay(180);
                    Require(window.WindowState == FormWindowState.Minimized, "Window did not minimize.");
                    // A minimized window cannot be the active target. Restore this owned
                    // fixture as setup, as activating its taskbar entry would do.
                    window.WindowState = FormWindowState.Normal;
                    await Task.Delay(180);
                    DesktopChecks.TakeForeground(window);
                    Console.WriteLine("PASS native minimize of the active window");

                    var beforeMove = window.Bounds;
                    Execute(actions, Completion(GestureDesktopAction.MoveWindow), frame);
                    Require(actions.IsMoving, "Move did not begin.");
                    actions.UpdateMove(GestureRuntimeChecks.Frame(2, 1100, x: .60f, y: .55f), true);
                    await Task.Delay(120);
                    Require(window.Left != beforeMove.Left || window.Top != beforeMove.Top, "Tracked centers did not move the window.");
                    actions.UpdateMove(GestureRuntimeChecks.Frame(3, 1200, "Thumb up", "Closed fist"), true);
                    Require(!actions.IsMoving, "Changing the final pose did not release the window.");
                    Console.WriteLine("PASS native movement follows both-hand center and releases with pose");

                    await VerifyGrab(actions, window);
                    await VerifyCameraGrab(actions, window);
                    await VerifyOlderPrograms();
                    DesktopChecks.TakeForeground(window);

                    Execute(actions, Completion(GestureDesktopAction.MoveWindow), frame);
                    var beforeFocusChange = window.Bounds;
                    var otherBeforeFocusChange = other.Bounds;
                    DesktopChecks.TakeForeground(other);
                    actions.UpdateMove(GestureRuntimeChecks.Frame(2, 1100, x: .7f, y: .7f), true);
                    await Task.Delay(100);
                    Require(!actions.IsMoving && window.Bounds == beforeFocusChange && other.Bounds == otherBeforeFocusChange,
                        "A focus change moved the old target or redirected the held move to another window.");
                    DesktopChecks.TakeForeground(window);
                    Console.WriteLine("PASS held movement releases when another window becomes active");

                    Execute(actions, Completion(GestureDesktopAction.MoveWindow), frame);
                    actions.UpdateMove(GestureRuntimeChecks.Frame(2, 1100, x: 1, y: 1), true);
                    await Task.Delay(100);
                    var work = Screen.FromHandle(window.Handle).WorkingArea;
                    Require(window.Left >= work.Left && window.Top >= work.Top && window.Right <= work.Right + 1 && window.Bottom <= work.Bottom + 1,
                        "Movement escaped the working area.");
                    actions.Expire(1451);
                    Require(!actions.IsMoving, "A stalled camera left movement active.");
                    Console.WriteLine("PASS movement clamps to working area and cancels on stalled frames");

                    Execute(actions, Completion(GestureDesktopAction.MoveWindow), frame);
                    var swap = GestureRuntimeChecks.Frame(2, 1100);
                    actions.UpdateMove(swap with { Left = swap.Left with { TrackId = 42 } }, true);
                    Require(!actions.IsMoving, "Movement followed a replacement hand.");
                    Console.WriteLine("PASS movement cancels on hand identity change");

                    Execute(actions, Completion(GestureDesktopAction.MoveWindow) with { MinimumConfidence = .90f }, frame);
                    var uncertain = GestureRuntimeChecks.Frame(2, 1100);
                    actions.UpdateMove(uncertain with { Right = uncertain.Right with { Confidence = .89f } }, true);
                    Require(!actions.IsMoving, "Movement ignored the gesture's stricter confidence threshold.");
                    Console.WriteLine("PASS held movement preserves per-gesture confidence threshold");

                    // Only the hand constrained to a real sign supplies a movement anchor.
                    // The other lane may be absent or present with an unrecognized sign.
                    foreach (bool rightHand in new[] { false, true })
                    {
                        window.Location = original.Location;
                        DesktopChecks.TakeForeground(window);
                        var single = GestureRuntimeChecks.Frame(20, 3000);
                        single = rightHand
                            ? single with { Left = new GestureHandSample(false, 0, null, 0, 0, 0) }
                            : single with { Right = new GestureHandSample(false, 0, null, 0, 0, 0) };
                        var oneHandMove = Completion(GestureDesktopAction.MoveWindow) with
                        {
                            LeftSign = rightHand ? "Indifferent" : "Open hand",
                            RightSign = rightHand ? "Closed fist" : "Indifferent",
                            LeftTrackId = rightHand ? 0 : 1,
                            RightTrackId = rightHand ? 2 : 0
                        };
                        var before = window.Bounds;
                        Execute(actions, oneHandMove, single);
                        var moved = single with { Sequence = 21, TimestampMilliseconds = 3100 };
                        moved = rightHand ? moved with { Right = moved.Right with { CenterX = .60f } }
                            : moved with { Left = moved.Left with { CenterX = .60f } };
                        actions.UpdateMove(moved, true); await Task.Delay(100);
                        Require(actions.IsMoving && window.Left != before.Left, "Single required hand did not move the window.");
                        var after = window.Bounds;
                        var incidental = new GestureHandSample(true, 77, null, 0, .99f, .01f);
                        var ignored = moved with { Sequence = 22, TimestampMilliseconds = 3200 };
                        ignored = rightHand ? ignored with { Left = incidental } : ignored with { Right = incidental };
                        actions.UpdateMove(ignored, true); await Task.Delay(80);
                        Require(actions.IsMoving && window.Bounds == after, "Ignored hand appearance or movement affected the window anchor.");
                        var changed = ignored with { Sequence = 23, TimestampMilliseconds = 3300 };
                        changed = rightHand ? changed with { Right = changed.Right with { TrackId = 99 } }
                            : changed with { Left = changed.Left with { TrackId = 99 } };
                        actions.UpdateMove(changed, true);
                        Require(!actions.IsMoving, "A replacement required hand kept a single-hand move active.");

                        var absentMove = oneHandMove with
                        {
                            Token = Guid.NewGuid(), GestureId = Guid.NewGuid(),
                            LeftSign = rightHand ? "Not present" : "Open hand",
                            RightSign = rightHand ? "Closed fist" : "Not present"
                        };
                        Execute(actions, absentMove, single);
                        actions.UpdateMove(ignored, true);
                        Require(!actions.IsMoving, "A forbidden visible hand did not release Not present movement.");
                    }
                    Console.WriteLine("PASS left-only and right-only movement follows the required hand; ignored hands cannot move it and absent-hand violations release it");

                    await VerifyActiveAppSurfaces(window, () => closeRequests);
                    DesktopChecks.TakeForeground(window);

                    // Begin recognition with A active, then complete with B active.
                    // No target selection or early capture exists in this path.
                    var closeDefinition = GestureRuntimeChecks.Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
                    closeDefinition.Action = GestureDesktopAction.CloseWindow;
                    var closeRuntime = new GestureRuntime(); closeRuntime.Configure([closeDefinition]);
                    DesktopChecks.TakeForeground(window);
                    closeRuntime.Process(GestureRuntimeChecks.Frame(101, 5000));
                    var firstStage = closeRuntime.Process(GestureRuntimeChecks.Frame(102, 5200));
                    Require(firstStage.MatchCount == 1 && firstStage.Completion is null, "Close replay did not accept its first stage.");
                    DesktopChecks.TakeForeground(other);
                    closeRuntime.Process(GestureRuntimeChecks.Frame(103, 5201, "Thumb up", "Closed fist"));
                    var closeFrame = GestureRuntimeChecks.Frame(104, 5401, "Thumb up", "Closed fist");
                    var completed = closeRuntime.Process(closeFrame).Completion ?? throw new InvalidOperationException("Close replay did not complete.");
                    Execute(actions, completed, closeFrame);
                    await Task.Delay(150);
                    Require(closeRequests == 0 && otherCloseRequests == 1 && !other.IsDisposed && actions.LastResult.Target?.Handle == other.Handle,
                        "Close did not reach only the active-at-completion window through its normal cancellation/save path.");
                    Require(actions.LastResult.Message.Contains("Alt+F4", StringComparison.Ordinal) &&
                        actions.LastTargetDiagnostic?.Contains("input=Alt+F4; keyboardSent=4/4", StringComparison.Ordinal) == true,
                        "Close did not send the actual Alt+F4 keyboard chord.");
                    Require((GetAsyncKeyState(0x12) & 0x8000) == 0 && (GetAsyncKeyState(0x73) & 0x8000) == 0,
                        "Close left an injected Alt or F4 key pressed.");
                    Require(!actions.Execute(completed, closeFrame, true).Success, "A Close completion executed twice.");
                    await Task.Delay(60);
                    Require(otherCloseRequests == 1, "A replayed completion posted another Close request.");
                    Console.WriteLine("PASS A-to-B focus change before completion closes only B; app cancellation and completion deduplication are respected");

                    nint otherHandle = other.Handle;
                    allowOtherClose = true;
                    DesktopChecks.TakeForeground(other);
                    Execute(actions, Completion(GestureDesktopAction.CloseWindow), frame);
                    await Task.Delay(150);
                    Require(otherCloseRequests == 2 && other.IsDisposed && !IsWindow(otherHandle) && closeRequests == 0,
                        "Accepted normal Close did not actually remove only the active owned window.");
                    Console.WriteLine("PASS accepted Alt+F4 actually closes the active owned window and releases its keys");

                    // After B is gone, a fresh completion must resolve A, never reuse B.
                    nint firstHandle = window.Handle;
                    DesktopChecks.TakeForeground(window);
                    allowClose = true;
                    Execute(actions, Completion(GestureDesktopAction.CloseWindow), frame);
                    PumpUntil(() => window.IsDisposed, "Alt+F4 did not close the final active window.");
                    Require(closeRequests == 1 && window.IsDisposed && !IsWindow(firstHandle) && otherCloseRequests == 2,
                        "A fresh Close did not resolve the now-active A after B closed.");
                    Console.WriteLine("PASS the next Close resolves the new active window after the previous target disappears");
                    Console.WriteLine("Native gesture checks passed. Camera OFF. Start key injection intentionally not invoked.");
                    result = 0;
                }
                catch (Exception error) { Console.WriteLine($"FAIL native gesture actions: {error}"); }
                finally { allowOtherClose = allowClose = true; if (!other.IsDisposed) other.Close(); if (!window.IsDisposed) window.Close(); }
            };
            Application.Run(window);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }

    private static GestureCompletion Completion(GestureDesktopAction action)
        => new(Guid.NewGuid(), Guid.NewGuid(), "Owned verification gesture", action, Guid.NewGuid(), "Open hand", "Closed fist", 1, 2);

    internal static GestureCompletion GrabCompletion() => new(Guid.NewGuid(), Guid.NewGuid(), "Owned grab", GestureDesktopAction.MoveWindow,
        Guid.NewGuid(), GestureHandCondition.Indifferent, GestureHandCondition.ClawClosed, 0, 2, RightLock: true);

    // The right hand holding (or opening) the claw at a camera position; the left hand is out of view.
    internal static GestureFrame ClawFrame(long sequence, long milliseconds, float x, float y, bool closed = true) =>
        new(sequence, milliseconds, new GestureHandSample(false, 0, null, 0, 0, 0),
            new GestureHandSample(true, 2, null, 0, x, y)
            {
                ClawClosed = closed, ClawClosedHeld = closed, ClawOpen = !closed, ClawOpenHeld = !closed, PinchRatio = closed ? .1f : .6f
            });

    // Move window with a locked Claw closed: the window is held at its visible top-left corner, follows
    // the hand, freezes the moment the claw starts opening, and stays where it was last held.
    private static async Task VerifyGrab(WindowGestureActions actions, Form window)
    {
        window.WindowState = FormWindowState.Normal;
        DesktopChecks.TakeForeground(window);
        await Task.Delay(120);
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var before, out int frameLeft, out _), "The window's visible frame could not be read.");
        // Physical pixels, like the visible frame: this check process is not DPI aware, HandGI is.
        var work = WindowGestureActions.PhysicalWorkingArea(window.Handle);
        long time = 40_000, sequence = 500;
        Execute(actions, GrabCompletion(), ClawFrame(sequence, time, .5f, .5f));
        Require(actions.IsGrabbing && actions.IsMoving && actions.LastResult.Message.Contains("open the claw", StringComparison.Ordinal),
            $"The locked Move window did not hold the window: {actions.LastResult.Message}");
        var indicator = actions.Indicator ?? throw new InvalidOperationException("The lock shape was not shown.");
        Require(indicator.Visible && indicator.Corner == before.Location,
            $"The lock shape is not on the window's visible top-left corner: {indicator.Corner} vs {before.Location}.");

        // The hand moves left in camera pixels (to the user's right in the mirrored view) and down.
        for (int i = 1; i <= 10; i++)
        {
            actions.UpdateMove(ClawFrame(++sequence, time += 33, .5f - i * .01f, .5f + i * .005f), true);
            await Task.Delay(33);
        }
        for (int i = 0; i < 12; i++)
        {
            actions.UpdateMove(ClawFrame(++sequence, time += 33, .4f, .55f), true);
            await Task.Delay(33);
        }
        Require(actions.IsGrabbing, $"The grab ended while the claw was held: {actions.LastResult.Message}");
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var moved, out _, out _), "The moved window's frame could not be read.");
        double right = (moved.Left - before.Left) / (double)work.Width, down = (moved.Top - before.Top) / (double)work.Height;
        Require(Math.Abs(right - .10) < .02 && Math.Abs(down - .05) < .02,
            $"The window did not follow the hand at the same speed and direction: {right:0.000} right, {down:0.000} down of the working area.");
        Require(indicator.Corner == moved.Location && actions.GrabCorner == moved.Location,
            $"The lock shape did not stay on the moved corner: {indicator.Corner} vs {moved.Location}.");
        Require(frameLeft >= 0 && moved.Size == before.Size, "Holding changed the window's size.");

        // Letting go: the first opening frame freezes the window; the opening fingers cannot drag it.
        actions.UpdateMove(ClawFrame(++sequence, time += 33, .33f, .60f, closed: false), true);
        await Task.Delay(60);
        Require(actions.IsGrabbing && indicator.CurrentLook == GrabIndicator.Look.Slipping, "Opening the claw did not freeze the grab.");
        actions.UpdateMove(ClawFrame(++sequence, time += 33, .30f, .62f, closed: false), true);
        actions.UpdateMove(ClawFrame(++sequence, time += 33, .28f, .64f, closed: false), true);
        await Task.Delay(80);
        Require(!actions.IsGrabbing && !actions.IsMoving && actions.LastResult.Message.Contains("the claw opened", StringComparison.Ordinal),
            $"Opening the claw did not release the window: {actions.LastResult.Message}");
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var placed, out _, out _) && placed.Location == moved.Location,
            $"The window drifted while the claw opened: {placed.Location} vs {moved.Location}.");
        Require(indicator.CurrentLook == GrabIndicator.Look.Releasing, "The lock shape did not show the release.");
        await Task.Delay((int)GrabIndicator.ReleaseMilliseconds + 250);
        Require(indicator.CurrentLook == GrabIndicator.Look.Hidden && !indicator.Visible, "The lock shape stayed on screen after the release.");
        Console.WriteLine("PASS native grab: held at the visible top-left corner, followed the hand (no joint room measured: the plain gain 1), froze while letting go, placed where last held");

        // Other gestures and failed attempts cannot drop a held window; a focus change still does.
        Execute(actions, GrabCompletion(), ClawFrame(++sequence, time += 33, .5f, .5f));
        Require(actions.IsGrabbing, "A second grab did not start.");
        var other = new Form { Text = "HandGI grab check — focus thief", StartPosition = FormStartPosition.Manual, Location = new Point(work.Left + 20, work.Top + 20), Size = new Size(320, 200) };
        other.Show();
        DesktopChecks.TakeForeground(other);
        actions.UpdateMove(ClawFrame(++sequence, time += 33, .45f, .5f), true);
        Require(!actions.IsGrabbing && actions.LastResult.Message.Contains("active app changed", StringComparison.Ordinal),
            $"A focus change did not end the grab: {actions.LastResult.Message}");
        other.Close();
        other.Dispose();
        DesktopChecks.TakeForeground(window);
        await Task.Delay(120);

        // A maximized window is restored and peeled off where its corner was, then follows the hand.
        string Where() => WindowGestureActions.TryVisibleFrame(window.Handle, out var frame, out _, out _)
            ? $"{window.WindowState} visible {frame} (logical {window.Bounds})" : "unreadable";
        Console.WriteLine($"INFO before maximize: {Where()}; physical work {work}");
        window.WindowState = FormWindowState.Maximized;
        await Task.Delay(250);
        DesktopChecks.TakeForeground(window);
        Console.WriteLine($"INFO maximized: {Where()}");
        Execute(actions, GrabCompletion(), ClawFrame(++sequence, time += 33, .5f, .5f));
        Require(actions.IsGrabbing, $"A maximized window was not grabbed: {actions.LastResult.Message}");
        Console.WriteLine($"INFO grab of the maximized window: {actions.LastResult.Message} lock shape {actions.Indicator?.Corner}");
        // Restoring is asynchronous: feed camera frames until the restored window has been peeled off.
        for (int i = 0; i < 30 && actions.IsGrabbing && actions.GrabCorner is null; i++)
        {
            await Task.Delay(33);
            actions.UpdateMove(ClawFrame(++sequence, time += 33, .5f, .5f), true);
        }
        Console.WriteLine($"INFO restored: {Where()} grabbing {actions.IsGrabbing} corner {actions.GrabCorner} ({actions.LastResult.Message})");
        Require(actions.IsGrabbing && actions.GrabCorner is not null, $"The maximized window was not peeled off: {actions.LastResult.Message}");
        // The peel-off itself is an asynchronous move: give Windows a moment to apply it.
        System.Drawing.Rectangle peeled = default;
        bool readPeeled = false;
        for (int i = 0; i < 20; i++)
        {
            readPeeled = WindowGestureActions.TryVisibleFrame(window.Handle, out peeled, out _, out _);
            if (readPeeled && Math.Abs(peeled.Left - work.Left) <= 2 && Math.Abs(peeled.Top - work.Top) <= 2) break;
            await Task.Delay(25);
        }
        Console.WriteLine($"INFO peeled: {Where()}");
        Require(window.WindowState == FormWindowState.Normal && readPeeled &&
            Math.Abs(peeled.Left - work.Left) <= 2 && Math.Abs(peeled.Top - work.Top) <= 2,
            $"The maximized window was not peeled off at the working area's corner: {window.WindowState} {peeled}.");
        Require(actions.GrabCorner == peeled.Location,
            $"The lock shape is not on the peeled-off window's corner: {actions.GrabCorner} against {peeled.Location}.");
        for (int i = 1; i <= 6; i++) { actions.UpdateMove(ClawFrame(++sequence, time += 33, .5f - i * .01f, .5f), true); await Task.Delay(33); }
        for (int i = 0; i < 10; i++) { actions.UpdateMove(ClawFrame(++sequence, time += 33, .44f, .5f), true); await Task.Delay(33); }
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var after, out _, out _) && after.Left > peeled.Left + work.Width / 50,
            "The peeled-off window did not follow the hand.");
        actions.Cancel("Grab check finished.");
        Require(!actions.IsGrabbing, "Cancel did not end the grab.");
        actions.CloseIndicator();
        Console.WriteLine("PASS native grab of a maximized window: restored, peeled off at its corner and moved; a focus change ends a grab");
    }

    // The hand's joints reach this far from the palm centre (camera widths and heights): the claw stays
    // measurable while the palm centre is at least this far inside the picture.
    private const float ReachSide = .06f, ReachUp = .20f, ReachDown = .05f;

    // A claw frame whose hand carries the room its joints leave. x and y are where the user sees the palm in
    // the mirrored preview (camera x is 1 - x). The camera stops seeing the grip at x .06 and .94, y .20 and .95.
    internal static GestureFrame RoomFrame(long sequence, long milliseconds, float x, float y, bool closed = true)
    {
        float camera = 1 - x;
        var frame = ClawFrame(sequence, milliseconds, camera, y, closed);
        var room = new HandGI.Core.Vision.FrameRoom(MathF.Max(0, camera - ReachSide), MathF.Max(0, y - ReachUp),
            MathF.Max(0, 1 - camera - ReachSide), MathF.Max(0, 1 - y - ReachDown));
        return frame with { Right = frame.Right with { ClawRoom = room } };
    }

    private static int Gap(Point a, Point b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    // Angela's case on a real window: the claw closes near the camera's top-left while the window sits low on the
    // right. The window must not jump; the hand at the camera's edge must keep the window gliding until it is
    // flush with the screen's top-left; the camera's usable bottom-right must reach the screen's bottom-right; a
    // hand that leaves through an edge is named and waited for, and comes back without a jump.
    private static async Task VerifyCameraGrab(WindowGestureActions actions, Form window)
    {
        var home = window.Location;
        window.WindowState = FormWindowState.Normal;
        var logical = Screen.FromHandle(window.Handle).WorkingArea;
        window.Location = new Point(logical.Right - window.Width - logical.Width / 12, logical.Bottom - window.Height - logical.Height / 12);
        DesktopChecks.TakeForeground(window);
        await Task.Delay(150);
        var work = WindowGestureActions.PhysicalWorkingArea(window.Handle);
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var start, out _, out _), "The window's visible frame could not be read.");
        long time = 70_000, sequence = 7_000;
        Execute(actions, GrabCompletion(), RoomFrame(sequence, time, .20f, .36f));
        Require(actions.IsGrabbing, $"The window low on the right was not held: {actions.LastResult.Message}");
        for (int i = 0; i < 8; i++) { actions.UpdateMove(RoomFrame(++sequence, time += 33, .20f, .36f), true); await Task.Delay(33); }
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var held, out _, out _) && Gap(held.Location, start.Location) <= 1,
            $"The window jumped when the claw closed: {held.Location} against {start.Location}.");
        var indicator = actions.Indicator ?? throw new InvalidOperationException("The lock shape was not shown.");
        Require(indicator.Camera is { Pushing: CameraEdge.None, Exited: CameraEdge.None } map &&
            Math.Abs(map.X - (.20 - .08) / .84) < .02 && Math.Abs(map.Y - (.36 - .22) / .71) < .02,
            $"The camera map does not show the hand near the camera's top-left: {indicator.Camera}.");

        // Into the top-left band and held there: the window keeps gliding up and to the left until it is flush with
        // the working area's top-left (on one screen), or has crossed onto a screen beyond it.
        var seen = CameraEdge.None;
        bool told = false;
        for (int i = 0; i < 150; i++)
        {
            float t = Math.Min(1, (i + 1) / 10f);
            actions.UpdateMove(RoomFrame(++sequence, time += 33, .20f - .11f * t, .36f - .12f * t), true);
            seen |= indicator.Camera?.Pushing ?? CameraEdge.None;
            told |= actions.LastResult.Message.Contains("so the window keeps moving", StringComparison.Ordinal);
            await Task.Delay(33);
            if (i > 12 && indicator.Camera is { Pushing: CameraEdge.None } &&
                WindowGestureActions.TryVisibleFrame(window.Handle, out var now, out _, out _) && now.Left <= work.Left + 1 && now.Top <= work.Top + 1) break;
        }
        Require(actions.IsGrabbing, $"The grab ended while the hand pushed at the camera's edge: {actions.LastResult.Message}");
        Require(seen == (CameraEdge.Left | CameraEdge.Top) && told, $"The glide was not shown and told as up and left: {seen}, \"{actions.LastResult.Message}\".");
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var corner, out _, out _) && corner.Left <= work.Left + 1 && corner.Top <= work.Top + 1,
            $"The hand at the camera's top-left did not bring the window to the screen's top-left: {corner.Location}, working area {work}.");
        if (Screen.AllScreens.Length == 1)
            Require(Math.Abs(corner.Left - work.Left) <= 1 && Math.Abs(corner.Top - work.Top) <= 1 && indicator.Camera is { Pushing: CameraEdge.None },
                $"On one screen the window did not stop flush with the top-left: {corner.Location}, camera map {indicator.Camera}.");

        // Across to the camera's usable bottom-right corner: the window reaches the screen's bottom-right.
        for (int i = 0; i < 62; i++)
        {
            float t = Math.Min(1, (i + 1) / 12f);
            actions.UpdateMove(RoomFrame(++sequence, time += 33, .09f + (.85f - .09f) * t, .24f + (.86f - .24f) * t), true);
            await Task.Delay(33);
        }
        var area = WindowGestureActions.PhysicalWorkingArea(window.Handle);
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var far, out _, out _) &&
            Math.Abs(far.Right - area.Right) <= 2 && Math.Abs(far.Bottom - area.Bottom) <= 2,
            $"The camera's usable bottom-right did not bring the window to the screen's bottom-right: {far}, working area {area}.");

        // The hand leaves through the camera's left edge: the grab names it and waits longer than for a hand lost
        // mid-picture; the window stays put; the hand comes back somewhere else and nothing jumps.
        var none = new GestureHandSample(false, 0, null, 0, 0, 0);
        for (int i = 1; i <= 3; i++) { actions.UpdateMove(RoomFrame(++sequence, time += 33, .85f - .26f * i, .5f), true); await Task.Delay(33); }
        await Task.Delay(200); // the window finishes following the last held frame at display rate
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var left, out _, out _), "The window's frame could not be read.");
        long lostAt = time + 33;
        while (time < lostAt + 1000)
        {
            actions.UpdateMove(new GestureFrame(++sequence, time += 33, none, none), true);
            await Task.Delay(33);
        }
        Require(actions.IsGrabbing && actions.LastResult.Message.Contains("left the camera on the left", StringComparison.Ordinal) &&
            indicator.Camera is { Exited: CameraEdge.Left },
            $"A hand that left through the left edge was not named and waited for: {actions.LastResult.Message}, camera map {indicator.Camera}.");
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var waited, out _, out _) && Gap(waited.Location, left.Location) <= 1,
            $"The window moved while the hand was away: {waited.Location} against {left.Location}.");
        for (int i = 0; i < 10; i++) { actions.UpdateMove(RoomFrame(++sequence, time += 33, .5f, .55f), true); await Task.Delay(33); }
        Require(WindowGestureActions.TryVisibleFrame(window.Handle, out var returned, out _, out _) && actions.IsGrabbing &&
            Gap(returned.Location, waited.Location) <= 1 && indicator.Camera is { Exited: CameraEdge.None },
            $"The returning hand did not take the window back without a jump: {returned.Location} against {waited.Location}.");

        // Away through the top edge for longer than the wait: the window is placed where it was last held.
        actions.UpdateMove(RoomFrame(++sequence, time += 33, .5f, .21f), true);
        lostAt = time + 33;
        while (actions.IsGrabbing && time < lostAt + GrabTracker.OutOfViewMilliseconds + 200)
        {
            actions.UpdateMove(new GestureFrame(++sequence, time += 33, none, none), true);
            await Task.Delay(33);
        }
        Require(!actions.IsGrabbing && actions.LastResult.Message.Contains("the hand left the camera", StringComparison.Ordinal) &&
            time - lostAt >= GrabTracker.OutOfViewMilliseconds,
            $"A hand gone through the top edge did not end the grab after the longer wait: {actions.LastResult.Message} after {time - lostAt} ms.");
        actions.CloseIndicator();
        window.Location = home;
        await Task.Delay(120);
        Console.WriteLine("PASS native camera-matched grab: no jump when the claw closes near the camera's top-left, the edge band glides the window " +
            "flush to the screen's top-left, the camera's usable bottom-right reaches the screen's, and a hand that leaves through an edge is named, waited for 1.2 s and resumes without a jump");
    }

    // Older programs, whose windows Windows enlarges or shrinks itself, on two real screens with different scales:
    // the claw peels a maximized window off the second screen's corner, carries it across to the main screen (from a
    // screen to its right or below it) and back, and lets it go. Wherever the hand is, Windows must draw the window
    // under the lock shape.
    private static async Task VerifyOlderPrograms()
    {
        var second = Screen.AllScreens.FirstOrDefault(s => !s.Primary);
        if (second is null) { Console.WriteLine("INFO one screen here: older programs between two screens are not tried on real windows"); return; }
        foreach (var (kind, context) in new[] { ("no scaling of its own", -1), ("the main screen's scale only", -2), ("text drawn larger by Windows", -5) })
        {
            nint before = SetThreadDpiAwarenessContext(context);
            Form form;
            try
            {
                form = new Form
                {
                    Text = $"HandGI older program check \u2014 {kind}", StartPosition = FormStartPosition.Manual, Size = new Size(560, 360),
                    BackColor = Color.FromArgb(58, 40, 30), ForeColor = Color.White
                };
                form.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Text = $"Camera OFF\n\nAn older program ({kind}).\nThe claw carries it between the two screens." });
                form.Show();
            }
            finally { SetThreadDpiAwarenessContext(before); }
            using (form)
            {
                form.Location = new Point(second.WorkingArea.Left + 300, second.WorkingArea.Top + 200);
                await Task.Delay(150);
                var work = WindowGestureActions.PhysicalWorkingArea(form.Handle);
                int here = WindowGestureActions.MonitorDpi(work.Location), there = WindowGestureActions.MonitorDpi(Point.Empty);
                System.Drawing.Rectangle main;
                using (WindowGestureActions.PhysicalPixels.Enter()) main = Screen.FromPoint(Point.Empty).WorkingArea;
                bool beneath = work.Top >= main.Bottom;
                if (here == there) { Console.WriteLine("INFO both screens have the same scale: older programs need no care here"); form.Close(); return; }
                // As it was done before: the same corner asked for in real pixels.
                WindowGestureActions.TryVisibleFrame(form.Handle, out _, out int left, out int top);
                using (WindowGestureActions.PhysicalPixels.Enter()) SetWindowPos(form.Handle, 0, work.Left - left, work.Top - top, 0, 0, 0x15);
                await Task.Delay(120);
                WindowGestureActions.TryVisibleFrame(form.Handle, out var old, out _, out _);
                form.Location = new Point(second.WorkingArea.Left + 300, second.WorkingArea.Top + 200);
                form.WindowState = FormWindowState.Maximized;
                await Task.Delay(250);
                DesktopChecks.TakeForeground(form);
                var actions = WindowGestureActions.CreateForOwnedTestWindows(form.Handle);
                long time = 200_000, sequence = 20_000;
                Execute(actions, GrabCompletion(), ClawFrame(sequence, time, .5f, .5f));
                for (int i = 0; i < 30 && actions.IsGrabbing && actions.GrabCorner is null; i++)
                {
                    await Task.Delay(33);
                    actions.UpdateMove(ClawFrame(++sequence, time += 33, .5f, .5f), true);
                }
                Require(actions.IsGrabbing && actions.GrabCorner is not null, $"The maximized window ({kind}) was not peeled off: {actions.LastResult.Message}");
                int worst = 0, longest = 0;
                // A window waits at a border between two scales for at most this long a way.
                int limit = (int)(form.Width * Math.Abs(here - there) / 96d / 2 + ScaledWindow.KeepPixels + 12);
                foreach (int step in new[] { 0, -2, -40, -90, -150, -230, -330, -480, -800, -480, -230, -90, -2, 0, 300 })
                {
                    var (right, down) = beneath ? (0, step) : (step, 0);
                    for (int i = 0; i < 12; i++)
                    {
                        actions.UpdateMove(ClawFrame(++sequence, time += 33, .5f - right / (float)work.Width, .5f + down / (float)work.Height), true);
                        await Task.Delay(33);
                    }
                    await Task.Delay(120); // the window finishes following the last held frame at display rate
                    Require(actions.IsGrabbing && actions.GrabCorner is not null, $"The grab of an older program ({kind}) ended at {step}: {actions.LastResult.Message}");
                    Point shape = actions.GrabCorner!.Value;
                    Require(WindowGestureActions.TryVisibleFrame(form.Handle, out var drawn, out _, out _), "The older program's frame could not be read.");
                    var (x, y) = WindowGestureActions.Reach(work.Left + right, work.Top + down, drawn.Width, drawn.Height, across: true);
                    var hand = new Point((int)Math.Round(x), (int)Math.Round(y));
                    worst = Math.Max(worst, Gap(drawn.Location, shape));
                    longest = Math.Max(longest, Gap(shape, hand));
                    Require(Gap(drawn.Location, shape) <= 2 && actions.Indicator?.Corner == shape,
                        $"An older program ({kind}) is drawn at {drawn.Location}, not under the lock shape at {shape}, with the hand at {hand}.");
                    Require(Gap(shape, hand) <= (step is 0 or -2 or -800 or 300 ? 2 : limit), $"An older program ({kind}) waits at {shape}, too far from the hand at {hand}.");
                }
                WindowGestureActions.TryVisibleFrame(form.Handle, out var held, out _, out _);
                for (int i = 0; i < 3; i++) { actions.UpdateMove(ClawFrame(++sequence, time += 33, .33f, .6f, closed: false), true); await Task.Delay(33); }
                await Task.Delay(120);
                Require(!actions.IsGrabbing && WindowGestureActions.TryVisibleFrame(form.Handle, out var placed, out _, out _) && placed.Location == held.Location,
                    $"An older program ({kind}) did not stay where it was let go: {actions.LastResult.Message}");
                actions.CloseIndicator();
                // Around the border every display tick looks for the nearest place Windows can draw.
                double average;
                using (WindowGestureActions.PhysicalPixels.Enter())
                {
                    var scaled = ScaledWindow.Read(form.Handle, out int display) ?? throw new InvalidOperationException($"An older program ({kind}) was not recognized.");
                    var clock = Stopwatch.StartNew();
                    for (int i = 0; i < 200; i++) scaled.Find(new Point(work.Left - 3 * i, work.Top + 40), display);
                    average = clock.Elapsed.TotalMilliseconds / 200;
                }
                Console.WriteLine($"PASS an older program ({kind}) on two screens ({there * 100 / 96} % and {here * 100 / 96} %): peeled off the second screen's corner, carried across and back, " +
                    $"never more than {worst} px from the lock shape, waiting at most {longest} px from the hand at the border, {average:0.00} ms to find a place there " +
                    $"(asked for in real pixels, as before, that corner is drawn at {old.Location})");
                form.Close();
            }
        }
    }

    private static void VerifyCloseKeyPlans()
    {
        var input = typeof(WindowGestureActions).GetNestedType("Input", BindingFlags.NonPublic)!;
        Require(Marshal.SizeOf(input) == (IntPtr.Size == 8 ? 40 : 28), "SendInput INPUT layout does not match Windows.");
        ushort[][] cases = [[], [0xA4], [0xA5], [0xA2, 0xA0], [0xA3, 0xA5], [0x5B, 0x5C, 0xA1], [0x73]];
        foreach (var initial in cases)
        {
            var held = initial.ToHashSet();
            var keys = WindowGestureActions.BuildCloseShortcut(held);
            Require(keys.Count(key => key.Key == 0x73 && !key.Up) == 1 && keys.Count(key => key.Key == 0x73 && key.Up) == 1,
                "An Alt+F4 plan repeated F4 or omitted its release.");
            if (held.Contains(0xA4) || held.Contains(0xA5))
                Require(!keys.Any(key => key.Key is 0xA4 or 0xA5), "The plan released or re-pressed the user's held Alt.");
            else Require(keys.Count(key => key.Key == 0xA4 && !key.Up) == 1 && keys.Count(key => key.Key == 0xA4 && key.Up) == 1,
                "The plan did not balance its own Alt press and release.");
            for (int sent = 0; sent <= keys.Length; sent++)
            {
                var delivered = keys.Take(sent).ToList();
                var recovery = WindowGestureActions.BuildCloseRecovery(held, delivered);
                Require(!recovery.Any(key => key.Key == 0x73 && !key.Up), "Partial delivery recovery could close a second window.");
                // Model a second partial SendInput during recovery, then ensure another
                // recovery still restores modifiers and only releases injected keys.
                for (int restored = 0; restored <= recovery.Length; restored++)
                {
                    var observed = delivered.Concat(recovery.Take(restored)).ToList();
                    var finalRecovery = WindowGestureActions.BuildCloseRecovery(held, observed);
                    Require(!finalRecovery.Any(key => key.Key == 0x73 && !key.Up), "Repeated recovery pressed F4 again.");
                    observed.AddRange(finalRecovery);
                    var state = held.ToHashSet();
                    foreach (var key in observed) { if (key.Up) state.Remove(key.Key); else state.Add(key.Key); }
                    Require(state.Where(key => key != 0x73).ToHashSet().SetEquals(held.Where(key => key != 0x73)),
                        "Partial delivery recovery left a modifier pressed or lost a previously held modifier.");
                    Require(!observed.Any(key => key.Key == 0x73 && !key.Up) || !state.Contains(0x73),
                        "Partial delivery recovery left injected F4 pressed.");
                    Require(WindowGestureActions.BuildCloseRecovery(held, observed).Length == 0,
                        "Recovery could not converge to the expected keyboard state.");
                }
            }
        }
    }

    private static void PumpUntil(Func<bool> condition, string problem)
    {
        var watch = Stopwatch.StartNew();
        while (!condition() && watch.ElapsedMilliseconds < 2000)
        {
            Application.DoEvents();
            Thread.Sleep(5);
        }
        Require(condition(), problem);
    }

    private static async Task VerifyActiveAppSurfaces(Form owner, Func<int> ownerCloseRequests)
    {
        int ownerRequestsBefore = ownerCloseRequests();
        using (var dialog = new Form
        {
            Text = "HandGI active owned dialog — camera OFF",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            Size = new Size(480, 280),
            ShowInTaskbar = false
        })
        {
            dialog.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                Text = "Camera OFF\n\nClose must reach this active dialog only.\nIts owner must remain open.\nThe first request is cancelled, like an unsaved-work prompt." });
            int requests = 0;
            bool allowClose = false;
            dialog.FormClosing += (_, args) => { requests++; args.Cancel = !allowClose; };
            dialog.Show(owner);
            nint handle = dialog.Handle;
            Require(GetWindow(handle, 4) == owner.Handle && GetAncestor(handle, 2) == handle,
                "Owned-dialog fixture did not create an owned top-level window.");
            var actions = WindowGestureActions.CreateForOwnedTestWindows(handle, owner.Handle);
            DesktopChecks.TakeForeground(dialog);
            Execute(actions, Completion(GestureDesktopAction.CloseWindow), GestureRuntimeChecks.Frame(501, 8000));
            await Task.Delay(150);
            Require(requests == 1 && !dialog.IsDisposed && actions.LastResult.Target?.Handle == handle &&
                ownerCloseRequests() == ownerRequestsBefore && !owner.IsDisposed,
                "Close did not reach only the active owned dialog's normal cancellation path.");
            allowClose = true;
            DesktopChecks.TakeForeground(dialog);
            Execute(actions, Completion(GestureDesktopAction.CloseWindow), GestureRuntimeChecks.Frame(502, 8200));
            await Task.Delay(150);
            Require(requests == 2 && dialog.IsDisposed && !IsWindow(handle) &&
                ownerCloseRequests() == ownerRequestsBefore && !owner.IsDisposed && IsWindow(owner.Handle),
                "Close redirected from the active owned dialog to its owner, or failed to close the dialog.");
            Console.WriteLine("PASS active owned dialog receives normal Close and cancellation; its owner remains open and receives no request");
        }

        using (var untitled = new Form
        {
            Text = string.Empty,
            StartPosition = FormStartPosition.CenterScreen,
            Size = new Size(480, 280)
        })
        {
            untitled.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                Text = "Camera OFF\n\nThis ordinary app window intentionally has no title.\nClose must still reach the active window." });
            int requests = 0;
            untitled.FormClosing += (_, _) => requests++;
            untitled.Show();
            nint handle = untitled.Handle;
            Require(GetWindowTextLengthW(handle) == 0 && GetWindow(handle, 4) == 0 && GetAncestor(handle, 2) == handle,
                "Untitled fixture was not an ordinary top-level window with an empty title.");
            var actions = WindowGestureActions.CreateForOwnedTestWindows(handle, owner.Handle);
            DesktopChecks.TakeForeground(untitled);
            Execute(actions, Completion(GestureDesktopAction.CloseWindow), GestureRuntimeChecks.Frame(503, 8400));
            await Task.Delay(150);
            Require(requests == 1 && untitled.IsDisposed && !IsWindow(handle) && actions.LastResult.Target?.Handle == handle &&
                ownerCloseRequests() == ownerRequestsBefore && !owner.IsDisposed,
                "An empty window title blocked Close or redirected it to another app window.");
            Console.WriteLine("PASS active untitled ordinary window receives Close without redirecting to another window");
        }

        using (var tool = new Form
        {
            Text = "HandGI active tool window — camera OFF",
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.SizableToolWindow,
            Size = new Size(480, 280)
        })
        {
            tool.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter,
                Text = "Camera OFF\n\nThis active app window uses a tool-window frame.\nClose must reach this window; other action filters remain in place." });
            int requests = 0;
            tool.FormClosing += (_, _) => requests++;
            tool.Show();
            nint handle = tool.Handle;
            Require((GetWindowLongPtrW(handle, -20).ToInt64() & 0x80) != 0 && GetAncestor(handle, 2) == handle,
                "Tool-window fixture did not set WS_EX_TOOLWINDOW on a top-level window.");
            var actions = WindowGestureActions.CreateForOwnedTestWindows(handle, owner.Handle);
            DesktopChecks.TakeForeground(tool);
            var previousState = tool.WindowState;
            var maximize = actions.Execute(Completion(GestureDesktopAction.MaximizeWindow), GestureRuntimeChecks.Frame(504, 8600), true);
            await Task.Delay(80);
            Require(!maximize.Success && tool.WindowState == previousState && requests == 0,
                "Close-specific eligibility weakened the existing tool-window filter for another action.");
            DesktopChecks.TakeForeground(tool);
            Execute(actions, Completion(GestureDesktopAction.CloseWindow), GestureRuntimeChecks.Frame(505, 8800));
            await Task.Delay(150);
            Require(requests == 1 && tool.IsDisposed && !IsWindow(handle) && actions.LastResult.Target?.Handle == handle &&
                ownerCloseRequests() == ownerRequestsBefore && !owner.IsDisposed,
                "A tool-window frame blocked Close or redirected it to another app window.");
            Console.WriteLine("PASS active app tool window receives Close while other action filters remain unchanged");
        }
    }
    private static void Execute(WindowGestureActions actions, GestureCompletion completion, GestureFrame frame)
    {
        var result = actions.Execute(completion, frame, true);
        Require(result.Success, "Action failed: " + result.Message);
    }
    // Read-only guard inspection avoids invoking a production executor against whatever
    // unrelated app might take focus while the test is running.
    private static WindowTarget? ReadTarget(WindowGestureActions actions, nint handle)
    {
        object?[] arguments = [handle, null, null, false];
        bool accepted = (bool)typeof(WindowGestureActions).GetMethod("TryReadTarget", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(actions, arguments)!;
        return accepted ? (WindowTarget?)arguments[1] : null;
    }
    private static bool ValidTarget(WindowGestureActions actions, WindowTarget target)
    {
        object?[] arguments = [target, null, false];
        return (bool)typeof(WindowGestureActions).GetMethod("Validate", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(actions, arguments)!;
    }
    [DllImport("user32.dll")] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(nint handle, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindow(nint handle);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint handle, uint command);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint handle, uint flags);
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint handle, int index);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLengthW(nint handle);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
