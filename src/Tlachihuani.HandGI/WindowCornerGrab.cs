// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame and display-rate window movement; the coordinator logs each grab's start and end)
using System.Runtime.InteropServices;
using HandGI.Core.Util;
using HandGI.Core.Vision;

namespace HandGI.App;

// Resize window: both finish signs locked, a hand frame on each of two opposite corners: the window is held by
// those corners, carried by both hands together and resized by the hands apart (CornerGrip). Windows' own drag has a
// single pointer, so HandGI places the window itself here, at display rate, and an app that draws slowly is sent the
// next size only after it has taken the last one.
internal sealed partial class WindowGestureActions
{
    private const int Style = -16, ThickFrame = 0x00040000, GetMinMaxInfo = 0x0024;
    /// <summary>An app that has not taken the last size after this long gets the next one anyway.</summary>
    internal const long ResizeWaitMilliseconds = 120;
    private CornerGrab? _corners;
    private GrabIndicator? _secondIndicator;

    /// <summary>A window is held by two opposite corners, one in each hand.</summary>
    internal bool IsHoldingCorners => _corners is not null;
    /// <summary>The lock shape on the right hand's corner; the left hand's is <see cref="Indicator"/>.</summary>
    internal GrabIndicator? SecondIndicator => _secondIndicator;
    /// <summary>Where both hands want the held window's visible frame, in physical pixels.</summary>
    internal Edges? CornersWanted => _corners is { Restoring: false } grab ? grab.Wanted : null;

    private sealed class CornerGrab(WindowTarget target, CornerGrip grip, GestureFrame frame, bool restoring, System.Drawing.Rectangle area)
    {
        internal WindowTarget Target { get; } = target;
        internal CornerGrip Grip { get; } = grip;
        internal long StartedAt { get; } = frame.TimestampMilliseconds;
        internal long LastSequence = frame.Sequence, LastTimestamp = frame.TimestampMilliseconds;
        internal bool Restoring = restoring;
        internal bool FromMaximized { get; init; }
        /// <summary>Where the window may be stretched to (<see cref="RoomOn"/>); it changes when the map starts again on another screen.</summary>
        internal System.Drawing.Rectangle Area = area;
        /// <summary>Invisible borders: how far the window's rectangle reaches past its visible frame on each side.</summary>
        internal Padding Borders;
        internal bool Resizable, Across;
        internal (double Width, double Height) Smallest;
        internal Edges Wanted, Shown;
        /// <summary>The visible frame last asked of Windows, and the window's whole size before it was asked to change.</summary>
        internal System.Drawing.Rectangle Placed;
        internal System.Drawing.Size SizeBefore;
        internal long SizeSentAt = -1;
        internal long LastAdvance100ns = -1;
        internal (System.Drawing.Size Size, Padding Borders)? RestoreProbe;
    }

    private WindowActionResult BeginCorners(WindowTarget target, GestureCompletion completion, GestureFrame frame)
    {
        using var physical = PhysicalPixels.Enter();
        var grip = new CornerGrip(completion, frame);
        if (!grip.Anchored) return new(false, "Lock needs both hands in view. Repeat the gesture.", target);
        var area = Screen.FromHandle(target.Handle).WorkingArea;
        bool maximized = IsZoomed(target.Handle) && !IsIconic(target.Handle), restoring = maximized || IsIconic(target.Handle);
        if (restoring && !(maximized ? RestoreInPlace(target.Handle, area) : ShowWindowAsync(target.Handle, 9)))
            return new(false, "Windows could not restore this window for moving.", target);
        var grab = new CornerGrab(target, grip, frame, restoring, area) { FromMaximized = maximized };
        if (!restoring && !SettleCorners(grab, null)) return new(false, "Windows could not read this window's position.", target);
        GrabSnapProblem = null;
        _corners = grab;
        ShowCornerIndicators(grab);
        string held = $"Window held by its {GestureHandCondition.CornerName(grip.LeftCorner)} and {GestureHandCondition.CornerName(grip.RightCorner)} corners.";
        return new(true, restoring || grab.Resizable
            ? held + " Move both hands to move it, spread or close them to resize it; open a hand to let it go."
            : held + " Its size is fixed. Move both hands to move it; open a hand to let it go.", target, true);
    }

    private WindowActionResult UpdateCorners(CornerGrab grab, GestureFrame frame, bool actionsAllowed, GestureDispatchGuard guard)
    {
        using var physical = PhysicalPixels.Enter();
        if (!actionsAllowed) return EndCorners("Window placed — hand control paused.");
        if (frame.Sequence <= grab.LastSequence || frame.TimestampMilliseconds <= grab.LastTimestamp ||
            frame.TimestampMilliseconds - grab.LastTimestamp > GestureRuntime.MaximumFrameGapMilliseconds)
            return EndCorners("Window placed — camera tracking paused.");
        if (frame.TimestampMilliseconds - grab.StartedAt > MaximumGrabMilliseconds) return EndCorners("Window placed. Hold it again to keep moving it.");
        if (!Validate(grab.Target, out var problem, dialogs: true)) return EndCorners(problem);
        if (!FocusMatches(grab.Target)) return EndCorners("Window placed — the active app changed.");
        grab.LastSequence = frame.Sequence;
        grab.LastTimestamp = frame.TimestampMilliseconds;
        var hold = grab.Grip.Update(frame);
        if (hold == GrabHold.Released) return EndCorners($"Window placed — {grab.Grip.ReleaseReason}.");
        if (grab.Restoring)
        {
            if (IsIconic(grab.Target.Handle) || IsZoomed(grab.Target.Handle) || !CornersSettled(grab))
                return frame.TimestampMilliseconds - grab.StartedAt > 1000 ? EndCorners("Windows did not restore the window for moving.") : LastResult;
            // A maximized window comes off with the size it had on the screen, so its corners stay in the hands.
            if (!SettleCorners(grab, grab.FromMaximized ? Screen.FromHandle(grab.Target.Handle) : null)) return EndCorners("The window position is unavailable.");
            grab.Restoring = false;
        }
        if (!guard.AllowsInput) return EndCorners("Window placed — hand control changed or tracking paused.");
        if (hold == GrabHold.Held)
        {
            if (!grab.Grip.Mapped) grab.Area = RoomOn(ScreenUnder(grab.Wanted), grab);
            grab.Wanted = OnScreens(grab.Grip.Follow(grab.Wanted, Edges.Of(grab.Area), grab.Smallest, grab.Resizable), grab);
        }
        foreach (var (indicator, rightHand) in new[] { (_indicator, false), (_secondIndicator, true) })
        {
            indicator?.SetHold(hold);
            indicator?.SetCamera(grab.Grip.Camera(rightHand));
        }
        AdvanceCorners(QpcClock.Now100ns());
        if (_corners is null) return LastResult;
        string waiting = Capitalized(grab.Grip.Waiting ?? "a hand");
        return LastResult = new(true, hold switch
        {
            GrabHold.Held => "Holding the window by two corners. Open a hand to let it go.",
            GrabHold.Slipping => "Letting go of the window…",
            _ when grab.Grip.LostEdge != CameraEdge.None =>
                $"{waiting} left the camera {EdgeWords(grab.Grip.LostEdge)}. Bring it back to keep moving the window.",
            _ => $"The window waits for {grab.Grip.Waiting ?? "your hand"}. Show the frame again to keep moving it."
        }, grab.Target, true);
    }

    /// <summary>One display-rate step: the shown edges approach the wanted ones, the window follows, then the lock shapes.</summary>
    internal void AdvanceCorners(long now100ns)
    {
        if (_corners is not CornerGrab grab || grab.Restoring) return;
        using var physical = PhysicalPixels.Enter();
        double dt = grab.LastAdvance100ns < 0 ? 1 / 60d : Math.Clamp((now100ns - grab.LastAdvance100ns) / 1e7, 0, .1);
        grab.LastAdvance100ns = now100ns;
        double follow = 1 - Math.Exp(-dt / FollowSeconds);
        grab.Shown = new(Approach(grab.Shown.Left, grab.Wanted.Left), Approach(grab.Shown.Top, grab.Wanted.Top),
            Approach(grab.Shown.Right, grab.Wanted.Right), Approach(grab.Shown.Bottom, grab.Wanted.Bottom));
        if (!PlaceCorners(grab, grab.Shown, now100ns / 10_000, waitForApp: true))
        {
            EndCorners("Windows did not accept the new window position.");
            return;
        }
        // The lock shapes hug the window as it is drawn now, which a slow app can leave a moment behind the hands.
        if (TryVisibleFrame(grab.Target.Handle, out var visible, out _, out _)) PlaceIndicators(grab, visible);

        double Approach(double shown, double wanted)
        {
            double next = shown + (wanted - shown) * follow;
            return Math.Abs(wanted - next) < .5 ? wanted : next;
        }
    }

    // Asks Windows for this visible frame; false when it refuses. While the app still owes the last size, nothing new is sent.
    private static bool PlaceCorners(CornerGrab grab, Edges edges, long now, bool waitForApp)
    {
        var next = WholePixels(edges, grab.Placed.Size);
        if (!grab.Resizable) next.Size = grab.Placed.Size;
        if (next == grab.Placed) return true;
        if (waitForApp && grab.SizeSentAt >= 0 && !TookSize(grab, now)) return true;
        bool resized = next.Size != grab.Placed.Size;
        if (resized && GetWindowRect(grab.Target.Handle, out var before))
        {
            grab.SizeBefore = new(before.Right - before.Left, before.Bottom - before.Top);
            grab.SizeSentAt = now;
        }
        if (!SetWindowPos(grab.Target.Handle, 0, next.X - grab.Borders.Left, next.Y - grab.Borders.Top,
            next.Width + grab.Borders.Horizontal, next.Height + grab.Borders.Vertical, resized ? AsyncMove & ~0x0001u : AsyncMove)) return false;
        grab.Placed = next;
        return true;
    }

    // The app has taken the last size, or another one of its own: what it insists on is its smallest size from then on.
    private static bool TookSize(CornerGrab grab, long now)
    {
        if (!GetWindowRect(grab.Target.Handle, out var current)) return true;
        int width = current.Right - current.Left - grab.Borders.Horizontal, height = current.Bottom - current.Top - grab.Borders.Vertical;
        bool taken = width == grab.Placed.Width && height == grab.Placed.Height;
        bool changed = current.Right - current.Left != grab.SizeBefore.Width || current.Bottom - current.Top != grab.SizeBefore.Height;
        if (!taken && !changed && now - grab.SizeSentAt < ResizeWaitMilliseconds) return false;
        if (!taken)
        {
            // An older program's window lands a pixel or two beside the place asked for: that is no size of its own.
            if (width > grab.Placed.Width + 3) grab.Smallest.Width = Math.Max(grab.Smallest.Width, width);
            if (height > grab.Placed.Height + 3) grab.Smallest.Height = Math.Max(grab.Smallest.Height, height);
        }
        grab.SizeSentAt = -1;
        return true;
    }

    // Whole pixels. A side within a pixel of its last length keeps it, so a window that is only carried is never resized.
    private static System.Drawing.Rectangle WholePixels(Edges edges, System.Drawing.Size last)
    {
        int width = Math.Abs(edges.Width - last.Width) < .9 ? last.Width : Math.Max(1, (int)Math.Round(edges.Width));
        int height = Math.Abs(edges.Height - last.Height) < .9 ? last.Height : Math.Max(1, (int)Math.Round(edges.Height));
        return new((int)Math.Round(edges.Left), (int)Math.Round(edges.Top), width, height);
    }

    private WindowActionResult EndCorners(string message)
    {
        using var physical = PhysicalPixels.Enter();
        var grab = _corners;
        _corners = null;
        if (grab is not null && !grab.Restoring)
        {
            // The window stays where both hands last held it: the frames spent letting go never move it.
            PlaceCorners(grab, grab.Wanted, QpcClock.Now100ns() / 10_000, waitForApp: false);
            _indicator?.Release(Edges.At(grab.Placed, grab.Grip.LeftCorner));
            _secondIndicator?.Release(Edges.At(grab.Placed, grab.Grip.RightCorner));
        }
        else
        {
            _indicator?.Release(null);
            _secondIndicator?.Release(null);
        }
        if (grab is not null) GrabEnded?.Invoke(message);
        return LastResult = new(true, message, grab?.Target);
    }

    private static bool SettleCorners(CornerGrab grab, Screen? fill)
    {
        nint handle = grab.Target.Handle;
        if (!TryBorders(handle, out var visible, out var borders)) return false;
        grab.Borders = borders;
        grab.Resizable = (GetWindowLongPtrW(handle, Style).ToInt64() & ThickFrame) != 0;
        grab.Across = ScaledWindow.Read(handle, out _) is null;
        grab.Smallest = SmallestSize(handle, borders, MonitorDpi(visible.Location) / 96d);
        grab.Placed = visible;
        grab.Wanted = grab.Shown = Edges.Of(grab.Resizable && fill is not null ? RoomOn(fill, grab) : visible);
        grab.LastAdvance100ns = grab.SizeSentAt = -1;
        return true;
    }

    private static bool TryBorders(nint handle, out System.Drawing.Rectangle visible, out Padding borders)
    {
        borders = Padding.Empty;
        if (!TryVisibleFrame(handle, out visible, out int left, out int top) || !GetWindowRect(handle, out var window)) return false;
        borders = new(left, top, window.Right - visible.Right, window.Bottom - visible.Bottom);
        return true;
    }

    // As for the claw: two camera frames in a row must read the same size and borders before the window is taken over.
    private static bool CornersSettled(CornerGrab grab)
    {
        if (!TryBorders(grab.Target.Handle, out var visible, out var borders)) return false;
        var probe = (visible.Size, borders);
        bool settled = grab.RestoreProbe == probe;
        grab.RestoreProbe = probe;
        return settled;
    }

    /// <summary>
    /// Restores a maximized window over the area it filled instead of its old, smaller place. Asynchronous, so an app
    /// that hangs cannot stall HandGI.
    /// </summary>
    private static bool RestoreInPlace(nint handle, System.Drawing.Rectangle area)
    {
        var placement = new WindowPlacement { Length = Marshal.SizeOf<WindowPlacement>() };
        // Windows reads this place in an older program's own, unscaled pixels. Such a window is restored where it was,
        // and the first step of the hold gives it the whole area.
        if (ScaledWindow.Read(handle, out _) is not null || !GetWindowPlacement(handle, ref placement)) return ShowWindowAsync(handle, 9);
        // Windows keeps the normal place in workspace coordinates: the taskbar of this screen does not count.
        var screen = Screen.FromHandle(handle);
        area.Offset(screen.Bounds.Left - screen.WorkingArea.Left, screen.Bounds.Top - screen.WorkingArea.Top);
        placement.Flags = 4; // asynchronous
        placement.ShowCommand = 1;
        placement.Normal = new Rectangle { Left = area.Left, Top = area.Top, Right = area.Right, Bottom = area.Bottom };
        return SetWindowPlacement(handle, ref placement) || ShowWindowAsync(handle, 9);
    }

    /// <summary>The smallest visible frame the app allows, never below what leaves room for both lock shapes.</summary>
    private static (double Width, double Height) SmallestSize(nint handle, Padding borders, double scale)
    {
        var info = new MinMaxInfo { MinTrack = new(GetSystemMetrics(34), GetSystemMetrics(35)), MaxTrack = new(GetSystemMetrics(59), GetSystemMetrics(60)) };
        info.MaxSize = info.MaxTrack;
        var asked = info;
        if (SendMessageTimeoutW(handle, GetMinMaxInfo, 0, ref asked, 0x0002, 60, out _) == 0) asked = info;
        return (Math.Max(190 * scale, asked.MinTrack.X - borders.Horizontal), Math.Max(120 * scale, asked.MinTrack.Y - borders.Vertical));
    }

    /// <summary>
    /// Where this window may be on a screen: its whole working area. Between screens of different scales, Windows turns
    /// the place of an older program's window into that program's units by the screen under its outer edges, the invisible
    /// borders included; one edge past the screen and the window is drawn half as large again. It stays inside with them.
    /// </summary>
    private static System.Drawing.Rectangle RoomOn(Screen screen, CornerGrab grab)
    {
        var area = screen.WorkingArea;
        return grab.Across ? area : System.Drawing.Rectangle.FromLTRB(area.Left + grab.Borders.Left + 1, area.Top + grab.Borders.Top + 1,
            area.Right - grab.Borders.Right - 1, area.Bottom - grab.Borders.Bottom - 1);
    }

    private static Screen ScreenUnder(Edges edges) =>
        Screen.FromPoint(new Point((int)Math.Round((edges.Left + edges.Right) / 2), (int)Math.Round((edges.Top + edges.Bottom) / 2)));

    /// <summary>
    /// Keeps a carried window whole on the screen its middle is on. A side with another screen beyond it is open, so
    /// the window can be carried across; an older program's window, which Windows would rescale there, stays.
    /// </summary>
    private static Edges OnScreens(Edges wanted, CornerGrab grab)
    {
        var screen = ScreenUnder(wanted);
        var (work, whole) = (RoomOn(screen, grab), screen.Bounds);
        if (!grab.Across || Screen.AllScreens.Length < 2) return wanted.Inside(Edges.Of(work));
        int x = (int)Math.Round(Math.Clamp((wanted.Left + wanted.Right) / 2, work.Left, work.Right - 1));
        int y = (int)Math.Round(Math.Clamp((wanted.Top + wanted.Bottom) / 2, work.Top, work.Bottom - 1));
        return wanted.Inside(new(Another(whole.Left - 1, y) ? double.NegativeInfinity : work.Left, Another(x, whole.Top - 1) ? double.NegativeInfinity : work.Top,
            Another(whole.Right, y) ? double.PositiveInfinity : work.Right, Another(x, whole.Bottom) ? double.PositiveInfinity : work.Bottom));

        static bool Another(int px, int py) => Screen.AllScreens.Any(other => other.Bounds.Contains(px, py));
    }

    private void ShowCornerIndicators(CornerGrab grab)
    {
        try
        {
            if (_indicator is null || _indicator.IsDisposed)
            {
                _indicator = new GrabIndicator();
                _indicator.Tick += OnIndicatorTick;
            }
            // The left hand's lock shape keeps the display steps for both.
            if (_secondIndicator is null || _secondIndicator.IsDisposed) _secondIndicator = new GrabIndicator();
            var at = grab.Restoring ? grab.Area : grab.Placed;
            int radius = CornerRadius(grab.Target.Handle);
            _indicator.Begin(Edges.At(at, grab.Grip.LeftCorner), radius, grab.Grip.LeftCorner);
            _secondIndicator.Begin(Edges.At(at, grab.Grip.RightCorner), radius, grab.Grip.RightCorner);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or ExternalException)
        {
            // The lock shapes are feedback only: the hold itself keeps working without them.
            _indicator = null;
            _secondIndicator = null;
        }
    }

    private void PlaceIndicators(CornerGrab grab, System.Drawing.Rectangle visible)
    {
        _indicator?.Place(Edges.At(visible, grab.Grip.LeftCorner));
        _secondIndicator?.Place(Edges.At(visible, grab.Grip.RightCorner));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        internal int Length, Flags, ShowCommand;
        internal Point MinPosition, MaxPosition;
        internal Rectangle Normal;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MinMaxInfo { internal Point Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }

    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetWindowPlacement(nint window, ref WindowPlacement placement);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPlacement(nint window, ref WindowPlacement placement);
    [DllImport("user32.dll")] private static extern nint SendMessageTimeoutW(nint window, uint message, nint wParam, ref MinMaxInfo info, uint flags, uint timeout, out nuint result);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
}
