// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame placement while a window is held; the coordinator logs each grab's start and end)
namespace HandGI.App;

/// <summary>Edges of the camera view, as the user sees them in the mirrored preview.</summary>
[Flags]
internal enum CameraEdge { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

/// <summary>
/// Where the palm centre would be, in camera widths and heights (mirrored like the preview), when the camera
/// stops seeing what the held sign needs: the hand moves freely between these.
/// </summary>
internal readonly record struct CameraLimits(double Left, double Top, double Right, double Bottom);

/// <summary>
/// The camera's edges are the screen's edges.
/// <para>When a window is grabbed, each axis gets a map from the locked hand's place in the camera view to
/// the window's place on the screen, anchored at both, so the window does not jump when the claw closes.
/// From there the hand's room to each side is matched to the window's room to that side: when the hand
/// reaches the last place where the camera still sees its grip (less a narrow band), the window reaches
/// the matching edge of the screen. A hand that closes the claw near the top-left of the camera while the
/// window sits low on the right therefore still has room to bring the window to the top-left: it moves
/// faster that way and slower the other way. This is the absolute mapping of Kinect's physical interaction
/// zone and Leap Motion's interaction box, re-anchored at the grab so nothing jumps.</para>
/// <para>Gains stay between <see cref="MinimumGain"/> and <see cref="MaximumGain"/> times the plain mapping
/// (one camera width per screen width), so a still hand keeps the window still and a small movement never
/// throws it.</para>
/// <para>In the band just inside the camera's edge the window keeps gliding toward that edge, faster the
/// deeper the hand goes, like dragging to the edge of a list: rate control at the input's limit (RubberEdge,
/// Casiez, Vogel, Pan and Chaillou, UIST 2007). The glide reaches what the map cannot: past the screen's
/// edge, another monitor, or an edge the gain limit kept out of reach. The hand never has to leave the
/// camera to keep moving the window. A hand that closed the claw inside a band must first go deeper than
/// where it began, so closing the claw near an edge never sets the window gliding by itself.</para>
/// </summary>
internal sealed class CameraReach
{
    /// <summary>The map's gain never goes below half, nor above three times, the plain one.</summary>
    internal const double MinimumGain = .5, MaximumGain = 3;
    /// <summary>Kept clear of the last place the camera sees the grip (camera widths or heights): filtering lags behind the hand.</summary>
    internal const double Safety = .02;
    /// <summary>The push band inside each camera edge, at most a fifth of the hand's room on that axis.</summary>
    internal const double Band = .07;
    /// <summary>With less room than this for the hand on an axis, that axis keeps the plain mapping and does not glide.</summary>
    internal const double MinimumRoom = .2;
    /// <summary>Gliding speed at the far edge of the band, in screen sizes per second; it grows with the square of the depth.</summary>
    internal const double PushSpeed = .8;

    /// <summary>One axis: from the hand's place (camera units) to the window corner's place (pixels).</summary>
    internal readonly struct Axis
    {
        /// <summary>The hand and the corner when the map began.</summary>
        internal readonly double Hand, Corner;
        /// <summary>Pixels per camera width or height in the plain mapping: the screen's own size.</summary>
        internal readonly double Scale;
        /// <summary>Hand places that bring the window flush with the screen's edges; past them lies the push band.</summary>
        internal readonly double RangeLow, RangeHigh;
        /// <summary>The far edges of the push bands: where the camera stops seeing the grip, less the safety margin.</summary>
        internal readonly double LimitLow, LimitHigh;
        /// <summary>The corner places that put the window flush against the screen's edges.</summary>
        internal readonly double CornerLow, CornerHigh;
        /// <summary>Pixels per camera unit toward each side.</summary>
        internal readonly double SlopeLow, SlopeHigh;
        /// <summary>False when the hand's room is unknown or too small: the plain mapping applies and nothing glides.</summary>
        internal readonly bool Matched;

        internal Axis(double hand, double? limitLow, double? limitHigh, double corner, double cornerLow, double cornerHigh, double scale)
        {
            Hand = hand;
            Corner = corner;
            Scale = scale;
            CornerLow = cornerLow;
            CornerHigh = Math.Max(cornerLow, cornerHigh);
            double low = (limitLow ?? double.NaN) + Safety, high = (limitHigh ?? double.NaN) - Safety;
            Matched = double.IsFinite(low) && double.IsFinite(high) && high - low >= MinimumRoom && scale > 0 &&
                double.IsFinite(hand) && double.IsFinite(corner);
            if (!Matched)
            {
                RangeLow = LimitLow = double.NegativeInfinity;
                RangeHigh = LimitHigh = double.PositiveInfinity;
                SlopeLow = SlopeHigh = scale;
                return;
            }
            double band = Math.Min(Band, (high - low) * .2);
            LimitLow = low;
            LimitHigh = high;
            RangeLow = low + band;
            RangeHigh = high - band;
            double at = Math.Clamp(hand, RangeLow, RangeHigh);
            SlopeLow = Slope(corner - CornerLow, at - RangeLow, scale);
            SlopeHigh = Slope(CornerHigh - corner, RangeHigh - at, scale);
        }

        // The window's room over the hand's room, kept within the gain limits.
        private static double Slope(double windowRoom, double handRoom, double scale) => handRoom <= 1e-6
            ? MaximumGain * scale
            : Math.Clamp(Math.Max(0, windowRoom) / handRoom, MinimumGain * scale, MaximumGain * scale);

        /// <summary>The corner's place for this hand place, before any glide.</summary>
        internal double Map(double hand)
        {
            if (!Matched) return Corner + (hand - Hand) * Scale;
            double at = Math.Clamp(Hand, RangeLow, RangeHigh), to = Math.Clamp(hand, RangeLow, RangeHigh);
            double place = Corner + (to - at) * (to < at ? SlopeLow : SlopeHigh);
            // The map stops at the screen's edges: only the glide carries the window past them, and a window
            // that already lies past an edge is never pulled back by the map.
            return Math.Clamp(place, Math.Min(CornerLow, Corner), Math.Max(CornerHigh, Corner));
        }

        /// <summary>The glide (pixels per second, signed) for a hand past where the glide starts on either side; zero elsewhere.</summary>
        internal double Push(double hand, double fromLow, double fromHigh)
        {
            if (!Matched || !double.IsFinite(hand)) return 0;
            if (hand < fromLow) return -PushSpeed * Scale * Square((fromLow - hand) / Math.Max(fromLow - LimitLow, 1e-3));
            if (hand > fromHigh) return PushSpeed * Scale * Square((hand - fromHigh) / Math.Max(LimitHigh - fromHigh, 1e-3));
            return 0;
        }

        private static double Square(double depth)
        {
            depth = Math.Clamp(depth, 0, 1);
            return depth * depth;
        }
    }

    internal Axis X { get; }
    internal Axis Y { get; }
    // Where the glide starts on each side (camera units). A hand that grabbed inside a band must first go deeper
    // than where it began; once the hand is back inside the range, the band starts at the range again.
    private double fromLeft, fromRight, fromTop, fromBottom;

    private CameraReach(Axis x, Axis y, (double X, double Y) hand, CameraReach? glide)
    {
        X = x;
        Y = y;
        // A map that continues a glide keeps where the glide starts; a new map starts it at the hand at worst.
        fromLeft = Math.Min(x.RangeLow, glide?.fromLeft ?? hand.X);
        fromRight = Math.Max(x.RangeHigh, glide?.fromRight ?? hand.X);
        fromTop = Math.Min(y.RangeLow, glide?.fromTop ?? hand.Y);
        fromBottom = Math.Max(y.RangeHigh, glide?.fromBottom ?? hand.Y);
    }

    /// <summary>Where the glide starts on each side now, in camera units (for the checks).</summary>
    internal (double Left, double Top, double Right, double Bottom) GlideStarts => (fromLeft, fromTop, fromRight, fromBottom);

    /// <summary>
    /// A map starting at this hand and this corner. The corner's flush range comes from the working area that
    /// holds it and the window's size; every unit is the caller's (physical pixels for real windows). Pass the
    /// map being replaced as <paramref name="glide"/> when the window was gliding, so the glide carries on.
    /// </summary>
    internal static CameraReach Begin((double X, double Y) hand, CameraLimits? limits, (double X, double Y) corner,
        (double Width, double Height) window, (double Left, double Top, double Width, double Height) work, CameraReach? glide = null) => new(
        new Axis(hand.X, limits?.Left, limits?.Right, corner.X, work.Left, work.Left + work.Width - window.Width, work.Width),
        new Axis(hand.Y, limits?.Top, limits?.Bottom, corner.Y, work.Top, work.Top + work.Height - window.Height, work.Height),
        hand, glide);

    /// <summary>The corner's place for this hand, gliding for <paramref name="seconds"/> while the hand is past where the glide starts.</summary>
    internal (double X, double Y, CameraEdge Pushing) Follow((double X, double Y) hand, double seconds)
    {
        // Back inside the range, a band starts at the range again.
        if (hand.X >= X.RangeLow) fromLeft = X.RangeLow;
        if (hand.X <= X.RangeHigh) fromRight = X.RangeHigh;
        if (hand.Y >= Y.RangeLow) fromTop = Y.RangeLow;
        if (hand.Y <= Y.RangeHigh) fromBottom = Y.RangeHigh;
        double vx = X.Push(hand.X, fromLeft, fromRight), vy = Y.Push(hand.Y, fromTop, fromBottom);
        var pushing = (vx < 0 ? CameraEdge.Left : vx > 0 ? CameraEdge.Right : CameraEdge.None) |
            (vy < 0 ? CameraEdge.Top : vy > 0 ? CameraEdge.Bottom : CameraEdge.None);
        seconds = double.IsFinite(seconds) ? Math.Clamp(seconds, 0, .1) : 0;
        return (X.Map(hand.X) + vx * seconds, Y.Map(hand.Y) + vy * seconds, pushing);
    }
}

/// <summary>
/// What the lock shape shows of the camera: the locked hand's place between the places where the camera stops
/// seeing its grip (0 to 1 each way), the inner area that spans the screen, the edges the hand is pushing
/// and the edge it left through. Only these numbers reach the screen: the camera's picture never does.
/// </summary>
internal readonly record struct CameraView(float X, float Y, float InnerLeft, float InnerTop, float InnerRight, float InnerBottom,
    CameraEdge Pushing, CameraEdge Exited)
{
    /// <summary>The view of a hand on a map; null when the map has no measured room on an axis.</summary>
    internal static CameraView? Of(CameraReach? map, (double X, double Y) hand, CameraEdge pushing, CameraEdge exited)
    {
        if (map is null || !map.X.Matched || !map.Y.Matched) return null;
        return new(Part(hand.X, map.X), Part(hand.Y, map.Y), Part(map.X.RangeLow, map.X), Part(map.Y.RangeLow, map.Y),
            Part(map.X.RangeHigh, map.X), Part(map.Y.RangeHigh, map.Y), pushing, exited);
    }

    private static float Part(double value, in CameraReach.Axis axis) =>
        (float)Math.Clamp((value - axis.LimitLow) / (axis.LimitHigh - axis.LimitLow), 0, 1);

    /// <summary>Nearly the same picture: redrawing it would change no pixel worth seeing.</summary>
    internal bool Looks(CameraView other) => Pushing == other.Pushing && Exited == other.Exited &&
        Math.Abs(X - other.X) < .004f && Math.Abs(Y - other.Y) < .004f &&
        Math.Abs(InnerLeft - other.InnerLeft) < .004f && Math.Abs(InnerTop - other.InnerTop) < .004f &&
        Math.Abs(InnerRight - other.InnerRight) < .004f && Math.Abs(InnerBottom - other.InnerBottom) < .004f;
}
