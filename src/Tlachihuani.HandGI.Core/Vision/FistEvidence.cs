// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
using System.Numerics;

namespace HandGI.Core.Vision;

/// <summary>
/// Landmark shape of a closed hand: each of the four fingertips folded back closer to the wrist than its
/// own middle joint (PIP). Thumbs-up and thumbs-down fold the same four fingers, so this shape never names
/// a sign by itself. The gesture runtime uses it only to keep a Closed-fist lock and to reject an Open-hand
/// classifier result that the landmarks contradict. It never changes the reported sign.
/// Measured on Angela's 8 December recordings (fingertip-to-wrist over PIP-to-wrist, worst finger):
/// every fist frame 0.63–0.79, every open-hand frame 1.30–1.45.
/// </summary>
internal static class FistEvidence
{
    internal const float FoldedRatio = 1f;

    internal static bool Shape(HandObservation observation, int width, int height)
    {
        Span<Vector3> points = stackalloc Vector3[21];
        for (int i = 0; i < points.Length; i++)
        {
            int offset = i * 3;
            var point = new Vector3(observation.Landmarks[offset], observation.Landmarks[offset + 1], observation.Landmarks[offset + 2]);
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z)) return false;
            // Cropped digits cannot show a fold; only the wrist may sit just past the frame edge.
            if (i != 0 && (point.X < 0 || point.X >= width || point.Y < 0 || point.Y >= height)) return false;
            points[i] = point;
        }
        float palmWidth = Vector3.Distance(points[5], points[17]);
        if (!float.IsFinite(palmWidth) || palmWidth < 4) return false;
        var wrist = points[0];
        if (wrist.X < -palmWidth || wrist.X >= width + palmWidth || wrist.Y < -palmWidth || wrist.Y >= height + palmWidth) return false;
        // Index, middle, ring and little finger: tip 8/12/16/20, middle joint 6/10/14/18.
        for (int tip = 8; tip <= 20; tip += 4)
        {
            float middleJoint = Vector3.Distance(wrist, points[tip - 2]);
            if (!(middleJoint > 0) || Vector3.Distance(wrist, points[tip]) >= FoldedRatio * middleJoint) return false;
        }
        return true;
    }
}
