// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame hand-condition matching)
using HandGI.Core.Vision;

namespace HandGI.App;

/// <summary>
/// A lane can require a recognized sign, a hand in view with any sign (Present), explicit absence,
/// or ignore that hand.
/// </summary>
internal static class GestureHandCondition
{
    internal const string Present = "Present";
    internal const string NotPresent = "Not present";
    internal const string Indifferent = "Indifferent";
    /// <summary>Thumb apart from the index fingertip, other fingers up: ready to grip. Read from the joints.</summary>
    internal const string ClawOpen = "Claw open";
    /// <summary>Thumb tip on the index fingertip, other fingers up: the grip. Read from the joints.</summary>
    internal const string ClawClosed = "Claw closed";
    /// <summary>Inclined fingers with explicit hand and facing direction.</summary>
    internal const string LeftTiltedPalm = global::HandGI.Core.Engine.HandFrame.LeftTiltedPalm,
        RightTiltedPalm = global::HandGI.Core.Engine.HandFrame.RightTiltedPalm,
        LeftTiltedBack = global::HandGI.Core.Engine.HandFrame.LeftTiltedBack,
        RightTiltedBack = global::HandGI.Core.Engine.HandFrame.RightTiltedBack;
    internal static bool IsTilted(string? sign) => sign is LeftTiltedPalm or RightTiltedPalm or LeftTiltedBack or RightTiltedBack;
    /// <summary>Upright fingers together, with the edge of the hand facing the camera.</summary>
    internal const string LeftSideHand = global::HandGI.Core.Engine.HandFrame.LeftSideHand,
        RightSideHand = global::HandGI.Core.Engine.HandFrame.RightSideHand;
    internal static bool IsSideHand(string? sign) => sign is LeftSideHand or RightSideHand;
    /// <summary>An open, flat hand with its palm facing the ceiling or the floor.</summary>
    internal const string LeftPalmUp = global::HandGI.Core.Engine.HandFrame.LeftPalmUp,
        LeftPalmDown = global::HandGI.Core.Engine.HandFrame.LeftPalmDown,
        RightPalmUp = global::HandGI.Core.Engine.HandFrame.RightPalmUp,
        RightPalmDown = global::HandGI.Core.Engine.HandFrame.RightPalmDown;
    internal static bool IsPalmDirection(string? sign) => sign is LeftPalmUp or LeftPalmDown or RightPalmUp or RightPalmDown;
    // A clear profile or horizontal palm rules out every other sign on the same hand.
    internal static bool IsExclusivePose(string? sign) => IsSideHand(sign) || IsPalmDirection(sign);
    // These poses are measured from joints but arrive in Sign, so the idle lookup and normal hand contact apply.
    internal static bool IsMeasuredPose(string? sign) => IsTilted(sign) || IsExclusivePose(sign);
    /// <summary>
    /// Every finger straight with the back of the hand to the camera: the classifier's open hand, turned. Which
    /// face the camera sees comes from the joints and the hand's side, so it never also counts as Open hand.
    /// </summary>
    internal const string BackOfHand = global::HandGI.Core.Engine.HandFrame.BackOfHand;
    /// <summary>
    /// The four hand frames: index finger straight, thumb apart, the other fingers folded, read from the joints.
    /// The left hand points right and the right hand points left. Each belongs to one hand and holds one corner of
    /// a window: the palm an upper corner, the back of the hand a lower one (<see cref="CornerEvidence"/>).
    /// </summary>
    internal const string FrontLeftFrame = "Front Left Hand Frame", BackLeftFrame = "Back Left Hand Frame",
        FrontRightFrame = "Front Right Hand Frame", BackRightFrame = "Back Right Hand Frame";

    internal static bool IsSign(string? condition) => condition is not null && GestureStateMachine.Signs.Contains(condition);
    /// <summary>The claws and the hand frames come from the finger joints, never from the sign classifier.</summary>
    internal static bool IsJointSign(string? condition) => IsClaw(condition) || Corner(condition) != WindowCorner.None;
    internal static bool IsClaw(string? condition) => condition is ClawOpen or ClawClosed;
    /// <summary>The window corner a hand frame holds; None for every other condition.</summary>
    internal static WindowCorner Corner(string? condition) => condition switch
    {
        FrontLeftFrame => WindowCorner.UpperLeft,
        BackLeftFrame => WindowCorner.LowerLeft,
        FrontRightFrame => WindowCorner.UpperRight,
        BackRightFrame => WindowCorner.LowerRight,
        _ => WindowCorner.None,
    };
    /// <summary>A sign that names a hand belongs to that anatomical hand wherever it appears in the picture.</summary>
    internal static bool Suits(string? condition, bool rightHand) => Corner(condition) switch
    {
        WindowCorner.UpperLeft or WindowCorner.LowerLeft => !rightHand,
        WindowCorner.UpperRight or WindowCorner.LowerRight => rightHand,
        _ => condition switch
        {
            LeftTiltedPalm or LeftTiltedBack or LeftSideHand or LeftPalmUp or LeftPalmDown => !rightHand,
            RightTiltedPalm or RightTiltedBack or RightSideHand or RightPalmUp or RightPalmDown => rightHand,
            _ => true
        },
    };
    internal static string CornerName(WindowCorner corner) => corner switch
    {
        WindowCorner.LowerLeft => "lower left",
        WindowCorner.UpperRight => "upper right",
        WindowCorner.LowerRight => "lower right",
        _ => "upper left",
    };
    /// <summary>Two corners across the window from each other: with both held, the window can be moved and resized.</summary>
    internal static bool Opposite(WindowCorner first, WindowCorner second) =>
        (first, second) is (WindowCorner.UpperLeft, WindowCorner.LowerRight) or (WindowCorner.LowerRight, WindowCorner.UpperLeft)
            or (WindowCorner.LowerLeft, WindowCorner.UpperRight) or (WindowCorner.UpperRight, WindowCorner.LowerLeft);
    /// <summary>
    /// Why the two locks of a stage cannot hold one window together; null when they can. One hand alone may lock any
    /// sign. Two hand frames hold two corners, which must be opposite; a frame cannot share a window with another sign.
    /// </summary>
    internal static string? LockProblem(GestureState state)
    {
        if (!state.LeftLock || !state.RightLock) return null;
        var left = Corner(state.LeftSign);
        var right = Corner(state.RightSign);
        if (left == WindowCorner.None && right == WindowCorner.None || Opposite(left, right)) return null;
        return left == WindowCorner.None || right == WindowCorner.None
            ? "A locked Hand Frame holds one corner. Lock it together with the Hand Frame of the opposite corner, or untick the other Lock."
            : $"These two frames both hold {(left == WindowCorner.UpperLeft ? "upper" : "lower")} corners. Two locked frames hold opposite corners: " +
                "Front Left with Back Right, or Back Left with Front Right.";
    }
    /// <summary>The lane needs a tracked hand in view: a sign, or Present.</summary>
    internal static bool NeedsHand(string? condition) => IsSign(condition) || condition == Present;
    internal static bool IsCondition(string? condition) => IsSign(condition) || condition is Present or NotPresent or Indifferent;

    /// <summary>Compact feedback where the card or preview already labels the anatomical hand.</summary>
    internal static string? PoseName(string? sign) => sign switch
    {
        LeftTiltedPalm or RightTiltedPalm => "Tilted palm",
        LeftTiltedBack or RightTiltedBack => "Tilted back",
        LeftSideHand or RightSideHand => "Side hand",
        LeftPalmUp or RightPalmUp => "Palm up",
        LeftPalmDown or RightPalmDown => "Palm down",
        _ => sign
    };

    internal static string Hint(string? condition) => condition switch
    {
        Present => "Keep this hand in the camera view. Any sign counts.",
        NotPresent => "Keep this hand out of the camera view.",
        Indifferent => "This hand is ignored, whether visible or absent.",
        ClawOpen => "Hold the thumb apart from the index fingertip, other fingers up, ready to grip.",
        ClawClosed => "Touch the thumb tip to the index fingertip, other fingers up: the grip.",
        "Open hand" => "Show your palm with your fingers pointing straight up.",
        BackOfHand => "Show the back of your hand with your fingers straight up.",
        LeftTiltedPalm or RightTiltedPalm => "Face your palm toward the camera. Point your straight fingers diagonally or sideways.",
        LeftTiltedBack or RightTiltedBack => "Face the back of your hand toward the camera. Point your straight fingers diagonally or sideways.",
        LeftSideHand or RightSideHand => "Turn the edge of your hand toward the camera. Keep your fingers together and pointing up.",
        LeftPalmUp or RightPalmUp => "Hold your hand open and flat with your palm facing the ceiling.",
        LeftPalmDown or RightPalmDown => "Hold your hand open and flat with your palm facing the floor.",
        FrontLeftFrame => "Palm to the camera, index finger pointing right, thumb down, other fingers folded.",
        BackLeftFrame => "Back of the hand to the camera, index finger pointing right, thumb up, other fingers folded.",
        FrontRightFrame => "Palm to the camera, index finger pointing left, thumb down, other fingers folded.",
        BackRightFrame => "Back of the hand to the camera, index finger pointing left, thumb up, other fingers folded.",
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
        // Present asks only for a tracked hand in view: any sign, an unclear one, or none.
        if (condition == Present) return GestureRuntime.ValidTrack(hand);
        if (hand.Unclear) return false;
        // A hand frame and a claw are measured from the joints. The classifier's confidence does not apply to them.
        if (Corner(condition) is var corner && corner != WindowCorner.None)
            return GestureRuntime.ValidTrack(hand) && hand.Corner == corner && !Contradicted(hand, condition);
        if (IsClaw(condition))
            return GestureRuntime.ValidTrack(hand) && (condition == ClawClosed ? hand.ClawClosed : hand.ClawOpen) && !Contradicted(hand, condition);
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
        // A clear profile or horizontal palm supersedes the classifier and any lingering claw or frame hold.
        _ when IsExclusivePose(hand.Sign) && condition != hand.Sign && IsSign(condition) => true,
        LeftSideHand or RightSideHand => hand.Upright == false || hand.PalmFacing || hand.BackFacing ||
            hand.FistShape || hand.ClawClosed || hand.Framing,
        LeftPalmUp or LeftPalmDown or RightPalmUp or RightPalmDown => hand.Upright == true || hand.PalmFacing ||
            hand.BackFacing || hand.FistShape || hand.ClawClosed || hand.Framing,
        // A thumb resting on the index fingertip is a grip, not an open hand; nor is the back of the hand.
        "Open hand" => hand.Upright == false || IsTilted(hand.Sign) || hand.FistShape || hand.ClawClosed || hand.BackFacing,
        BackOfHand => hand.Upright == false || IsTilted(hand.Sign) || hand.FistShape || hand.ClawClosed || hand.PalmFacing,
        LeftTiltedPalm or RightTiltedPalm => hand.Upright == true || hand.FistShape || hand.ClawClosed || hand.BackFacing,
        LeftTiltedBack or RightTiltedBack => hand.Upright == true || hand.FistShape || hand.ClawClosed || hand.PalmFacing,
        // A straight index finger over folded ones is a hand frame, which the classifier often takes for a thumb sign.
        "Closed fist" or "Thumb up" or "Thumb down" => hand.OpenShape || hand.Framing,
        FrontLeftFrame or BackLeftFrame or FrontRightFrame or BackRightFrame => hand.OpenShape || hand.FistShape,
        ClawOpen => hand.FistShape || hand.ClawClosed,
        ClawClosed => hand.FistShape || hand.OpenShape,
        _ => false,
    };

    /// <summary>
    /// Weaker evidence that keeps an existing lock and never starts one (hysteresis): the hand's own
    /// shape still shows the sign, or the sign is still the strongest named sign at half the gesture's
    /// confidence. Never while another sign is clearly shown or the shape contradicts this one.
    /// A held Present is kept while the same hand is still reported in view.
    /// </summary>
    internal static bool Sustains(GestureHandSample hand, string? condition, float minimumConfidence,
        float keepRatio = GestureRuntime.KeepConfidenceRatio)
    {
        if (condition == Present) return hand.Visible && hand.TrackId > 0;
        if (!IsSign(condition) || !GestureRuntime.ValidTrack(hand) || Contradicted(hand, condition)) return false;
        // These poses have no raw classifier label. The current joint measurement must agree.
        if (IsExclusivePose(condition)) return Matches(hand, condition, minimumConfidence);
        // A held frame or claw is kept by the looser of its joint thresholds; the classifier's sign does not compete with it.
        if (Corner(condition) is var corner && corner != WindowCorner.None) return hand.CornerHeld == corner;
        if (IsClaw(condition)) return condition == ClawClosed ? hand.ClawClosedHeld : hand.ClawOpenHeld;
        if (IsSign(hand.Sign) && hand.Sign != condition && hand.Confidence >= minimumConfidence) return false;
        return (condition == "Open hand" && hand.OpenShape) || (condition == BackOfHand && hand.OpenShape && hand.BackFacing) ||
            (condition == "Closed fist" && hand.FistShape) ||
            (hand.NamedSign == condition && float.IsFinite(hand.NamedScore) &&
             hand.NamedScore >= minimumConfidence * keepRatio);
    }

    internal static bool Matches(GestureFrame frame, string? left, string? right,
        float minimumConfidence = GestureRuntime.DefaultMinimumConfidence, float? rightConfidence = null) =>
        // A detected hand whose side could not be assigned is not proof that either
        // anatomical hand is absent. Indifferent deliberately ignores that uncertainty.
        (!frame.HandPresenceUncertain || (left != NotPresent && right != NotPresent)) &&
        Matches(frame.Left, left, minimumConfidence) && Matches(frame.Right, right, rightConfidence ?? minimumConfidence) &&
        // Only lanes that need a hand participate in identity checks: one physical hand cannot be
        // both hands. An ignored hand cannot cancel a one-hand gesture because its track or sign is uncertain.
        (!NeedsHand(left) || !NeedsHand(right) || frame.Left.TrackId != frame.Right.TrackId);

    /// <summary>
    /// One camera frame can satisfy both conditions. Present is satisfied by every sign. Claw open is
    /// measured from the joints while Open hand and Back of the hand come from the classifier, so one open
    /// hand can show a claw too. Open hand and Back of the hand never overlap: the camera sees one face.
    /// </summary>
    internal static bool Overlaps(string? first, string? second) =>
        IsCondition(first) && IsCondition(second) &&
        (first == Indifferent || second == Indifferent || first == second ||
         (first == Present && IsSign(second)) || (second == Present && IsSign(first)) ||
         (first, second) is (ClawOpen, "Open hand") or ("Open hand", ClawOpen) or (ClawOpen, BackOfHand) or (BackOfHand, ClawOpen));

    internal static bool Overlaps(GestureState first, GestureState second) =>
        Overlaps(first.LeftSign, second.LeftSign) && Overlaps(first.RightSign, second.RightSign);

    /// <summary>
    /// The next stage asks this hand for nothing new. Present followed by a sign does ask for
    /// something new: the hand first stays in view, then shows that sign.
    /// </summary>
    internal static bool Repeats(string? from, string? to) =>
        Overlaps(from, to) && !(from == Present && IsSign(to));

    /// <summary>Consecutive stages need a change in at least one hand.</summary>
    internal static bool Repeats(GestureState from, GestureState to) =>
        Repeats(from.LeftSign, to.LeftSign) && Repeats(from.RightSign, to.RightSign);
}
