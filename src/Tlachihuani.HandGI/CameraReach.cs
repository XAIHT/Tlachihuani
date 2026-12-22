// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame placement while a window is held; the coordinator logs each grab's start and end)
namespace HandGI.App;

/// <summary>Edges of the camera view, as the user sees them in the mirrored preview.</summary>
[Flags]
internal enum CameraEdge { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

/// <summary>
/// Where the grip point would be, in camera widths and heights (mirrored like the preview), when the camera
/// stops seeing what the held sign needs: the hand moves freely between these.
/// </summary>
internal readonly record struct CameraLimits(double Left, double Top, double Right, double Bottom);

/// <summary>
/// Convert the grip's camera coordinates to screen fractions using the current hand geometry.
/// A closer or larger hand needs less travel to reach the same screen edge.
/// An unmeasured axis uses the full camera frame.
/// </summary>
internal static class CameraReach
{
    // Leave the grip measurable when it reaches an edge. Ignore degenerate measurements.
    internal const double Safety = .02;
    private const double MinimumRoom = .2;

    internal static (double X, double Y) Normalize((double X, double Y) hand, CameraLimits? limits, GestureMotionSettings? settings = null)
    {
        var motion = settings ?? GestureMotionSettings.Default;
        return (Fraction(hand.X, limits?.Left, limits?.Right, motion, motion.HorizontalGain, motion.HorizontalOffset),
            Fraction(hand.Y, limits?.Top, limits?.Bottom, motion, motion.VerticalGain, motion.VerticalOffset));
    }

    private static double Fraction(double value, double? low, double? high, GestureMotionSettings motion, double gain, double offset)
    {
        if (!double.IsFinite(value)) return .5;
        double start = (low ?? double.NaN) + motion.CameraMargin, end = (high ?? double.NaN) - motion.CameraMargin;
        if (double.IsFinite(start) && double.IsFinite(end) && end - start >= motion.MinimumCameraRoom)
            value = (value - start) / (end - start);
        if (gain != 1 || offset != 0) value = (value - .5) * gain + .5 + offset;
        // Joint coordinates and room measurements arrive as floats. Round their subpixel
        // residue at the boundary so the first sample at either limit actually hits it.
        const double tolerance = 1e-6;
        return value <= tolerance ? 0 : value >= 1 - tolerance ? 1 : value;
    }

    // The visible top-left is the anchor. The rest of the window may extend beyond the screen.
    // Screen rectangles exclude the right and bottom coordinates, so the last pixel is one before each.
    internal static (double X, double Y) Move((double X, double Y) normalized, Edges screen) =>
        (screen.Left + normalized.X * Math.Max(0, screen.Width - 1),
         screen.Top + normalized.Y * Math.Max(0, screen.Height - 1));
}

/// <summary>Normalized grip position and edge feedback. The indicator never shows camera images.</summary>
internal readonly record struct CameraView(float X, float Y, float InnerLeft, float InnerTop, float InnerRight, float InnerBottom,
    CameraEdge Pushing, CameraEdge Exited)
{
    internal static CameraView Of((double X, double Y) normalized, CameraEdge exited)
    {
        var (x, y) = normalized;
        var reached = (x <= 0 ? CameraEdge.Left : x >= 1 ? CameraEdge.Right : CameraEdge.None) |
                      (y <= 0 ? CameraEdge.Top : y >= 1 ? CameraEdge.Bottom : CameraEdge.None);
        return new((float)x, (float)y, .03f, .05f, .97f, .95f, reached, exited);
    }

    /// <summary>Nearly the same picture: redrawing it would change no pixel worth seeing.</summary>
    internal bool Looks(CameraView other) => Pushing == other.Pushing && Exited == other.Exited &&
        Math.Abs(X - other.X) < .004f && Math.Abs(Y - other.Y) < .004f &&
        Math.Abs(InnerLeft - other.InnerLeft) < .004f && Math.Abs(InnerTop - other.InnerTop) < .004f &&
        Math.Abs(InnerRight - other.InnerRight) < .004f && Math.Abs(InnerBottom - other.InnerBottom) < .004f;
}
