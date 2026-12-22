// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame and display-rate window movement; the coordinator logs each grab's start and end)
using System.Runtime.InteropServices;
using HandGI.Core.Util;
using HandGI.Core.Vision;

namespace HandGI.App;

// Move window with a locked finish sign: the window is grabbed at its visible top-left corner, follows the
// locked hand at display rate, and is placed where it was last held when the hand lets go. The hand's place
// in the camera view is mapped onto the screen so the camera's edges are the screen's edges (CameraReach).
internal sealed partial class WindowGestureActions
{
    // Convert the configured response to a display-rate weight on each axis. Zero is
    // immediate, including the first movement after a hold starts. Never predict past it.
    internal static double DisplayWeight(double elapsed, double activity, GestureMotionSettings? settings = null)
    {
        settings ??= GestureMotionSettings.Default;
        double slow = settings.DisplayResponseMilliseconds, fast = settings.FastResponseMilliseconds;
        double response = slow + (fast - slow) * Math.Clamp(activity, 0, 1);
        return response <= 0 ? 1 : 1 - Math.Exp(-elapsed * 1000 / response);
    }

    private const int ExtendedFrameBounds = 9, WindowCornerPreference = 33;
    private const uint AsyncMove = 0x0001 | 0x0004 | 0x0010 | 0x4000; // no size, no z-order, no activation, asynchronous
    private Grab? _grab;
    private GrabIndicator? _indicator;

    /// <summary>
    /// Grab positions are physical pixels. DWM reports a window's visible frame in physical pixels whatever
    /// the caller's DPI awareness, so the frame, the working area, the monitor, every SetWindowPos and the
    /// lock shape are all handled with this thread per-monitor aware for the duration. HandGI already is
    /// per-monitor aware, so in the app this changes nothing; it keeps a DPI-unaware host from moving a
    /// window 1.5 times too far on a 150 % screen.
    /// </summary>
    internal readonly struct PhysicalPixels : IDisposable
    {
        private static readonly nint PerMonitorAwareV2 = new(-4);
        private readonly nint previous;
        private PhysicalPixels(nint previous) => this.previous = previous;
        internal static PhysicalPixels Enter() => new(SetThreadDpiAwarenessContext(PerMonitorAwareV2));
        public void Dispose() { if (previous != 0) SetThreadDpiAwarenessContext(previous); }
    }

    /// <summary>The working area of the monitor showing <paramref name="window"/>, in physical pixels.</summary>
    internal static System.Drawing.Rectangle PhysicalWorkingArea(nint window)
    {
        using var physical = PhysicalPixels.Enter();
        return Screen.FromHandle(window).WorkingArea;
    }

    /// <summary>Raised on every display tick while the lock shape is shown, before the window moves: pump camera frames here.</summary>
    internal event Action? GrabTick;
    /// <summary>Raised once when a held window is let go, with the reason (for the log).</summary>
    internal event Action<string>? GrabEnded;
    internal bool IsGrabbing => _grab is not null || _corners is not null;
    internal GrabIndicator? Indicator => _indicator;
    /// <summary>Where the held window's visible top-left corner is shown, in physical pixels.</summary>
    internal Point? GrabCorner => _grab is { Restoring: false } grab && grab.PlacedLeft != int.MinValue ? grab.Corner : null;
    internal GrabHold? GrabState => _grab?.Tracker.State ?? _corners?.Grip.State;
    /// <summary>The full physical bounds of the monitor holding the active window, including the taskbar.</summary>
    internal static System.Drawing.Rectangle PhysicalBounds(nint window)
    {
        using var physical = PhysicalPixels.Enter();
        return Screen.FromHandle(window).Bounds;
    }

    private sealed class Grab(WindowTarget target, GrabTracker tracker, GestureFrame frame,
        bool restoring, System.Drawing.Rectangle screen)
    {
        internal WindowTarget Target { get; } = target;
        internal GrabTracker Tracker { get; } = tracker;
        internal long StartedAt { get; } = frame.TimestampMilliseconds;
        internal long LastSequence = frame.Sequence, LastTimestamp = frame.TimestampMilliseconds;
        internal bool Restoring = restoring;
        // Windows may change the frame during restore. Preserve exactly what was measured at lock.
        internal System.Drawing.Rectangle Screen { get; } = screen;
        internal (double X, double Y) Position = tracker.Mapped;
        internal long LockTimestamp100ns { get; } = frame.Timestamp100ns;
        internal long LatestTimestamp100ns = frame.Timestamp100ns;
        private long lastMapped100ns = long.MinValue;

        // Advance once per captured sample. The display can tick multiple times per
        // frame, and restoration may finish before any further observation arrives.
        internal void Map((double X, double Y) position, long timestamp100ns)
        {
            if (timestamp100ns <= lastMapped100ns) return;
            Position = position;
            (TargetLeft, TargetTop) = Tracker.ScreenPoint(Edges.Of(Screen), timestamp100ns, timestamp100ns == LockTimestamp100ns);
            lastMapped100ns = timestamp100ns;
        }

        internal int FrameLeft, FrameTop;
        internal double TargetLeft, TargetTop, ShownLeft, ShownTop;
        internal int PlacedLeft = int.MinValue, PlacedTop = int.MinValue;
        internal Point Corner;
        internal bool VerifyPosition, CorrectedEdge;
        internal long VerifyUntil;
        internal ScaledWindow? Scaled;
        internal int ScaledDisplay = -1;
        internal ScaledWindow.Place? ScaledPlace;
        internal long LastAdvance100ns = -1;
        internal (System.Drawing.Size Size, int FrameLeft, int FrameTop)? RestoreProbe;
        internal GestureDispatchGuard Guard;
    }

    private WindowActionResult BeginGrab(WindowTarget target, GestureCompletion completion, GestureFrame frame, GestureDispatchGuard guard)
    {
        using var physical = PhysicalPixels.Enter();
        var tracker = new GrabTracker(completion, frame);
        if (!tracker.Anchored) return new(false, "Lock needs the locked hand in view. Repeat the gesture.", target);
        var screen = PhysicalBounds(target.Handle);
        tracker.DisplayDpi = MonitorDpi(screen.Location);
        bool restoring = IsIconic(target.Handle) || IsZoomed(target.Handle);
        var grab = new Grab(target, tracker, frame, restoring, screen) { Guard = guard };
        if (restoring)
        {
            if (!ShowWindowAsync(target.Handle, 9))
                return new(false, "Windows could not restore this window for moving.", target);
        }
        else if (!Settle(grab)) return new(false, "Windows could not read this window's position.", target);
        _grab = grab;
        if (!restoring) Place(grab);
        if (_grab is null) return LastResult;
        ShowIndicator(grab);
        _indicator?.SetCamera(CameraView.Of(grab.Position, CameraEdge.None));
        return new(true, $"Window held. Move your hand to move it, then {LetGo(tracker.LockSign)} to let it go.", target, true);
    }

    private WindowActionResult UpdateGrab(Grab grab, GestureFrame frame, bool actionsAllowed, GestureDispatchGuard guard, bool draw = true)
    {
        using var physical = PhysicalPixels.Enter();
        if (!actionsAllowed) return EndGrab("Window placed — hand control paused.");
        if (frame.Sequence <= grab.LastSequence || frame.TimestampMilliseconds <= grab.LastTimestamp ||
            frame.TimestampMilliseconds - grab.LastTimestamp > GestureRuntime.MaximumFrameGapMilliseconds)
            return EndGrab("Window placed — camera tracking paused.");
        if (frame.TimestampMilliseconds - grab.StartedAt >= grab.Tracker.Motion.MaximumGrabSeconds * 1000) return EndGrab("Window placed. Grab it again to keep moving it.");
        if (!Validate(grab.Target, out var problem, dialogs: true)) return EndGrab(problem);
        if (!FocusMatches(grab.Target)) return EndGrab("Window placed — the active app changed.");
        if (!guard.AllowsInput) return EndGrab("Window placed — hand control changed or tracking paused.");
        grab.Guard = guard;
        grab.LastSequence = frame.Sequence;
        grab.LastTimestamp = frame.TimestampMilliseconds;
        var hold = grab.Tracker.Update(frame);
        if (hold == GrabHold.Slipping && grab.VerifyPosition && !grab.Restoring) VerifyPosition(grab);
        if (hold == GrabHold.Released) return EndGrab($"Window placed — {grab.Tracker.ReleaseReason}.");
        if (grab.Restoring && frame.TimestampMilliseconds - grab.StartedAt > 1000)
            return EndGrab("Windows did not restore the window for moving.");
        if (hold == GrabHold.Held)
        {
            grab.LatestTimestamp100ns = frame.Timestamp100ns;
            if (!grab.Restoring) grab.Map(grab.Tracker.Mapped, grab.LatestTimestamp100ns);
        }
        if (!draw) return LastResult;
        _indicator?.SetHold(hold);
        _indicator?.SetCamera(CameraView.Of(grab.Position, grab.Tracker.LostEdge));
        AdvanceGrab(QpcClock.Now100ns());
        if (_grab is null) return LastResult;
        string letGo = Capitalized(LetGo(grab.Tracker.LockSign));
        return LastResult = new(true, hold switch
        {
            GrabHold.Held => $"Holding the window. {letGo} to let it go.",
            GrabHold.Slipping => "Letting go of the window…",
            _ when grab.Tracker.LostEdge != CameraEdge.None =>
                $"Your hand left the camera {EdgeWords(grab.Tracker.LostEdge)}. Bring it back to keep moving the window.",
            _ => "The window waits. Show your hand again to keep moving it."
        }, grab.Target, true);
    }

    // "on the left", "at the top", "at the top left"…, as the user sees the mirrored preview.
    private static string EdgeWords(CameraEdge edge)
    {
        string vertical = edge.HasFlag(CameraEdge.Top) ? "top" : edge.HasFlag(CameraEdge.Bottom) ? "bottom" : "";
        string side = edge.HasFlag(CameraEdge.Left) ? "left" : edge.HasFlag(CameraEdge.Right) ? "right" : "";
        return vertical.Length == 0 ? $"on the {side}" : side.Length == 0 ? $"at the {vertical}" : $"at the {vertical} {side}";
    }

    /// <summary>
    /// One display-rate step: the shown position approaches the hand's latest position (an exponential
    /// follow, so 30 camera frames a second still move the window smoothly), and the lock shape follows.
    /// </summary>
    internal void AdvanceGrab(long now100ns)
    {
        if (_grab is not Grab grab || grab.Tracker.State != GrabHold.Held) return;
        using var physical = PhysicalPixels.Enter();
        if (grab.Restoring)
        {
            // Restore asynchronously. Both the indicator timer and the frame pump can complete the
            // placement, even if the hand stays still and no second observation arrives.
            if (IsIconic(grab.Target.Handle) || IsZoomed(grab.Target.Handle) || !RestoreSettled(grab)) return;
            if (!Validate(grab.Target, out var problem, dialogs: true)) { EndGrab(problem); return; }
            if (!Settle(grab)) { EndGrab("The window position is unavailable."); return; }
            grab.Restoring = false;
            Place(grab);
            if (_grab is null) return;
            grab.Map(grab.Tracker.Mapped, grab.LatestTimestamp100ns);
            return;
        }
        double dt = Math.Clamp((now100ns - grab.LastAdvance100ns) / 1e7, 0, .1);
        grab.LastAdvance100ns = now100ns;
        var activity = grab.Tracker.Activity;
        grab.ShownLeft += (grab.TargetLeft - grab.ShownLeft) * DisplayWeight(dt, activity.X, grab.Tracker.Motion);
        grab.ShownTop += (grab.TargetTop - grab.ShownTop) * DisplayWeight(dt, activity.Y, grab.Tracker.Motion);
        if (Math.Abs(grab.TargetLeft - grab.ShownLeft) < .5) grab.ShownLeft = grab.TargetLeft;
        if (Math.Abs(grab.TargetTop - grab.ShownTop) < .5) grab.ShownTop = grab.TargetTop;
        Place(grab);
    }

    private void Place(Grab grab)
    {
        int x = (int)Math.Round(grab.ShownLeft), y = (int)Math.Round(grab.ShownTop);
        bool again = grab.ScaledPlace is { } last && grab.Scaled!.Misdrawn(grab.Target.Handle, last);
        if (x == grab.PlacedLeft && y == grab.PlacedTop && !again)
        {
            if (grab.VerifyPosition) VerifyPosition(grab);
            return;
        }
        if (!grab.Guard.AllowsInput || !FocusMatches(grab.Target))
        {
            EndGrab("Window placed — hand control or the active window changed.");
            return;
        }
        grab.CorrectedEdge = false;
        if (!MoveTo(grab, x, y))
        {
            EndGrab("Windows did not accept the new window position.");
            return;
        }
        _indicator?.Place(grab.Corner);
    }

    // A DPI-virtualized app can round the requested position outwards by one physical pixel.
    // Wait for the asynchronous move, compensate once if the visible anchor landed outside,
    // and put the indicator on the actual DWM corner. Never chase a slow or constrained app.
    private void VerifyPosition(Grab grab)
    {
        if (!TryVisibleFrame(grab.Target.Handle, out var frame, out var borderX, out var borderY)) return;
        // Moving a per-monitor-aware window across a seam can change its invisible
        // resize border a tick after SetWindowPos. Rebase only when the underlying
        // window has landed at the exact requested outer point. Never resize it.
        if (grab.Scaled is null && !grab.CorrectedEdge &&
            frame.Left - borderX == grab.PlacedLeft - grab.FrameLeft &&
            frame.Top - borderY == grab.PlacedTop - grab.FrameTop &&
            (borderX != grab.FrameLeft || borderY != grab.FrameTop) &&
            Math.Abs(borderX - grab.FrameLeft) <= 16 && Math.Abs(borderY - grab.FrameTop) <= 16 &&
            grab.Guard.AllowsInput && FocusMatches(grab.Target))
        {
            grab.FrameLeft = borderX;
            grab.FrameTop = borderY;
            grab.CorrectedEdge = true;
            if (MoveTo(grab, grab.PlacedLeft, grab.PlacedTop)) _indicator?.Place(grab.Corner);
            return;
        }
        if (grab.Scaled is null && !grab.CorrectedEdge && Environment.TickCount64 < grab.VerifyUntil) return;
        int dx = grab.Corner.X - frame.Left, dy = grab.Corner.Y - frame.Top;
        if (Math.Abs(dx) > 3 || Math.Abs(dy) > 3) return;
        grab.VerifyPosition = false;
        if (!grab.CorrectedEdge && !grab.Screen.Contains(frame.Location))
        {
            int x = grab.PlacedLeft, y = grab.PlacedTop;
            int inwardX = Math.Clamp(frame.Left, grab.Screen.Left, grab.Screen.Right - 1) - frame.Left;
            int inwardY = Math.Clamp(frame.Top, grab.Screen.Top, grab.Screen.Bottom - 1) - frame.Top;
            grab.CorrectedEdge = true;
            if (grab.Guard.AllowsInput && FocusMatches(grab.Target) && MoveTo(grab, x + inwardX, y + inwardY))
            {
                // The correction belongs to this target, not a new camera sample.
                grab.PlacedLeft = x;
                grab.PlacedTop = y;
                _indicator?.Place(grab.Corner);
                return;
            }
        }
        grab.Corner = frame.Location;
        _indicator?.Place(grab.Corner);
    }

    // Puts the window's visible corner there. Asynchronous, size and z-order kept, never activated: a busy app cannot stall HandGI.
    private static bool MoveTo(Grab grab, int x, int y)
    {
        var corner = new Point(x, y);
        if (grab.Scaled is { } scaled && scaled.Find(corner, grab.ScaledDisplay) is { } place)
        {
            if (!scaled.Move(grab.Target.Handle, place, AsyncMove)) return false;
            grab.ScaledDisplay = place.Display;
            grab.ScaledPlace = place;
            corner = place.Corner;
        }
        else if (!SetWindowPos(grab.Target.Handle, 0, x - grab.FrameLeft, y - grab.FrameTop, 0, 0, AsyncMove)) return false;
        grab.PlacedLeft = x;
        grab.PlacedTop = y;
        grab.Corner = corner;
        grab.VerifyPosition = true;
        grab.VerifyUntil = Environment.TickCount64 + 200;
        return true;
    }

    private WindowActionResult EndGrab(string message)
    {
        using var physical = PhysicalPixels.Enter();
        var grab = _grab;
        _grab = null;
        if (grab is not null && !grab.Restoring)
        {
            _indicator?.Release(grab.Corner);
        }
        else _indicator?.Release(null);
        if (grab is not null) GrabEnded?.Invoke(message);
        return LastResult = new(true, message, grab?.Target);
    }

    /// <summary>
    /// Windows restores a maximized window asynchronously, and for a moment its visible frame and its window
    /// rectangle can disagree. The restored window is peeled off only once two consecutive probes
    /// read the same size and borders, so the borders measured for every later move are the settled ones.
    /// </summary>
    private static bool RestoreSettled(Grab grab)
    {
        if (!TryVisibleFrame(grab.Target.Handle, out var visible, out int frameLeft, out int frameTop)) return false;
        var probe = (visible.Size, frameLeft, frameTop);
        bool settled = grab.RestoreProbe == probe;
        grab.RestoreProbe = probe;
        return settled;
    }

    // Restore and normal lock use the same calculation. Do not animate from the old screen location.
    private static bool Settle(Grab grab)
    {
        if (!TryBorders(grab.Target.Handle, out _, out var borders)) return false;
        grab.FrameLeft = borders.Left;
        grab.FrameTop = borders.Top;
        grab.LastAdvance100ns = QpcClock.Now100ns();
        grab.Scaled = ScaledWindow.Read(grab.Target.Handle, out grab.ScaledDisplay);
        grab.Map(grab.Position, grab.LockTimestamp100ns);
        grab.ShownLeft = grab.TargetLeft;
        grab.ShownTop = grab.TargetTop;
        return true;
    }

    /// <summary>
    /// The window as people see it. Windows 10 and 11 frames carry invisible resize borders, so
    /// GetWindowRect is wider than the visible window; DWM's extended frame bounds are what is drawn.
    /// </summary>
    internal static bool TryVisibleFrame(nint handle, out System.Drawing.Rectangle visible, out int frameLeft, out int frameTop)
    {
        visible = default;
        frameLeft = frameTop = 0;
        using var physical = PhysicalPixels.Enter();
        if (!GetWindowRect(handle, out var window)) return false;
        var bounds = window;
        if (DwmGetWindowAttribute(handle, ExtendedFrameBounds, out Rectangle frame, Marshal.SizeOf<Rectangle>()) == 0 &&
            frame.Right > frame.Left && frame.Bottom > frame.Top) bounds = frame;
        visible = System.Drawing.Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        frameLeft = bounds.Left - window.Left;
        frameTop = bounds.Top - window.Top;
        return visible.Width > 0 && visible.Height > 0;
    }

    private void ShowIndicator(Grab grab)
    {
        // Created per-monitor aware, so the lock shape is placed in the same physical pixels as the window.
        using var physical = PhysicalPixels.Enter();
        try
        {
            if (_indicator is null || _indicator.IsDisposed)
            {
                _indicator = new GrabIndicator();
                _indicator.Tick += OnIndicatorTick;
            }
            var corner = grab.Restoring ? grab.Screen.Location : grab.Corner;
            _indicator.Begin(corner, CornerRadius(grab.Target.Handle), screen: grab.Screen);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException or ExternalException)
        {
            // The lock shape is feedback only: the grab itself keeps working without it.
            _indicator = null;
        }
    }

    private void OnIndicatorTick()
    {
        GrabTick?.Invoke();
        if (_grab is not null) AdvanceGrab(QpcClock.Now100ns());
        if (_corners is not null) AdvanceCorners(QpcClock.Now100ns());
    }

    /// <summary>Closes the lock shapes for good (HandGI is closing).</summary>
    internal void CloseIndicator()
    {
        var second = _secondIndicator;
        _secondIndicator = null;
        if (second is { IsDisposed: false }) { second.Close(); second.Dispose(); }
        var indicator = _indicator;
        _indicator = null;
        if (indicator is null || indicator.IsDisposed) return;
        indicator.Tick -= OnIndicatorTick;
        indicator.Close();
        indicator.Dispose();
    }

    // Windows 11 rounds top-level window corners (8 logical pixels, or 4 for the small style); Windows 10 does not.
    private static int CornerRadius(nint handle)
    {
        if (Environment.OSVersion.Version.Build < 22000) return 0;
        return DwmGetWindowAttribute(handle, WindowCornerPreference, out int preference, sizeof(int)) == 0
            ? preference switch { 1 => 0, 3 => 4, _ => 8 } : 8;
    }

    internal static int MonitorDpi(Point point)
    {
        using var physical = PhysicalPixels.Enter();
        nint monitor = MonitorFromPoint(point, 2);
        return monitor != 0 && GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 && dpi is >= 48 and <= 960 ? (int)dpi : 96;
    }

    private static string LetGo(string sign) => sign == GestureHandCondition.ClawClosed ? "open the claw"
        : GestureHandCondition.Corner(sign) != WindowCorner.None ? "open your hand" : $"stop showing {sign}";
    private static string Capitalized(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, int attribute, out Rectangle value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint window, int attribute, out int value, int size);
    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);
    [DllImport("user32.dll")] private static extern nint SetThreadDpiAwarenessContext(nint context);
}
