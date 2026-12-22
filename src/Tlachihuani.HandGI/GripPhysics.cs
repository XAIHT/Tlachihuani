// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (continuous position tracking on the camera path)
namespace HandGI.App;

/// <summary>One corner of a window. The physical calibration belongs to the hand that owns it.
/// Windows DPI is a UI scaling factor, never a measurement of the monitor's physical dimensions.</summary>
internal sealed class GripPhysics
{
    private long last = -1;
    private Edges previousScreen;
    private double x, y, vx, vy;
    private Attraction horizontal, vertical;

    // Solve a critically damped spring for each actual capture interval. Its
    // equilibrium depends on distance to the edge, never the camera frame rate.
    private struct Attraction
    {
        private double offset, velocity;

        internal double Update(double force, double seconds, double dt)
        {
            double equilibrium = force * seconds * seconds;
            double error = offset - equilibrium;
            double decay = Math.Exp(-dt / seconds);
            double b = velocity + error / seconds;
            velocity = (velocity - b * dt / seconds) * decay;
            offset = equilibrium + (error + b * dt) * decay;
            return offset;
        }
    }
    private (double X, double Y) output;

    internal (double X, double Y) Map((double X, double Y) normalized, Edges screen, GestureMotionSettings motion,
        double displayDpi, long timestamp100ns, bool resize = false)
    {
        bool reset = last < 0 || previousScreen != screen;
        if (!reset && timestamp100ns <= last) return output;
        double dt = reset ? 0 : (timestamp100ns - last) / 1e7;
        previousScreen = screen;
        last = timestamp100ns;
        double width = Math.Max(0, screen.Width - (resize ? 0 : 1)), height = Math.Max(0, screen.Height - (resize ? 0 : 1));
        var (u, v) = normalized;
        if (motion.AspectRatio > 0 && width > 0 && height > 0)
        {
            double gain = motion.AspectRatio * screen.Height / screen.Width;
            if (gain > 1) u = .5 + (u - .5) * gain;
            else v = .5 + (v - .5) / gain;
        }
        double scale = motion.ReferenceDpi > 0 ? displayDpi / motion.ReferenceDpi : 1;
        double tx = Attract(Math.Clamp(u, 0, 1) * width, width);
        double ty = Attract(Math.Clamp(v, 0, 1) * height, height);
        double sx = motion.ScreenWidthMm > 0 ? screen.Width / motion.ScreenWidthMm : motion.PhysicalPpi / 25.4;
        double sy = motion.ScreenHeightMm > 0 ? screen.Height / motion.ScreenHeightMm : motion.PhysicalPpi / 25.4;
        bool metric = sx > 0 && sy > 0;
        if (reset || !metric || dt > GestureRuntime.MaximumFrameGapMilliseconds / 1000d ||
            (motion.SpeedMmPerSecond == 0 && motion.AccelerationMmPerSecond2 == 0 && motion.GravityMmPerSecond2 == 0))
        {
            x = tx; y = ty;
            vx = vy = 0;
            horizontal = vertical = default;
        }
        else
        {
            // Integrate in millimetres before pixel quantization. A diagonal move shares a single speed budget.
            if (motion.GravityMmPerSecond2 > 0)
            {
                double tau = motion.GravityResponseMilliseconds / 1000;
                tx = Math.Clamp(tx + sx * horizontal.Update(Pull(tx, width, sx), tau, dt), 0, width);
                ty = Math.Clamp(ty + sy * vertical.Update(Pull(ty, height, sy), tau, dt), 0, height);
            }
            double ax = (tx - x) / sx / dt, ay = (ty - y) / sy / dt;
            if (motion.AccelerationMmPerSecond2 > 0)
            {
                double dvx = ax - vx, dvy = ay - vy;
                Limit(ref dvx, ref dvy, motion.AccelerationMmPerSecond2 * dt);
                ax = vx + dvx; ay = vy + dvy;
            }
            if (motion.SpeedMmPerSecond > 0) Limit(ref ax, ref ay, motion.SpeedMmPerSecond);
            vx = ax; vy = ay;
            x = Step(x, tx, ref vx, sx, width);
            y = Step(y, ty, ref vy, sy, height);
        }

        return output = (screen.Left + Snap(x, width, sx), screen.Top + Snap(y, height, sy));

        double Attract(double value, double span)
        {
            double radius = Math.Min(motion.GravityRadius * scale, span * .5);
            if (motion.Gravity == 0 || radius <= 0) return value;
            double d = Math.Min(value, span - value);
            if (d >= radius) return value;
            double shift = d * motion.Gravity / 100;
            return value <= span / 2 ? value - shift : value + shift;
        }

        double Pull(double target, double span, double pixelsPerMm)
        {
            double radius = Math.Min(span * .5, motion.GravityRadiusMm * pixelsPerMm);
            if (radius <= 0 || motion.GravityMmPerSecond2 == 0) return 0;
            double d = Math.Min(target, span - target);
            return Math.Sign(target - span * .5) * motion.GravityMmPerSecond2 * Math.Max(0, 1 - d / radius);
        }

        double Step(double position, double target, ref double velocity, double pixelsPerMm, double span)
        {
            double next = position + velocity * dt * pixelsPerMm;
            if ((position - target) * (next - target) <= 0)
            {
                if (position == target || next != target) velocity = 0;
                return target;
            }
            if (next < 0 || next > span) velocity = 0;
            return Math.Clamp(next, 0, span);
        }

        double Snap(double value, double span, double density)
        {
            if (motion.Stride == 1 && motion.StrideMm == 0) return value;
            double step = metric && motion.StrideMm > 0 ? motion.StrideMm * density : motion.Stride * scale;
            return step <= 1 || value <= 0 || value >= span ? value : Math.Min(span, Math.Round(value / step) * step);
        }
    }

    private static void Limit(ref double x, ref double y, double maximum)
    {
        double length = Math.Sqrt(x * x + y * y);
        if (length <= maximum) return;
        x *= maximum / length;
        y *= maximum / length;
    }
}
