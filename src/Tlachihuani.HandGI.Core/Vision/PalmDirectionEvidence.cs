// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
using System.Numerics;
using HandGI.Core.Engine;

namespace HandGI.Core.Vision;

/// <summary>Flat palms facing the ceiling or floor, in unmirrored camera coordinates.</summary>
internal static class PalmDirectionEvidence
{
    internal readonly record struct Pose(int Side, bool Down)
    {
        internal string Name => Side == 0 ? Down ? HandFrame.LeftPalmDown : HandFrame.LeftPalmUp
            : Down ? HandFrame.RightPalmDown : HandFrame.RightPalmUp;
    }

    internal static string? Sign(HandObservation hand, int width, int height, int side)
    {
        if (side is not (0 or 1)) return null;
        int model = TwoHandIdentityTracker.AnatomicalSide(hand.Handedness);
        if (model >= 0 && model != side) return null;
        return Measure(hand, width, height) is { } pose && pose.Side == side ? pose.Name : null;
    }

    // A foreshortened palm can look like the other hand turned over. Require a
    // separate vote from thumb, knuckle and finger depth before changing a lane
    // proposal. A track is never renamed. The identity tracker still arbitrates.
    internal static bool RefineSide(HandObservation hand, int width, int height, int lane)
    {
        if (Measure(hand, width, height) is not { } pose || lane >= 0 && pose.Side != lane) return false;
        if (TwoHandIdentityTracker.AnatomicalSide(hand.Handedness) != pose.Side)
        {
            const float minimum = TwoHandIdentityTracker.MinimumHandednessConfidence;
            hand.Handedness = pose.Side == 1 ? minimum : 1 - minimum;
        }
        return true;
    }

    internal static bool UncertainEdge(HandObservation hand, int width, int height)
    {
        // In noisy pictures, two fingers cut off at the same lateral edge
        // can reverse the apparent ordering of the fingers. With weak,
        // competing evidence, abstain even on the unfiltered retry. A palm
        // near the top or bottom can still have a clear horizontal span.
        if (!hand.NoiseRecovery || hand.Presence >= .95f || hand.Ready[0] >= .80f) return false;
        float margin = .03f * Math.Min(width, height);
        int left = 0, right = 0;
        for (int tip = 8; tip <= 20; tip += 4)
        {
            float x = hand.Landmarks[tip * 3];
            if (x < margin) left++;
            if (x >= width - margin) right++;
        }
        return left >= 2 || right >= 2;
    }

    internal static Pose? Measure(HandObservation hand, int width, int height)
    {
        if (!hand.HasHand || hand.Presence is not (>= HandFrame.ClearPresence and <= 1) ||
            hand.Handedness is not (>= 0 and <= 1) || width <= 0 || height <= 0) return null;
        ReadOnlySpan<float> xyz = hand.Landmarks;
        Span<Vector3> p = stackalloc Vector3[21];
        var wrist = new Vector3(xyz[0], xyz[1], xyz[2]);
        for (int i = 0; i < p.Length; i++)
        {
            var point = new Vector3(xyz[i*3], xyz[i*3+1], xyz[i*3+2]);
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z) ||
                point.X < -width * .10f || point.X >= width * 1.10f ||
                point.Y < -height * .15f || point.Y >= height * 1.15f) return null;
            p[i] = point - wrist;
        }

        if (UncertainEdge(hand, width, height)) return null;

        float scale = p[9].Length();
        if (!(scale >= 4 && scale <= Math.Max(width, height))) return null;
        for (int i = 1; i < p.Length; i++) p[i] /= scale;
        Vector3 span = p[5] - p[17];
        if (span.Length() is not (>= .20f and <= 3)) return null;
        var across = Vector3.Normalize(span);
        // Two windings must agree. For a right hand, positive Y points
        // toward the floor. A horizontal reflection reverses both windings.
        var normal = Vector3.Normalize(Vector3.Cross(p[5], p[17]));
        var edge = Vector3.Normalize(Vector3.Cross(p[8], p[20]));
        float winding = normal.Y > 0 ? 1 : -1;
        if (!(normal.Y * winding > .15f && edge.Y * winding > .09f && MathF.Abs(across.Y) < .98f)) return null;

        Vector3 mean = default, tips = default, directions = default;
        float straight = 1, reach = 1.45f, bend = 0, minLength = 3, maxZ = -1, maxY = 0;
        float low = 3, high = -3, bottom = -3, top = 3, knuckles = 0, joints = 0;
        for (int i = 5; i <= 17; i += 4)
        {
            var finger = p[i+3] - p[i];
            var first = p[i+1] - p[i];
            var last = p[i+3] - p[i+1];
            float path = first.Length() + Vector3.Distance(p[i+1], p[i+2]) + Vector3.Distance(p[i+2], p[i+3]);
            float length = finger.Length();
            if (!(length >= .15f && path < 3 && first.Length() > .025f && last.Length() > .025f)) return null;
            straight = MathF.Min(straight, length / path);
            reach = MathF.Min(reach, p[i+3].Length() / p[i+1].Length());
            minLength = MathF.Min(minLength, length);
            bend += .25f * Vector3.Dot(Vector3.Normalize(first), Vector3.Normalize(last));
            mean += .25f * finger;
            tips += .25f * p[i+3];
            directions += .25f * finger / length;
            maxZ = MathF.Max(maxZ, finger.Z / length);
            maxY = MathF.Max(maxY, MathF.Abs(finger.Y) / length);
            low = MathF.Min(low, p[i+3].Y);
            high = MathF.Max(high, p[i+3].Y);
            top = MathF.Min(top, p[i].Y);
            bottom = MathF.Max(bottom, p[i].Y);
            knuckles += .25f * p[i].Y;
            joints += .25f * p[i+1].Y;
        }
        if (!(straight > .72f && reach > .90f && directions.Length() > .80f && bend > .42f)) return null;
        var fingers = Vector3.Normalize(mean);
        var axis = Vector3.Normalize(tips);
        var thumb = p[4] - p[5];
        // A thumb projected onto the last joint of the index finger can
        // reverse the winding. A folded thumb also needs a clearer view.
        float thumbGap = Vector3.Distance(p[4], p[8]);
        float overlap = new Vector2(p[4].X - p[7].X, p[4].Y - p[7].Y).Length();
        // In a palm aimed at the lens the wrist-to-middle-knuckle distance
        // shrinks in projection. Use the same feature cap as in calibration.
        float thumbReach = p[4].Length();
        if (thumbGap < .40f || overlap < .12f || thumbReach > 4f || fingers.Y > .85f && thumbGap < .80f) return null;
        // A level, edge-on palm needs no perspective correction. Its projected
        // thickness approaches zero and gives no independent thumb cue.
        if (MathF.Abs(normal.Y) > .90f && MathF.Abs(edge.Y) > .80f && maxY < .20f &&
            MathF.Abs(p[9].Y) < .20f && MathF.Abs(p[4].Y) < .20f && straight > .93f && reach > 1.1f)
        {
            int side = TwoHandIdentityTracker.AnatomicalSide(hand.Handedness);
            return side < 0 ? null : new Pose(side, (side == 1) == (winding > 0));
        }

        // Two regularized logistic fits on the December calibration set. Use
        // signed log odds directly. Neither model has a screen position input.
        // The first separates flat palms from tilts, frames, fists and profiles.
        float shape = -27.408f + 32.225f * winding * normal.Y - 3.132f * winding * edge.Y
            + 1.566f * winding * Vector3.Cross(fingers, across).Y
            - 4.550f * straight + 0.809f * reach - 4.929f * directions.Length() + 12.643f * bend
            - 22.332f * MathF.Abs(fingers.Y) + 12.743f * MathF.Abs(axis.Y) + 23.755f * MathF.Abs(axis.Z)
            - 5.444f * (high - low) + 8.531f * MathF.Abs(across.Y) - 8.256f * MathF.Abs(p[9].Z)
            - 3.050f * MathF.Abs(fingers.Z) + 12.670f * MathF.Min(2, span.Length()) + 4.523f * MathF.Abs(normal.Z)
            - 5.737f * MathF.Min(2, Vector3.Distance(p[20], p[8])) + 5.621f * MathF.Min(2.4f, tips.Length())
            + 1.142f * MathF.Abs(joints - knuckles) - 2.654f * maxZ + 7.874f * maxY - 7.591f * minLength
            + 5.910f * MathF.Min(2, thumbGap) - 10.566f * MathF.Min(2, Vector3.Distance(p[17], p[4]))
            - 0.039f * MathF.Abs(normal.Y - edge.Y) + 9.006f * MathF.Abs(fingers.Y - axis.Y)
            - 5.617f * MathF.Min(1, bottom - top) + 13.127f * MathF.Min(2.5f, thumbReach) - 2.827f * winding * normal.Z
            - 1.588f * MathF.Min(2, overlap) - 2.949f * MathF.Min(2, thumb.Length()) - 6.001f * MathF.Abs(across.Z)
            - 4.875f * MathF.Min(2, Vector3.Distance(p[4], p[2])) - 17.053f * MathF.Abs(p[4].Z)
            - 4.844f * Vector3.Distance(Vector3.Normalize(p[8]-p[5]), Vector3.Normalize(p[20]-p[17]))
            - 2.316f * MathF.Min(2, MathF.Abs(p[4].Y));
        if (!(shape > 0)) return null;

        // In the second fit, horizontal quantities change sign with winding.
        // Up/down stays invariant under reflection while the anatomical side flips.
        float turn = 1.856f + .325f * winding * (2 * hand.Handedness - 1)
            + 6.230f * p[4].Y + 9.966f * (p[4].Y - knuckles) - 10.387f * thumb.Y + 3.249f * thumb.Z
            + .844f * p[9].Y + 3.255f * p[9].Z - 2.811f * winding * normal.Z
            - 6.860f * fingers.Y + 8.192f * axis.Y - 3.230f * axis.Z - 2.267f * fingers.Z
            - 3.196f * winding * across.X + 4.404f * winding * p[4].X
            + 1.179f * p[4].Z - 2.733f * winding * mean.X - 1.063f * (tips.Y - p[4].Y)
            + 4.060f * (p[2].Y - p[5].Y);
        bool down = turn > 0;
        int predicted = down == (winding > 0) ? 1 : 0;
        float support = predicted == 1 ? hand.Handedness : 1 - hand.Handedness;
        if (!(MathF.Abs(turn) >= 3f) || support < .03f) return null;
        return new Pose(predicted, down);
    }
}
