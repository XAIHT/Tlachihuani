// Tlachihuani — Angela López Mendoza · XAIHT
// Deterministic camera-off replays. All timestamps are capture times, never sleeps.
using HandGI.App;
using HandGI.Core.Vision;

internal static class GripMotionChecks
{
    private static readonly Edges Wide = new(-3440, -300, 0, 1140), Tall = new(150, -1920, 1230, 0);
    private static readonly GestureHandSample Gone = new(false, 0, null, 0, 0, 0);

    internal static void Run()
    {
        ChangingReach();
        UnequalMargins();
        RecoverAfterOcclusion();
        // The display step uses elapsed time. Splitting the same interval into more display
        // ticks cannot change the total distance covered while the target stays still.
        double Weight(double dt, double speed) => WindowGestureActions.DisplayWeight(dt, speed);
        Require(Weight(.01, 1) > Weight(.01, 0) && Weight(0, 1) == 0 && Weight(.1, 1) <= 1,
            "Display step did not adapt to movement.");
        foreach (var activity in new[] { 0d, .25, .5, 1 })
            Require(Near(Weight(.03, activity), 1 - (1 - Weight(.01, activity)) * (1 - Weight(.02, activity))),
                "Motion depends on screen refresh rate.");
        foreach (var area in new[] { Wide, Tall })
        foreach (int x in new[] { (int)area.Left, (int)area.Right - 1 })
        foreach (int y in new[] { (int)area.Top, (int)area.Bottom - 1 })
        {
            var bounds = new System.Drawing.Rectangle((int)area.Left, (int)area.Top, (int)area.Width, (int)area.Height);
            var corner = new System.Drawing.Point(x, y);
            var facing = GrabIndicator.Facing(corner, 1.5f, bounds, WindowCorner.UpperLeft);
            var map = GrabIndicator.CameraMapBox(corner, 1.5f, facing);
            Require(((System.Drawing.RectangleF)bounds).Contains(map), "The camera map went off screen.");
        }
        // Repeating intervals in ms average 15, 30 and 60 Hz, followed by an irregular camera.
        int[][] intervals = [[67, 66, 67], [33, 33, 34], [16, 17, 17], [15, 64, 17, 38, 53, 20]];
        foreach (var cadence in intervals)
        {
            Move(cadence);
            Resize(cadence, true);
            Resize(cadence, false);
        }
        Console.WriteLine("PASS grip trajectories at 15/30/60 Hz and irregular cadence, wide and tall displays, both resize diagonals.");
    }

    private static void Move(int[] cadence)
    {
        var done = new GestureCompletion(Guid.NewGuid(), Guid.NewGuid(), "Move", GestureDesktopAction.MoveWindow,
            Guid.NewGuid(), GestureHandCondition.Indifferent, GestureHandCondition.ClawClosed, 0, 2, RightLock: true);
        var a = new GrabTracker(done, Claw(0, .1, .9, 1920, 1080));
        var b = new GrabTracker(done, Claw(0, .1, .9, 1080, 1920));
        var noise = new GrabTracker(done, Claw(0, .1, .5, 1920, 1080));
        double noiseSum = 0;
        int samples = 0;
        for (int ms = 0; ms < 2200; ms += cadence[samples++ % cadence.Length])
        {
            // A slow start, a brisk sweep, sudden reversal, stop, then two step inputs.
            double x = ms switch
            {
                < 500 => .1 + ms * .0002,
                < 1100 => .2 + (ms - 500) * .001,
                < 1350 => .8 - (ms - 1100) * .0024,
                < 1600 => .2,
                < 1900 => .9,
                _ => .1
            };
            if (ms > 0)
                Require(a.Update(Claw(ms, x, 1 - x, 1920, 1080)) == GrabHold.Held &&
                    b.Update(Claw(ms, x, 1 - x, 1080, 1920)) == GrabHold.Held &&
                    noise.Update(Claw(ms, x, .5 + (samples % 2 == 0 ? .001 : -.001), 1920, 1080)) == GrabHold.Held,
                    $"Lost a claw at {ms} ms.");
            var p = Project(a, Wide);
            var q = Project(b, Tall);
            Require(Near(p.X, q.X) && Near(p.Y, q.Y), $"Camera or display aspect changed motion at {ms} ms: {p}, {q}.");
            Require(p.X is >= .09999 and <= .90001 && p.Y is >= .09999 and <= .90001, $"Step overshoot at {ms} ms: {p}.");
            double error = Math.Max(Math.Abs(p.X - x), Math.Abs(p.Y - (1 - x)));
            if (ms == 0) Require(error < 1e-5, $"First lock was filtered: {p}.");
            if (ms is >= 300 and < 500) Require(error < .02, $"Slow move stalled at {ms} ms: {p}.");
            if (ms is >= 700 and < 1100) Require(error < .05, $"Over 50 ms behind a one-screen/s sweep at {ms} ms: {p}.");
            if (ms is >= 1220 and < 1350) Require(error < .12, $"Late reversal at {ms} ms: {p}.");
            if (ms is >= 1500 and < 1600 or >= 1780 and < 1900 or >= 2080)
                Require(error < .01, $"Failed to settle at {ms} ms: {p}, target {x}.");
            noiseSum += Math.Abs(noise.Mapped.Y - .5);
        }
        Require(noiseSum / samples < .0006, $"Horizontal movement leaked vertical jitter: {noiseSum / samples}.");
    }

    private static GestureFrame Claw(int ms, double x, double y, int width, int height)
    {
        // Contact travels the inner 80% of the camera. The rest allows room for the fingers.
        float u = (float)((.9 - .8 * x) * width) / width, v = (float)((.1 + .8 * y) * height) / height;
        var hand = new GestureHandSample(true, 2, null, 0, .5f, .5f)
        {
            ClawClosed = true, ClawClosedHeld = true, PinchRatio = .1f, ClawPoint = (u, v),
            ClawRoom = new FrameRoom(u - .08f, v - .08f, .92f - u, .92f - v)
        };
        return new(ms + 1, ms + 1000, Gone, hand);
    }

    private static (double X, double Y) Project(GrabTracker tracker, Edges screen)
    {
        var (x, y) = CameraReach.Move(tracker.Mapped, screen);
        return ((x - screen.Left) / (screen.Width - 1), (y - screen.Top) / (screen.Height - 1));
    }

    private static void Resize(int[] cadence, bool upperLeft)
    {
        var done = new GestureCompletion(Guid.NewGuid(), Guid.NewGuid(), "Resize", GestureDesktopAction.ResizeWindow,
            Guid.NewGuid(), upperLeft ? GestureHandCondition.FrontLeftFrame : GestureHandCondition.BackLeftFrame,
            upperLeft ? GestureHandCondition.BackRightFrame : GestureHandCondition.FrontRightFrame, 1, 2, LeftLock: true, RightLock: true);
        GestureFrame Pair(int ms, double t) => new(ms + 1, ms + 1000,
            Hand(1, done.LeftSign, .28 - .22 * t, upperLeft ? .24 - .15 * t : .68 + .24 * t),
            Hand(2, done.RightSign, .7 + .21 * t, upperLeft ? .68 + .24 * t : .24 - .15 * t));
        static GestureHandSample Hand(int id, string sign, double x, double y) => new(true, id, null, 0, .5f, .5f)
        {
            Corner = GestureHandCondition.Corner(sign), CornerHeld = GestureHandCondition.Corner(sign),
            CornerPoint = ((float)(1 - x), (float)y)
        };

        var grip = new CornerGrip(done, Pair(0, 0));
        int index = 0;
        for (int ms = 0; ms < 1300; ms += cadence[index++ % cadence.Length])
        {
            double t = Math.Clamp(Math.Min(ms, 1000 - ms) / 500d, 0, 1);
            if (ms > 0) Require(grip.Update(Pair(ms, t)) == GrabHold.Held, $"Lost a resize grip at {ms} ms.");
            foreach (var screen in new[] { Wide, Tall })
            {
                var rect = grip.Follow(screen, screen, (100, 100), resizable: true);
                var actual = new Edges((rect.Left - screen.Left) / screen.Width, (rect.Top - screen.Top) / screen.Height,
                    (rect.Right - screen.Left) / screen.Width, (rect.Bottom - screen.Top) / screen.Height);
                double tolerance = ms == 0 ? 1e-5 : ms >= 1200 ? .01 : .04;
                Require(Math.Abs(actual.Left - (.28 - .22 * t)) < tolerance && Math.Abs(actual.Top - (.24 - .15 * t)) < tolerance &&
                    Math.Abs(actual.Right - (.7 + .21 * t)) < tolerance && Math.Abs(actual.Bottom - (.68 + .24 * t)) < tolerance,
                    $"Unexpected rectangle at {ms} ms on {screen} for {done.LeftSign}: {actual}.");
            }
        }
    }

    private static void UnequalMargins()
    {
        // The contacts are measured in the mirrored view. The raw room and the raw x
        // coordinate are reversed, just as in a real camera sample.
        static GestureHandSample Hand(int id, string sign, float x, float y) => new(true, id, null, 0, 1 - x, y)
        {
            Corner = GestureHandCondition.Corner(sign), CornerHeld = GestureHandCondition.Corner(sign),
            CornerPoint = (1 - x, y),
            CornerRoom = new FrameRoom(.95f - x, y - .1f, x - .05f, .9f - y)
        };

        var left = new GestureMotionSettings { CameraMargin = .10, NearWidth = 0, FarWidth = 0, NearHeight = 0, FarHeight = 0 };
        var right = left with { CameraMargin = .20 };
        var unit = new Edges(0, 0, 1, 1);
        foreach (bool upperLeft in new[] { true, false })
        {
            var done = new GestureCompletion(Guid.NewGuid(), Guid.NewGuid(), "Resize", GestureDesktopAction.ResizeWindow,
                Guid.NewGuid(), upperLeft ? GestureHandCondition.FrontLeftFrame : GestureHandCondition.BackLeftFrame,
                upperLeft ? GestureHandCondition.BackRightFrame : GestureHandCondition.FrontRightFrame, 1, 2, LeftLock: true, RightLock: true);
            // After the two margins, x spans [.15, .75]. The upper hand determines
            // whether y spans [.20, .70] or [.30, .80]. The contacts span the middle half.
            float top = upperLeft ? .325f : .425f, bottom = top + .25f;
            var frame = new GestureFrame(1, 1000,
                Hand(1, done.LeftSign, .30f, upperLeft ? top : bottom),
                Hand(2, done.RightSign, .60f, upperLeft ? bottom : top));
            Edges At(GestureMotionSettings a, GestureMotionSettings b) =>
                new CornerGrip(done with { LeftMotion = a, RightMotion = b }, frame).Follow(unit, unit, default, true);
            void Check(Edges observed, Edges expected)
            {
                Require(Near(observed.Left, expected.Left) && Near(observed.Right, expected.Right) &&
                    Near(observed.Top, expected.Top) && Near(observed.Bottom, expected.Bottom),
                    $"Mismatched two-hand range for {done.LeftSign}: {observed} instead of {expected}.");
            }
            Check(At(left, right), new(.25, .25, .75, .75));
            // The stricter hand can force one or both axes to fall back to the full camera.
            Check(At(left, right with { MinimumCameraRoom = .55 }), new(.25, top, .75, bottom));
            Check(At(left with { MinimumCameraRoom = .65 }, right), new(.30, top, .60, bottom));
            Check(At(left with { HorizontalGain = .8, HorizontalOffset = .03 },
                right with { VerticalGain = 1.2, VerticalOffset = -.04 }),
                new(.33, upperLeft ? .25 : .16, .75, upperLeft ? .76 : .75));
            // Both inward index lengths are .05 on an axis spanning .60.
            // They reserve .10 at the near end and .05 at the far end after scaling.
            var scaled = At(left with { NearWidth = .6, FarWidth = .3 }, right with { NearWidth = .6, FarWidth = .3 });
            Require(Near(scaled.Width, (.5 - .1) / (.95 - .1)) && Near(scaled.Height, .5),
                $"Fingertip compensation used a different range from the contacts: {scaled}.");
        }
        Console.WriteLine("PASS asymmetric resize margins, shared per-axis fallback, individual gains and both diagonals.");
    }

    private static void RecoverAfterOcclusion()
    {
        var done = WindowGestureActionChecks.GrabCompletion();
        var hand = new GrabTracker(done, Claw(0, .85, .05, 1280, 720));
        Require(Near(hand.Mapped.X, .85), "First lock was rate limited.");
        for (int i = 1; i <= 8; i++)
        {
            var frame = Claw(i * 33, .1, .8, 1280, 720) with { Right = Gone };
            Require(hand.Update(frame) == GrabHold.Lost && Near(hand.Mapped.X, .85), "A hidden hand moved.");
        }
        for (int i = 9; i < 17; i++)
        {
            var old = hand.Mapped;
            Require(hand.Update(Claw(i * 33, .1, .8, 1280, 720)) == GrabHold.Held &&
                old.X - hand.Mapped.X is >= 0 and <= .133 && hand.Mapped.Y - old.Y is >= 0 and <= .133,
                "Motion while hidden was applied as one frame of travel.");
        }
        Require(Near(hand.Mapped.X, .1) && Near(hand.Mapped.Y, .8), "Recovery left the grip behind.");
        hand.Update(Claw(561, 1, 0, 1280, 720));
        Require(hand.Mapped == (1, 0), $"Recovery limited the next fully observed movement: {hand.Mapped}.");
    }

    private static void ChangingReach()
    {
        // Keep the contact in exactly the same camera position. Moving closer to the lens
        // doubles the visible extent of the hand and changes its usable travel on both axes.
        var done = WindowGestureActionChecks.GrabCompletion();
        GestureFrame At(int ms, float size)
        {
            var frame = Claw(ms, .75, .25, 1920, 1080);
            return frame with { Right = frame.Right with
            {
                ClawRoom = new FrameRoom(.3f - size, .3f - size, .7f - size, .7f - size)
            } };
        }
        var tracker = new GrabTracker(done, At(0, .08f));
        Require(Near(tracker.Mapped.X, .75) && Near(tracker.Mapped.Y, .25), "Wrong initial hand size.");
        for (int i = 1; i <= 45; i++) tracker.Update(At(i * 33, .18f));
        Require(Math.Abs(tracker.Mapped.X - 5d / 6) < .001 && Math.Abs(tracker.Mapped.Y - 1d / 6) < .001,
            $"Closer hand retained the old scale: {tracker.Mapped}.");
        for (int i = 46; i <= 90; i++) tracker.Update(At(i * 33, .08f));
        Require(Math.Abs(tracker.Mapped.X - .75) < .001 && Math.Abs(tracker.Mapped.Y - .25) < .001,
            $"Farther hand retained the old scale: {tracker.Mapped}.");

        // At fixed contacts the horizontal and vertical room can change independently.
        var resize = done with { Action = GestureDesktopAction.ResizeWindow, LeftLock = true, LeftTrackId = 1,
            LeftSign = GestureHandCondition.FrontLeftFrame, RightSign = GestureHandCondition.BackRightFrame };
        GestureFrame Pair(int i, float outerX, float outerY) => new(i + 1, 1000 + 33 * i,
            new GestureHandSample(true, 1, null, 0, .3f, .3f)
            {
                Corner = WindowCorner.UpperLeft, CornerHeld = WindowCorner.UpperLeft, CornerPoint = (.7f, .3f),
                CornerRoom = new FrameRoom(.6f, outerY, outerX, .6f)
            },
            new GestureHandSample(true, 2, null, 0, .7f, .7f)
            {
                Corner = WindowCorner.LowerRight, CornerHeld = WindowCorner.LowerRight, CornerPoint = (.3f, .7f),
                CornerRoom = new FrameRoom(outerX, .6f, .6f, outerY)
            });
        // Isolate outer camera reach from the independent fingertip compensation.
        var reachOnly = new GestureMotionSettings { NearWidth = 0, FarWidth = 0, NearHeight = 0, FarHeight = 0 };
        resize = resize with { LeftMotion = reachOnly, RightMotion = reachOnly };
        var grip = new CornerGrip(resize, Pair(0, .22f, .22f));
        var area = new Edges(0, 0, 1920, 1080);
        var initial = grip.Follow(area, area, default, true);
        for (int i = 1; i <= 45; i++) grip.Update(Pair(i, .12f, .22f));
        var wider = grip.Follow(area, area, default, true);
        Require(Math.Abs(initial.Width - 960) < 1 && Math.Abs(wider.Width - 1280) < 1 &&
            Math.Abs(wider.Height - 540) < 1, $"Changing reach distorted the aspect ratio: {initial} -> {wider}.");
        grip.Update(Pair(46, .01f, .01f));
        Require(grip.Follow(area, area, default, true) == area, "Both grips reached their edges but the screen was not filled.");
        Require(grip.Follow(area, area, default, true, atLock: true) == initial, "The original restore points were overwritten.");
        Console.WriteLine("PASS changing apparent hand size, independent aspect changes and original restore geometry.");
    }

    private static bool Near(double x, double y) => Math.Abs(x - y) < 1e-5;
    private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
}
