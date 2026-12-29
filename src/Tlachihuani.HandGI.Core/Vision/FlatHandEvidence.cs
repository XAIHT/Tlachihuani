// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame landmark geometry)
using System.Numerics;
using HandGI.Core.Engine;

namespace HandGI.Core.Vision;

/// <summary>Resolve an open thumb gap on a flat, fully extended hand seen from the side.</summary>
internal static class FlatHandEvidence
{
    internal static bool PointsDown(HandObservation hand, int width, int height, int side) =>
        hand.Presence >= HandFrame.ClearPresence && HasFlatGeometry(hand, width, height, side,
            hand.PalmScores.Supports || hand.SweepScores.Supports,
            hand.SweepScores.Supports && hand.PalmScores is { First: > 0, Second: > 0 });

    // Only after a flat, clear observation with no competing named pose.
    // A borderline reading also has to reject the same joints reflected
    // within this lane. Never change which hand owns the track.
    internal static bool ConfirmsOpenGap(HandObservation hand, int side)
    {
        if (hand.TrackId <= 0 || hand.Presence is not (>= HandFrame.ClearPresence and <= 1) ||
            !hand.PalmScores.Supports || !hand.SweepScores.Supports ||
            !PalmNetworks.OpenGap(hand, side).Strong) return false;
        if (hand.Presence >= .95f && TwoHandIdentityTracker.AnatomicalSide(hand.Handedness) == side)
            return true;
        return hand.PalmScores.Strong && hand.SweepScores.Strong &&
            (side == 0 ? 1 - hand.Handedness : hand.Handedness) > .5f &&
            PalmNetworks.Sweep(hand, side, reflect: true) is { First: <= -6, Second: <= -6 } &&
            PalmNetworks.OpenGap(hand, side, reflect: true) is { First: <= -6, Second: <= -6 };
    }

    // Weak observations can request one new measurement. They never vote.
    internal static bool NeedsConfirmation(HandObservation hand, int width, int height, int side) =>
        hand.TrackId > 0 && hand.Presence < HandFrame.ClearPresence &&
        HasFlatGeometry(hand, width, height, side) && ClawEvidence.Measure(hand, width, height).Open &&
        CornerEvidence.Measure(hand, width, height, side) is
            { Framing: false, Held: WindowCorner.None, Shown: WindowCorner.None };

    internal static bool Confirms(HandObservation hand, HandObservation retry, int width, int height, int side) =>
        retry.HasHand && retry.Presence is >= HandFrame.ClearPresence and <= 1 &&
        ValidScores(retry) && TwoHandIdentityTracker.AnatomicalSide(retry.Handedness) == side &&
        TwoHandIdentityTracker.SamePhysicalHand(hand, retry) &&
        InFrame(retry, width, height) &&
        HandFrame.Shape(retry, width, height, side).ExclusiveSign ==
            (side == 0 ? HandFrame.LeftPalmDown : HandFrame.RightPalmDown);

    private static bool InFrame(HandObservation hand, int width, int height)
    {
        var xyz = hand.Landmarks;
        for (int i = 0; i < xyz.Length; i += 3)
            if (!(xyz[i] >= 0 && xyz[i] < width && xyz[i + 1] >= 0 && xyz[i + 1] < height &&
                  float.IsFinite(xyz[i + 2]))) return false;
        return true;
    }

    private static bool ValidScores(HandObservation hand)
    {
        // The six-way model has no horizontal palm class. It must abstain.
        if (hand.Ready[0] < .70f) return false;
        float total = 0;
        foreach (float score in hand.Ready)
        {
            if (score is not (>= 0 and <= 1)) return false;
            total += score;
        }
        return MathF.Abs(total - 1) <= .001f;
    }

    internal static bool SuitableForReview(HandObservation hand, int width, int height, int side) =>
        TwoHandIdentityTracker.AnatomicalSide(hand.Handedness) == side &&
        ValidObservation(hand, width, height, side);

    private static bool ValidObservation(HandObservation hand, int width, int height, int side) =>
        side is 0 or 1 && hand.HasHand && hand.Presence is >= .5f and <= 1 && ValidScores(hand) &&
        InFrame(hand, width, height) && !PalmDirectionEvidence.UncertainEdge(hand, width, height);

    // Only a previously assigned lane can survive a weak side vote. Require
    // agreement on this view and rejection of its reflection. Never reassign it.
    private static bool SupportsTrack(HandObservation hand, int side) =>
        hand.TrackId > 0 && hand.Presence >= HandFrame.ClearPresence &&
        (side == 0 ? 1 - hand.Handedness : hand.Handedness)
            is > .5f and < TwoHandIdentityTracker.MinimumHandednessConfidence &&
        hand.PalmScores.Strong && hand.SweepScores.Strong &&
        PalmNetworks.Sweep(hand, side, reflect: true) is { First: <= -6, Second: <= -6 };

    private static bool HasFlatGeometry(HandObservation hand, int width, int height, int side,
        bool supported = false, bool moving = false)
    {
        // A palm parallel to the floor can look like a claw from its thumb and
        // index alone. Require independent anatomical support and all four rays.
        bool clearSide = TwoHandIdentityTracker.AnatomicalSide(hand.Handedness) == side;
        if (!ValidObservation(hand, width, height, side) || !clearSide && !SupportsTrack(hand, side))
            return false;

        var xyz = hand.Landmarks;
        Span<Vector3> p = stackalloc Vector3[21];
        for (int i = 0; i < p.Length; i++)
            p[i] = new Vector3(xyz[3 * i], xyz[3 * i + 1], xyz[3 * i + 2]);

        float scale = Vector3.Distance(p[9], p[0]);
        if (!(scale >= 4 && scale <= Math.Max(width, height))) return false;
        float direction = side == 0 ? -1 : 1;
        var axis = p[12] - p[0];
        float gap = Vector3.Distance(p[4], p[8]) / scale;
        float thumb = (p[4].Y - p[5].Y) / scale;
        // With independent joint support allow some foreshortening and roll.
        // Keep the winding, extension and depth checks on every finger.
        if (!(direction * axis.X >= (supported ? .80f : .93f) * axis.Length() &&
              direction * Vector3.Cross(p[5] - p[0], p[17] - p[0]).Y > 0 &&
              direction * Vector3.Cross(p[8] - p[0], p[20] - p[0]).Y > 0 &&
              thumb > (supported ? -.05f : .04f) && thumb < .55f && gap is > .4f and <= 1.15f)) return false;

        // The index is behind the little finger at the knuckles, the
        // intermediate joints and the tips. Mirroring changes X and side
        // together. It leaves this depth ordering and Y unchanged.
        for (int j = 5; j <= 8; j++)
            if (!(p[j].Z - p[j + 12].Z > (supported ? .06f : .12f) * scale)) return false;

        float top = height, bottom = 0, highTip = height, lowTip = 0;
        for (int i = 5; i <= 17; i += 4)
        {
            var ray = p[i + 3] - p[i];
            float length = ray.Length();
            float path = 0;
            for (int joint = i; joint < i + 3; joint++)
            {
                float bone = Vector3.Distance(p[joint], p[joint + 1]);
                if (!(bone > .025f * scale)) return false;
                path += bone;
            }
            if (!(length >= .15f * scale && path < 3 * scale && length >= .95f * path &&
                  direction * ray.X >= (supported ? .72f : .84f) * length && MathF.Abs(ray.Y) <= .50f * length))
                return false;
            // In close views the little finger can start much nearer the wrist.
            // Use its own knuckle only after both model pairs agree on a tracked hand.
            float reach = Vector3.Distance(p[0], p[i + 3]);
            if (!(reach > 1.35f * scale ||
                  i == 17 && clearSide && hand.TrackId > 0 && hand.PalmScores.Supports && hand.SweepScores.Supports &&
                  reach > 1.20f * scale && reach > 1.65f * Vector3.Distance(p[0], p[i]) &&
                  length >= .97f * path)) return false;
            top = MathF.Min(top, p[i].Y);
            bottom = MathF.Max(bottom, p[i].Y);
            highTip = MathF.Min(highTip, p[i + 3].Y);
            lowTip = MathF.Max(lowTip, p[i + 3].Y);
        }
        // When hands touch, even straight fingers can fan apart. Require
        // the four tips to share one narrow horizontal band.
        return bottom - top < .50f * scale && lowTip - highTip < (moving ? .50f : supported ? .35f : .25f) * scale;
    }
}
