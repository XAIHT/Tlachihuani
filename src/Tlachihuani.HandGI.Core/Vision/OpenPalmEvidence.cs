// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
using System.Numerics;

namespace HandGI.Core.Vision;

internal static class OpenPalmEvidence
{
    // This is a pose agreement score, not a calibrated model probability. Retain the
    // unmodified softmax separately. A second named sign can never be replaced.
    internal static float Support(HandObservation observation, int width, int height)
    {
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
        Span<Vector3> points = stackalloc Vector3[21];
        for (int i = 0; i < points.Length; i++)
        {
            int offset = i * 3;
            var point = new Vector3(observation.Landmarks[offset], observation.Landmarks[offset + 1], observation.Landmarks[offset + 2]);
            // Cropped or non-finite landmarks cannot corroborate the whole hand.
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z) ||
                point.X < 0 || point.X >= width || point.Y < 0 || point.Y >= height) return 0;
            points[i] = point;
        }
        float palmWidth = Vector3.Distance(points[5], points[17]);
        if (!float.IsFinite(palmWidth) || palmWidth < 4) return 0;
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
