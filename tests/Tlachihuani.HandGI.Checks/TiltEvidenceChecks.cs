// Tlachihuani — Angela López Mendoza · XAIHT
// Pixel landmarks only. No camera, keyboard, windows or system volume.
using System.Numerics;
using HandGI.App;
using HandGI.Core.Audio;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Vision;
using HandGI.Core.SelfTest;

internal static class TiltEvidenceChecks
{
    private const int Width = 1280, Height = 720;

    internal static void Run()
    {
        foreach (var (side, back, tilted) in new[]
        {
            (0, false, HandFrame.LeftTiltedPalm), (0, true, HandFrame.LeftTiltedBack),
            (1, false, HandFrame.RightTiltedPalm), (1, true, HandFrame.RightTiltedBack),
        })
        {
            string vertical = back ? HandFrame.BackOfHand : "Open hand";
            foreach (int degrees in new[] { 0, -11, 11, -13, 13, -15, 15, -17, 17, -19, 19, -23, 23, 35, -35, 67, -67, 90, -90, 125, -125, 180 })
            {
                string? expected = Math.Abs(degrees) switch { <= 11 => vertical, >= 19 and <= 90 => tilted, _ => null };
                var hand = Pose(side, back, degrees);
                foreach (var (width, height) in new[] { (Width, Height), (Height, Width) })
                {
                    var frame = new HandFrame();
                    frame.Set(hand, width, height, side);
                    var sample = AppController.Sample(GestureObservedHand.From(frame));
                    var shape = HandFrame.Shape(hand, width, height, side);
                    string description = $"{tilted} {degrees}° at {width} × {height}";
                    Check(frame.SignName == expected && frame.Ready.SequenceEqual(hand.Ready) && frame.OpenShape,
                        $"Unexpected winner, scores or shape for {description}. Got {frame.SignName}.");
                    Check(sample.Upright == (expected == vertical) && shape.Upright == (expected == vertical),
                        $"Lost orientation in the handoff for {description}.");
                    Check(expected != tilted || !frame.ClawOpen && !shape.ClawOpen && frame.ClawOpenHeld,
                        $"Tilt started a claw or changed grip hysteresis for {description}.");
                    foreach (var sign in ReadyGestures.All.Where(r => r.Label == ReadyGestures.OpenPalmLabel || r.Source == ReadySignSource.Tilt))
                    {
                        bool match = expected == sign.Name;
                        Check(GestureHandCondition.Matches(sample, sign.Name) == match &&
                            (GestureFusion.ReadyScore(sign, hand.Ready, shape) > 0) == match,
                            $"Statics or Dynamics mismatch for {description} against {sign.Name}.");
                    }
                    if (expected != vertical)
                        Check(frame.NamedSign is null && frame.OpenPalmGeometrySupport == 0 &&
                            !GestureHandCondition.Sustains(sample, vertical, .55f),
                            $"Rotated shape kept a vertical lock for {description}.");
                    var copy = new HandFrame();
                    frame.CopyTo(copy);
                    Check(copy.Upright == frame.Upright && copy.SignName == expected, $"Copy lost {description}.");
                    copy.Clear();
                    Check(copy.Upright is null && copy.SignName is null, $"Clear retained {description}.");
                }
            }

            // Orientation must be measured even when the model has no open-handed winner.
            var none = Pose(side, back, 45);
            Array.Clear(none.Ready);
            none.Ready[0] = 1;
            var report = new HandFrame();
            report.Set(none, Width, Height, side);
            Check(report.SignName == tilted && report.Confidence == 1 && report.Ready[0] == 1,
                $"A classifier result of None masked {tilted}.");
        }
        var tracking = SelfTests.CheckTwoHandTracking();
        Check(tracking.Outcome == SelfTestOutcome.Pass, tracking.Detail);
        CheckDepthCues();
        RejectInvalidHands();
        CheckReplacementAndHold();
        foreach (float confidence in new[] { .509f, .53f, .61f, .95f })
        foreach (string sign in new[] { "Open hand", "Closed fist" })
        {
            var frame = new HandFrame();
            frame.Set(RightClosePose(sign, confidence), 640, 480, 1);
            Check(frame.SignName == sign && frame.Confidence == confidence, "Close fixture changed its requested score.");
        }
        Console.WriteLine("PASS Four tilted signs and upright hands, aspect ratio, missing and bent digits, learned replacements and immediate release.");
    }

    private static void CheckDepthCues()
    {
        foreach (int side in new[] { 0, 1 })
        foreach (bool back in new[] { false, true })
        foreach (int angle in new[] { -60, 0, 60 })
        {
            var hand = Pose(side, back, angle);
            hand.Handedness = .5f;
            TiltEvidence.RefineSide(hand, Width, Height);
            Check(hand.Handedness == .5f, "Flat depth was used to invent a side.");
            hand.Landmarks[5] = hand.Landmarks[8] = back ? 6 : -6;
            hand.Landmarks[29] = hand.Landmarks[41] = back ? -1 : 1;
            TiltEvidence.RefineSide(hand, Width, Height);
            Check(TwoHandIdentityTracker.AnatomicalSide(hand.Handedness) == (angle == 0 ? -1 : side),
                "A mirrored, rotated or upright hand used the wrong depth evidence.");
            hand.Handedness = side == 0 ? .99f : .01f;
            TiltEvidence.RefineSide(hand, Width, Height);
            Check(TwoHandIdentityTracker.AnatomicalSide(hand.Handedness) == 1 - side, "Replaced a confident side.");
        }
        Check(TiltEvidence.DepthFacing(-.1f, -.04f) == 0 && TiltEvidence.DepthFacing(.1f, .04f) == 0 &&
            TiltEvidence.DepthFacing(float.NaN, .03f) == 0, "Inconsistent depth was accepted.");
    }

    private static void RejectInvalidHands()
    {
        void Reject(HandObservation hand, string reason, int side = 0)
        {
            var frame = new HandFrame();
            frame.Set(hand, Width, Height, side);
            var shape = HandFrame.Shape(hand, Width, Height, side);
            Check(frame.SignName is null && frame.NamedSign is null && !shape.Upright && shape.TiltedSign is null,
                $"Invalid hand accepted for {reason}.");
        }
        Reject(Pose(0, false, 60), "unknown side", -1);
        var tucked = Pose(0, false, 60);
        Array.Copy(tucked.Landmarks, 5 * 3, tucked.Landmarks, 4 * 3, 3);
        Reject(tucked, "tucked thumb");
        foreach (int angle in new[] { 0, 55 })
        {
            var hand = Pose(0, false, angle);
            hand.Presence = .89f;
            Reject(hand, "low presence");
            hand = Pose(0, false, angle);
            hand.Landmarks[62] = float.NaN;
            Reject(hand, "invalid landmark");
            hand = Pose(0, false, angle);
            hand.Landmarks[12 * 3 + 1] = -1;
            Reject(hand, "clipped middle finger");
            for (int first = 5; first <= 17; first += 4)
            {
                hand = Pose(0, false, angle);
                Array.Copy(hand.Landmarks, first * 3, hand.Landmarks, (first + 3) * 3, 3);
                Reject(hand, $"folded finger {first}");
                hand = Pose(0, false, angle);
                Array.Copy(hand.Landmarks, (first + 1) * 3, hand.Landmarks, (first + 2) * 3, 3);
                Reject(hand, $"missing joint {first + 2}");
            }
        }
    }

    private static void CheckReplacementAndHold()
    {
        var model = ModelCatalog.LoadGestures();
        CheckReplacement(model, "Open hand", Pose(0, false, 0), 0,
            HandFrame.Shape(Pose(0, false, 40), Width, Height, 0));
        foreach (int side in new[] { 0, 1 })
        foreach (bool up in new[] { true, false })
        {
            string sign = side == 0
                ? up ? HandFrame.LeftPalmUp : HandFrame.LeftPalmDown
                : up ? HandFrame.RightPalmUp : HandFrame.RightPalmDown;
            CheckReplacement(model, sign, PalmDirectionChecks.Pose(side, up), side,
                HandFrame.Shape(PalmDirectionChecks.Pose(side, !up), Width, Height, side),
                HandFrame.Shape(PalmDirectionChecks.Pose(1 - side, up), Width, Height, 1 - side),
                HandFrame.Shape(Pose(side, false, 0), Width, Height, side));
        }
        Console.WriteLine("PASS taught palm directions require the same hand and facing and release immediately after a turn.");
    }

    private static void CheckReplacement(MediaPipeGestureModel model, string name, HandObservation hand, int side,
        params HandShapeSignals[] conflicts)
    {
        var profile = GestureProfile.CreateDefault();
        int index = profile.Classes.FindIndex(c => c.Name == name);
        int replacement = profile.ReplaceWithMine(index);
        var matching = HandFrame.Shape(hand, Width, Height, side);
        var embedding = model.Embed(MediaPipeGestureModel.Normalize(hand.Landmarks, Width, Height));
        var weights = new ClassifierWeights { ClassCount = 2 };
        model.Whiten(embedding, weights.Centroids);
        double norm = Math.Sqrt(weights.Centroids.Sum(v => (double)v * v));
        for (int j = 0; j < embedding.Length; j++) weights.Centroids[j] /= (float)norm;
        profile.Weights = weights;
        var fusion = new GestureFusion();
        var probs = new float[HandGraphs.MaxGestures];
        // Force the same perfect learned match on every picture. Only the measured pose changes.
        foreach (var conflict in conflicts)
        {
            fusion.Fuse(profile, model, hand.Ready, [0, 1], embedding, probs, conflict);
            Check(probs[replacement] == 0 && fusion.OwnShare == 0, $"A taught {name} bypassed the pose check for {conflict}.");
        }
        fusion.Fuse(profile, model, hand.Ready, [0, 1], embedding, probs, matching);
        Check(probs[replacement] == 1 && fusion.OwnShare == 1, $"A taught {name} was lost.");

        // Deliberately pass stale high scores with maximum hysteresis. Neither
        // the original nor its replacement may repeat or dwell after the turn.
        profile.Decision = new() { EnterFrames = 1, Smoothing = .05f, EnterThreshold = .04f, ExitThreshold = 0 };
        foreach (int sign in new[] { replacement, index })
        foreach (var conflict in conflicts)
        {
            profile.Classes[index].Enabled = sign == index;
            profile.Classes[replacement].Enabled = sign == replacement;
            Array.Clear(probs);
            probs[sign] = 1;
            var decider = new GestureDecider(profile, new Volume(), () => false);
            var active = decider.Update(true, probs, .5f, 0, 0, [], matching);
            var ended = decider.Update(true, probs, .5f, 500, 0, [], conflict);
            Check(active.ActiveClass == sign && ended.ActiveClass < 0 && ended.Smoothed[sign] == 0,
                $"A stale {name} survived the change to {conflict}.");
        }
    }

    // The two resident-service checks exercise exact classifier scores including
    // .509 at a .51 threshold. Share the rest between None and another class so
    // the special near-tie correction for None vs Open cannot raise that score.
    internal static HandObservation RightClosePose(string sign, float confidence)
    {
        var hand = Pose(1, false, 0);
        if (sign == "Closed fist")
            for (int first = 5; first <= 17; first += 4)
                Array.Copy(hand.Landmarks, first * 3, hand.Landmarks, (first + 3) * 3, 3);
        hand.Handedness = .99f;
        hand.Presence = .99f;
        Array.Clear(hand.Ready);
        hand.Ready[0] = hand.Ready[5] = (1 - confidence) / 2;
        hand.Ready[sign == "Open hand" ? ReadyGestures.OpenPalmLabel : 3] = confidence;
        return hand;
    }

    private static HandObservation Pose(int side, bool back, int degrees)
    {
        var hand = new HandObservation { HasHand = true, TrackId = side + 1, Presence = 1 };
        hand.Ready[ReadyGestures.OpenPalmLabel] = 1;
        var rotation = Matrix3x2.CreateRotation(degrees * MathF.PI / 180);
        void Point(int i, float x, float y)
        {
            if ((side == 1) != back) x = -x;
            var pixel = Vector2.Transform(new Vector2(x, y), rotation) + new Vector2(350, 350);
            hand.Landmarks[i * 3] = pixel.X;
            hand.Landmarks[i * 3 + 1] = pixel.Y;
        }
        Point(0, 0, 0);
        for (int i = 1; i <= 4; i++) Point(i, -21 * i, -10 * i);
        for (int finger = 0; finger < 4; finger++)
        for (int j = 0; j < 4; j++)
            Point(5 + 4 * finger + j, -33 + 22 * finger, -90 - (finger == 3 ? 20 : 26) * j);
        return hand;
    }

    private sealed class Volume : IVolumeSink
    {
        public float Level => .5f;
        public bool Muted => false;
        public event Action<float, bool>? Changed { add { } remove { } }
        public void SetLevel(float value) => throw new InvalidOperationException();
        public void ToggleMute() => throw new InvalidOperationException();
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
