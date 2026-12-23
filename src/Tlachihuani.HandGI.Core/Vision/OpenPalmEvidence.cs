// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
using System.Numerics;

namespace HandGI.Core.Vision;

internal static class OpenPalmEvidence
{
    // The extended shape can disprove a fist at any angle. Only an upright
    // hand may corroborate the classifier's Open hand row.
    internal readonly record struct Reading(float Alignment, bool Upright, bool Tilted);

    // This is a pose agreement score, not a calibrated model probability. Retain the
    // unmodified softmax separately. A second named sign can never be replaced.
    internal static float Support(HandObservation observation, Reading pose)
    {
        if (!pose.Upright || pose.Alignment == 0) return 0;
        var scores = observation.Ready;
        const int palm = 4;
        if (observation.Presence is not (>= .90f and <= 1f) || scores[palm] < .40f ||
            scores[0] - scores[palm] > .20f || scores[0] + scores[palm] < .90f) return 0;
        float total = 0;
        for (int i = 0; i < scores.Length; i++)
        {
            float score = scores[i];
            if (score is not (>= 0 and <= 1) || (i != 0 && i != palm && score >= scores[palm])) return 0;
            total += score;
        }
        if (MathF.Abs(total - 1) > .001f) return 0;
        return pose.Alignment;
    }

    internal static Reading Measure(HandObservation observation, int width, int height)
    {
        if (width <= 0 || height <= 0 || observation.Presence is not (>= .90f and <= 1f)) return default;
        Span<Vector3> points = stackalloc Vector3[21];
        for (int i = 0; i < points.Length; i++)
        {
            int offset = i * 3;
            var point = new Vector3(observation.Landmarks[offset], observation.Landmarks[offset + 1], observation.Landmarks[offset + 2]);
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z)) return default;
            // Cropped digits cannot corroborate the whole hand. A hand close to the camera can
            // have just its wrist below the frame (8 December video 5); its digits still decide.
            if (i != 0 && (point.X < 0 || point.X >= width || point.Y < 0 || point.Y >= height)) return default;
            points[i] = point;
        }
        float palmWidth = Vector3.Distance(points[5], points[17]);
        if (!float.IsFinite(palmWidth) || palmWidth < 4) return default;
        // A wrist far outside the frame is an extrapolation, not an observation.
        var wrist = points[0];
        if (wrist.X < -palmWidth || wrist.X >= width + palmWidth || wrist.Y < -palmWidth || wrist.Y >= height + palmWidth) return default;
        var direction = TiltEvidence.Measure(points, palmWidth);
        return new(Shape(points, palmWidth), direction.Upright, direction.Tilted);
    }

    // Rotation-independent evidence for lock retention and for rejecting a
    // contradictory fist or thumb. The thumb must also be straight and apart.
    private static float Shape(ReadOnlySpan<Vector3> points, float palmWidth)
    {
        if (Vector3.Distance(points[4], points[5]) < .60f * palmWidth) return 0;
        float weakestAlignment = 1;
        // CMC→MCP→IP→tip on the thumb and MCP→PIP→DIP→tip on the four fingers.
        // Adjacent segments of an extended finger point in the same direction.
        for (int first = 1; first <= 17; first += 4)
        {
            var a = points[first + 1] - points[first];
            var b = points[first + 2] - points[first + 1];
            var c = points[first + 3] - points[first + 2];
            float lengthA = a.Length(), lengthB = b.Length(), lengthC = c.Length();
            float shortest = MathF.Min(lengthA, MathF.Min(lengthB, lengthC));
            float longest = MathF.Max(lengthA, MathF.Max(lengthB, lengthC));
            if (shortest < palmWidth * .03f || longest > palmWidth * 1.5f) return 0;
            float pip = Vector3.Dot(a / lengthA, b / lengthB);
            float dip = Vector3.Dot(b / lengthB, c / lengthC);
            weakestAlignment = MathF.Min(weakestAlignment, MathF.Min(pip, dip));
            if (Vector3.Distance(points[0], points[first + 3]) < 1.10f * Vector3.Distance(points[0], points[first + 1])) return 0;
        }
        // Maximum bend of 45° at either measured joint, on every digit.
        return weakestAlignment >= .7071068f ? MathF.Min(1, weakestAlignment) : 0;
    }
}
