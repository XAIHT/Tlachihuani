// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame movement shared by practice and native window control)
namespace HandGI.App;

internal static class GestureMotion
{
    internal static bool MatchesCompletion(GestureCompletion completion, GestureFrame frame) =>
        GestureHandCondition.Matches(frame, completion.LeftSign, completion.RightSign, completion.MinimumConfidence) &&
        (!GestureHandCondition.IsSign(completion.LeftSign) || frame.Left.TrackId == completion.LeftTrackId) &&
        (!GestureHandCondition.IsSign(completion.RightSign) || frame.Right.TrackId == completion.RightTrackId);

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
