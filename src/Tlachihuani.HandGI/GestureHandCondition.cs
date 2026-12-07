// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame hand-condition matching)
namespace HandGI.App;

/// <summary>A lane can require a recognized sign, explicit absence, or ignore that hand.</summary>
internal static class GestureHandCondition
{
    internal const string NotPresent = "Not present";
    internal const string Indifferent = "Indifferent";

    internal static bool IsSign(string? condition) => condition is not null && GestureStateMachine.Signs.Contains(condition);
    internal static bool IsCondition(string? condition) => IsSign(condition) || condition is NotPresent or Indifferent;

    internal static string Hint(string? condition) => condition switch
    {
        NotPresent => "Keep this hand out of the camera view.",
        Indifferent => "This hand is ignored, whether visible or absent.",
        null => "Choose a sign or hand condition.",
        _ => "Show this sign clearly and hold it briefly."
    };

    internal static bool Matches(GestureHandSample? hand, string? condition,
        float minimumConfidence = GestureRuntime.DefaultMinimumConfidence)
    {
        if (!float.IsFinite(minimumConfidence) || minimumConfidence is < GestureRuntime.MinimumConfidence or > .99f)
            return false;
        // A missing/malformed sample is not evidence of an absent hand. The engine must
        // explicitly report Visible=false in this fresh camera frame.
        if (hand is null) return false;
        if (condition == Indifferent) return true;
        if (condition == NotPresent) return !hand.Visible;
        return IsSign(condition) && GestureRuntime.ValidTrack(hand) && hand.Sign == condition &&
            float.IsFinite(hand.Confidence) && hand.Confidence >= minimumConfidence && hand.Confidence <= 1;
    }

    internal static bool Matches(GestureFrame frame, string? left, string? right,
        float minimumConfidence = GestureRuntime.DefaultMinimumConfidence) =>
        // A detected hand whose side could not be assigned is not proof that either
        // anatomical hand is absent. Indifferent deliberately ignores that uncertainty.
        (!frame.HandPresenceUncertain || (left != NotPresent && right != NotPresent)) &&
        Matches(frame.Left, left, minimumConfidence) && Matches(frame.Right, right, minimumConfidence) &&
        // Only constrained sign lanes participate in identity checks. An ignored hand
        // cannot cancel a one-hand gesture because its track or sign is uncertain.
        (!IsSign(left) || !IsSign(right) || frame.Left.TrackId != frame.Right.TrackId);

    internal static bool Overlaps(string? first, string? second) =>
        IsCondition(first) && IsCondition(second) &&
        (first == Indifferent || second == Indifferent || first == second);

    internal static bool Overlaps(GestureState first, GestureState second) =>
        Overlaps(first.LeftSign, second.LeftSign) && Overlaps(first.RightSign, second.RightSign);
}
