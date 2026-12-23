// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
using System.Numerics;

namespace HandGI.Core.Vision;

/// <summary>
/// Direction of the four fingers in camera pixels, before preview mirroring.
/// Measuring in pixels keeps the angle independent of the picture's aspect ratio.
/// Leave a gap between upright and tilted so a small tremor cannot switch signs.
/// </summary>
internal static class TiltEvidence
{
    internal const float UprightDegrees = 12, TiltStartDegrees = 18, TiltEndDegrees = 100;

    // Signed distances to the plane through the wrist and outside knuckles,
    // in palm widths. The normal always points away from the camera. Mirroring
    // changes the winding but leaves the two measured depths unchanged.
    internal static (float Thumb, float Arch) Depth(ReadOnlySpan<float> xyz)
    {
        static Vector3 Point(ReadOnlySpan<float> p, int i) => new(p[3*i], p[3*i+1], p[3*i+2]);
        if (xyz.Length < 63) return default;
        Vector3 wrist = Point(xyz, 0), index = Point(xyz, 5), little = Point(xyz, 17);
        Vector3 normal = Vector3.Cross(index - wrist, little - wrist);
        float width = Vector3.Distance(index, little), length = normal.Length();
        if (!(width >= 4 && length > 0 && MathF.Abs(normal.Z) >= .45f * length)) return default;
        normal *= MathF.CopySign(1, normal.Z) / (width * length);
        float thumb = Vector3.Dot(normal, (Point(xyz, 1) + Point(xyz, 2)) * .5f - wrist);
        float arch = Vector3.Dot(normal, (Point(xyz, 9) + Point(xyz, 13)) * .5f - wrist);
        return (thumb, arch);
    }

    // Conservative boundaries fitted by TiltPhotoChecks on flat, tilted hands.
    // Both depth cues must independently agree outside their uncertainty bands.
    internal static int DepthFacing(float thumb, float arch)
    {
        if (!float.IsFinite(thumb) || !float.IsFinite(arch)) return 0;
        if (thumb <= -.041f && arch >= .010f) return -1;
        if (thumb >= .009f && arch <= .005f) return 1;
        return 0;
    }

    internal static void RefineSide(HandObservation hand, int width, int height)
    {
        // Require a high-quality tilt before reconsidering the handedness estimate.
        // Preserve confident labels and leave edge-on or conflicting hands alone.
        if (hand.Handedness is not (> .05f and < .95f) || hand.Presence < .95f ||
            !OpenPalmEvidence.Measure(hand, width, height).Tilted) return;
        int winding = BackOfHandEvidence.Facing(hand, 1);
        if (winding == 0) return;
        var depth = Depth(hand.Landmarks);
        int face = DepthFacing(depth.Thumb, depth.Arch);
        if (face == 0) return;
        int side = face == winding ? 1 : 0;
        if (TwoHandIdentityTracker.AnatomicalSide(hand.Handedness) == side) return;
        // Give a corrected observation only the minimum lane admission weight.
        const float minimum = TwoHandIdentityTracker.MinimumHandednessConfidence;
        hand.Handedness = side == 1 ? minimum : 1 - minimum;
    }

    internal static (bool Upright, bool Tilted) Measure(ReadOnlySpan<Vector3> points, float palmWidth)
    {
        var direction = Vector2.Zero;
        bool allUp = true;
        for (int first = 5; first <= 17; first += 4)
        {
            var knuckle = points[first];
            var middle = points[first + 1];
            var end = points[first + 2];
            var tip = points[first + 3];
            var delta = new Vector2(tip.X - knuckle.X, tip.Y - knuckle.Y);
            // A folded finger, or one pointing into the camera, has no reliable direction.
            float a = Vector3.Distance(knuckle, middle), b = Vector3.Distance(middle, end), c = Vector3.Distance(end, tip);
            if (MathF.Min(a, MathF.Min(b, c)) < .03f * palmWidth || MathF.Max(a, MathF.Max(b, c)) > 1.5f * palmWidth)
                return default;
            float path = a + b + c;
            if (delta.Length() < .35f * palmWidth || Vector3.Distance(knuckle, tip) < .90f * path ||
                Vector3.Distance(points[0], tip) < 1.08f * Vector3.Distance(points[0], middle)) return default;
            allUp &= tip.Y < end.Y && end.Y < middle.Y && middle.Y < knuckle.Y && -delta.Y >= 1.43f * MathF.Abs(delta.X); // Allow natural finger spread up to 35°.
            direction += Vector2.Normalize(delta);
        }
        float angle = MathF.Atan2(MathF.Abs(direction.X), -direction.Y) * (180 / MathF.PI);
        // Require agreement across the hand. Opposing fingers cannot average to an upright hand.
        if (allUp && angle <= UprightDegrees) return (true, false);
        if (!(angle >= TiltStartDegrees && angle <= TiltEndDegrees) || direction.Length() < 3.8f) return default;

        // Only the four long fingers set the angle. The thumb must lie outside
        // the index knuckle and clear of the fingertip, even when rolled in depth.
        float spread = Vector3.Dot(points[4] - points[5], points[5] - points[17]) / (palmWidth * palmWidth);
        bool thumbOut = spread >= .15f && Vector3.Distance(points[4], points[8]) >= .6f * palmWidth;
        return (false, thumbOut);
    }
}
