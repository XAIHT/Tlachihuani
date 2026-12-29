// Tlachihuani — Angela López Mendoza · XAIHT
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Vision;

internal static class FlatHandEvidenceChecks
{
    private const int Width = 1280, Height = 720;

    internal static void Run()
    {
        foreach (int side in new[] { 0, 1 })
        foreach (float scale in new[] { .55f, 1f, 1.4f })
        foreach (int y in new[] { 120, 360, 590 })
        {
            var hand = LevelHand(side, y, scale);
            string name = side == 0 ? HandFrame.LeftPalmDown : HandFrame.RightPalmDown;
            Check(ClawEvidence.Measure(hand, Width, Height).Open &&
                PalmDirectionEvidence.Measure(hand, Width, Height) is null,
                "The open-gap fixture must exercise the second check.");
            Check(FlatHandEvidence.PointsDown(hand, Width, Height, side), "A straight, flat hand was rejected.");
            var frame = new HandFrame();
            frame.Set(hand, Width, Height, side);
            var sample = AppController.Sample(GestureObservedHand.From(frame));
            var shape = HandFrame.Shape(hand, Width, Height, side);
            Check(frame.SignName == name && !frame.ClawOpen && !frame.ClawOpenHeld &&
                !frame.ClawClosed && shape.ExclusiveSign == name && frame.Ready.SequenceEqual(hand.Ready) &&
                GestureHandCondition.Matches(sample, name) &&
                !GestureHandCondition.Matches(sample, GestureHandCondition.ClawOpen),
                "A flat hand became a competing gesture.");
            foreach (var sign in ReadyGestures.All)
                Check((GestureFusion.ReadyScore(sign, hand.Ready, shape) > 0) == (sign.Name == name),
                    $"Statics disagreed with Dynamics for {name} and {sign.Name}.");
            Check(!FlatHandEvidence.PointsDown(hand, Width, Height, 1 - side), "Evidence crossed lanes.");
            CheckTrackedHand(side, y, scale, name);
            var weak = LevelHand(side, y, scale);
            Check(!FlatHandEvidence.NeedsConfirmation(hand, Width, Height, side), "Retried a clear hand.");
            weak.Presence = .79f;
            Check(FlatHandEvidence.NeedsConfirmation(weak, Width, Height, side) &&
                !FlatHandEvidence.PointsDown(weak, Width, Height, side) &&
                FlatHandEvidence.Confirms(weak, hand, Width, Height, side) &&
                !FlatHandEvidence.Confirms(weak, weak, Width, Height, side) &&
                !FlatHandEvidence.Confirms(weak, hand, Width, Height, 1 - side), "Retry evidence crossed lanes or confidence levels.");
            var other = LevelHand(side, y + 40, scale);
            Check(!FlatHandEvidence.Confirms(weak, other, Width, Height, side), "A different hand confirmed the retry.");
            hand.Landmarks[20 * 3] = -1;
            Check(!FlatHandEvidence.Confirms(weak, hand, Width, Height, side), "A clipped hand confirmed the retry.");
            weak.TrackId = 0;
            Check(!FlatHandEvidence.NeedsConfirmation(weak, Width, Height, side), "Retried an unassigned hand.");
        }

        void Reject(Action<HandObservation> corrupt)
        {
            var hand = LevelHand(0, 360, 1);
            corrupt(hand);
            Check(!FlatHandEvidence.PointsDown(hand, Width, Height, 0), "Invalid palm evidence passed.");
        }
        Reject(h => h.Presence = .899f);
        Reject(h => h.Handedness = .5f);
        Reject(h => h.Ready[4] = .8f);
        Reject(h => h.Ready[0] = float.NaN);
        Reject(h => h.Landmarks[20 * 3] = -1);
        Reject(h => h.Landmarks[4 * 3 + 1] -= 80);
        Reject(h => h.Landmarks[11 * 3 + 2] = float.NaN);
        Reject(h => Array.Copy(h.Landmarks, 9 * 3, h.Landmarks, 10 * 3, 3));
        Reject(h => h.Landmarks[20 * 3 + 1] += 16);
        Reject(h => h.Landmarks[8 * 3 + 2] = h.Landmarks[20 * 3 + 2]);
        var edge = LevelHand(0, 360, 1);
        for (int i = 0; i < edge.Landmarks.Length; i += 3) edge.Landmarks[i] -= 430;
        edge.Ready[0] = .75f;
        edge.Ready[2] = .25f;
        edge.Presence = .93f;
        Check(FlatHandEvidence.PointsDown(edge, Width, Height, 0), "A clear edge pose failed.");
        edge.NoiseRecovery = true;
        Check(!FlatHandEvidence.PointsDown(edge, Width, Height, 0) &&
            HandFrame.Shape(edge, Width, Height, 0).ExclusiveSign is null, "Noise protection was bypassed.");
        edge.Presence = .80f;
        Check(!FlatHandEvidence.NeedsConfirmation(edge, Width, Height, 0), "Retried a noisy edge pose.");
        for (int finger = 5; finger <= 17; finger += 4)
            Reject(h => h.Landmarks[(finger + 3) * 3] = h.Landmarks[finger * 3]);
        CheckNetwork();
        CheckSweep();
        CheckTogether();
        Console.WriteLine("PASS flat palm and open claw separation, mirrored lanes, three heights, three scales, two-hand motion and invalid evidence.");
    }

    private static void CheckTrackedHand(int side, int y, float scale, string name)
    {
        var hand = LevelHand(side, y, scale);
        bool Down() => FlatHandEvidence.PointsDown(hand, Width, Height, side);
        bool SameSign()
        {
            var frame = new HandFrame();
            frame.Set(hand, Width, Height, side);
            return frame.SignName == name && !frame.ClawOpen &&
                HandFrame.Shape(hand, Width, Height, side).ExclusiveSign == name;
        }
        // A shorter but fully extended little finger, with its knuckle near the wrist.
        void LittleFinger(float start, float step)
        {
            for (int j = 0; j < 4; j++)
                hand.Landmarks[3 * (17 + j)] = 640 + (side == 0 ? -1 : 1) * scale * (start + j * step);
        }
        LittleFinger(64, 18);
        hand.PalmScores = new(6, 6);
        Check(!Down(), "One pair alone accepted a short finger.");
        hand.SweepScores = new(6, 6);
        Check(Down() && SameSign(), "An extended little finger failed the close-view check.");
        hand.Handedness = side == 0 ? .4f : .6f;
        Check(!Down(), "A weak side vote and a short finger cannot confirm each other.");
        hand.Handedness = side == 0 ? .1f : .9f;
        hand.PalmScores = new(6, 3);
        Check(!Down(), "A divided base pair accepted a short finger.");
        hand.PalmScores = new(6, 6);
        hand.TrackId = 0;
        Check(!Down(), "A short finger established its own track.");
        hand.TrackId = 1;
        LittleFinger(88, 10);
        Check(!Down(), "A short reach relative to the knuckle passed.");
        LittleFinger(50, 18);
        Check(!Down(), "A collapsed little finger passed.");

        hand = LevelHand(side, y, scale);
        hand.Handedness = side == 0 ? .4f : .6f;
        hand.PalmScores = hand.SweepScores = new(7, 7);
        Check(Down() && SameSign() && !FlatHandEvidence.SuitableForReview(hand, Width, Height, side),
            "A tracked side vote failed or contaminated the crop check.");
        hand.TrackId = 0;
        Check(!Down(), "Weak handedness created its own lane.");
        hand.TrackId = 1;
        hand.SweepScores = new(7, 5);
        Check(!Down(), "Divided sweep evidence rescued an uncertain lane.");
        hand.SweepScores = new(7, 7);
        hand.Handedness = .5f;
        Check(!Down(), "A tied vote supplied a side.");
        hand.Handedness = side == 0 ? .55f : .45f;
        Check(!Down(), "The track overruled the opposite side.");
    }

    private static void CheckNetwork()
    {
        var hand = LevelHand(0, 360, 1);
        var left = PalmNetworks.Evaluate(hand, 0);
        var right = PalmNetworks.Evaluate(LevelHand(1, 150, .75f), 1);
        Check(left != default && Math.Abs(left.First - right.First) < .001f &&
            Math.Abs(left.Second - right.Second) < .001f, "Scores changed under reflection, translation or scaling.");
        Check(!new PalmNetworks.Scores(6, -4).Supports && !new PalmNetworks.Scores(-6, 4).Opposes(.9f),
            "One network decided the pose alone.");
        var frame = new HandFrame();
        hand.PalmScores = new(-5, -5);
        frame.Set(hand, Width, Height, 0);
        Check(frame.SignName is null && !frame.ClawOpen && !frame.ClawClosed &&
            HandFrame.Shape(hand, Width, Height, 0).UnassignedSideHand,
            "Rejecting a palm exposed a competing sign.");
        hand.PalmScores = new(5, 5);
        hand.Presence = .89f;
        frame.Set(hand, Width, Height, 0);
        var copy = new HandFrame();
        frame.CopyTo(copy);
        var sample = AppController.Sample(GestureObservedHand.From(copy));
        Check(sample.PossiblePalmDown && sample.Unclear && sample.Sign is null &&
            !GestureHandCondition.Matches(sample, HandFrame.LeftPalmDown) &&
            !GestureHandCondition.Sustains(sample, HandFrame.LeftPalmDown, .55f),
            "A weak network vote started or held a sign.");
        frame.Clear();
        frame.CopyTo(copy);
        Check(!GestureObservedHand.From(copy).PossiblePalmDown, "A stale vote survived frame reuse.");
        hand.Landmarks[13] = float.NaN;
        Check(PalmNetworks.Evaluate(hand, 0) == default, "A corrupt joint reached the networks.");
        hand.Clear();
        Check(hand.PalmScores == default && PalmNetworks.Evaluate(hand, 1) == default,
            "A missing hand kept an earlier vote.");
        hand = LevelHand(0, 300, 1);
        Array.Copy(hand.Landmarks, 0, hand.Landmarks, 27, 3);
        Check(PalmNetworks.Evaluate(hand, 0) == default && PalmNetworks.Evaluate(hand, -1) == default,
            "A zero-length palm or unknown side reached the networks.");
    }

    private static void CheckSweep()
    {
        var left = LevelHand(0, 360, 1);
        var right = LevelHand(1, 150, .75f);
        static bool Same(PalmNetworks.Scores a, PalmNetworks.Scores b) =>
            a != default && Math.Abs(a.First - b.First) < .001f && Math.Abs(a.Second - b.Second) < .001f;
        Check(Same(PalmNetworks.Sweep(left, 0), PalmNetworks.Sweep(right, 1)) &&
            Same(PalmNetworks.Sweep(left, 0, true), PalmNetworks.Sweep(right, 1, true)) &&
            Same(PalmNetworks.OpenGap(left, 0), PalmNetworks.OpenGap(right, 1)) &&
            Same(PalmNetworks.OpenGap(left, 0, true), PalmNetworks.OpenGap(right, 1, true)) &&
            Same(PalmNetworks.Background(left, 0), PalmNetworks.Background(right, 1)),
            "Palm scores depend on camera position, scale or mirroring.");
        foreach (int side in new[] { 0, 1 })
        {
            var borderline = LevelHand(side, 360, 1);
            borderline.PalmScores = borderline.SweepScores = new(6, 6);
            bool Confirms() => FlatHandEvidence.ConfirmsOpenGap(borderline, side);
            Check(!FlatHandEvidence.ConfirmsOpenGap(borderline, 1 - side),
                "A mirrored hand claimed the other lane.");
            borderline.Presence = .89f;
            Check(!Confirms(), "An unclear crop resolved a tilt.");
            borderline.Presence = .93f;
            borderline.SweepScores = new(6, 5);
            Check(!Confirms(), "A borderline tilt overrode a split sweep vote.");
            borderline.Presence = .98f;
            borderline.TrackId = 0;
            Check(!Confirms(), "An unassigned crop resolved a tilt.");
        }
        left.PalmScore = .52f;
        left.PalmScores = PalmNetworks.Evaluate(left, 0);
        Check(!HandTracker.ReviewOutput(left, 0, Width, Height) && left.HasHand && left.SweepScores != default,
            "A low detector score hid a real hand.");
        left.CopyTo(right);
        Check(right.SweepScores == left.SweepScores, "The primary hand lost the sweep evidence.");
        right.Clear();
        Check(right.SweepScores == default, "Sweep scores leaked to the next picture.");
        left.Landmarks[1] = float.NaN;
        Check(PalmNetworks.Sweep(left, 0) == default && PalmNetworks.Background(left, 0) == default &&
            PalmNetworks.OpenGap(left, 0) == default && PalmNetworks.OpenGap(right, 1) == default,
            "Invalid joints reached additional networks.");
    }

    private static void CheckTogether()
    {
        var sequence = new GestureStateMachine { LockMilliseconds = 25, TimeWindowSeconds = .5 };
        var state = sequence.AddState(HandFrame.LeftPalmDown, HandFrame.RightPalmDown, 80, 0);
        state.LeftHoldMilliseconds = state.RightHoldMilliseconds = 100;
        state.IsFinish = true;
        var gesture = new GestureDefinition
        {
            Id = Guid.NewGuid(), Name = "Flat palms", Sequence = sequence,
            MinimumConfidence = .55f, Enabled = true, Action = GestureDesktopAction.None
        };
        var runtime = new GestureRuntime();
        runtime.Configure([gesture]);
        var frame = new HandFrame();
        int Hits(bool fan, bool weak)
        {
            runtime.Reset();
            int hits = 0;
            for (int i = 0; i < 12; i++)
            {
                // The same sign moves vertically on consecutive pictures.
                GestureHandSample Sample(int side)
                {
                    var hand = LevelHand(side, 290 + i * 4, 1);
                    if (side == 0 && fan) hand.Landmarks[20 * 3 + 1] += 16;
                    if (side == 1 && weak) hand.Presence = .89f;
                    frame.Set(hand, Width, Height, side);
                    return AppController.Sample(GestureObservedHand.From(frame));
                }
                long ms = 1000 + 50 * i;
                if (runtime.Process(new GestureFrame(i + 1, ms, Sample(0), Sample(1), true, false, ms * 10000))
                    .Completion is not null) hits++;
            }
            return hits;
        }
        Check(Hits(false, false) == 1 && Hits(true, false) == 0 && Hits(false, true) == 0,
            "Both hands must agree through the hold, with no repeat while moving.");
    }

    // A synthetic hand with parallel fingers and a thumb below the index.
    private static HandObservation LevelHand(int side, int y, float scale)
    {
        var hand = new HandObservation { HasHand = true, TrackId = side + 1, Presence = .96f, Handedness = side == 0 ? .1f : .9f };
        hand.Ready[0] = .90f;
        hand.Ready[2] = .10f;
        void Point(int index, float along, float down, float depth)
        {
            hand.Landmarks[3 * index] = 640 + (side == 0 ? -1 : 1) * scale * along;
            hand.Landmarks[3 * index + 1] = y + scale * down;
            hand.Landmarks[3 * index + 2] = depth * scale;
        }
        Point(0, 0, 0, 0);
        Point(1, 40, 0, 18);
        Point(2, 75, 5, 40);
        Point(3, 108, 15, 62);
        Point(4, 141, 25, 80);
        for (int digit = 0; digit < 4; digit++)
        for (int joint = 0; joint < 4; joint++)
        {
            float along = 100 - digit * 4 + (35 - digit * 2) * joint;
            Point(5 + 4 * digit + joint, along, -12 + 11 * digit + (10 - 2 * digit) * joint, 9 - 5 * digit);
        }
        return hand;
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
