// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
namespace HandGI.Core.Vision;

/// <summary>
/// Which face of the hand the camera sees, from three joints and the hand's anatomical side. In the camera's
/// own (unmirrored) picture a right hand that shows its palm has the index knuckle on one side of the line from
/// the wrist to the little-finger knuckle, and a right hand that shows its back has it on the other; the left
/// hand is the mirror image. Turning the hand in its own plane (fingers up, sideways or down) never changes the
/// side, only showing the other face does. A hand seen edge-on is neither. The landmarks alone cannot tell a
/// right hand's back from a left hand's palm (same outline), so the hand's side comes from the two-hand
/// tracker, which keeps a hand's identity while it turns.
/// </summary>
internal static class BackOfHandEvidence
{
    /// <summary>
    /// How clearly one face must point at the camera: the sine of the angle from wrist→index knuckle to
    /// wrist→little-finger knuckle. A flat hand facing the camera measures about 0.5–0.7; edge-on about 0.
    /// </summary>
    internal const float MinimumTurn = .25f;

    private const int Wrist = 0, IndexKnuckle = 5, LittleKnuckle = 17;

    /// <summary>+1 when the back of the hand faces the camera, -1 when the palm does, 0 when unknown or edge-on.</summary>
    /// <param name="side">0 = the subject's left hand, 1 = the right; any other value means unknown.</param>
    internal static int Facing(HandObservation observation, int side)
    {
        if (side is not (0 or 1) || observation.Landmarks is not { } points || points.Length < (LittleKnuckle + 1) * 3) return 0;
        float wx = points[Wrist * 3], wy = points[Wrist * 3 + 1];
        float ax = points[IndexKnuckle * 3] - wx, ay = points[IndexKnuckle * 3 + 1] - wy;
        float bx = points[LittleKnuckle * 3] - wx, by = points[LittleKnuckle * 3 + 1] - wy;
        float lengths = MathF.Sqrt(ax * ax + ay * ay) * MathF.Sqrt(bx * bx + by * by);
        if (!float.IsFinite(lengths) || lengths < 1) return 0;
        float turn = (ax * by - ay * bx) / lengths;
        if (!float.IsFinite(turn) || MathF.Abs(turn) < MinimumTurn) return 0;
        // A right hand showing its palm turns negative in picture coordinates (y down); a left hand positive.
        bool palm = side == 1 ? turn < 0 : turn > 0;
        return palm ? -1 : 1;
    }
}
