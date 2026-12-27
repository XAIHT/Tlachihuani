// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
using System.Numerics;
using HandGI.Core.Engine;

namespace HandGI.Core.Vision;

/// <summary>Upright fingers together, little-finger edge toward the camera.</summary>
internal static class SideHandEvidence
{
    // SideMediaChecks fits a separating plane using both wrists and palm
    // turns. Depth alone can be misleading near the edge of a wide-angle lens.
    internal const float MaximumProfile = .33f;

    internal static int Side(HandObservation hand, int width, int height)
    {
        if (!hand.HasHand || hand.Presence is not (>= HandFrame.ClearPresence and <= 1f)) return -1;
        return Measure(hand.Landmarks, width, height, out _);
    }

    internal readonly record struct Metrics(float Width, float Depth, float Extension, float Thumb)
    {
        internal float Score(float depthWeight = .5f, float extensionWeight = 1, float thumbWeight = 0) =>
            Width - depthWeight * Depth + extensionWeight * (1.33f - Extension) - thumbWeight * Thumb;
    }

    internal static int Measure(ReadOnlySpan<float> xyz, int width, int height, out Metrics metrics)
    {
        metrics = new(float.NaN, 0, 0, 0);
        if (xyz.Length < 63 || width <= 0 || height <= 0) return -1;
        Span<Vector3> p = stackalloc Vector3[21];
        for (int i = 0; i < p.Length; i++)
        {
            var point = new Vector3(xyz[3*i], xyz[3*i+1], xyz[3*i+2]);
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z)) return -1;
            if (i > 0 && (point.X < 0 || point.Y < 0 || point.X >= width || point.Y >= height)) return -1;
            p[i] = point;
        }

        // Palm width collapses in profile. Use wrist to middle knuckle in image
        // pixels as the reference, including for a wrist just below the picture.
        var palm = p[9] - p[0];
        float scale = new Vector2(palm.X, palm.Y).Length();
        if (!float.IsFinite(scale) || scale < 4 || p[0].X < -scale || p[0].X >= width + scale ||
            p[0].Y < -scale || p[0].Y >= height + scale) return -1;
        var direction = Vector2.Zero;
        float extension = float.PositiveInfinity;
        bool upright = true;
        for (int first = 5; first <= 17; first += 4)
        {
            var finger = p[first+3] - p[first];
            var delta = new Vector2(finger.X, finger.Y);
            float path = Vector3.Distance(p[first], p[first+1]) + Vector3.Distance(p[first+1], p[first+2])
                + Vector3.Distance(p[first+2], p[first+3]);
            if (delta.Length() < .42f * scale || finger.Length() < .90f * path || !float.IsFinite(path)) return -1;
            float joint = Vector3.Distance(p[first+1], p[0]);
            if (joint < .1f * scale) return -1;
            upright &= -delta.Y >= .70f * delta.Length();
            extension = MathF.Min(extension, Vector3.Distance(p[first+3], p[0]) / joint);
            direction += Vector2.Normalize(delta);
        }

        // Project onto the axis across the fingers. This is independent of the
        // hand's location, camera aspect ratio and small rotations of the wrist.
        var across = new Vector3(Vector2.Normalize(new Vector2(-direction.Y, direction.X)), 0);
        float knuckles = SpanAcross(p, 5, across) / scale;
        float tips = SpanAcross(p, 8, across) / scale;
        float depth = (p[5].Z - p[17].Z) / scale;
        float thumb = Vector3.Dot(p[4] - p[5], across) / scale;
        metrics = new(.5f * (knuckles + tips), depth, extension, MathF.Abs(thumb));
        float profile = metrics.Score();
        // On a partial turn, require all four tips to extend clearly past
        // their middle joints. A palm facing forward also projects a narrow
        // outline at the sides of a wide-angle camera.
        if (knuckles > .30f && extension < 1.33f) return -1;
        if (!(upright && direction.Length() >= 3.90f && -direction.Y >= .9063f * direction.Length() && // 25 degrees
              depth is >= .12f and <= .85f && knuckles <= .50f && tips <= .55f && profile <= MaximumProfile &&
              MathF.Abs(thumb) >= .08f && Vector3.Distance(p[4], p[8]) >= .46f * scale)) return -1;
        // With the little finger nearest, the thumb projects to the subject's
        // anatomical side in the unmirrored camera input. Require lane agreement.
        return thumb > 0 ? 1 : 0;
    }

    // When only the tips are visible to a second palm proposal, the model
    // sometimes treats those tips as the knuckles of another, much smaller
    // hand. Never discard a clear candidate or an established second track.
    internal static bool IsFingerFragment(HandObservation candidate, HandObservation profile, int width, int height)
    {
        if (candidate.TrackId != 0 || !candidate.HasHand ||
            candidate.Presence >= HandFrame.ClearPresence || Side(profile, width, height) < 0) return false;
        static Vector2 At(HandObservation h, int i) => new(h.Landmarks[3*i], h.Landmarks[3*i+1]);
        var root = At(profile, 9);
        var tip = At(profile, 12);
        var wrist = At(candidate, 0);
        float scale = Vector2.Distance(root, At(profile, 0));
        if (Vector2.Distance(wrist, At(candidate, 9)) > .65f * scale ||
            Vector2.Distance(wrist, (root + tip) * .5f) > .35f * scale) return false;
        var tips = (At(profile, 8) + tip + At(profile, 16) + At(profile, 20)) * .25f;
        for (int i = 5; i <= 17; i += 4)
            if (Vector2.Distance(At(candidate, i), tips) > .35f * scale) return false;
        return true;
    }

    private static float SpanAcross(ReadOnlySpan<Vector3> points, int first, Vector3 across)
    {
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        for (int i = first; i <= first + 12; i += 4)
        {
            float at = Vector3.Dot(points[i], across);
            low = MathF.Min(low, at);
            high = MathF.Max(high, at);
        }
        return high - low;
    }
}
