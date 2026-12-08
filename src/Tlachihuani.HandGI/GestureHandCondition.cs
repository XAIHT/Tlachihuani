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
            float.IsFinite(hand.Confidence) && hand.Confidence >= minimumConfidence && hand.Confidence <= 1 &&
            !Contradicted(hand, condition);
    }

    /// <summary>
    /// The landmarks plainly show the opposite shape, so the classifier is wrong for this frame:
    /// straight fingers cannot be a fist or a thumb sign, and folded fingers cannot be an open hand.
    /// </summary>
    internal static bool Contradicted(GestureHandSample hand, string? condition) => condition switch
    {
        "Open hand" => hand.FistShape,
        "Closed fist" or "Thumb up" or "Thumb down" => hand.OpenShape,
        _ => false,
    };

    /// <summary>
    /// Weaker evidence that keeps an existing lock and never starts one (hysteresis): the hand's own
    /// shape still shows the sign, or the sign is still the strongest named sign at half the gesture's
    /// confidence. Never while another sign is clearly shown or the shape contradicts this one.
    /// </summary>
    internal static bool Sustains(GestureHandSample hand, string? condition, float minimumConfidence)
    {
        if (!IsSign(condition) || !GestureRuntime.ValidTrack(hand) || Contradicted(hand, condition)) return false;
        if (IsSign(hand.Sign) && hand.Sign != condition && hand.Confidence >= minimumConfidence) return false;
        return (condition == "Open hand" && hand.OpenShape) || (condition == "Closed fist" && hand.FistShape) ||
            (hand.NamedSign == condition && float.IsFinite(hand.NamedScore) &&
             hand.NamedScore >= minimumConfidence * GestureRuntime.KeepConfidenceRatio);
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
