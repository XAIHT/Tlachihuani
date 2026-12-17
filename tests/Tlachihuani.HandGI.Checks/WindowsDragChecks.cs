// Tlachihuani — Angela López Mendoza · XAIHT
// Moves the real pointer and presses the mouse button, on this check's own windows only. Never opens a camera.
using HandGI.App;
using System.Runtime.InteropServices;

// The claw holds a window the mouse's way (WindowsDrag): the hand moves the pointer on the window's title bar and
// Windows moves the window, shows its snap layouts at the top of the screen and snaps the window at the top, at a
// corner and at an edge, exactly as for the mouse. Afterwards the pointer is back where it was and no mouse button
// is left down. A window without a title bar, a window on HandGI's own thread and a mouse that takes over keep the
// movement HandGI had before. Exit 3 names a desktop setting that keeps the check from running.
internal static class WindowsDragChecks
{
    private const int WindowWidth = 560, WindowHeight = 360, Tolerance = 12;

    internal static int Run(string output)
    {
        Directory.CreateDirectory(output);
        if (WindowsDrag.ButtonHeld())
        {
            Console.WriteLine("BLOCKED a mouse button is held. Release it and run the check again.");
            return 3;
        }
        if (SystemParametersInfoW(0x0082, 0, out int arranging, 0) && arranging == 0)
        {
            Console.WriteLine("BLOCKED Snap windows is off (Settings > System > Multitasking). This check needs it on.");
            return 3;
        }
        Console.WriteLine("This check moves the mouse pointer and presses its button on its own window. Please don't touch the mouse.");
        Form? target = null;
        nint handle = 0;
        using var opened = new ManualResetEventSlim();
        var owner = new Thread(() =>
        {
            using var window = new Form
            {
                Text = "HandGI snap check — owned window",
                StartPosition = FormStartPosition.CenterScreen,
                Size = new Size(WindowWidth, WindowHeight),
                BackColor = Color.FromArgb(28, 35, 46)
            };
            window.Controls.Add(new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White,
                Text = "Camera OFF\n\nHandGI holds this window by its title bar and moves the pointer.\n" +
                    "Top: maximize · Corner: quarter · Edge: half\n\nPlease don't touch the mouse."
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
        // HandGI's side runs on another thread, as in the app: Windows' drag runs on the held window's thread.
        int result = 1;
        var driver = new Thread(() =>
        {
            var context = new ApplicationContext();
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            SynchronizationContext.Current!.Post(async _ =>
            {
                try { result = await Verify(held, handle); }
                catch (Exception error) { Console.WriteLine($"FAIL Windows snapping with the claw: {error}"); }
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
        var first = Pointer();
        using var own = new Form
        {
            Text = "HandGI snap check — window on HandGI's thread",
            StartPosition = FormStartPosition.Manual,
            Location = new Point(80, 80),
            Size = new Size(420, 240),
            BackColor = Color.FromArgb(35, 46, 58)
        };
        var actions = WindowGestureActions.CreateForOwnedTestWindows(handle, own.Handle);
        actions.UseWindowsDrag = true;
        var hand = new Hand();
        uint thread = GetWindowThreadProcessId(handle, out _);
        try
        {
            var screen = Bounds(handle);
            bool top = Free(new Point(screen.Left + screen.Width / 2, screen.Top - 1));
            bool left = Free(new Point(screen.Left - 1, screen.Top + screen.Height / 2));
            bool right = Free(new Point(screen.Right, screen.Top + screen.Height / 2));
            int ran = 0;

            // The top of the screen: the snap layouts appear and the window maximizes, as for the mouse.
            if (top)
            {
                await Snap(actions, hand, target, handle, thread, "top", .5f, .24f,
                    point => point.Y == screen.Top, followCheck: true);
                Require(IsZoomed(handle), "Top: Windows did not maximize the window let go at the top of the screen.");
                Console.WriteLine("PASS the claw drags through Windows: the window follows the pointer, the snap layouts show at the top, and the window maximizes there");
                ran++;
            }
            else Console.WriteLine("SKIP top: another screen continues the desktop above this one, so Windows does not snap there.");

            // A corner: a quarter of the working area.
            if (top && (left || right))
            {
                bool atLeft = left;
                await Snap(actions, hand, target, handle, thread, "corner", atLeft ? .09f : .91f, .24f,
                    point => point.Y == screen.Top && point.X == (atLeft ? screen.Left : screen.Right - 1));
                var work = WindowGestureActions.PhysicalWorkingArea(handle);
                var quarter = new Rectangle(atLeft ? work.Left : work.Left + work.Width / 2, work.Top, work.Width / 2, work.Height / 2);
                RequireFrame(handle, quarter, "Corner");
                Dismiss(handle);
                Console.WriteLine("PASS the claw snaps the window into a quarter of the screen at a corner");
                ran++;
            }
            else Console.WriteLine("SKIP corner: no free corner on this screen.");

            // An edge: half of the working area.
            if (left || right)
            {
                bool atRight = right;
                await Snap(actions, hand, target, handle, thread, "edge", atRight ? .91f : .09f, .55f,
                    point => point.X == (atRight ? screen.Right - 1 : screen.Left));
                var work = WindowGestureActions.PhysicalWorkingArea(handle);
                var half = new Rectangle(atRight ? work.Left + work.Width / 2 : work.Left, work.Top, work.Width / 2, work.Height);
                RequireFrame(handle, half, "Edge");
                Dismiss(handle);
                Console.WriteLine("PASS the claw snaps the window into half of the screen at an edge");
                ran++;
            }
            else Console.WriteLine("SKIP edge: no free side on this screen.");
            Require(ran > 0, "No free edge on this screen: Windows could not snap anywhere.");

            await MouseTakesOver(actions, hand, target, handle, thread);
            await NoTitleBar(actions, hand, target, handle);
            await OwnThread(actions, hand, own);
            Require(!WindowsDrag.ButtonHeld(), "A mouse button was left down.");
            Console.WriteLine("Windows snapping checks passed. Camera OFF. Only this check's windows received the pointer and the button.");
            return 0;
        }
        finally
        {
            actions.Cancel("The check finished.");
            await Task.Delay(300);
            using (WindowGestureActions.PhysicalPixels.Enter()) SetCursorPos(first.X, first.Y);
        }
    }

    // Grabs the owned window in the middle of the screen, carries the pointer with the hand at (x, y) of the camera view
    // until `reached`, holds it there while Windows shows where the window will go, and lets go.
    private static async Task Snap(WindowGestureActions actions, Hand hand, Form target, nint handle, uint thread,
        string name, float x, float y, Func<Point, bool> reached, bool followCheck = false)
    {
        Place(target);
        await Task.Delay(400);
        var home = Pointer();
        Grab(actions, hand, handle, name);
        if (followCheck)
        {
            // The window follows the pointer exactly, and the lock shape stays on the window's corner.
            Require(WindowGestureActions.TryVisibleFrame(handle, out var before, out _, out _), "The window's frame could not be read.");
            var from = Pointer();
            await Carry(actions, hand, .5f, .55f, .44f, .60f, 8);
            for (int i = 0; i < 8; i++) await Step(actions, hand, .44f, .60f);
            var to = Pointer();
            Require(WindowGestureActions.TryVisibleFrame(handle, out var after, out _, out _), "The window's frame could not be read.");
            Require(Gap(to, from) > 40, $"The hand did not move the pointer: {from} to {to}.");
            Require(Math.Abs(after.X - before.X - (to.X - from.X)) <= 2 && Math.Abs(after.Y - before.Y - (to.Y - from.Y)) <= 2,
                $"The window did not follow the pointer: it moved {after.X - before.X},{after.Y - before.Y}; the pointer {to.X - from.X},{to.Y - from.Y}.");
            Require(WindowsDrag.InDrag(thread, handle), "Windows' drag is not running while the hand moves the window.");
            var indicator = actions.Indicator ?? throw new InvalidOperationException("The lock shape was not shown.");
            Require(Gap(indicator.Corner, after.Location) <= 1, $"The lock shape left the window's corner: {indicator.Corner} vs {after.Location}.");
            await Carry(actions, hand, .44f, .60f, x, y, 12);
        }
        else await Carry(actions, hand, .5f, .55f, x, y, 12);
        bool there = reached(Pointer());
        for (int i = 0; i < 150 && !there; i++)
        {
            await Step(actions, hand, x, y);
            there = reached(Pointer());
        }
        Require(there, $"{name}: the pointer did not reach the edge of the screen: {Pointer()}.");
        Require(actions.IsGrabbing && WindowsDrag.InDrag(thread, handle), $"{name}: Windows' drag is not running at the edge: {actions.LastResult.Message}");
        for (int i = 0; i < 20; i++) await Step(actions, hand, x, y);
        Require(actions.IsGrabbing && GetForegroundWindow() == handle, $"{name}: the grab did not survive Windows' snap preview: {actions.LastResult.Message}");
        DesktopChecks.Photo($"windows-snap-{name}-held");
        for (int i = 0; i < 30 && actions.IsGrabbing; i++) await Step(actions, hand, x, y, closed: false);
        Require(!actions.IsGrabbing, $"{name}: opening the claw did not let the window go: {actions.LastResult.Message}");
        Require(await Until(() => !WindowsDrag.InDrag(thread, handle), 1500), $"{name}: Windows' drag did not end.");
        Require(!WindowsDrag.ButtonHeld(), $"{name}: the mouse button was left down.");
        Require(await Until(() => Gap(Pointer(), home) <= 1, 2000), $"{name}: the pointer did not go back: {Pointer()} against {home}.");
        await Task.Delay(400);
        DesktopChecks.Photo($"windows-snap-{name}");
    }

    // The mouse moves while the claw holds the window: the grab ends where the mouse left it and the pointer stays there.
    private static async Task MouseTakesOver(WindowGestureActions actions, Hand hand, Form target, nint handle, uint thread)
    {
        Place(target);
        await Task.Delay(400);
        var home = Pointer();
        Grab(actions, hand, handle, "mouse");
        await Carry(actions, hand, .5f, .55f, .46f, .58f, 6);
        var held = Pointer();
        var moved = new Point(held.X + 90, held.Y + 50);
        using (WindowGestureActions.PhysicalPixels.Enter()) SetCursorPos(moved.X, moved.Y);
        await Step(actions, hand, .46f, .58f);
        await Step(actions, hand, .46f, .58f);
        Require(!actions.IsGrabbing && actions.LastResult.Message.Contains("the mouse moved", StringComparison.Ordinal),
            $"The grab did not end when the mouse moved: {actions.LastResult.Message}");
        Require(await Until(() => !WindowsDrag.InDrag(thread, handle), 1500), "Windows' drag did not end after the mouse took over.");
        Require(!WindowsDrag.ButtonHeld(), "The mouse button was left down after the mouse took over.");
        await Task.Delay(1200);
        Require(Gap(Pointer(), moved) <= 1, $"The pointer was taken back from the mouse: {Pointer()} against {moved}.");
        using (WindowGestureActions.PhysicalPixels.Enter()) SetCursorPos(home.X, home.Y);
        Console.WriteLine("PASS when the mouse moves, the grab ends where the mouse left the window and the pointer stays with the mouse");
    }

    // A window without a title bar keeps HandGI's own movement: the pointer never moves.
    private static async Task NoTitleBar(WindowGestureActions actions, Hand hand, Form target, nint handle)
    {
        target.Invoke(() => { target.FormBorderStyle = FormBorderStyle.None; });
        try
        {
            Place(target);
            await Task.Delay(400);
            var home = Pointer();
            var result = actions.Execute(WindowGestureActionChecks.GrabCompletion(), hand.Frame(.5f, .55f), true);
            Require(result.Success && actions.IsGrabbing && !actions.GrabUsesWindowsDrag &&
                (actions.GrabSnapProblem ?? "").Contains("title bar", StringComparison.Ordinal),
                $"A window without a title bar was not moved by HandGI itself: {result.Message} ({actions.GrabSnapProblem}).");
            Require(Gap(Pointer(), home) <= 1, "The pointer moved for a window without a title bar.");
            Require(WindowGestureActions.TryVisibleFrame(handle, out var before, out _, out _), "The window's frame could not be read.");
            await Carry(actions, hand, .5f, .55f, .44f, .60f, 8);
            for (int i = 0; i < 6; i++) await Step(actions, hand, .44f, .60f);
            Require(WindowGestureActions.TryVisibleFrame(handle, out var after, out _, out _) && Gap(after.Location, before.Location) > 40,
                $"HandGI did not move the window without a title bar: {before.Location} to {after.Location}.");
            for (int i = 0; i < 30 && actions.IsGrabbing; i++) await Step(actions, hand, .44f, .60f, closed: false);
            Require(!actions.IsGrabbing && !WindowsDrag.ButtonHeld() && Gap(Pointer(), home) <= 1,
                "Letting go of the window without a title bar touched the pointer or the button.");
            Console.WriteLine("PASS a window without a title bar is moved by HandGI itself, without the pointer");
        }
        finally { target.Invoke(() => { target.FormBorderStyle = FormBorderStyle.Sizable; }); }
    }

    // A window on HandGI's own thread keeps HandGI's own movement: Windows' drag would stop that thread.
    private static async Task OwnThread(WindowGestureActions actions, Hand hand, Form own)
    {
        own.Show();
        DesktopChecks.TakeForeground(own);
        await Task.Delay(400);
        var home = Pointer();
        var result = actions.Execute(WindowGestureActionChecks.GrabCompletion(), hand.Frame(.5f, .55f), true);
        Require(result.Success && actions.IsGrabbing && !actions.GrabUsesWindowsDrag &&
            (actions.GrabSnapProblem ?? "").Contains("own window thread", StringComparison.Ordinal),
            $"A window on HandGI's own thread was given to Windows' drag: {result.Message} ({actions.GrabSnapProblem}).");
        Require(Gap(Pointer(), home) <= 1, "The pointer moved for a window on HandGI's own thread.");
        for (int i = 0; i < 30 && actions.IsGrabbing; i++) await Step(actions, hand, .5f, .55f, closed: false);
        Require(!actions.IsGrabbing && !WindowsDrag.ButtonHeld(), "Letting go of the window on HandGI's thread failed.");
        own.Hide();
        Console.WriteLine("PASS a window on HandGI's own thread is moved by HandGI itself, without the pointer");
    }

    private static void Grab(WindowGestureActions actions, Hand hand, nint handle, string name)
    {
        var result = actions.Execute(WindowGestureActionChecks.GrabCompletion(), hand.Frame(.5f, .55f), true);
        Require(result.Success && actions.IsGrabbing, $"{name}: the claw did not hold the window: {result.Message}");
        Require(actions.GrabUsesWindowsDrag, $"{name}: the grab did not use Windows' drag: {actions.GrabSnapProblem}.");
        Require(result.Message.Contains("snap it", StringComparison.Ordinal) && result.Message.Contains("open the claw", StringComparison.Ordinal),
            $"{name}: the grab does not say how to snap and let go: {result.Message}");
        Require(actions.GrabPointer is { } grip && Gap(Pointer(), grip) <= 1, $"{name}: the pointer is not where HandGI holds it.");
        Require(WindowGestureActions.TryVisibleFrame(handle, out var frame, out _, out _) && frame.Contains(Pointer()) &&
            Pointer().Y - frame.Top < frame.Height / 4, $"{name}: the pointer is not on the window's title bar: {Pointer()} in {frame}.");
    }

    // The window back in the middle of its screen, normal size, in front.
    private static void Place(Form target) => target.Invoke(() =>
    {
        target.WindowState = FormWindowState.Normal;
        var work = Screen.FromControl(target).WorkingArea;
        target.Bounds = new Rectangle(work.Left + (work.Width - WindowWidth) / 2, work.Top + (work.Height - WindowHeight) / 2,
            WindowWidth, WindowHeight);
        DesktopChecks.TakeForeground(target);
    });

    // After a half or a quarter, Windows offers the other windows for the rest of the screen: Esc closes that offer.
    private static void Dismiss(nint handle)
    {
        if (GetForegroundWindow() == handle) return;
        KeyInput[] keys =
        [
            new() { Type = 1, Key = 0x1B },
            new() { Type = 1, Key = 0x1B, Flags = 0x0002 }
        ];
        SendInput((uint)keys.Length, keys, Marshal.SizeOf<KeyInput>());
        Thread.Sleep(300);
    }

    private static void RequireFrame(nint handle, Rectangle expected, string name)
    {
        Require(WindowGestureActions.TryVisibleFrame(handle, out var frame, out _, out _), $"{name}: the window's frame could not be read.");
        Require(Math.Abs(frame.Left - expected.Left) <= Tolerance && Math.Abs(frame.Top - expected.Top) <= Tolerance &&
            Math.Abs(frame.Right - expected.Right) <= Tolerance && Math.Abs(frame.Bottom - expected.Bottom) <= Tolerance,
            $"{name}: Windows did not snap the window into {expected}: its frame is {frame}.");
    }

    private static async Task Carry(WindowGestureActions actions, Hand hand, float fromX, float fromY, float toX, float toY, int steps)
    {
        for (int i = 1; i <= steps; i++)
        {
            float t = i / (float)steps;
            await Step(actions, hand, fromX + (toX - fromX) * t, fromY + (toY - fromY) * t);
        }
    }

    private static async Task Step(WindowGestureActions actions, Hand hand, float x, float y, bool closed = true)
    {
        actions.UpdateMove(hand.Frame(x, y, closed), true);
        await Task.Delay(33);
    }

    private static async Task<bool> Until(Func<bool> condition, int milliseconds)
    {
        for (int waited = 0; waited < milliseconds && !condition(); waited += 30) await Task.Delay(30);
        return condition();
    }

    private static Point Pointer()
    {
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        return GetCursorPos(out var point) ? point : throw new InvalidOperationException("Windows did not report the pointer.");
    }

    private static Rectangle Bounds(nint handle)
    {
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        return Screen.FromHandle(handle).Bounds;
    }

    // No screen continues the desktop at that point: Windows snaps at that edge.
    private static bool Free(Point beyond)
    {
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        return MonitorFromPoint(beyond, 0) == 0;
    }

    private static int Gap(Point a, Point b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    // One claw frame after another, 33 ms apart in camera time.
    private sealed class Hand
    {
        private long sequence = 90_000, time = 900_000;
        internal GestureFrame Frame(float x, float y, bool closed = true) =>
            WindowGestureActionChecks.RoomFrame(++sequence, time += 33, x, y, closed);
    }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct KeyInput
    {
        [FieldOffset(0)] internal uint Type;
        [FieldOffset(8)] internal ushort Key;
        [FieldOffset(10)] internal ushort Scan;
        [FieldOffset(12)] internal uint Flags;
        [FieldOffset(16)] internal uint Time;
        [FieldOffset(24)] internal nuint ExtraInfo;
    }

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, KeyInput[] inputs, int size);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SystemParametersInfoW(uint action, uint parameter, out int value, uint update);
}
