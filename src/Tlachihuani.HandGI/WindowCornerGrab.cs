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
    private CornerGrab? _corners;
    private GrabIndicator? _secondIndicator;

    /// <summary>A window is held by two opposite corners, one in each hand.</summary>
    internal bool IsHoldingCorners => _corners is not null;
    /// <summary>The lock shape on the right hand's corner; the left hand's is <see cref="Indicator"/>.</summary>
    internal GrabIndicator? SecondIndicator => _secondIndicator;
    /// <summary>Where both hands want the held window's visible frame, in physical pixels.</summary>
    internal Edges? CornersWanted => _corners is { Restoring: false } grab ? grab.Wanted : null;

    private sealed class CornerGrab(WindowTarget target, CornerGrip grip, GestureFrame frame, bool restoring,
        System.Drawing.Rectangle area, GestureMotionSettings left, GestureMotionSettings right)
    {
        internal WindowTarget Target { get; } = target;
        internal CornerGrip Grip { get; } = grip;
        internal GestureMotionSettings Left { get; } = left;
        internal GestureMotionSettings Right { get; } = right;
        // One shared native window must honor both signs' time limits.
        internal double MaximumGrabMilliseconds { get; } = 1000 * Math.Min(left.MaximumGrabSeconds, right.MaximumGrabSeconds);
        internal double ResizeWaitMilliseconds { get; } = Math.Min(left.ResizeWaitMilliseconds, right.ResizeWaitMilliseconds);
        internal long StartedAt { get; } = frame.TimestampMilliseconds;
        internal long LastSequence = frame.Sequence, LastTimestamp = frame.TimestampMilliseconds;
        internal bool Restoring = restoring;
        internal GestureDispatchGuard Guard;
        /// <summary>Full physical bounds of the monitor owning the window when both hands locked.</summary>
        internal System.Drawing.Rectangle Area { get; } = area;
        /// <summary>Invisible borders: how far the window's rectangle reaches past its visible frame on each side.</summary>
        internal Padding Borders;
        internal bool Resizable;
        internal (double Width, double Height) Smallest;
        internal Edges Wanted, Shown;
        /// <summary>The visible frame last asked of Windows, and the window's whole size before it was asked to change.</summary>
        internal System.Drawing.Rectangle Placed;
        internal System.Drawing.Size SizeBefore;
        internal long SizeSentAt = -1;
        internal long LastAdvance100ns = -1;
        internal (System.Drawing.Size Size, Padding Borders)? RestoreProbe;
    }

    private WindowActionResult BeginCorners(WindowTarget target, GestureCompletion completion, GestureFrame frame, GestureDispatchGuard guard)
    {
        using var physical = PhysicalPixels.Enter();
        var grip = new CornerGrip(completion, frame);
        if (!grip.Anchored) return new(false, "Lock needs both hands in view. Repeat the gesture.", target);
        var area = PhysicalBounds(target.Handle);
        grip.DisplayDpi = MonitorDpi(area.Location);
        bool restoring = IsZoomed(target.Handle) || IsIconic(target.Handle);
        if (restoring && !ShowWindowAsync(target.Handle, 9))
            return new(false, "Windows could not restore this window for resizing.", target);
        var grab = new CornerGrab(target, grip, frame, restoring, area, completion.LeftMotion, completion.RightMotion) { Guard = guard };
        if (!restoring && !PlaceLock(grab, out var problem)) return new(false, problem, target);
        _corners = grab;
        ShowCornerIndicators(grab);
        string held = $"Window held by its {GestureHandCondition.CornerName(grip.LeftCorner)} and {GestureHandCondition.CornerName(grip.RightCorner)} corners.";
        return new(true, restoring || grab.Resizable
            ? held + " Move both hands to move it, spread or close them to resize it; open a hand to let it go."
            : held + " Its size is fixed. Move both hands to move it; open a hand to let it go.", target, true);
    }

    private WindowActionResult UpdateCorners(CornerGrab grab, GestureFrame frame, bool actionsAllowed, GestureDispatchGuard guard, bool draw = true)
    {
        using var physical = PhysicalPixels.Enter();
        if (!actionsAllowed) return EndCorners("Window placed — hand control paused.");
        if (frame.Sequence <= grab.LastSequence || frame.TimestampMilliseconds <= grab.LastTimestamp ||
            frame.TimestampMilliseconds - grab.LastTimestamp > GestureRuntime.MaximumFrameGapMilliseconds)
            return EndCorners("Window placed — camera tracking paused.");
        if (frame.TimestampMilliseconds - grab.StartedAt >= grab.MaximumGrabMilliseconds) return EndCorners("Window placed. Hold it again to keep moving it.");
        if (!Validate(grab.Target, out var problem, dialogs: true)) return EndCorners(problem);
        if (!FocusMatches(grab.Target)) return EndCorners("Window placed — the active app changed.");
        if (!guard.AllowsInput) return EndCorners("Window placed — hand control changed or tracking paused.");
        grab.Guard = guard;
        grab.LastSequence = frame.Sequence;
        grab.LastTimestamp = frame.TimestampMilliseconds;
        var hold = grab.Grip.Update(frame);
        if (hold == GrabHold.Released) return EndCorners($"Window placed — {grab.Grip.ReleaseReason}.");
        if (grab.Restoring && frame.TimestampMilliseconds - grab.StartedAt > 1000)
            return EndCorners("Windows did not restore the window for resizing.");
        if (hold == GrabHold.Held && !grab.Restoring)
            grab.Wanted = grab.Grip.Follow(grab.Wanted, Edges.Of(grab.Area), grab.Smallest, grab.Resizable);
        if (!draw) return LastResult;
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
        if (_corners is not CornerGrab grab) return;
        using var physical = PhysicalPixels.Enter();
        if (!FocusMatches(grab.Target))
        {
            EndCorners("Window placed — the active app changed.");
            return;
        }
        if (!grab.Guard.AllowsInput)
        {
            EndCorners("Window placed — hand control changed or tracking paused.");
            return;
        }
        if (grab.Grip.State != GrabHold.Held) return;
        if (grab.Restoring)
        {
            // The display timer can finish the initial placement without a second camera observation.
            if (IsIconic(grab.Target.Handle) || IsZoomed(grab.Target.Handle) || !CornersSettled(grab)) return;
            if (!PlaceLock(grab, out var problem)) { EndCorners(problem); return; }
            grab.Restoring = false;
            PlaceIndicators(grab, grab.Placed);
            grab.Wanted = grab.Grip.Follow(grab.Wanted, Edges.Of(grab.Area), grab.Smallest, grab.Resizable);
            return;
        }
        double dt = Math.Clamp((now100ns - grab.LastAdvance100ns) / 1e7, 0, .1);
        grab.LastAdvance100ns = now100ns;
        var left = grab.Grip.LeftActivity;
        var right = grab.Grip.RightActivity;
        grab.Shown = ApproachCorners(grab.Shown, grab.Wanted, Edges.Of(grab.Area), grab.Smallest, grab.Resizable,
            grab.Grip.LeftCorner == WindowCorner.UpperLeft,
            (DisplayWeight(dt, left.X, grab.Left), DisplayWeight(dt, left.Y, grab.Left)),
            (DisplayWeight(dt, right.X, grab.Right), DisplayWeight(dt, right.Y, grab.Right)));
        if (!PlaceCorners(grab, grab.Shown, now100ns / 10_000))
        {
            EndCorners("Windows did not accept the new window position.");
            return;
        }
        // The lock shapes hug the window as it is drawn now, which a slow app can leave a moment behind the hands.
        if (TryVisibleFrame(grab.Target.Handle, out var visible, out _, out _)) PlaceIndicators(grab, visible);
    }

    // Each hand controls its own horizontal and vertical edge. When one sign moves
    // faster, never let it cross the slower corner or shrink below the allowed size.
    internal static Edges ApproachCorners(Edges shown, Edges wanted, Edges area, (double Width, double Height) minimum,
        bool resizable, bool leftUpper, (double X, double Y) left, (double X, double Y) right)
    {
        var x = Axis(shown.Left, shown.Right, wanted.Left, wanted.Right, minimum.Width, left.X, right.X);
        var y = Axis(shown.Top, shown.Bottom, wanted.Top, wanted.Bottom, minimum.Height,
            leftUpper ? left.Y : right.Y, leftUpper ? right.Y : left.Y);
        return new Edges(x.Low, y.Low, x.High, y.High).Inside(area);

        (double Low, double High) Axis(double low, double high, double targetLow, double targetHigh,
            double smallest, double lowWeight, double highWeight)
        {
            if (!resizable)
            {
                double moved = Approach(low, targetLow, (lowWeight + highWeight) / 2);
                return (moved, moved + (high - low));
            }
            double a = Approach(low, targetLow, lowWeight), b = Approach(high, targetHigh, highWeight);
            if (b - a >= smallest) return (a, b);
            // Keep the faster corner under its hand and carry the opposite edge.
            return lowWeight >= highWeight ? (a, a + smallest) : (b - smallest, b);
        }

        static double Approach(double shown, double wanted, double follow)
        {
            double next = shown + (wanted - shown) * follow;
            return Math.Abs(wanted - next) < .5 ? wanted : next;
        }
    }

    // Asks Windows for this visible frame; false when it refuses. While the app still owes the last size, nothing new is sent.
    private static bool PlaceCorners(CornerGrab grab, Edges edges, long now)
    {
        var next = WholePixels(edges);
        if (!grab.Resizable) next.Size = grab.Placed.Size;
        if (next == grab.Placed) return true;
        if (grab.SizeSentAt >= 0 && !TookSize(grab, now)) return true;
        bool resized = next.Size != grab.Placed.Size;
        if (resized && GetWindowRect(grab.Target.Handle, out var before))
        {
            grab.SizeBefore = new(before.Right - before.Left, before.Bottom - before.Top);
            grab.SizeSentAt = now;
        }
        var outer = new System.Drawing.Rectangle(next.X - grab.Borders.Left, next.Y - grab.Borders.Top,
            next.Width + grab.Borders.Horizontal, next.Height + grab.Borders.Vertical);
        if (!ScaledWindow.PlaceOnScreen(grab.Target.Handle, outer, (int)grab.Grip.DisplayDpi,
            resized ? AsyncMove & ~0x0001u : AsyncMove)) return false;
        grab.Placed = next;
        return true;
    }

    // This check only provides backpressure. SetWindowPos runs on the target thread.
    // A delayed or intermediate rectangle is not evidence of the app's minimum size.
    // Learning the old size here could freeze a slow window at full screen for the whole hold.
    private static bool TookSize(CornerGrab grab, long now)
    {
        if (!GetWindowRect(grab.Target.Handle, out var current)) return true;
        int width = current.Right - current.Left - grab.Borders.Horizontal, height = current.Bottom - current.Top - grab.Borders.Vertical;
        bool taken = width == grab.Placed.Width && height == grab.Placed.Height;
        bool changed = current.Right - current.Left != grab.SizeBefore.Width || current.Bottom - current.Top != grab.SizeBefore.Height;
        if (!taken && !changed && now - grab.SizeSentAt < grab.ResizeWaitMilliseconds) return false;
        grab.SizeSentAt = -1;
        return true;
    }

    // Round both edges in the same direction on a half-pixel. Rounding ties to even
    // alternates widths for an odd native minimum moving across successive pixels.
    internal static System.Drawing.Rectangle WholePixels(Edges edges)
    {
        static int Pixel(double value) => (int)Math.Floor(value + .5);
        return System.Drawing.Rectangle.FromLTRB(Pixel(edges.Left), Pixel(edges.Top), Pixel(edges.Right), Pixel(edges.Bottom));
    }

    private WindowActionResult EndCorners(string message)
    {
        using var physical = PhysicalPixels.Enter();
        var grab = _corners;
        _corners = null;
        if (grab is not null && !grab.Restoring)
        {
            // Releasing, losing focus or pausing must not send another move to the old target.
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

    // Place immediately, without filtering from the window's old position. Restoration is asynchronous,
    // so this may run after newer observations have arrived, using both points from the original lock.
    private bool PlaceLock(CornerGrab grab, out string problem)
    {
        nint handle = grab.Target.Handle;
        problem = "Windows could not read this window's position.";
        if (!TryBorders(handle, out var visible, out var borders)) return false;
        grab.Borders = borders;
        grab.Resizable = (GetWindowLongPtrW(handle, Style).ToInt64() & ThickFrame) != 0;
        // A restored window can straddle two monitors. Use the DPI of the chosen screen,
        // even when the restored top-left is across the seam.
        if (grab.Resizable)
        {
            var native = SmallestSize(handle, borders, (int)grab.Grip.DisplayDpi);
            grab.Smallest = ResizeMinimum(grab.Left, grab.Right, grab.Area.Size, native);
        }
        grab.Placed = visible;
        grab.LastAdvance100ns = QpcClock.Now100ns();
        grab.Wanted = grab.Shown = grab.Grip.Follow(Edges.Of(visible), Edges.Of(grab.Area), grab.Smallest, grab.Resizable, atLock: true);
        if (!Validate(grab.Target, out problem, dialogs: true)) return false;
        if (!grab.Guard.AllowsInput || !FocusMatches(grab.Target))
        {
            problem = "Hand control or the active window changed. Repeat the gesture.";
            return false;
        }
        if (PlaceCorners(grab, grab.Wanted, QpcClock.Now100ns() / 10_000)) return true;
        problem = "Windows did not accept the new window position.";
        return false;
    }

    private static bool TryBorders(nint handle, out System.Drawing.Rectangle visible, out Padding borders)
    {
        borders = Padding.Empty;
        if (!TryVisibleFrame(handle, out visible, out int left, out int top) || !GetWindowRect(handle, out var window)) return false;
        borders = new(left, top, window.Right - visible.Right, window.Bottom - visible.Bottom);
        return true;
    }

    // As for the claw: two consecutive display ticks must read the same size and borders before the window is taken over.
    private static bool CornersSettled(CornerGrab grab)
    {
        if (!TryBorders(grab.Target.Handle, out var visible, out var borders)) return false;
        var probe = (visible.Size, borders);
        bool settled = grab.RestoreProbe == probe;
        grab.RestoreProbe = probe;
        return settled;
    }

    // Both signs' minimums are visible physical pixels. Limit the request to the
    // captured monitor, but never ask the application to go below its own limits.
    internal static (double Width, double Height) ResizeMinimum(GestureMotionSettings left, GestureMotionSettings right,
        System.Drawing.Size screen, (double Width, double Height) native) =>
        (Math.Max(native.Width, Math.Min(screen.Width, Math.Ceiling(Math.Max(left.MinimumWidth, right.MinimumWidth)))),
         Math.Max(native.Height, Math.Min(screen.Height, Math.Ceiling(Math.Max(left.MinimumHeight, right.MinimumHeight)))));

    /// <summary>Use the app's track limits, in its own DPI units, then subtract the invisible frame in physical pixels.</summary>
    private static (double Width, double Height) SmallestSize(nint handle, Padding borders, int monitorDpi)
    {
        uint dpi = GetDpiForWindow(handle);
        if (dpi == 0) dpi = (uint)monitorDpi;
        var info = new MinMaxInfo
        {
            MinTrack = new(GetSystemMetricsForDpi(34, dpi), GetSystemMetricsForDpi(35, dpi)),
            MaxTrack = new(GetSystemMetricsForDpi(59, dpi), GetSystemMetricsForDpi(60, dpi))
        };
        info.MaxSize = info.MaxTrack;
        var asked = info;
        if (SendMessageTimeoutW(handle, GetMinMaxInfo, 0, ref asked, 0x0002, 60, out _) == 0) asked = info;
        double scale = (double)monitorDpi / dpi;
        return (Math.Max(1, Math.Ceiling(asked.MinTrack.X * scale) - borders.Horizontal),
            Math.Max(1, Math.Ceiling(asked.MinTrack.Y * scale) - borders.Vertical));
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
            _indicator.SetCamera(grab.Grip.Camera(false));
            _secondIndicator.SetCamera(grab.Grip.Camera(true));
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
    private struct MinMaxInfo { internal Point Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }

    [DllImport("user32.dll")] private static extern nint SendMessageTimeoutW(nint window, uint message, nint wParam, ref MinMaxInfo info, uint flags, uint timeout, out nuint result);
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
}
