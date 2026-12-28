// Tlachihuani — Angela López Mendoza · XAIHT
// Synthetic camera-space landmarks only.
using System.Numerics;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Training;
using HandGI.Core.Vision;

internal static class SideHandChecks
{
    private const int Width = 1280, Height = 720;

    internal static void Run()
    {
        foreach (int side in new[] { 0, 1 })
        {
            var hand = Pose(side);
            string sign = side == 0 ? HandFrame.LeftSideHand : HandFrame.RightSideHand;
            Check(SideHandEvidence.Side(hand, Width, Height) == side, $"Wrong anatomical side for {sign}.");
            var fragment = Pose(1 - side);
            fragment.TrackId = 0;
            fragment.Presence = .6f;
            for (int j = 0; j < 21; j++)
            {
                fragment.Landmarks[j * 3] = Width / 2f;
                fragment.Landmarks[j * 3 + 1] = Height / 2f - (j == 0 ? 133 : 177);
            }
            Check(SideHandEvidence.IsFingerFragment(fragment, hand, Width, Height), "A fingertip echo created a second hand.");
            fragment.Presence = .95f;
            Check(!SideHandEvidence.IsFingerFragment(fragment, hand, Width, Height), "A clear second hand was dropped.");
            fragment.Presence = .6f;
            fragment.TrackId = 2;
            Check(!SideHandEvidence.IsFingerFragment(fragment, hand, Width, Height), "A tracked second hand was dropped.");
            fragment.TrackId = 0;
            fragment.Landmarks[0] += 100;
            Check(!SideHandEvidence.IsFingerFragment(fragment, hand, Width, Height), "An independent wrist was dropped.");
            var frame = new HandFrame();
            foreach (int lane in new[] { side, -1, 1 - side })
            {
                string? expected = lane == side ? sign : null;
                frame.Set(hand, Width, Height, lane);
                var shape = HandFrame.Shape(hand, Width, Height, lane);
                Check(frame.SignName == expected && shape.SideSign == expected &&
                    frame.Confidence == (expected is null ? 0 : 1), $"Unexpected winner for {sign} in lane {lane}.");
                Check(!frame.OpenShape && !frame.FistShape && frame.NamedSign is null &&
                    !frame.ClawOpen && !frame.ClawClosed && !frame.ClawOpenHeld && !frame.ClawClosedHeld &&
                    frame.Corner == WindowCorner.None && frame.CornerHeld == WindowCorner.None &&
                    !shape.ClawOpen && !shape.ClawClosed && shape.TiltedSign is null,
                    $"Competing sign or hold for {sign} in lane {lane}.");
                foreach (var ready in ReadyGestures.All)
                    Check(GestureFusion.ReadyScore(ready, hand.Ready, shape) == (ready.Name == expected ? 1 : 0),
                        $"Wrong static score for {ready.Name} against {sign} in lane {lane}.");
            }

            void Reject(HandObservation candidate, string reason)
            {
                Check(SideHandEvidence.Side(candidate, Width, Height) == -1, $"{sign} accepted {reason}.");
            }
            hand.Presence = .5f;
            Reject(hand, "weak presence");
            Array.Clear(hand.Ready);
            hand.Ready[3] = 1; // Even a classifier certain about a fist cannot rescue a weak hand.
            frame.Set(hand, Width, Height, side);
            Check(frame.HasHand && frame.SignName is null && frame.NamedSign is null &&
                frame.Confidence == 0 && GestureObservedHand.From(frame).Unclear, "Blur published a sign.");
            Reject(Pose(side, degrees: 40), "inclined fingers");
            Reject(Pose(side, span: 72), "wide knuckles and fingertips");
            Reject(Pose(side, depth: 0), "flat depth");
            Reject(Pose(side, depth: -30), "the index edge facing the camera");
            hand = Pose(side);
            hand.Landmarks[4 * 3] = hand.Landmarks[5 * 3];
            Reject(hand, "an ambiguous thumb direction");
            hand = Pose(side);
            Array.Copy(hand.Landmarks, 13 * 3, hand.Landmarks, 16 * 3, 3);
            Reject(hand, "a curled ring finger");
            hand = Pose(side);
            hand.Landmarks[12 * 3 + 1] = -1;
            Reject(hand, "an out-of-frame fingertip");
            hand = Pose(side);
            hand.Landmarks[8 * 3 + 2] = float.NaN;
            Reject(hand, "a non-finite depth");
        }
        Console.WriteLine("PASS Side hands, anatomical lanes, competing signs and invalid edge poses.");
        CheckOtherSigns();
    }

    // The classifier rows are controlled inputs. Exercise the joint gates, including a
    // turn away from a side hand on the same track, independently of image acquisition.
    private static void CheckOtherSigns()
    {
        var random = new Random(2712);
        var frame = new HandFrame();
        var seen = new HashSet<string>();
        int negatives = 0;
        foreach (int side in new[] { 0, 1 })
        {
            HandObservation Render(SyntheticHands.Pose pose, int label, bool jitter = false)
            {
                var hand = new HandObservation { HasHand = true, TrackId = side + 1, Presence = 1, Handedness = side };
                var pixels = SyntheticHands.Render(pose, random, Width, Height, jitter);
                if (side == 0)
                    for (int i = 0; i < pixels.Length; i += 3) pixels[i] = Width - pixels[i];
                pixels.CopyTo(hand.Landmarks, 0);
                hand.Ready[label] = 1;
                return hand;
            }

            void Verify(HandObservation hand, string expected)
            {
                frame.Set(Pose(side), Width, Height, side);
                frame.Set(hand, Width, Height, side);
                var sample = AppController.Sample(GestureObservedHand.From(frame));
                var shape = HandFrame.Shape(hand, Width, Height, side);
                Check(!shape.UnassignedSideHand && shape.SideSign is null && !GestureHandCondition.IsSideHand(frame.SignName),
                    $"Side hand stole {expected} on lane {side}.");
                foreach (string profile in new[] { HandFrame.LeftSideHand, HandFrame.RightSideHand })
                    Check(!GestureHandCondition.Matches(sample, profile) &&
                        !GestureHandCondition.Sustains(sample, profile, GestureRuntime.DefaultMinimumConfidence),
                        $"{profile} started or remained locked on {expected}.");
                var ready = ReadyGestures.All.Single(r => r.Name == expected);
                Check(GestureHandCondition.Matches(sample, expected) && GestureFusion.ReadyScore(ready, hand.Ready, shape) > 0,
                    $"Lost {expected} on lane {side} after a side hand.");
                seen.Add(expected);
            }

            Verify(Render(SyntheticHands.ClosedFist, 3), "Closed fist");
            Verify(Render(SyntheticHands.ThumbUp, 2), "Thumb up");
            Verify(Render(SyntheticHands.ThumbDown, 1), "Thumb down");
            Verify(Render(SyntheticHands.Victory, 5), "Peace and love");
            var palm = SyntheticHands.OpenPalm;
            var back = palm with { Yaw = 180 };
            Verify(Render(palm, ReadyGestures.OpenPalmLabel), "Open hand");
            Verify(Render(back, ReadyGestures.OpenPalmLabel), HandFrame.BackOfHand);
            Verify(PalmDirectionChecks.Pose(side, true), side == 0 ? HandFrame.LeftPalmUp : HandFrame.RightPalmUp);
            Verify(PalmDirectionChecks.Pose(side, false), side == 0 ? HandFrame.LeftPalmDown : HandFrame.RightPalmDown);
            foreach (int angle in new[] { -45, 45 })
            {
                Verify(Render(palm with { Roll = angle }, ReadyGestures.OpenPalmLabel),
                    side == 0 ? HandFrame.LeftTiltedPalm : HandFrame.RightTiltedPalm);
                Verify(Render(back with { Roll = angle }, ReadyGestures.OpenPalmLabel),
                    side == 0 ? HandFrame.LeftTiltedBack : HandFrame.RightTiltedBack);
            }
            var claw = Render(palm, 0);
            Verify(claw, GestureHandCondition.ClawOpen);
            Array.Copy(claw.Landmarks, 4 * 3, claw.Landmarks, 8 * 3, 3); // index touches thumb
            Verify(claw, GestureHandCondition.ClawClosed);
            var corner = SyntheticHands.PointingUp with
            {
                Roll = -90, ThumbAbduction = SyntheticHands.ThumbUp.ThumbAbduction, ThumbFlex = SyntheticHands.ThumbUp.ThumbFlex
            };
            Verify(Render(corner, 1), side == 0 ? GestureHandCondition.FrontLeftFrame : GestureHandCondition.FrontRightFrame);
            Verify(Render(corner with { Yaw = 180 }, 2), side == 0 ? GestureHandCondition.BackLeftFrame : GestureHandCondition.BackRightFrame);

            // A narrow silhouette is insufficient. Include edge-on hands with at
            // least one bent finger, even with a confident Open hand classifier row.
            foreach (var pose in new[] { SyntheticHands.ClosedFist, SyntheticHands.ThumbUp, SyntheticHands.ThumbDown,
                SyntheticHands.Victory, SyntheticHands.PointingUp, SyntheticHands.ILoveYou, SyntheticHands.PinkyUp, SyntheticHands.ThreeFingers })
            foreach (int yaw in new[] { -90, -70, 70, 90 })
            for (int i = 0; i < 12; i++)
            {
                var candidate = Render(pose with { Yaw = yaw }, ReadyGestures.OpenPalmLabel, jitter: true);
                Check(SideHandEvidence.Side(candidate, Width, Height) == -1,
                    $"Unexpected side on {pose.Name}, lane {side}, yaw {yaw}, sample {i}.");
                negatives++;
            }
        }
        Check(seen.SetEquals(ReadyGestures.All.Where(r => r.Source != ReadySignSource.SideHand).Select(r => r.Name)),
            "Missing a built-in sign in the side-hand transition checks.");
        Console.WriteLine($"PASS Side-hand transitions to {seen.Count} other signs and {negatives} jittered negative poses.");
    }

    private static HandObservation Pose(int side, float degrees = 0, float span = 10, float depth = 30)
    {
        var hand = new HandObservation { HasHand = true, TrackId = side + 1, Presence = 1, Handedness = side };
        hand.Ready[ReadyGestures.OpenPalmLabel] = 1; // Force a competing classifier winner.
        var rotation = Matrix3x2.CreateRotation(degrees * MathF.PI / 180);
        void Point(int joint, float x, float y, float z)
        {
            var pixel = Vector2.Transform(new Vector2(side == 1 ? x : -x, y), rotation);
            hand.Landmarks[joint * 3] = Width / 2 + pixel.X;
            hand.Landmarks[joint * 3 + 1] = Height / 2 + pixel.Y;
            hand.Landmarks[joint * 3 + 2] = z;
        }
        Point(0, 0, 0, 0);
        for (int i = 1; i <= 4; i++) Point(i, i * 8.75f, -i * 20, i * depth / 8);
        for (int finger = 0; finger < 4; finger++)
        {
            float offset = .5f - finger / 3f;
            for (int joint = 0; joint < 4; joint++)
                Point(5 + finger * 4 + joint, span * offset, -100 - joint * 26, depth * offset);
        }
        return hand;
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
