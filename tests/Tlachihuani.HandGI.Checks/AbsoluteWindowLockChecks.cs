// Tlachihuani — Angela López Mendoza · XAIHT
// The target and driver have separate UI queues. Exercise the asynchronous SetWindowPos path.
using HandGI.App;

internal static class AbsoluteWindowLockChecks
{
    internal static int Run(string output)
    {
        Directory.CreateDirectory(output);
        return RunOwned("HandGI lock check — owned window",
            "A simulated claw places this window at each screen corner.", Verify);
    }

    internal static int RunOwned(string title, string message, Func<Form, nint, Task<int>> verify)
    {
        Require(Application.SetHighDpiMode(HighDpiMode.PerMonitorV2), "Cannot verify exact physical placement.");
        Form? target = null;
        nint handle = 0;
        using var opened = new ManualResetEventSlim();
        var owner = new Thread(() =>
        {
            using var window = new Form
            {
                Text = title,
                StartPosition = FormStartPosition.CenterScreen,
                Size = new Size(560, 360),
                BackColor = Color.FromArgb(28, 35, 46)
            };
            window.Controls.Add(new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White,
                Text = "Camera OFF\n\n" + message
            });
            window.Shown += (_, _) => { handle = window.Handle; target = window; opened.Set(); };
            Application.Run(window);
        }) { IsBackground = true };
        owner.SetApartmentState(ApartmentState.STA);
        owner.Start();
        if (!opened.Wait(10_000) || target is not Form held)
        {
            Console.WriteLine("FAIL the owned window did not open.");
            return 1;
        }
        // The two UI threads pump their messages independently.
        int result = 1;
        var driver = new Thread(() =>
        {
            var context = new ApplicationContext();
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            SynchronizationContext.Current!.Post(async _ =>
            {
                try { result = await verify(held, handle); }
                catch (Exception error) { Console.WriteLine($"FAIL {title}: {error}"); }
                finally { context.ExitThread(); }
            }, null);
            Application.Run(context);
        });
        driver.SetApartmentState(ApartmentState.STA);
        driver.Start();
        driver.Join();
        try { held.Invoke(held.Close); }
        catch (Exception error) when (error is InvalidOperationException or ObjectDisposedException) { }
        owner.Join(5000);
        return result;
    }

    private static async Task<int> Verify(Form target, nint handle)
    {
        var actions = WindowGestureActions.CreateForOwnedTestWindow(handle);
        try
        {
            await FocusOwned(target, handle);
            var bounds = WindowGestureActions.PhysicalBounds(handle);
            Require(WindowGestureActions.TryVisibleFrame(handle, out var original, out _, out _), "Cannot read the original frame.");
            var outer = target.Invoke(() => target.Size);
            long sequence = 100, time = 33_000;
            foreach (var (x, y) in new[] { (0f, 0f), (1f, 0f), (0f, 1f), (1f, 1f), (.2f, .7f) })
            {
                // Recenter if most of the window crossed a seam and changed the target monitor.
                if (WindowGestureActions.PhysicalBounds(handle) != bounds)
                {
                    target.Invoke(() => target.Location = new Point(bounds.Left + 100, bounds.Top + 100));
                    await Task.Delay(150);
                }
                if (x == 1 && y == 1)
                {
                    target.Invoke(() => target.WindowState = FormWindowState.Maximized);
                    await Task.Delay(350);
                    Require(target.Invoke(() => target.WindowState) == FormWindowState.Maximized,
                        "The owned window was not maximized before the corner lock.");
                }
                await FocusOwned(target, handle);
                // One camera observation only. A timer may settle DWM, but the hand never needs to move.
                var frame = WindowGestureActionChecks.ClawFrame(++sequence, time += 33, 1 - x, y);
                var result = actions.Execute(WindowGestureActionChecks.GrabCompletion(), frame, true, expectedForeground: handle);
                Require(result.Success && actions.IsGrabbing, $"Cross-thread grab failed: {result.Message}");
                int left = bounds.Left + (int)Math.Round(x * (bounds.Width - 1));
                int top = bounds.Top + (int)Math.Round(y * (bounds.Height - 1));
                Rectangle visible = default;
                bool Reached() => WindowGestureActions.TryVisibleFrame(handle, out visible, out _, out _) &&
                    visible.Left == left && visible.Top == top && actions.Indicator?.Corner == visible.Location;
                // An asynchronous monitor-DPI transition can change the invisible borders
                // one tick after the initial frame. Check both the settled anchor and the
                // outer size. No second gesture frame is supplied while waiting.
                await Task.Delay(240);
                for (int i = 0; i < 30 && !Reached(); i++) await Task.Delay(20);
                Require(Reached(), $"Cross-thread lock at {x},{y} expected {left},{top} but saw {visible}.");
                Require(target.Invoke(() => target.Size) == outer, $"Move resized the native window at {x},{y}. Expected {outer}, saw {visible} from {original}.");
                Require(target.Invoke(() => target.WindowState) == FormWindowState.Normal, "The first lock failed to restore the target.");
                for (int i = 0; i < 3; i++)
                    actions.UpdateMove(WindowGestureActionChecks.ClawFrame(++sequence, time += 33, .5f, .5f, closed: false), true);
                await Task.Delay(100);
                Require(!actions.IsMoving && Reached() && target.Invoke(() => target.Size) == outer, $"Releasing at {x},{y} changed bounds: {visible}.");
                Console.WriteLine($"PASS cross-thread lock and release at {x},{y} -> {visible}");
            }
            await FocusOwned(target, handle);
            var limited = WindowGestureActionChecks.GrabCompletion() with
            {
                LeftMotion = new() { MaximumGrabSeconds = 5 },
                RightMotion = new() { MaximumGrabSeconds = 1 }
            };
            GestureFrame HeldClaw(int step) => WindowGestureActionChecks.ClawFrame(++sequence, time += step, .6f, .3f);
            var started = actions.Execute(limited, HeldClaw(33), true, expectedForeground: handle);
            Require(started.Success && actions.IsGrabbing, $"Timed Move did not start: {started.Message}");
            for (int ms = 250; ms <= 1000; ms += 250)
            {
                actions.UpdateMove(HeldClaw(250), true);
                Require(actions.IsGrabbing == (ms < 1000), $"Right-hand Move limit failed after {ms} ms: {actions.LastResult.Message}");
            }
            Console.WriteLine("PASS only the locked right sign determines Move's time limit.");
            await NativeResizeChecks.Verify(target, handle, actions);
            return 0;
        }
        finally
        {
            actions.Cancel();
            actions.CloseIndicator();
        }
    }

    // Moving an owned window to an extreme corner can let the desktop take focus.
    // Reacquire only that exact test window before a new lock. Never refocus inside a hold.
    internal static async Task FocusOwned(Form target, nint handle)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            target.Invoke(() =>
            {
                Require(target.Handle == handle, "The disposable test window changed identity.");
                DesktopChecks.TakeForeground(target);
            });
            await Task.Delay(80);
            if (DesktopChecks.GetForegroundWindow() == handle) return;
        }
        throw new InvalidOperationException("The owned test window did not become active.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
