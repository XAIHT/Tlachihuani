// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame inference)
using System.Numerics;

namespace HandGI.Core.Vision;

/// <summary>Independent palm-down checks on two subsets of the 21 joints.
/// Both use the same anatomical coordinates for the two hands. Only agreement
/// outside the abstention band can change a decision.</summary>
internal static partial class PalmNetworks
{
    internal readonly record struct Scores(float First, float Second)
    {
        // These are margins, not confidence percentages or action thresholds.
        internal bool Supports => First >= 4 && Second >= 4;
        internal bool Strong => First >= 6 && Second >= 6;
        internal bool Opposes(float handedness)
        {
            // RefineSide can supply the minimum lane vote from the same
            // winding that generated this sign. That vote isn't independent.
            float margin = MathF.Max(handedness, 1 - handedness) <=
                TwoHandIdentityTracker.MinimumHandednessConfidence ? -.75f : -1.5f;
            return First <= margin && Second <= margin;
        }
    }

    internal static Scores Evaluate(HandObservation hand, int side) =>
        Evaluate(hand, side, Weights0, Weights1);

    internal static Scores Sweep(HandObservation hand, int side, bool reflect = false) =>
        Evaluate(hand, side, Sweep0, Sweep1, reflect);

    internal static Scores Background(HandObservation hand, int side) =>
        Evaluate(hand, side, Background0, Background1);

    // Extra weight on open thumb gaps in both classes. These scores can
    // corroborate a measured palm, never supply a hand or a lane.
    internal static Scores OpenGap(HandObservation hand, int side, bool reflect = false) =>
        Evaluate(hand, side, Claw0, Claw1, reflect);

    private static Scores Evaluate(HandObservation hand, int side, ReadOnlySpan<float> first,
        ReadOnlySpan<float> second, bool reflect = false)
    {
        if (!hand.HasHand || side is not (0 or 1) || hand.Presence is not (>= .5f and <= 1) ||
            hand.Handedness is not (>= 0 and <= 1) || hand.Ready[0] is not (>= 0 and <= 1))
            return default;

        var xyz = hand.Landmarks;
        var wrist = new Vector3(xyz[0], xyz[1], xyz[2]);
        float scale = Vector3.Distance(wrist, new Vector3(xyz[27], xyz[28], xyz[29]));
        if (!(scale >= 4 && float.IsFinite(scale))) return default;
        Span<Vector3> joints = stackalloc Vector3[21];
        for (int i = 0; i < joints.Length; i++)
        {
            var p = new Vector3(xyz[3 * i], xyz[3 * i + 1], xyz[3 * i + 2]);
            p = (p - wrist) / scale;
            if (!(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z))) return default;
            if ((side == 0) != reflect) p.X = -p.X;
            joints[i] = Vector3.Clamp(p, new Vector3(-3), new Vector3(3));
        }
        float support = side == 0 ? 1 - hand.Handedness : hand.Handedness;
        return new(Run(joints, support, hand.Ready[0], Joints0, first),
                   Run(joints, support, hand.Ready[0], Joints1, second));
    }

    private static float Run(ReadOnlySpan<Vector3> joints, float support, float background,
        ReadOnlySpan<int> indices, ReadOnlySpan<float> weights)
    {
        Span<float> input = stackalloc float[3 * indices.Length + 2];
        int j = 0;
        foreach (int i in indices)
        {
            var p = joints[i];
            input[j++] = p.X;
            input[j++] = p.Y;
            input[j++] = p.Z;
        }
        input[j++] = support;
        input[j] = background;
        Span<float> first = stackalloc float[16];
        Span<float> second = stackalloc float[8];
        int offset = Layer(input, first, weights);
        offset += Layer(first, second, weights[offset..]);
        return Dot(second, weights.Slice(offset, second.Length)) + weights[^1];
    }

    private static float Dot(ReadOnlySpan<float> input, ReadOnlySpan<float> row)
    {
        float sum = 0;
        for (int j = 0; j < input.Length; j++) sum += input[j] * row[j];
        return sum;
    }

    private static int Layer(ReadOnlySpan<float> input, Span<float> output, ReadOnlySpan<float> weights)
    {
        int bias = input.Length * output.Length;
        for (int i = 0; i < output.Length; i++)
        {
            var row = weights.Slice(i * input.Length, input.Length);
            output[i] = MathF.Max(0, Dot(input, row) + weights[bias + i]);
        }
        return bias + output.Length;
    }
}
