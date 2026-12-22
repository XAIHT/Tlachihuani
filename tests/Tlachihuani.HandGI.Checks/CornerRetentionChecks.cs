// Tlachihuani — Angela López Mendoza · XAIHT
// Synthetic landmarks and timestamped observations. No camera or native input.
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Vision;

internal static class CornerRetentionChecks
{
    private static readonly GestureMotionSettings Defaults = GestureMotionSettings.Default;

    internal static void Run()
    {
        CheckProjection();
        CheckOverlap();
        CheckTwoSignMove();
        CheckTracking();
        CheckFilter();
        Console.WriteLine("PASS projected thumb evidence, overlap and release, per-sign timing, recovery, confidence and motion filters.");
    }

    // Mirror and invert the same constructed skeleton to test all four handed faces.
    private static GestureHandSample FrameSign(bool right, bool palm, int thumbX, int thumbY)
    {
        (int X, int Y)[] points =
        [
            (200, 148), (212, 170), (220, 185), (230, 200), (thumbX, thumbY),
            (306, 164), (348, 168), (376, 166), (400, 166),
            (302, 138), (338, 124), (310, 130), (286, 136),
            (290, 114), (318, 100), (294, 110), (274, 120),
            (272, 96), (296, 80), (286, 88), (276, 98)
        ];
        var hand = new HandObservation { HasHand = true, TrackId = right ? 2 : 1, Presence = .99f, Handedness = right ? 1 : 0 };
        for (int i = 0; i < points.Length; i++)
        {
            hand.Landmarks[3 * i] = right ? points[i].X : 1000 - points[i].X;
            hand.Landmarks[3 * i + 1] = palm ? points[i].Y : 600 - points[i].Y;
        }
        var read = new HandFrame();
        read.Set(hand, 1000, 600, right ? 1 : 0);
        return AppController.Sample(GestureObservedHand.From(read));
    }

    private static void CheckProjection()
    {
        foreach (bool right in new[] { false, true })
        foreach (bool palm in new[] { false, true })
        {
            var clear = FrameSign(right, palm, 282, 256);
            string sign = GestureStateMachine.Signs.Single(s => GestureHandCondition.Corner(s) == clear.Corner &&
                clear.Corner != WindowCorner.None);
            // With the thumb angled back toward the wrist, the 3D dot product
            // against the knuckles is zero, but a large signed image gap remains.
            var reaching = FrameSign(right, palm, 210, 212);
            Require(reaching.Corner == WindowCorner.None && reaching.CornerHeld == clear.Corner &&
                reaching.CornerPoint == clear.CornerPoint && !GestureHandCondition.Matches(reaching, sign) &&
                GrabTracker.Keeps(reaching, sign, .55f), $"An angled thumb either started a frame or failed to keep {sign}.");
            Require(!GrabTracker.Keeps(FrameSign(right, palm, 210, 164), sign, .55f) &&
                !GrabTracker.Keeps(FrameSign(right, palm, 210, 106), sign, .55f),
                $"A thumb on the index axis or its wrong side kept {sign}.");
        }
    }

    private static void CheckOverlap()
    {
        var a = FrameSign(false, true, 282, 256);
        var b = FrameSign(true, false, 282, 256);
        var obscured = a with { Corner = WindowCorner.None, CornerHeld = WindowCorner.None, CornerPoint = null };
        GestureFrame Frame(int ms, GestureHandSample left) => new(ms + 1, ms, left, b);
        var locked = new GestureCompletion(Guid.NewGuid(), Guid.NewGuid(), "Resize", GestureDesktopAction.ResizeWindow,
            Guid.NewGuid(), GestureHandCondition.FrontLeftFrame, GestureHandCondition.BackRightFrame, 1, 2, LeftLock: true)
        {
            LeftMotion = Defaults with { OverlapMilliseconds = 1700, PairedReleaseMilliseconds = 100, PairedReleaseFrames = 4 },
            RightMotion = Defaults with { OverlapMilliseconds = 200, PairedReleaseMilliseconds = 0, PairedReleaseFrames = 1 }
        };
        GrabTracker Start() => new(locked, Frame(0, a), paired: true);
        // A horizontal index may be reliable even as the thumb folds into its
        // shadow. The old frame must freeze, never become a fresh match.
        var uncertain = FrameSign(false, true, 210, 164);
        Require(uncertain.CornerUnsure && !GestureHandCondition.Matches(uncertain, locked.LeftSign, .55f),
            "Uncertain thumb must not start or steer a grip.");
        var recovering = Start();
        Require(recovering.Update(Frame(33, uncertain)) == GrabHold.Lost &&
            recovering.Update(Frame(1300, a with { Visible = false })) == GrabHold.Lost &&
            recovering.Update(Frame(1670, a with { TrackId = 7 })) == GrabHold.Held,
            "A thumb occlusion followed by a short tracking gap was treated as a release.");
        var custom = new GrabTracker(locked with { LeftMotion = Defaults with { PairedLossMilliseconds = 300 } },
            Frame(0, a), paired: true);
        Require(custom.Update(Frame(10, uncertain)) == GrabHold.Lost &&
            custom.Update(Frame(309, uncertain)) == GrabHold.Lost &&
            custom.Update(Frame(310, uncertain)) == GrabHold.Released,
            "Resize tracking gap did not respect this sign's deadline.");
        var tracker = Start();
        tracker.Project(Frame(0, a), null, reset: true, target: (.15, .25));
        for (int ms = 50; ms <= 1400; ms += 50)
            Require(tracker.Update(Frame(ms, obscured), covered: true) == GrabHold.Lost && tracker.Mapped == (.15, .25),
                "A brief thumb occlusion moved or released the corner.");
        Require(tracker.Update(Frame(1450, a)) == GrabHold.Held, "The original frame did not recover.");
        for (int ms = 1500; ms < 3200; ms += 50)
            Require(tracker.Update(Frame(ms, obscured), covered: true) == GrabHold.Lost, "The overlap ended early.");
        Require(tracker.Update(Frame(3200, obscured), covered: true) == GrabHold.Released, "The overlap had no deadline.");
        foreach (var released in new[] { obscured with { OpenShape = true }, obscured with { FistShape = true },
            FrameSign(false, false, 282, 256) })
        {
            var grip = Start();
            foreach (int ms in new[] { 50, 100, 150 })
                Require(grip.Update(Frame(ms, released), covered: true) == GrabHold.Slipping, "Wrong paired release sample count.");
            Require(grip.Update(Frame(200, released), covered: true) == GrabHold.Released, "Overlap hid a clear release.");
        }
        var timed = Start();
        foreach (int ms in new[] { 20, 40, 60, 80, 100 })
            Require(timed.Update(Frame(ms, obscured with { FistShape = true })) == GrabHold.Slipping, "The paired release time was ignored.");
        Require(timed.Update(Frame(120, obscured with { FistShape = true })) == GrabHold.Released, "Paired release was late.");
    }

    private static GestureCompletion Move() => new(Guid.NewGuid(), Guid.NewGuid(), "Move", GestureDesktopAction.MoveWindow,
        Guid.NewGuid(), "Thumb up", "Thumb down", 1, 2, LeftLock: true, RightLock: true);

    private static GestureFrame Both(int ms, float x = .5f) => new(ms + 1, ms,
        new(true, 1, "Thumb up", .99f, x, .5f), new(true, 2, "Thumb down", .99f, x, .5f));

    private static void CheckTwoSignMove()
    {
        var done = Move() with
        {
            LeftMotion = Defaults with { SpikeThreshold = 0, ConfidencePercent = 90, ReleaseFrames = 2, ReleaseMilliseconds = 50,
                InertiaMilliseconds = 250, MaximumGrabSeconds = 40, DisplayResponseMilliseconds = 48 },
            RightMotion = Defaults with { SpikeThreshold = 0, ConfidencePercent = 45, ReleaseFrames = 3, ReleaseMilliseconds = 0,
                MaximumGrabSeconds = 60, DisplayResponseMilliseconds = 20 }
        };
        var pair = new GrabTracker(done, Both(0));
        var a = new GrabTracker(done with { RightLock = false }, Both(0));
        var b = new GrabTracker(done with { LeftLock = false }, Both(0));
        var moved = Both(33, .3f);
        pair.Update(moved);
        a.Update(moved);
        b.Update(moved);
        Require(a.Mapped.X < b.Mapped.X && Near(pair.Mapped.X, (a.Mapped.X + b.Mapped.X) * .5) &&
            pair.Motion.MaximumGrabSeconds == 40 && pair.Motion.DisplayResponseMilliseconds == 34,
            "The two-hand center did not honor both response profiles.");
        var isolated = new GrabTracker(Move() with {
            LeftMotion = Defaults with { JitterBand = .05 },
            RightMotion = Defaults with { JitterBand = 0 }
        }, Both(0));
        var shake = Both(33) with { Left = Both(33).Left with { CenterX = .52f } };
        Require(isolated.Update(shake) == GrabHold.Held && Near(isolated.Mapped.X, .5),
            "A small left-hand shake leaked through the still right hand.");
        var missing = Both(66) with { Right = Both(66).Right with { Visible = false } };
        var duplicate = Both(99) with { Right = Both(99).Right with { TrackId = 1 } };
        Require(isolated.Update(missing) == GrabHold.Lost && isolated.Update(duplicate) == GrabHold.Lost &&
            isolated.Update(Both(132)) == GrabHold.Held,
            "One tracking identity took both hands during reacquisition.");
        var weakLeft = moved.Left with { Confidence = .6f };
        var weakRight = moved.Right with { Confidence = .6f };
        var wrongRight = moved.Right with { Sign = "Open hand" };
        Require(pair.Update(Both(60) with { Right = weakRight }) == GrabHold.Held &&
            pair.Update(Both(90) with { Left = weakLeft }) == GrabHold.Slipping &&
            pair.Update(Both(150) with { Right = wrongRight }) == GrabHold.Slipping &&
            pair.Update(Both(210) with { Left = weakLeft }) == GrabHold.Slipping &&
            pair.Update(Both(240) with { Left = weakLeft }) == GrabHold.Slipping &&
            pair.Update(Both(260) with { Left = weakLeft }) == GrabHold.Released,
            "One hand inherited the other's confidence or release history.");
        var second = new GrabTracker(done, Both(0));
        Require(second.Update(Both(30) with { Right = wrongRight }) == GrabHold.Slipping &&
            second.Update(Both(90) with { Right = wrongRight }) == GrabHold.Slipping &&
            second.Update(Both(100) with { Right = wrongRight }) == GrabHold.Released, "Right release samples ignored.");
    }

    private static void CheckTracking()
    {
        var done = Move() with
        {
            LeftLock = false,
            RightMotion = Defaults with { LostMilliseconds = 80, OutOfViewMilliseconds = 180,
                EdgeZone = .15, RecoverySpeed = 2, RecoveryIntervalMilliseconds = 10 }
        };
        GestureFrame Lost(int ms) => Both(ms) with { Right = new(false, 0, null, 0, 0, 0) };
        foreach (bool edge in new[] { false, true })
        {
            var tracker = new GrabTracker(done, Both(0, edge ? .9f : .5f));
            int end = 20 + (edge ? 180 : 80);
            Require(tracker.Update(Lost(20)) == GrabHold.Lost && tracker.Update(Lost(end - 1)) == GrabHold.Lost &&
                tracker.Update(Lost(end)) == GrabHold.Released, "The configured edge or loss time was ignored.");
        }
        var resume = new GrabTracker(done, Both(0));
        Require(resume.Update(Lost(20)) == GrabHold.Lost && resume.Update(Both(60, .1f)) == GrabHold.Held &&
            Near(resume.Mapped.X, .52), "Recovery did not use the configured speed and step.");
        var f = Both(0, .3f);
        f = f with { Right = f.Right with { HandRoom = new FrameRoom(.2f, .4f, .6f, .4f) } };
        var margin = done with { RightMotion = Defaults with { CameraMargin = .1 } };
        var fallback = done with { RightMotion = margin.RightMotion with { MinimumCameraRoom = .9 } };
        Require(Near(new GrabTracker(margin, f).Mapped.X, 5d / 6) &&
            Near(new GrabTracker(fallback, f).Mapped.X, .7), "Per-sign camera limits were ignored.");
    }

    private static void CheckFilter()
    {
        static double Step(GestureMotionSettings settings)
        {
            var filter = new OneEuroFilter(settings);
            filter.Reset(0, .5, .5);
            return filter.Filter(.033, .51, .5).X;
        }
        var d = Defaults;
        double normal = Step(d);
        Require(Step(d with { MinimumCutoffHz = 10 }) > normal && Step(d with { SpeedCoefficient = 0 }) < normal &&
            Step(d with { DerivativeCutoffHz = .5 }) < normal && Step(d with { AccelerationWeight = 0 }) < normal &&
            Step(d with { AccelerationIntervalMilliseconds = 0 }) < normal && Step(d with { NoiseFloor = .5 }) < normal &&
            Step(d with { MaximumSpeed = .1 }) < normal && Step(d with { InertiaMilliseconds = 200 }) < normal,
            "A per-sign response control had no effect on its filter.");
        var inertial = new OneEuroFilter(d with { InertiaMilliseconds = 500 });
        Require(inertial.Filter(1, .2, .7) == (.2, .7) && inertial.Filter(1.01, 1, 0) == (1, 0),
            "Inertia delayed first contact or an exact edge.");
    }

    private static bool Near(double x, double y) => Math.Abs(x - y) < 1e-6;
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
