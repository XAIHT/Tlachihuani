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
        object?[] arguments = [handle, null, null];
        bool accepted = (bool)typeof(WindowGestureActions).GetMethod("TryReadTarget", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(actions, arguments)!;
        return accepted ? (WindowTarget?)arguments[1] : null;
    }
    private static bool ValidTarget(WindowGestureActions actions, WindowTarget target)
    {
        object?[] arguments = [target, null];
        return (bool)typeof(WindowGestureActions).GetMethod("Validate", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(actions, arguments)!;
    }
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindow(nint handle);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint handle, uint command);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint handle, uint flags);
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint handle, int index);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLengthW(nint handle);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
