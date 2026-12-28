// Tlachihuani — Angela López Mendoza · XAIHT
// Camera-off checks from synthetic joint coordinates through the live observation path.
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Vision;

internal static class GripPointChecks
{
    private const int Width = 1000, Height = 600;
    private static readonly GestureHandSample Gone = new(false, 0, null, 0, 0, 0);

    internal static int Run()
    {
        try
        {
            CheckClaw();
            CheckFrames();
            CornerRetentionChecks.Run();
            CheckEveryMoveLock();
            GripMotionChecks.Run();
            GripPhysicsChecks.Run();
            Console.WriteLine("PASS locked contact points from joints, mirroring, reach, filtering, release and fallback. Camera OFF.");
            return 0;
        }
        catch (Exception error) { Console.WriteLine($"FAIL grip contacts: {error}"); return 1; }
    }

    private static HandObservation Hand((int X, int Y)[] joints, bool right = true)
    {
        var hand = new HandObservation { HasHand = true, TrackId = right ? 2 : 1, Presence = .99f, Handedness = right ? 1 : 0 };
        for (int i = 0; i < 21; i++)
        {
            hand.Landmarks[i * 3] = joints[i].X;
            hand.Landmarks[i * 3 + 1] = joints[i].Y;
        }
        return hand;
    }

    private static GestureHandSample Sample(HandObservation observation)
    {
        var hand = new HandFrame();
        hand.Set(observation, Width, Height, observation.Handedness > .5f ? 1 : 0);
        var copy = new HandFrame();
        hand.CopyTo(copy);
        hand.Clear();
        Require(hand.ClawPoint is null && hand.CornerPoint is null, "A cleared hand retained a contact.");
        var observed = GestureObservedHand.From(copy);
        copy.Clear();
        return AppController.Sample(observed);
    }

    private static void CheckClaw()
    {
        var hand = Hand([
            (300, 460), (270, 420), (230, 350), (210, 270), (220, 202),
            (250, 320), (219, 253), (211, 198), (240, 198),
            (290, 310), (290, 250), (290, 205), (290, 160),
            (320, 320), (320, 265), (320, 220), (320, 180),
            (350, 330), (350, 275), (350, 240), (350, 200)
        ]);
        var closed = Sample(hand);
        Require(closed.ClawClosed && closed.ClawPoint.HasValue, "Synthetic claw did not reach the coordinator.");
        var done = new GestureCompletion(Guid.NewGuid(), Guid.NewGuid(), "Move", GestureDesktopAction.MoveWindow,
            Guid.NewGuid(), GestureHandCondition.Indifferent, GestureHandCondition.ClawClosed, 0, 2, RightLock: true);
        var frame = new GestureFrame(1, 1000, Gone, closed);
        var tracker = new GrabTracker(done, frame);
        CheckPoint(tracker, .77, 200d / Height);
        CheckPoint(new GrabTracker(done, frame with { Mirror = false }), .23, 200d / Height);
        var room = closed.ClawRoom!.Value;
        var limits = tracker.Limits!.Value;
        Require(Near(limits.Left, .77 - room.Right) && Near(limits.Right, .77 + room.Left) &&
            Near(limits.Top, 200d / Height - room.Up) && Near(limits.Bottom, 200d / Height + room.Down),
            "The camera room was measured around a different point.");

        // Keep the palm still. Moving only the two fingertips must move the held window.
        hand.Landmarks[4 * 3] += 60;
        hand.Landmarks[8 * 3] += 60;
        var moved = Sample(hand);
        Require(moved.CenterX == closed.CenterX && moved.CenterY == closed.CenterY, "The fixture moved the palm.");
        Require(tracker.Update(new(2, 1033, Gone, moved)) == GrabHold.Held && Near(tracker.Position.X, .71) && tracker.Mapped.X < CameraReach.Normalize((.77, 200d / Height), limits).X,
            "Fingertip movement did not pass through the motion filter.");
        var last = tracker.Mapped;
        hand.Landmarks[8 * 3] = Width;
        var cropped = Sample(hand);
        Require(cropped.ClawPoint is null && tracker.Update(new(3, 1066, Gone, cropped)) == GrabHold.Lost &&
            tracker.Mapped == last, "A cropped fingertip moved the grip.");
        hand.Landmarks[8 * 3] = 430;
        Require(tracker.Update(new(4, 1099, Gone, Sample(hand))) == GrabHold.Slipping && tracker.Mapped == last,
            "The opening fingers pulled the window.");

        CheckPoint(new GrabTracker(done, frame with { Right = closed with { ClawPoint = null } }), 1 - closed.CenterX, closed.CenterY);
        CheckPoint(new GrabTracker(done with { RightSign = "Thumb up" }, frame), 1 - closed.CenterX, closed.CenterY);
    }

    private static void CheckFrames()
    {
        (int X, int Y)[] joints =
        [
            (200, 148), (220, 176), (248, 202), (270, 228), (282, 256),
            (306, 164), (348, 168), (376, 166), (400, 166),
            (302, 138), (338, 124), (310, 130), (286, 136),
            (290, 114), (318, 100), (294, 110), (274, 120),
            (272, 96), (296, 80), (286, 88), (276, 98)
        ];
        var right = Sample(Hand(joints));
        var left = Sample(Hand(joints.Select(p => (Width - p.X, Height - p.Y)).ToArray(), right: false));
        Require(right.Corner == WindowCorner.UpperRight && left.Corner == WindowCorner.LowerLeft, "The opposite frame fixture is invalid.");
        var frame = new GestureFrame(1, 1000, left, right);
        var done = new GestureCompletion(Guid.NewGuid(), Guid.NewGuid(), "Resize", GestureDesktopAction.ResizeWindow,
            Guid.NewGuid(), GestureHandCondition.BackLeftFrame, GestureHandCondition.FrontRightFrame, 1, 2, LeftLock: true, RightLock: true);
        CheckPoint(new GrabTracker(done with { RightLock = false }, frame, paired: true), .306, 436d / Height);
        CheckPoint(new GrabTracker(done with { LeftLock = false }, frame, paired: true), .694, 164d / Height);
        var faint = Hand(joints);
        faint.Presence = .65f;
        var held = Sample(faint);
        Require(held.Corner == WindowCorner.None && held.CornerHeld == WindowCorner.UpperRight &&
            held.CornerPoint.HasValue && held.CornerPoint == right.CornerPoint, "A weaker hold changed the contact landmark.");
    }

    private static void CheckEveryMoveLock()
    {
        using var preview = new GestureActionPreview();
        const string ignore = GestureHandCondition.Indifferent;
        int checks = 0;
        foreach (bool right in new[] { false, true })
        foreach (string sign in GestureStateMachine.Signs.Where(s => GestureHandCondition.Suits(s, right)))
        foreach (int x in new[] { 0, 1 })
        foreach (int y in new[] { 0, 1 })
        {
            // The tracked contact reaches the usable camera edge with the hand still in view.
            var room = new FrameRoom((1 - x) * .8f, y * .8f, x * .8f, (1 - y) * .8f);
            var hand = Pose(sign, right ? 2 : 1, x == 0 ? .9f : .1f, y == 0 ? .1f : .9f, room);
            if (right) Check(ignore, sign, Gone, hand, x, y);
            else Check(sign, ignore, hand, Gone, x, y);
        }

        // Both locks on Move use the contact midpoint. Opposite frames belong to Resize.
        var signs = GestureStateMachine.Signs.Where(s => GestureHandCondition.Corner(s) == WindowCorner.None).ToArray();
        foreach (string left in signs.Where(s => GestureHandCondition.Suits(s, rightHand: false)))
        foreach (string right in signs.Where(s => GestureHandCondition.Suits(s, rightHand: true)))
            Check(left, right, Pose(left, 1, .68f, .35f), Pose(right, 2, .18f, .4f), .57, .375);
        Console.WriteLine($"PASS {checks} first-frame Move placements across all lock signs and legal hand pairs.");

        void Check(string left, string right, GestureHandSample a, GestureHandSample b, double x, double y)
        {
            var definition = GestureRuntimeChecks.Definition((left, right));
            definition.Action = GestureDesktopAction.MoveWindow;
            var stage = definition.Sequence.States.Single();
            stage.LeftLock = left != ignore;
            stage.RightLock = right != ignore;
            var runtime = new GestureRuntime();
            runtime.Configure([definition]);
            var frame = new GestureFrame(1, 1000, a, b, Mirror: true);
            runtime.Process(frame);
            frame = frame with { Sequence = 2, TimestampMilliseconds = 1000 + GestureRuntime.DwellMilliseconds };
            var result = runtime.Process(frame);
            Require(result.Completion is { Holds: true }, $"No lock for {left} / {right}: {result.Status}.");
            preview.Complete(definition.Action, frame, result.Completion);
            var point = preview.SampleCorner;
            Require(preview.Holding && Near(point.X, x) && Near(point.Y, y),
                $"First lock for {left} / {right} placed the upper-left at {point}, expected ({x}, {y}).");
            // Turn a side hand forward or flip a horizontal palm on the same track.
            if ((GestureHandCondition.IsExclusivePose(left) && right == ignore) ||
                (GestureHandCondition.IsExclusivePose(right) && left == ignore))
            {
                var held = new GrabTracker(result.Completion!, frame);
                long start = frame.TimestampMilliseconds;
                bool isLeft = right == ignore;
                GestureFrame Turn(long sequence, long ms)
                {
                    string turned = (isLeft ? left : right) switch
                    {
                        GestureHandCondition.LeftPalmUp => GestureHandCondition.LeftPalmDown,
                        GestureHandCondition.LeftPalmDown => GestureHandCondition.LeftPalmUp,
                        GestureHandCondition.RightPalmUp => GestureHandCondition.RightPalmDown,
                        GestureHandCondition.RightPalmDown => GestureHandCondition.RightPalmUp,
                        _ => "Open hand"
                    };
                    var palm = Pose(turned, isLeft ? 1 : 2, .5f, .5f) with
                        { Upright = turned == "Open hand", PalmFacing = turned == "Open hand", OpenShape = turned == "Open hand" };
                    return new(sequence, start + ms, isLeft ? palm : Gone, isLeft ? Gone : palm);
                }
                Require(held.Update(frame with { Sequence = 3, TimestampMilliseconds = start + 30 }) == GrabHold.Held &&
                    held.Update(Turn(4, 60)) == GrabHold.Slipping &&
                    held.Update(Turn(5, 60 + GrabTracker.ReleaseMilliseconds)) == GrabHold.Released,
                    $"Turning the palm did not release the window lock for {left} / {right}.");
            }
            checks++;
        }

        static GestureHandSample Pose(string sign, long id, float x, float y, FrameRoom? room = null)
        {
            bool joint = GestureHandCondition.IsJointSign(sign);
            bool claw = GestureHandCondition.IsClaw(sign);
            var corner = GestureHandCondition.Corner(sign);
            return new(true, id, joint ? null : sign, GestureHandCondition.IsExclusivePose(sign) ? 1f : .99f, joint ? .5f : x, joint ? .5f : y)
            {
                ClawClosed = sign == GestureHandCondition.ClawClosed,
                ClawOpen = sign == GestureHandCondition.ClawOpen,
                Corner = corner, CornerHeld = corner,
                ClawPoint = claw ? (x, y) : null, CornerPoint = corner != WindowCorner.None ? (x, y) : null,
                HandRoom = joint ? null : room, ClawRoom = claw ? room : null, CornerRoom = corner != WindowCorner.None ? room : null
            };
        }
    }

    private static void CheckPoint(GrabTracker tracker, double x, double y) =>
        Require(tracker.Anchored && Near(tracker.Position.X, x) && Near(tracker.Position.Y, y),
            $"Expected contact ({x}, {y}), received {tracker.Position}.");

    private static bool Near(double actual, double expected) => Math.Abs(actual - expected) < 1e-6;
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
