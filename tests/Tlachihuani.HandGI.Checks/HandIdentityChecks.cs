// Tlachihuani — Angela López Mendoza · XAIHT
// Synthetic hands only: no camera, model or GPU is opened.
using HandGI.Core.Vision;

internal static class HandIdentityChecks
{
    private const int Width = 1280, Height = 720;

    internal static void Run()
    {
        UnclearFramesKeepTheLane();
        OppositeLaneExplainsAWrongLabel();
        OneWrongLabelCannotHoldALane();
        UnexplainedContradictionIsWithheldThenReleased();
        FreshHandsWithTheSameLabelStayUnassigned();
        ShortLossIsReacquiredWithItsIdentity();
        DuplicateCropsResetBothLanes();
        CrossedHandsKeepTheirIdentity();
        Console.WriteLine("PASS Hand identity: unclear and wrong side labels, the opposite-lane rule, withholding, " +
            "short-loss reacquisition, duplicates and crossed hands.");
    }

    private static void UnclearFramesKeepTheLane()
    {
        var session = new Session();
        session.Step(Hand(500, 500, .98f));
        long id = session.Right.TrackId;
        Require(session.Right.HasHand && id > 0 && !session.Left.HasHand, "A clear right hand was not assigned.");
        for (int i = 0; i < 4; i++)
        {
            session.Step(Hand(505 + i * 5, 500, .55f, id));
            Require(session.Right.HasHand && session.Right.TrackId == id && !session.Left.HasHand,
                "One unclear handedness frame ended a tracked hand.");
        }
    }

    private static void OppositeLaneExplainsAWrongLabel()
    {
        // Angela's 8 December recording: an open right hand close to the camera was labelled Left
        // for half a second while her left hand stayed clearly Left. Both hands used to be dropped.
        var session = new Session();
        session.Step(Hand(950, 600, .01f), Hand(500, 560, .99f, size: 300));
        long left = session.Left.TrackId, right = session.Right.TrackId;
        Require(left > 0 && right > 0 && left != right, "Two clear hands were not both assigned.");
        for (int i = 0; i < 5; i++) session.Step(Hand(950, 600, .01f, left), Hand(500, 560, .99f, right, 300));
        for (int i = 0; i < 8; i++)
        {
            // Mix tracked crops and fresh palm crops of the right hand, as the tracker produces them.
            long crop = i % 3 == 2 ? 0 : right;
            session.Step(Hand(950, 600, .01f, left), Hand(520 + i * 2, 560, i % 4 == 0 ? .55f : .22f, crop, 560));
            Require(session.Left.TrackId == left && session.Right.TrackId == right,
                "A wrong label on one hand removed or swapped a hand while the other hand held the opposite lane.");
        }
    }

    private static void OneWrongLabelCannotHoldALane()
    {
        // A hand that took a free lane from a single wrong label is not established: when its
        // labels turn back, the other hand cannot vouch for it.
        var session = new Session();
        session.Step(Hand(950, 600, .01f));
        for (int i = 0; i < 5; i++) session.Step(Hand(950, 600, .01f, session.Left.TrackId));
        long left = session.Left.TrackId;
        session.Step(Hand(950, 600, .01f, left), Hand(400, 560, .90f));
        long wrong = session.Right.TrackId;
        Require(session.Right.HasHand && wrong != left, "Setup: the once-mislabelled hand was not assigned.");
        session.Step(Hand(950, 600, .01f, left), Hand(400, 560, .05f, wrong));
        Require(!session.Right.HasHand && session.Left.TrackId == left, "A single wrong label let a hand keep the opposite lane.");
    }

    private static void UnexplainedContradictionIsWithheldThenReleased()
    {
        var session = new Session();
        session.Step(Hand(500, 500, .98f));
        for (int i = 0; i < 9; i++) session.Step(Hand(500, 500, .98f, session.Right.TrackId));
        long right = session.Right.TrackId;
        long released = 0;
        int frames = 0;
        for (; frames < 20 && released == 0; frames++)
        {
            // After a withheld frame there is no tracked crop: the hand returns as a palm crop.
            session.Step(Hand(500, 500, .05f, frames == 0 ? right : 0));
            Require(!session.Right.HasHand, "A hand that confidently contradicts its lane kept producing that lane's signs.");
            Require(!session.Left.HasHand || session.Left.TrackId != right, "A contradicted hand carried its old identity to the opposite lane.");
            if (session.Left.HasHand) released = session.Left.TrackId;
        }
        Require(released != 0 && frames <= 8, "A hand that is consistently the other side was never released to that lane.");
    }

    private static void FreshHandsWithTheSameLabelStayUnassigned()
    {
        var session = new Session();
        session.Step(Hand(400, 500, .10f), Hand(900, 500, .05f));
        Require(!session.Left.HasHand && !session.Right.HasHand, "Two new hands with the same side were assigned by guesswork.");
    }

    private static void ShortLossIsReacquiredWithItsIdentity()
    {
        var session = new Session();
        session.Step(Hand(600, 400, .97f));
        for (int i = 0; i < 4; i++) session.Step(Hand(600, 400, .97f, session.Right.TrackId));
        long right = session.Right.TrackId;
        for (int i = 0; i < 6; i++) session.Step();
        Require(!session.Right.HasHand && !session.Left.HasHand, "An empty frame produced a hand.");
        session.Step(Hand(630, 410, .62f));
        Require(session.Right.HasHand && session.Right.TrackId == right, "A briefly lost hand was not reacquired with its identity.");
        for (int i = 0; i <= TwoHandIdentityTracker.MaximumLostFrames; i++) session.Step();
        session.Step(Hand(630, 410, .62f));
        Require(!session.Right.HasHand && !session.Left.HasHand, "An unclear hand inherited a lane after its memory expired.");
    }

    private static void DuplicateCropsResetBothLanes()
    {
        var session = new Session();
        session.Step(Hand(400, 500, .02f), Hand(900, 500, .98f));
        long right = session.Right.TrackId;
        session.Step(Hand(400, 500, .02f, session.Left.TrackId), Hand(401, 501, .98f, right));
        Require(!session.Left.HasHand && !session.Right.HasHand, "Two crops of one physical hand satisfied two lanes.");
        session.Step(Hand(900, 500, .98f, right));
        Require(session.Right.HasHand && session.Right.TrackId != right, "A reset lane kept the identity of a duplicated hand.");
    }

    private static void CrossedHandsKeepTheirIdentity()
    {
        var session = new Session();
        session.Step(Hand(900, 300, .02f), Hand(380, 600, .98f));
        long left = session.Left.TrackId, right = session.Right.TrackId;
        for (int i = 1; i <= 10; i++)
        {
            float travel = i / 10f;
            session.Step(Hand(900 - 520 * travel, 300, .02f, left), Hand(380 + 520 * travel, 600, .98f, right));
            Require(session.Left.TrackId == left && session.Right.TrackId == right, "Crossing the hands exchanged their identities.");
        }
    }

    private static HandObservation Hand(float x, float y, float rightProbability, long track = 0, float size = 220)
    {
        var hand = new HandObservation { HasHand = true, Presence = .99f, Handedness = rightProbability, TrackId = track,
            Roi = new RotatedRect(x, y, size, size, 0) };
        for (int i = 0; i < hand.Landmarks.Length / 3; i++)
        {
            hand.Landmarks[i * 3] = x + MathF.Cos(i * .3f) * size * .3f;
            hand.Landmarks[i * 3 + 1] = y + MathF.Sin(i * .3f) * size * .3f;
        }
        return hand;
    }

    private sealed class Session
    {
        private readonly TwoHandIdentityTracker _tracker = new();
        private readonly HandObservation[] _candidates = Enumerable.Range(0, 6).Select(_ => new HandObservation()).ToArray();
        internal HandObservation Left { get; } = new();
        internal HandObservation Right { get; } = new();

        internal void Step(params HandObservation[] hands)
        {
            for (int i = 0; i < hands.Length; i++) hands[i].CopyTo(_candidates[i]);
            _tracker.Update(_candidates, hands.Length, Width, Height, Left, Right);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
