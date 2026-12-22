// Tlachihuani — Angela López Mendoza · XAIHT
// Physical output checks use precise simulated capture timestamps. No actual camera or display is required.
using HandGI.App;

internal static class GripPhysicsChecks
{
    private static readonly Edges Panel = new(-2000, 100, 0, 1100);
    private const long Start = 100_000_000;
    private static readonly GestureMotionSettings Defaults = GestureMotionSettings.Default;

    internal static void Run()
    {
        Projection();
        VectorLimits();
        Timing();
        Console.WriteLine("PASS physical Move and Resize: precise timing, fresh locks, vector mm/s and mm/s² limits, calibrated stride, aspect and gravity.");
    }

    private static void Projection()
    {
        // Coordinates are measured from this screen's top-left, not the desktop origin.
        static (double X, double Y) Project(double x, double y, GestureMotionSettings settings, bool resize = true)
        {
            var p = new GripPhysics().Map((x, y), Panel, settings, 144, Start, resize);
            return (p.X - Panel.Left, p.Y - Panel.Top);
        }

        Check(Project(1, 1, Defaults, resize: false), (1999, 999), "Move endpoint");
        Check(Project(1, 1, Defaults), (2000, 1000), "Resize endpoint");
        Check(Project(.250125, .60025, Defaults), (500.25, 600.25), "Subpixel precision before final rounding");
        Check(Project(.250125, .60025, Defaults with { ReferenceDpi = 96 }), (500.25, 600.25), "One-pixel stride stays continuous at 150%");
        var grid = Defaults with { Stride = 10, ReferenceDpi = 96 };
        Check(Project(.0155, .044, grid), (30, 45), "15-pixel grid at 150%");
        Check(Project(.0155, .044, grid with { ReferenceDpi = 0 }), (30, 40), "Physical pixel grid");
        Check(Project(1, 1, grid, resize: false), (1999, 999), "Grid does not divide the Move span");
        Check(Project(1, 1, grid), (2000, 1000), "Grid does not divide the Resize span");

        var metric = grid with { PhysicalPpi = 254, StrideMm = 2 };
        Check(Project(.0155, .044, metric), (40, 40), "2 mm stride at 10 pixels/mm");
        metric = metric with { ScreenWidthMm = 500, ScreenHeightMm = 500 };
        Check(Project(.0155, .044, metric), (32, 44), "Panel dimensions override PPI separately for each axis");
        Check(Project(.6, .65, Defaults with { AspectRatio = 1 }), (1200, 800), "Centered vertical expansion");
        Check(Project(.6, .65, Defaults with { AspectRatio = 4 }), (1400, 650), "Centered horizontal expansion");
        Check(Project(.9, .2, Defaults with { AspectRatio = 4 }), (2000, 200), "Aspect remains on screen");

        var pull = Defaults with { Gravity = 100, GravityRadius = 20, ReferenceDpi = 96 };
        Check(Project(.0125, .96, pull), (0, 960), "Only horizontal contact is inside the scaled radius");
        Check(Project(.9875, .02, pull), (2000, 0), "Two edges attract independently");
        Check(Project(.0125, .96, pull with { ReferenceDpi = 0 }), (25, 960), "Outside the physical pixel radius");
    }

    private static void VectorLimits()
    {
        // 4 pixels/mm horizontally and 2 pixels/mm vertically. A component-wise limiter
        // would run sqrt(2) too fast along this diagonal. Exercise both coordinates together.
        var speed = Defaults with { ScreenWidthMm = 500, ScreenHeightMm = 500, SpeedMmPerSecond = 100 };
        var physics = new GripPhysics();
        var start = physics.Map((.25, .25), Panel, speed, 144, Start, true);
        Check(start, (-1500, 350), "First lock bypasses the speed limit");
        var next = physics.Map((.75, .75), Panel, speed, 144, Start + 200_000, true);
        Check(((next.X - start.X) / 4, (next.Y - start.Y) / 2), (Math.Sqrt(2), Math.Sqrt(2)), "2 mm diagonal step");

        var motion = speed with { AccelerationMmPerSecond2 = 400 };
        physics = new GripPhysics();
        var last = physics.Map((.5, .5), Panel, motion, 144, Start, true);
        long stamp = Start;
        double vx = 0, vy = 0, peak = 0;
        int[] intervals = [17, 32, 24, 12, 21];
        for (int i = 0; i < 44; i++)
        {
            int ms = intervals[i % intervals.Length];
            double dt = ms / 1000d;
            stamp += ms * 10_000L;
            var point = physics.Map(i < 16 ? (.9, .9) : (.1, .1), Panel, motion, 144, stamp, true);
            double x = (point.X - last.X) / (4 * dt), y = (point.Y - last.Y) / (2 * dt);
            double speedNow = double.Hypot(x, y), acceleration = double.Hypot(x - vx, y - vy) / dt;
            Require(speedNow <= 100.0001 && acceleration <= 400.001,
                $"Frame {i} at {ms} ms: {speedNow} mm/s, {acceleration} mm/s² exceeded the vector limits.");
            peak = Math.Max(peak, speedNow);
            (vx, vy, last) = (x, y, point);
        }
        Require(peak > 90 && vx < 0 && vy < 0, "The limiter stalled or failed to reverse direction.");

        var ppi = Defaults with { PhysicalPpi = 254, SpeedMmPerSecond = 50 };
        physics = new GripPhysics();
        physics.Map((0, 0), Panel, ppi, 192, Start);
        Check(physics.Map((1, 0), Panel, ppi, 192, Start + 200_000), (-1990, 100), "Physical PPI independent of desktop DPI");
    }

    private static void Timing()
    {
        var capped = Defaults with { PhysicalPpi = 254, SpeedMmPerSecond = 10 };
        var a = new GripPhysics();
        var b = new GripPhysics();
        var first = a.Map((1, 1), Panel, capped, 96, Start);
        Check(first, (-1, 1099), "Fresh lock bypasses limits");
        b.Map((1, 1), Panel, capped, 96, Start);
        Check(a.Map((.1, .4), Panel, capped, 96, Start), first, "Duplicate timestamp");
        Check(a.Map((.9, .1), Panel, capped, 96, Start - 100_000), first, "Stale timestamp");
        var updated = a.Map((0, 0), Panel, capped, 96, Start + 330_000);
        Check(updated, b.Map((0, 0), Panel, capped, 96, Start + 330_000), "Stale samples cannot alter velocity");
        Require(updated.X < first.X && updated.Y < first.Y, "A fresh timestamp failed to advance.");
        Check(new GripPhysics().Map((0, 0), Panel, capped, 96, Start + 330_000), (-2000, 100), "No shared state between grabs");
        Check(a.Map((.25, .75), new Edges(0, 0, 401, 801), capped, 144, Start + 340_000), (100, 600), "Changed screen resets position");

        var gravity = Defaults with { PhysicalPpi = 254, GravityMmPerSecond2 = 500, GravityRadiusMm = 10 };
        var edge = new GripPhysics();
        edge.Map((.2, .5), Panel, gravity, 96, Start, true);
        var near = edge.Map((.025, .5), Panel, gravity, 96, Start + 300_000, true);
        Require(near.X >= Panel.Left && near.X < Panel.Left + 50 && Math.Abs(near.Y - 600) < .0001,
            $"Metric gravity should pull only the nearby horizontal coordinate, got {near}.");
        (double X, double Y) AtCadence(int[] intervals)
        {
            var mapping = new GripPhysics();
            var result = mapping.Map((.025, .5), Panel, gravity, 96, Start, true);
            long t = Start;
            foreach (var interval in intervals)
                result = mapping.Map((.025, .5), Panel, gravity, 96, t += interval * 10_000L, true);
            return result;
        }
        Check(AtCadence([16, 50, 12, 22, 10, 90]), AtCadence([50, 50, 50, 50]),
            "Changing capture frequency changed gravity at the same elapsed time");
    }

    private static void Check((double X, double Y) actual, (double X, double Y) expected, string message) =>
        Require(double.Hypot(actual.X - expected.X, actual.Y - expected.Y) < .0001, $"{message}: expected {expected}, got {actual}.");

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
