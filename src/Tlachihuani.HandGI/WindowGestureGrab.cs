// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame and display-rate window movement; the coordinator logs each grab's start and end)
using System.Runtime.InteropServices;
using HandGI.Core.Util;
using HandGI.Core.Vision;

namespace HandGI.App;

// Move window with a locked finish sign: the window is grabbed at its visible top-left corner, follows the
// locked hand at display rate, and is placed where it was last held when the hand lets go. The hand's place
// in the camera view is mapped onto the screen so the camera's edges are the screen's edges (CameraReach).
// When Windows can run the drag (WindowsDrag), the hand moves the pointer on the window's title bar instead and
// Windows moves the window, with the snap layouts and outlines the mouse gets.
internal sealed partial class WindowGestureActions
{
    /// <summary>A grab never lasts longer than this; grab again to keep moving the window.</summary>
    internal const long MaximumGrabMilliseconds = 120_000;
    /// <summary>The shown position approaches the hand's position with this time constant, refreshed at display rate.</summary>
    internal const double FollowSeconds = .028;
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
    /// <summary>Whether the held window moves through Windows' own drag, the mouse's way, with snapping.</summary>
    internal bool GrabUsesWindowsDrag => _grab?.Drag is not null;
    /// <summary>Where HandGI holds the pointer during Windows' drag, in physical pixels; null without it.</summary>
    internal Point? GrabPointer => _grab?.Drag?.Pointer;
    /// <summary>Why the last grab moved the window itself rather than through Windows' drag; null when it used Windows' drag.</summary>
    internal string? GrabSnapProblem { get; private set; }

    private sealed class Grab(WindowTarget target, GestureCompletion completion, GrabTracker tracker, GestureFrame frame,
        bool restoring, System.Drawing.Rectangle restoreArea)
    {
        internal WindowTarget Target { get; } = target;
        internal GestureCompletion Completion { get; } = completion;
        internal GrabTracker Tracker { get; } = tracker;
        internal long StartedAt { get; } = frame.TimestampMilliseconds;
        internal long LastSequence = frame.Sequence, LastTimestamp = frame.TimestampMilliseconds;
        internal bool Restoring = restoring;
        /// <summary>The corner the lock shape hugs: a hand frame's own, else the upper left one.</summary>
        internal WindowCorner Held { get; } = HeldCorner(completion) is var corner && corner != WindowCorner.None ? corner : WindowCorner.UpperLeft;
        /// <summary>The working area a maximized window filled; its restored copy is peeled off at this corner.</summary>
        internal System.Drawing.Rectangle RestoreArea { get; } = restoreArea;
        /// <summary>The invisible resize border: visible top-left minus window-rectangle top-left.</summary>
        internal int FrameLeft, FrameTop, Width, Height;
        internal double StartLeft, StartTop, TargetLeft, TargetTop, ShownLeft, ShownTop;
        /// <summary>From the hand's place in the camera view to the corner's place on the screen; null until the first held frame.</summary>
        internal CameraReach? Map;
        /// <summary>The tracker's starting point the map was made for: a new one starts a new map.</summary>
        internal int MapAnchors = -1;
        /// <summary>The camera frame the window last followed (milliseconds), for the glide's time step; -1 after a pause.</summary>
        internal long FollowedAt = -1;
        /// <summary>The camera edges the hand is pushing (the window glides that way).</summary>
        internal CameraEdge Pushing;
        /// <summary>Where the visible corner was last wanted.</summary>
        internal int PlacedLeft = int.MinValue, PlacedTop = int.MinValue;
        /// <summary>Where Windows then draws it: the same place, except while an older program's window waits at a border between two scales.</summary>
        internal Point Corner;
        /// <summary>The size of the visible frame while Windows moves it (Width and Height are then the pointer's).</summary>
        internal System.Drawing.Size DraggedSize;
        /// <summary>Where the lock shape goes: the held corner of the window as it is drawn.</summary>
        internal Point LockPoint => Edges.At(new(Corner, Drag is null ? new(Width, Height) : DraggedSize), Held);
        /// <summary>Set for an older program's window when the screens have different scales: it needs its place worked out (<see cref="ScaledWindow"/>).</summary>
        internal ScaledWindow? Scaled;
        /// <summary>The screen whose scale that window has, and the place it was last sent to.</summary>
        internal int ScaledDisplay = -1;
        internal ScaledWindow.Place? ScaledPlace;
        internal long LastAdvance100ns = -1;
        /// <summary>The restored window's size and borders on the previous frame, while it is being restored.</summary>
        internal (System.Drawing.Size Size, int FrameLeft, int FrameTop)? RestoreProbe;
        /// <summary>Set while Windows runs the drag: the hand then moves the pointer (Target and Shown are its place) and Windows the window.</summary>
        internal WindowsDrag? Drag;
        /// <summary>The mouse moved the pointer during the drag: the grab ends where it is and the pointer stays.</summary>
        internal bool TakenOver;
    }

    /// <summary>The corner that a single locked hand frame holds; None for every other lock.</summary>
    private static WindowCorner HeldCorner(GestureCompletion completion) =>
        GestureHandCondition.Corner(completion.LeftLock ? completion.LeftSign : completion.RightLock ? completion.RightSign : null);

    private WindowActionResult BeginGrab(WindowTarget target, GestureCompletion completion, GestureFrame frame)
    {
        using var physical = PhysicalPixels.Enter();
        var tracker = new GrabTracker(completion, frame);
        if (!tracker.Anchored) return new(false, "Lock needs the locked hand in view. Repeat the gesture.", target);
        var area = Screen.FromHandle(target.Handle).WorkingArea;
        // The mouse's way first: in Windows' own drag a maximized window comes off by itself, and the screen's
        // top, edges and corners snap the window.
        WindowsDrag? drag = null;
        GrabSnapProblem = UseWindowsDrag ? null : "Windows' drag is off for this check";
        if (UseWindowsDrag)
        {
            drag = WindowsDrag.TryBegin(target.Handle, out string problem);
            if (drag is null) GrabSnapProblem = problem;
        }
        bool restoring = drag is null && (IsIconic(target.Handle) || IsZoomed(target.Handle));
        if (restoring && !ShowWindowAsync(target.Handle, 9))
            return new(false, "Windows could not restore this window for moving.", target);
        var grab = new Grab(target, completion, tracker, frame, restoring, area) { Drag = drag };
        if (drag is not null) SettleDrag(grab, drag);
        else if (!restoring && !Settle(grab, null)) return new(false, "Windows could not read this window's position.", target);
        _grab = grab;
        if (!restoring) Place(grab);
        // The mouse took over (or Windows refused the pointer) at once: the grab has already ended.
        if (_grab is null) return LastResult;
        ShowIndicator(grab);
        string letGo = LetGo(tracker.LockSign);
        return new(true, drag is not null
            ? $"Window held. Move your hand to move it, or to the screen's top, edges or corners to snap it; {letGo} to let it go."
            : $"Window held. Move your hand to move it; {letGo} to let it go.", target, true);
    }

    private WindowActionResult UpdateGrab(Grab grab, GestureFrame frame, bool actionsAllowed, GestureDispatchGuard guard)
    {
        using var physical = PhysicalPixels.Enter();
        if (!actionsAllowed) return EndGrab("Window placed — hand control paused.");
        if (frame.Sequence <= grab.LastSequence || frame.TimestampMilliseconds <= grab.LastTimestamp ||
            frame.TimestampMilliseconds - grab.LastTimestamp > GestureRuntime.MaximumFrameGapMilliseconds)
            return EndGrab("Window placed — camera tracking paused.");
        if (frame.TimestampMilliseconds - grab.StartedAt > MaximumGrabMilliseconds) return EndGrab("Window placed. Grab it again to keep moving it.");
        if (!Validate(grab.Target, out var problem, dialogs: HeldCorner(grab.Completion) != WindowCorner.None)) return EndGrab(problem);
        if (!FocusMatches(grab.Target)) return EndGrab("Window placed — the active app changed.");
        grab.LastSequence = frame.Sequence;
        grab.LastTimestamp = frame.TimestampMilliseconds;
        var hold = grab.Tracker.Update(frame);
        if (hold == GrabHold.Released) return EndGrab($"Window placed — {grab.Tracker.ReleaseReason}.");
        if (grab.Restoring)
        {
            if (IsIconic(grab.Target.Handle) || IsZoomed(grab.Target.Handle) || !RestoreSettled(grab))
                return frame.TimestampMilliseconds - grab.StartedAt > 1000 ? EndGrab("Windows did not restore the window for moving.") : LastResult;
            // Peel the restored window off at the corner where the maximized one had it.
            if (!Settle(grab, grab.RestoreArea.Location)) return EndGrab("The window position is unavailable.");
            grab.Restoring = false;
            grab.Tracker.Rebase();
            Place(grab);
        }
        if (!guard.AllowsInput) return EndGrab("Window placed — hand control changed or tracking paused.");
        if (hold == GrabHold.Held)
        {
            var (x, y) = Follow(grab, frame);
            grab.TargetLeft = x;
            grab.TargetTop = y;
        }
        else
        {
            grab.FollowedAt = -1;
            grab.Pushing = CameraEdge.None;
        }
        _indicator?.SetHold(hold);
        _indicator?.SetCamera(CameraView.Of(grab.Map, grab.Tracker.Position, grab.Pushing,
            hold == GrabHold.Lost ? grab.Tracker.LostEdge : CameraEdge.None));
        AdvanceGrab(QpcClock.Now100ns());
        if (_grab is null) return LastResult;
        string letGo = Capitalized(LetGo(grab.Tracker.LockSign));
        return LastResult = new(true, hold switch
        {
            GrabHold.Held when grab.Pushing != CameraEdge.None =>
                $"Holding the window. Your hand is at the edge of the camera, so the window keeps moving {Direction(grab.Pushing)}. {letGo} to let it go.",
            GrabHold.Held => $"Holding the window. {letGo} to let it go.",
            GrabHold.Slipping => "Letting go of the window…",
            _ when grab.Tracker.LostEdge != CameraEdge.None =>
                $"Your hand left the camera {EdgeWords(grab.Tracker.LostEdge)}. Bring it back to keep moving the window.",
            _ => "The window waits. Show your hand again to keep moving it."
        }, grab.Target, true);
    }

    /// <summary>
    /// The hand's place in the camera view gives the corner's place on the screen (<see cref="CameraReach"/>).
    /// The map starts again, at the window's current place, whenever the tracker starts from a new point and
    /// after every glide, so the window never jumps.
    /// </summary>
    private static (double X, double Y) Follow(Grab grab, GestureFrame frame)
    {
        var tracker = grab.Tracker;
        double seconds = grab.FollowedAt < 0 ? 0 : (frame.TimestampMilliseconds - grab.FollowedAt) / 1000d;
        grab.FollowedAt = frame.TimestampMilliseconds;
        if (grab.Map is null || grab.MapAnchors != tracker.Anchors) Remap(grab, (grab.TargetLeft, grab.TargetTop));
        var (x, y, pushing) = grab.Map!.Follow(tracker.Position, seconds);
        var placed = grab.Drag is not null ? ReachPointer(x, y) : Reach(x, y, grab.Width, grab.Height, across: grab.Scaled is not null);
        // The glide carries the window past the map's range: the map starts again where the window now is, and
        // the glide carries on. A window already against the last screen edge that way cannot glide further.
        if (pushing != CameraEdge.None) Remap(grab, placed, grab.Map);
        grab.Pushing = Unblocked(pushing, (x, y), placed);
        return placed;
    }

    // A map from the hand's current place to this corner, over the working area that holds the corner. The map
    // it replaces is passed while the window glides, so the glide carries on from where it started.
    private static void Remap(Grab grab, (double X, double Y) corner, CameraReach? glide = null)
    {
        // The pointer of Windows' drag reaches the screen's very edges, where Windows snaps; a corner stays on the working area.
        var screen = Screen.FromPoint(new Point((int)Math.Round(corner.X), (int)Math.Round(corner.Y)));
        var work = grab.Drag is not null ? screen.Bounds : screen.WorkingArea;
        grab.Map = CameraReach.Begin(grab.Tracker.Position, grab.Tracker.Limits, corner, (grab.Width, grab.Height),
            (work.Left, work.Top, work.Width, work.Height), glide);
        grab.MapAnchors = grab.Tracker.Anchors;
    }

    /// <summary>
    /// The glide's edges, less those the screens stopped: the placed corner fell short of the wanted one that way
    /// by more than <paramref name="tolerance"/> (half a pixel, against rounding).
    /// </summary>
    internal static CameraEdge Unblocked(CameraEdge pushing, (double X, double Y) wanted, (double X, double Y) placed, double tolerance = .5)
    {
        if (placed.X > wanted.X + tolerance) pushing &= ~CameraEdge.Left;
        if (placed.X < wanted.X - tolerance) pushing &= ~CameraEdge.Right;
        if (placed.Y > wanted.Y + tolerance) pushing &= ~CameraEdge.Top;
        if (placed.Y < wanted.Y - tolerance) pushing &= ~CameraEdge.Bottom;
        return pushing;
    }

    // "on the left", "at the top", "at the top left"…, as the user sees the mirrored preview.
    private static string EdgeWords(CameraEdge edge)
    {
        string vertical = edge.HasFlag(CameraEdge.Top) ? "top" : edge.HasFlag(CameraEdge.Bottom) ? "bottom" : "";
        string side = edge.HasFlag(CameraEdge.Left) ? "left" : edge.HasFlag(CameraEdge.Right) ? "right" : "";
        return vertical.Length == 0 ? $"on the {side}" : side.Length == 0 ? $"at the {vertical}" : $"at the {vertical} {side}";
    }

    // "left", "up", "up and left"…
    private static string Direction(CameraEdge edge)
    {
        string vertical = edge.HasFlag(CameraEdge.Top) ? "up" : edge.HasFlag(CameraEdge.Bottom) ? "down" : "";
        string side = edge.HasFlag(CameraEdge.Left) ? "left" : edge.HasFlag(CameraEdge.Right) ? "right" : "";
        return vertical.Length == 0 ? side : side.Length == 0 ? vertical : $"{vertical} and {side}";
    }

    /// <summary>
    /// One display-rate step: the shown position approaches the hand's latest position (an exponential
    /// follow, so 30 camera frames a second still move the window smoothly), and the lock shape follows.
    /// </summary>
    internal void AdvanceGrab(long now100ns)
    {
        if (_grab is not Grab grab || grab.Restoring) return;
        using var physical = PhysicalPixels.Enter();
        double dt = grab.LastAdvance100ns < 0 ? 1 / 60d : Math.Clamp((now100ns - grab.LastAdvance100ns) / 1e7, 0, .1);
        grab.LastAdvance100ns = now100ns;
        double follow = 1 - Math.Exp(-dt / FollowSeconds);
        grab.ShownLeft += (grab.TargetLeft - grab.ShownLeft) * follow;
        grab.ShownTop += (grab.TargetTop - grab.ShownTop) * follow;
        if (Math.Abs(grab.TargetLeft - grab.ShownLeft) < .5) grab.ShownLeft = grab.TargetLeft;
        if (Math.Abs(grab.TargetTop - grab.ShownTop) < .5) grab.ShownTop = grab.TargetTop;
        Place(grab);
    }

    private void Place(Grab grab)
    {
        int x = (int)Math.Round(grab.ShownLeft), y = (int)Math.Round(grab.ShownTop);
        if (grab.Drag is { } drag)
        {
            Drag(grab, drag, x, y);
            return;
        }
        bool again = grab.ScaledPlace is { } last && grab.Scaled!.Misdrawn(grab.Target.Handle, last);
        if (x == grab.PlacedLeft && y == grab.PlacedTop && !again) return;
        if (!MoveTo(grab, x, y))
        {
            EndGrab("Windows did not accept the new window position.");
            return;
        }
        _indicator?.Place(grab.LockPoint);
    }

    // Puts the window's visible corner there. Asynchronous, size and z-order kept, never activated: a busy app cannot stall HandGI.
    private static bool MoveTo(Grab grab, int x, int y)
    {
        var corner = new Point(x, y);
        if (grab.Scaled is { } scaled && scaled.Find(corner, grab.ScaledDisplay) is { } place)
        {
            if (!scaled.Move(grab.Target.Handle, place, AsyncMove)) return false;
            if (place.Display != grab.ScaledDisplay)
            {
                var size = scaled.VisibleSize(place.Display);
                (grab.Width, grab.Height, grab.ScaledDisplay) = (size.Width, size.Height, place.Display);
            }
            grab.ScaledPlace = place;
            corner = place.Corner;
        }
        else if (!SetWindowPos(grab.Target.Handle, 0, x - grab.FrameLeft, y - grab.FrameTop, 0, 0, AsyncMove)) return false;
        grab.PlacedLeft = x;
        grab.PlacedTop = y;
        grab.Corner = corner;
        return true;
    }

    private WindowActionResult EndGrab(string message)
    {
        using var physical = PhysicalPixels.Enter();
        var grab = _grab;
        _grab = null;
        if (grab?.Drag is { } drag)
        {
            // Windows drops or snaps the window where the hand last held it: the frames spent letting go never move it.
            Point? at = grab.TakenOver ? null : new Point((int)Math.Round(grab.TargetLeft), (int)Math.Round(grab.TargetTop));
            drag.Release(at, restorePointer: !grab.TakenOver);
            _indicator?.Release(grab.LockPoint);
        }
        else if (grab is not null && !grab.Restoring)
        {
            // The window stays where it was last held: the frames spent letting go never move it.
            int x = (int)Math.Round(grab.TargetLeft), y = (int)Math.Round(grab.TargetTop);
            if (x != grab.PlacedLeft || y != grab.PlacedTop) MoveTo(grab, x, y);
            _indicator?.Release(grab.LockPoint);
        }
        else _indicator?.Release(null);
        if (grab is not null) GrabEnded?.Invoke(message);
        return LastResult = new(true, message, grab?.Target);
    }

    /// <summary>
    /// Windows restores a maximized window asynchronously, and for a moment its visible frame and its window
    /// rectangle can disagree. The restored window is peeled off only once two consecutive camera frames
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

    private static bool Settle(Grab grab, Point? peelAt)
    {
        if (!TryVisibleFrame(grab.Target.Handle, out var visible, out int frameLeft, out int frameTop)) return false;
        grab.FrameLeft = frameLeft;
        grab.FrameTop = frameTop;
        grab.Width = visible.Width;
        grab.Height = visible.Height;
        var corner = peelAt ?? visible.Location;
        grab.StartLeft = grab.TargetLeft = grab.ShownLeft = corner.X;
        grab.StartTop = grab.TargetTop = grab.ShownTop = corner.Y;
        grab.Corner = corner;
        grab.Scaled = ScaledWindow.Read(grab.Target.Handle, out grab.ScaledDisplay);
        grab.ScaledPlace = null;
        // The camera-to-screen map starts on the next held frame, at this corner.
        grab.Map = null;
        grab.FollowedAt = -1;
        grab.Pushing = CameraEdge.None;
        grab.LastAdvance100ns = -1;
        return true;
    }

    // With Windows' drag the hand moves the pointer, held on the title bar: the camera map follows that single point.
    private static void SettleDrag(Grab grab, WindowsDrag drag)
    {
        grab.Width = grab.Height = 1;
        grab.StartLeft = grab.TargetLeft = grab.ShownLeft = drag.Grip.X;
        grab.StartTop = grab.TargetTop = grab.ShownTop = drag.Grip.Y;
        bool read = TryVisibleFrame(grab.Target.Handle, out var visible, out _, out _);
        grab.Corner = read ? visible.Location : drag.Grip;
        grab.DraggedSize = read ? visible.Size : default;
        grab.Scaled = null;
        grab.ScaledPlace = null;
        grab.Map = null;
        grab.FollowedAt = -1;
        grab.Pushing = CameraEdge.None;
        grab.LastAdvance100ns = -1;
    }

    /// <summary>
    /// One step of Windows' drag: the pointer goes where the hand holds it and the lock shape follows the window
    /// Windows moves. The mouse moving the pointer ends the grab there; so does Windows ending its drag (Esc, or
    /// a real click). A window for which Windows never starts a drag is moved by HandGI itself from then on.
    /// </summary>
    private void Drag(Grab grab, WindowsDrag drag, int x, int y)
    {
        if (drag.TakenOver())
        {
            grab.TakenOver = true;
            EndGrab("Window placed — the mouse moved.");
            return;
        }
        switch (drag.Check())
        {
            case WindowsDrag.Progress.Ended:
                EndGrab("Window placed — Windows ended the drag.");
                return;
            case WindowsDrag.Progress.NotStarted:
                MoveItself(grab, drag);
                return;
        }
        if ((x != grab.PlacedLeft || y != grab.PlacedTop) && !drag.MoveTo(new Point(x, y)))
        {
            EndGrab("Windows did not accept the pointer position.");
            return;
        }
        grab.PlacedLeft = x;
        grab.PlacedTop = y;
        if (TryVisibleFrame(grab.Target.Handle, out var visible, out _, out _) && (visible.Location != grab.Corner || visible.Size != grab.DraggedSize))
        {
            grab.Corner = visible.Location;
            grab.DraggedSize = visible.Size;
            _indicator?.Place(grab.LockPoint);
        }
    }

    // Windows did not start a drag for this window: the button comes up and HandGI moves the window from where it is.
    private void MoveItself(Grab grab, WindowsDrag drag)
    {
        grab.Drag = null;
        drag.Release(null, restorePointer: true);
        GrabSnapProblem = "Windows did not start a drag for this window";
        if (IsIconic(grab.Target.Handle) || IsZoomed(grab.Target.Handle) || !Settle(grab, null))
        {
            // Neither Windows nor HandGI can move it now: marked as not yet held, EndGrab leaves it where it is.
            grab.Restoring = true;
            EndGrab("Window left in place — Windows did not start moving it. Grab it again to move it.");
            return;
        }
        grab.PlacedLeft = grab.PlacedTop = int.MinValue;
        Place(grab);
    }

    // Keeps the pointer of Windows' drag on a screen, up to its very edges and corners, where Windows snaps.
    internal static (double X, double Y) ReachPointer(double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y)) return (0, 0);
        using var physical = PhysicalPixels.Enter();
        var point = new Point((int)Math.Round(Math.Clamp(x, -1_000_000, 1_000_000)), (int)Math.Round(Math.Clamp(y, -1_000_000, 1_000_000)));
        var bounds = Screen.FromPoint(point).Bounds;
        return (Math.Clamp(x, bounds.Left, bounds.Right - 1), Math.Clamp(y, bounds.Top, bounds.Bottom - 1));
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

    // Keeps the held corner on a screen, with enough of the window inside a working area to grab it again. With
    // across, what lies past the screen's right or bottom edge counts too when it is on the next screen: the window
    // passes that edge smoothly instead of jumping over it.
    internal static (double X, double Y) Reach(double x, double y, int width, int height, bool across = false)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y)) return (0, 0);
        using var physical = PhysicalPixels.Enter();
        var corner = new Point((int)Math.Round(Math.Clamp(x, -1_000_000, 1_000_000)), (int)Math.Round(Math.Clamp(y, -1_000_000, 1_000_000)));
        var work = Screen.FromPoint(corner).WorkingArea;
        double scale = MonitorDpi(corner) / 96d;
        int keepWidth = Math.Min(width, (int)Math.Round(160 * scale)), keepHeight = Math.Min(height, (int)Math.Round(48 * scale));
        int right = across && OnScreen(work.Right, y + keepHeight / 2d) ? work.Right - 1 : Math.Max(work.Left, work.Right - keepWidth);
        int bottom = across && OnScreen(x + keepWidth / 2d, work.Bottom) ? work.Bottom - 1 : Math.Max(work.Top, work.Bottom - keepHeight);
        return (Math.Clamp(x, work.Left, right), Math.Clamp(y, work.Top, bottom));

        static bool OnScreen(double left, double top)
        {
            var point = new Point((int)Math.Round(left), (int)Math.Round(top));
            return Screen.FromPoint(point).WorkingArea.Contains(point);
        }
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
            var corner = grab.Restoring ? Edges.At(grab.RestoreArea, grab.Held) : grab.LockPoint;
            _indicator.Begin(corner, CornerRadius(grab.Target.Handle), grab.Held);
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
