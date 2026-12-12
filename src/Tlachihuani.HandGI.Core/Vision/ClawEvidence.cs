// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
using System.Numerics;

namespace HandGI.Core.Vision;

/// <summary>
/// The claw, read from the finger joints alone: the gap between the thumb tip and the index fingertip,
/// over the hand's own length, while the middle, ring and little fingers stay up. The built-in sign
/// classifier has no claw (it reported every one of Angela's claw photographs as "None"), so the two
/// claw signs never come from it.
/// Measured on Angela's 11 December photographs (thumb tip to index fingertip in 3-D, over the larger
/// of wrist-to-middle-knuckle and one and a half knuckle widths): closed claw 0.11–0.17, open claw
/// 0.36–0.85. In all ten photographs the middle, ring and little fingertips were 1.26–1.44 times as
/// far from the wrist as their own middle joints.
/// Each claw has two thresholds (hysteresis, as Meta and Ultraleap recommend for pinches): it starts
/// beyond the stricter one and is kept until the looser one is crossed, so a hand that hovers near a
/// threshold cannot flicker. Between <see cref="ClosedEnter"/> and <see cref="OpenEnter"/> no new claw
/// of either kind starts.
/// </summary>
internal static class ClawEvidence
{
    /// <summary>A closed claw starts at or below this gap.</summary>
    internal const float ClosedEnter = .22f;
    /// <summary>A closed claw is kept at or below this gap; above it the grip is letting go.</summary>
    internal const float ClosedKeep = .32f;
    /// <summary>An open claw starts at or above this gap.</summary>
    internal const float OpenEnter = .33f;
    /// <summary>An open claw is kept at or above this gap.</summary>
    internal const float OpenKeep = .27f;
    /// <summary>A finger is up when its tip is this many times farther from the wrist than its middle joint.</summary>
    internal const float RaisedRatio = 1.15f;
    /// <summary>Either claw needs at least this many of the middle, ring and little fingers up.</summary>
    internal const int RaisedFingersNeeded = 2;

    // The gap uses the thumb tip, the index tip and the palm's own knuckles; a cropped one cannot be trusted.
    // FrameRoom.ForClaw measures how far a hand can move before one of these leaves the picture.
    internal static readonly int[] Required = [4, 5, 8, 9, 17];

    /// <summary>One hand's claw measurement. An unmeasured gap is NaN: never evidence of a closed or an open claw.</summary>
    internal readonly record struct Reading(float Gap, int RaisedFingers)
    {
        internal static readonly Reading Unmeasured = new(float.NaN, 0);
        internal bool Measured => float.IsFinite(Gap);
        internal bool Closed => Measured && Gap <= ClosedEnter && RaisedFingers >= RaisedFingersNeeded;
        internal bool Open => Measured && Gap >= OpenEnter && RaisedFingers >= RaisedFingersNeeded;
        internal bool ClosedHeld => Measured && Gap <= ClosedKeep;
        internal bool OpenHeld => Measured && Gap >= OpenKeep;
    }

    internal static Reading Measure(HandObservation observation, int width, int height)
    {
        var landmarks = observation.Landmarks;
        if (landmarks is null || landmarks.Length < 63 || width <= 0 || height <= 0) return Reading.Unmeasured;
        Span<Vector3> points = stackalloc Vector3[21];
        for (int i = 0; i < points.Length; i++)
        {
            int offset = i * 3;
            var point = new Vector3(landmarks[offset], landmarks[offset + 1], landmarks[offset + 2]);
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z)) return Reading.Unmeasured;
            points[i] = point;
        }
        foreach (int index in Required)
            if (!Inside(points[index], width, height)) return Reading.Unmeasured;
        float knuckles = Vector3.Distance(points[5], points[17]);
        float palm = Vector3.Distance(points[0], points[9]);
        // A palm turned sideways keeps its length; a hand pointing at the camera keeps its knuckle width.
        float length = MathF.Max(palm, 1.5f * knuckles);
        if (!float.IsFinite(length) || knuckles < 4 || length < 8) return Reading.Unmeasured;
        var wrist = points[0];
        // A wrist far outside the frame is an extrapolation, not an observation.
        if (wrist.X < -knuckles || wrist.X >= width + knuckles || wrist.Y < -knuckles || wrist.Y >= height + knuckles)
            return Reading.Unmeasured;
        float gap = Vector3.Distance(points[4], points[8]) / length;
        if (!float.IsFinite(gap)) return Reading.Unmeasured;
        int raised = 0;
        // Middle, ring and little finger: tip 12/16/20, middle joint 10/14/18. The middle joint must be in view.
        // A raised hand near the top of the camera view often has fingertips just past the edge; the hand
        // model continues them along the finger, so a tip up to one knuckle width outside still counts.
        // (Angela's sixth photograph: middle and ring tips 27 and 31 px above the picture, fingers plainly up.)
        for (int tip = 12; tip <= 20; tip += 4)
        {
            if (!Near(points[tip], width, height, knuckles) || !Inside(points[tip - 2], width, height)) continue;
            float joint = Vector3.Distance(wrist, points[tip - 2]);
            if (joint > 0 && Vector3.Distance(wrist, points[tip]) >= RaisedRatio * joint) raised++;
        }
        return new Reading(gap, raised);
    }

    private static bool Inside(Vector3 point, int width, int height) =>
        point.X >= 0 && point.X < width && point.Y >= 0 && point.Y < height;

    private static bool Near(Vector3 point, int width, int height, float margin) =>
        point.X >= -margin && point.X < width + margin && point.Y >= -margin && point.Y < height + margin;
}
