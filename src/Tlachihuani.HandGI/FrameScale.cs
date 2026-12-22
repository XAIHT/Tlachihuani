// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (paired landmark geometry evaluated at camera cadence)
namespace HandGI.App;

/// <summary>Maps two L-shaped hands to a rectangle. The knuckles are stable contacts, but
/// the fingertips touch long before the knuckles can coincide. Use the measured inward
/// reach on each axis to compensate for this distance and leave room at full extension.</summary>
internal sealed class FrameScale
{
    private long last = -1;
    private Extent leftExtent, rightExtent;
    private Axis width, height;

    internal ((double X, double Y) Left, (double X, double Y) Right) Measure(
        GrabTracker left, GrabTracker right, bool leftUpper, long time)
    {
        var a = left.Limits!.Value;
        var b = right.Limits!.Value;
        var u = left.Motion;
        var v = right.Motion;
        // Each hand reserves space at the two edges it controls. Both points and the
        // measured finger lengths must use the same usable span, including on fallback.
        double minimum = Math.Max(u.MinimumCameraRoom, v.MinimumCameraRoom);
        var horizontal = Range(a.Left + u.CameraMargin, b.Right - v.CameraMargin, minimum);
        var vertical = leftUpper
            ? Range(a.Top + u.CameraMargin, b.Bottom - v.CameraMargin, minimum)
            : Range(b.Top + v.CameraMargin, a.Bottom - u.CameraMargin, minimum);
        double dt = last < 0 ? double.PositiveInfinity : Math.Max(0, time - last) / 1e7;
        last = time;
        // The other limit of each hand is the length of the finger reaching into the rectangle.
        // Viewed in a mirror the left index points right. The thumb of the upper hand points down.
        leftExtent.Update(1 - a.Right, leftUpper ? 1 - a.Bottom : a.Top, left.Motion, dt);
        rightExtent.Update(b.Left, leftUpper ? b.Top : 1 - b.Bottom, right.Motion, dt);
        var l = Project(left);
        var r = Project(right);
        double w = width.Measure(r.X - l.X, horizontal.Span, leftExtent.X, rightExtent.X, u.NearWidth, v.NearWidth, u.FarWidth, v.FarWidth, u, v);
        double h = height.Measure(leftUpper ? r.Y - l.Y : l.Y - r.Y, vertical.Span, leftExtent.Y, rightExtent.Y, u.NearHeight, v.NearHeight, u.FarHeight, v.FarHeight, u, v);
        // Scale translation and separation by the same derivative. In the free range
        // the far edge's motion then cancels out of the near edge's coordinates.
        double x = width.Origin(l.X, r.X, w);
        double y = height.Origin(l.Y, r.Y, h);
        return ((x, leftUpper ? y : y + h), (x + w, leftUpper ? y + h : y));

        (double X, double Y) Project(GrabTracker hand)
        {
            var (px, py) = hand.Position;
            // Apply the individual gain and offset without subtracting either margin twice.
            return CameraReach.Normalize(((px - horizontal.Start) / horizontal.Span,
                (py - vertical.Start) / vertical.Span), null, hand.Motion);
        }
    }

    private static (double Start, double Span) Range(double start, double end, double minimum)
    {
        double span = end - start;
        return double.IsFinite(span) && span >= minimum ? (start, span) : (0d, 1d);
    }

    private struct Extent
    {
        internal double X, Y;

        internal void Update(double x, double y, GestureMotionSettings settings, double dt)
        {
            double alpha = settings.SpanResponseMilliseconds == 0 ? 1 : 1 - Math.Exp(-dt * 1000 / settings.SpanResponseMilliseconds);
            X += (Math.Clamp(x, 0, 1) - X) * alpha;
            Y += (Math.Clamp(y, 0, 1) - Y) * alpha;
        }
    }

    private struct Axis
    {
        private bool closed, open;
        private double gain;

        internal readonly double Origin(double first, double second, double extent) =>
            Math.Clamp((1 + (first + second - 1) * gain - extent) * .5, 0, 1 - extent);

        internal double Measure(double span, double room, double first, double second,
            double nearA, double nearB, double farA, double farB, GestureMotionSettings a, GestureMotionSettings b)
        {
            // Preserve a useful middle range even if a hand covers much of the lens.
            double near = Math.Clamp((first * nearA + second * nearB) / room, 0, .33);
            double far = Math.Clamp(1 - (first * farA + second * farB) / room, near + .25, 1);
            gain = 1 / (far - near);
            double t = (span - near) * gain;
            double band = (a.EndBand + b.EndBand) * .5;
            closed = t <= (closed ? band : 0);
            open = t >= (open ? 1 - band : 1);
            return closed ? 0 : open ? 1 : t;
        }
    }
}
