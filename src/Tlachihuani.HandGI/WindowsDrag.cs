// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (display-rate pointer movement while a window is held; the coordinator logs each grab's start and end)
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace HandGI.App;

/// <summary>
/// Moves a held window the way the mouse does. HandGI presses the left mouse button on the window's title
/// bar and moves the pointer with the hand, so Windows runs its own drag: it shows the snap layouts at the top
/// of the screen and the outlines at the screen's edges and corners, and when the claw opens there it maximizes
/// the window or snaps it to a half or a quarter, exactly as for the mouse. Afterwards the pointer goes back
/// where it was.
/// <para>Only a title bar is ever pressed, and Windows itself names it: the window answers WM_NCHITTEST with
/// HTCAPTION for that point and no other window covers it, so the press can never click a button, a tab or a
/// link. Without such a point, with a mouse button already held, with ClickLock on, or for a window on
/// HandGI's own thread (Windows' drag would stop that thread), the grab moves the window itself, as before,
/// without snapping. A button HandGI pressed is always released: when the grab ends, when the mouse takes
/// over, when Windows ends the drag, and when HandGI closes.</para>
/// </summary>
internal sealed class WindowsDrag
{
    /// <summary>How long HandGI looks for a title bar to press before moving the window itself.</summary>
    internal const int SearchMilliseconds = 250;
    /// <summary>With the button down and the pointer moved, Windows has this long to start its drag.</summary>
    internal const int StartMilliseconds = 1500;
    /// <summary>After the button is released, Windows has this long to finish its drag before the pointer goes back.</summary>
    internal const int FinishMilliseconds = 1000;
    /// <summary>The pointer is farther than this (physical pixels) from where HandGI put it: the mouse took over.</summary>
    internal const int TakeOverPixels = 3;

    internal enum Progress { Pressed, Dragging, Ended, NotStarted }

    private const int Caption = 2, Transparent = -1, SwapButtons = 23, DoubleClickWidth = 36, DoubleClickHeight = 37;
    private const uint HitTest = 0x0084, AbortIfHung = 0x0002, ErrorOnExit = 0x0020, ClickLock = 0x101E, Arranging = 0x0082, InMoveSize = 0x0002;
    private const uint LeftDown = 0x0002, LeftUp = 0x0004, RightDown = 0x0008, RightUp = 0x0010;
    // Logical pixels below the window's visible top edge, and fractions of its width: where a title bar is
    // looked for, most likely first. The right end holds the window's buttons, the left its icon.
    private static readonly int[] Rows = [14, 9, 20, 26];
    private static readonly double[] Columns = [.5, .42, .58, .34, .66, .26, .74, .18, .82];
    private static readonly object Gate = new();
    private static WindowsDrag? active;
    private static bool watchingExit;
    private static long releasedAt = -100_000;
    private static Point releasedWhere;

    private readonly uint thread;
    private readonly bool swapped;
    private readonly long pressedAt = Environment.TickCount64;
    private bool pressed = true, started;

    private WindowsDrag(nint window, uint thread, Point grip, Point start, bool swapped)
    {
        Window = window;
        this.thread = thread;
        Grip = Pointer = grip;
        Start = start;
        this.swapped = swapped;
    }

    internal nint Window { get; }
    /// <summary>Where the button went down on the title bar, in physical pixels.</summary>
    internal Point Grip { get; }
    /// <summary>Where the pointer was before the grab: it goes back there afterwards.</summary>
    internal Point Start { get; }
    /// <summary>Where HandGI last put the pointer, as Windows reports it.</summary>
    internal Point Pointer { get; private set; }

    /// <summary>
    /// Presses the button on <paramref name="window"/>'s title bar. Null, with the reason in
    /// <paramref name="problem"/>, when Windows' drag cannot be used: the pointer is then where it was.
    /// </summary>
    internal static WindowsDrag? TryBegin(nint window, out string problem)
    {
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        lock (Gate)
        {
            if (active is not null) { problem = "another window is held"; return null; }
            if (IsIconic(window)) { problem = "the window is minimized"; return null; }
            uint thread = GetWindowThreadProcessId(window, out _);
            if (thread == 0) { problem = "the window closed"; return null; }
            if (thread == GetCurrentThreadId()) { problem = "the window belongs to HandGI's own window thread"; return null; }
            if (ButtonHeld()) { problem = "a mouse button is held"; return null; }
            if (SystemParametersInfoW(ClickLock, 0, out int clickLock, 0) && clickLock != 0) { problem = "ClickLock is on in the mouse settings"; return null; }
            // With Snap windows off, Windows' drag would only move the window, which HandGI does without the pointer.
            if (SystemParametersInfoW(Arranging, 0, out int arranging, 0) && arranging == 0) { problem = "Snap windows is off in the Windows settings"; return null; }
            if (!GetCursorPos(out var start)) { problem = "Windows did not report where the pointer is"; return null; }
            if (!FindGrip(window, out var grip)) { problem = "the window has no free title bar that Windows lets HandGI press"; return null; }
            if (!SetCursorPos(grip.X, grip.Y) || !GetCursorPos(out var placed) || placed != grip)
            {
                SetCursorPos(start.X, start.Y);
                problem = "Windows did not move the pointer to the title bar";
                return null;
            }
            // With the buttons swapped for a left hand, the right button is the one that drags.
            bool swapped = GetSystemMetrics(SwapButtons) != 0;
            if (Send(swapped ? RightDown : LeftDown) != 1)
            {
                SetCursorPos(start.X, start.Y);
                problem = "Windows did not accept the mouse button";
                return null;
            }
            if (!watchingExit)
            {
                // A button HandGI pressed never stays down, whatever ends HandGI.
                watchingExit = true;
                AppDomain.CurrentDomain.ProcessExit += (_, _) => ReleaseActive();
                AppDomain.CurrentDomain.UnhandledException += (_, _) => ReleaseActive();
            }
            problem = string.Empty;
            return active = new WindowsDrag(window, thread, grip, start, swapped);
        }
    }

    /// <summary>Whether Windows is running the drag, has ended it, or never started it although the pointer moved.</summary>
    internal Progress Check()
    {
        if (!pressed) return Progress.Ended;
        if (InDrag(thread, Window))
        {
            started = true;
            return Progress.Dragging;
        }
        if (started) return Progress.Ended;
        // Windows starts its drag once the pointer leaves the drag rectangle, or after the double-click time.
        bool moved = Math.Abs(Pointer.X - Grip.X) > 16 || Math.Abs(Pointer.Y - Grip.Y) > 16;
        return moved && Environment.TickCount64 - pressedAt > StartMilliseconds ? Progress.NotStarted : Progress.Pressed;
    }

    /// <summary>The pointer is no longer where HandGI put it: someone moved the mouse.</summary>
    internal bool TakenOver()
    {
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        return pressed && GetCursorPos(out var now) &&
            (Math.Abs(now.X - Pointer.X) > TakeOverPixels || Math.Abs(now.Y - Pointer.Y) > TakeOverPixels);
    }

    /// <summary>Puts the pointer there: Windows' drag moves the window with it.</summary>
    internal bool MoveTo(Point point)
    {
        if (!pressed) return false;
        if (point == Pointer) return true;
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        if (!SetCursorPos(point.X, point.Y)) return false;
        Pointer = GetCursorPos(out var now) ? now : point;
        return true;
    }

    /// <summary>
    /// Lets go. The pointer first returns to <paramref name="at"/>, where the hand last held the window, and the
    /// button is released there, so Windows drops or snaps the window at that place. With
    /// <paramref name="restorePointer"/>, the pointer then goes back where it was before the grab once Windows
    /// has finished, unless the mouse moved meanwhile or another grab owns it.
    /// </summary>
    internal void Release(Point? at, bool restorePointer)
    {
        Point released;
        using (WindowGestureActions.PhysicalPixels.Enter())
        {
            lock (Gate)
            {
                if (!pressed) return;
                pressed = false;
                if (ReferenceEquals(active, this)) active = null;
                if (at is { } place && place != Pointer && SetCursorPos(place.X, place.Y))
                    Pointer = GetCursorPos(out var there) ? there : place;
                // Once more if Windows refused: a button HandGI pressed must not stay down.
                if (Send(swapped ? RightUp : LeftUp) != 1) Send(swapped ? RightUp : LeftUp);
                released = Pointer;
                releasedAt = Environment.TickCount64;
                releasedWhere = released;
            }
        }
        if (!restorePointer) return;
        var start = Start;
        uint owner = thread;
        nint window = Window;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            using var physical = WindowGestureActions.PhysicalPixels.Enter();
            var clock = Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < FinishMilliseconds && InDrag(owner, window)) Thread.Sleep(15);
            Thread.Sleep(40);
            lock (Gate)
            {
                if (active is not null || !GetCursorPos(out var now) ||
                    Math.Abs(now.X - released.X) > TakeOverPixels || Math.Abs(now.Y - released.Y) > TakeOverPixels) return;
                SetCursorPos(start.X, start.Y);
            }
        });
    }

    private static void ReleaseActive()
    {
        WindowsDrag? drag;
        lock (Gate) drag = active;
        drag?.Release(null, false);
    }

    internal static bool ButtonHeld() => (GetAsyncKeyState(0x01) & 0x8000) != 0 || (GetAsyncKeyState(0x02) & 0x8000) != 0 ||
        (GetAsyncKeyState(0x04) & 0x8000) != 0;

    // The first point near the top of the visible window that Windows itself calls this window's title bar.
    private static bool FindGrip(nint window, out Point grip)
    {
        grip = default;
        if (!WindowGestureActions.TryVisibleFrame(window, out var visible, out _, out _)) return false;
        double scale = WindowGestureActions.MonitorDpi(visible.Location) / 96d;
        var clock = Stopwatch.StartNew();
        foreach (int row in Rows)
        {
            int y = visible.Top + (int)Math.Round(row * scale);
            if (y >= visible.Bottom) continue;
            foreach (double column in Columns)
            {
                if (clock.ElapsedMilliseconds > SearchMilliseconds) return false;
                var point = new Point(visible.Left + (int)Math.Round((visible.Width - 1) * column), y);
                if (!NearLastRelease(point, scale) && IsCaption(window, point))
                {
                    grip = point;
                    return true;
                }
            }
        }
        return false;
    }

    // A press just after HandGI's last release, at the same place, would make a double click on the title bar.
    private static bool NearLastRelease(Point point, double scale) =>
        Environment.TickCount64 - releasedAt < GetDoubleClickTime() + 100L &&
        Math.Abs(point.X - releasedWhere.X) <= GetSystemMetrics(DoubleClickWidth) * scale + 2 &&
        Math.Abs(point.Y - releasedWhere.Y) <= GetSystemMetrics(DoubleClickHeight) * scale + 2;

    // Windows' own answer for that point, from the window the press would reach: this window's title bar, or the
    // drag bar an app lays over its own title bar (Windows Terminal, apps that draw their title bar), with no other
    // app's window over it. A child window that lets the press through (HTTRANSPARENT) passes the question to its
    // parent, as Windows does, unless another child under it could take the press instead.
    private static bool IsCaption(nint window, Point point)
    {
        nint under = WindowFromPoint(point);
        if (under == 0 || GetAncestor(under, 2) != window) return false;
        for (nint asked = under; ; asked = GetAncestor(asked, 1))
        {
            int hit = HitTestAt(asked, point);
            if (hit == Caption) return true;
            if (hit != Transparent || asked == window || CoveredBelow(asked, point)) return false;
        }
    }

    // Another visible window under this child at that point: Windows could give it the press instead of the parent.
    private static bool CoveredBelow(nint child, Point point)
    {
        for (nint below = GetWindow(child, 2); below != 0; below = GetWindow(below, 2))
            if (IsWindowVisible(below) && GetWindowRect(below, out var box) &&
                point.X >= box.Left && point.X < box.Right && point.Y >= box.Top && point.Y < box.Bottom) return true;
        return false;
    }

    // Asked in this thread's physical pixels: Windows itself translates the point for an older program that counts
    // logical ones (translating it here too would ask about the wrong place).
    private static int HitTestAt(nint window, Point point)
    {
        nint position = ((point.Y & 0xFFFF) << 16) | (point.X & 0xFFFF);
        return SendMessageTimeoutW(window, HitTest, 0, position, AbortIfHung | ErrorOnExit, 60, out nint result) == 0
            ? int.MinValue : unchecked((int)result);
    }

    /// <summary>Windows runs its move or size loop for <paramref name="window"/> on that window's thread.</summary>
    internal static bool InDrag(uint thread, nint window)
    {
        var info = new GuiThreadInfo { Size = Marshal.SizeOf<GuiThreadInfo>() };
        return GetGUIThreadInfo(thread, ref info) && (info.Flags & InMoveSize) != 0 && info.MoveSize == window;
    }

    private static uint Send(uint flags)
    {
        MouseInputRecord[] input = [new() { Type = 0, Mouse = new MouseData { Flags = flags } }];
        return SendInput(1, input, Marshal.SizeOf<MouseInputRecord>());
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInputRecord { internal uint Type; internal MouseData Mouse; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseData { internal int X, Y; internal uint Data, Flags, Time; internal nuint ExtraInfo; }
    [StructLayout(LayoutKind.Sequential)]
    private struct Box { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThreadInfo
    {
        internal int Size;
        internal uint Flags;
        internal nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        internal int CaretLeft, CaretTop, CaretRight, CaretBottom;
    }

    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint SendMessageTimeoutW(nint window, uint message, nint wParam, nint lParam, uint flags, uint timeout, out nint result);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint window, uint command);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetWindowRect(nint window, out Box box);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern uint GetDoubleClickTime();
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SystemParametersInfoW(uint action, uint parameter, out int value, uint update);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, MouseInputRecord[] inputs, int size);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
}
