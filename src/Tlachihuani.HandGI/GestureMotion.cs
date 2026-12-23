// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame movement shared by practice and native window control)
namespace HandGI.App;

internal static class GestureMotion
{
    internal static bool MatchesCompletion(GestureCompletion completion, GestureFrame frame) =>
        GestureHandCondition.Matches(frame, completion.LeftSign, completion.RightSign,
            completion.LeftMotion.Confidence(completion.MinimumConfidence), completion.RightMotion.Confidence(completion.MinimumConfidence)) &&
        (!GestureHandCondition.IsSign(completion.LeftSign) || frame.Left.TrackId == completion.LeftTrackId) &&
        (!GestureHandCondition.IsSign(completion.RightSign) || frame.Right.TrackId == completion.RightTrackId);

    /// <summary>
    /// The finish still stands on this frame, judged as the recognizer judges a held sign: the same hands, each
    /// sign shown clearly or kept by the weaker evidence that keeps a lock. A gesture may finish on that weaker
    /// evidence, so a stricter test before the action would refuse a gesture already accepted as correct.
    /// Another sign clearly shown, another hand, or a hand on a side that must be empty still refuses it.
    /// </summary>
    internal static bool StillFinishes(GestureCompletion completion, GestureFrame frame) =>
        (completion.LeftModifier == GestureModifier.None || frame.Left.TrackId == completion.LeftTrackId) &&
        (completion.RightModifier == GestureModifier.None || frame.Right.TrackId == completion.RightTrackId) &&
        (!frame.HandPresenceUncertain ||
            (completion.LeftSign != GestureHandCondition.NotPresent && completion.RightSign != GestureHandCondition.NotPresent)) &&
        Stands(frame.Left, completion.LeftSign, completion.LeftTrackId, completion.MinimumConfidence, completion.LeftMotion) &&
        Stands(frame.Right, completion.RightSign, completion.RightTrackId, completion.MinimumConfidence, completion.RightMotion) &&
        (!GestureHandCondition.NeedsHand(completion.LeftSign) || !GestureHandCondition.NeedsHand(completion.RightSign) ||
            frame.Left.TrackId != frame.Right.TrackId);

    private static bool Stands(GestureHandSample hand, string condition, long track, float confidence, GestureMotionSettings motion)
    {
        confidence = motion.Confidence(confidence);
        return (!GestureHandCondition.IsSign(condition) || hand.TrackId == track) &&
            (GestureHandCondition.Matches(hand, condition, confidence) ||
             GestureHandCondition.Sustains(hand, condition, confidence, (float)(motion.KeepConfidencePercent / 100)));
    }

    // Only hands explicitly assigned a sign participate. An ignored hand cannot pull the window.
    internal static bool TryCenter(GestureFrame frame, string leftCondition, string rightCondition,
        out (float X, float Y) center)
    {
        center = default;
        bool left = GestureHandCondition.IsSign(leftCondition), right = GestureHandCondition.IsSign(rightCondition);
        if (!left && !right || left && !GestureRuntime.ValidTrack(frame.Left) || right && !GestureRuntime.ValidTrack(frame.Right)) return false;
        float x = left && right ? (frame.Left.CenterX + frame.Right.CenterX) * .5f
            : left ? frame.Left.CenterX : frame.Right.CenterX;
        float y = left && right ? (frame.Left.CenterY + frame.Right.CenterY) * .5f
            : left ? frame.Left.CenterY : frame.Right.CenterY;
        center = (frame.Mirror ? 1 - x : x, y);
        return true;
    }
}
