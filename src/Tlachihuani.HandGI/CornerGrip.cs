// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame grip tracking shared by practice and native window control)
using HandGI.Core.Vision;

namespace HandGI.App;

/// <summary>The four edges of a window, in whatever unit the caller uses (physical pixels for real windows).</summary>
internal readonly record struct Edges(double Left, double Top, double Right, double Bottom)
{
    internal double Width => Right - Left;
    internal double Height => Bottom - Top;
    internal Edges Moved(double dx, double dy) => new(Left + dx, Top + dy, Right + dx, Bottom + dy);
    internal static Edges Of(Rectangle r) => new(r.Left, r.Top, r.Right, r.Bottom);

    /// <summary>Moves these edges, without resizing them, into an area; a side longer than the area starts at its low edge.</summary>
    internal Edges Inside(Edges area) => Moved(Shift(Left, Right, area.Left, area.Right), Shift(Top, Bottom, area.Top, area.Bottom));

    private static double Shift(double low, double high, double areaLow, double areaHigh) =>
        low < areaLow || high - low >= areaHigh - areaLow ? areaLow - low : high > areaHigh ? areaHigh - high : 0;

    /// <summary>The point at one corner.</summary>
    internal static Point At(Rectangle r, WindowCorner corner) => corner switch
    {
        WindowCorner.LowerLeft => new(r.Left, r.Bottom),
        WindowCorner.UpperRight => new(r.Right, r.Top),
        WindowCorner.LowerRight => new(r.Right, r.Bottom),
        _ => new(r.Left, r.Top),
    };
}

/// <summary>
/// One window held by two opposite corners, a hand frame on each: the left hand always has a left corner and the
/// right hand the right corner across from it. Each hand is followed by its own <see cref="GrabTracker"/>, so each
/// sign is kept, lost and let go by the claw's rules; the window stands still unless both hands hold it.
/// Both hands use a common camera rectangle recomputed on each valid frame. The two outside horizontal limits
/// come from the left and right hands respectively, and the vertical ones from the upper and lower hands.
/// Coordinates are absolute from the first frame. A new window under the same hands gets the same bounds.
/// </summary>
internal sealed class CornerGrip
{
    private readonly GrabTracker left, right;
    private readonly Edges lockPoints;
    private readonly FrameScale scale = new();
    private readonly GripPhysics leftOutput = new(), rightOutput = new();
    private readonly long lockTime;
    private long sampleTime;
    internal double DisplayDpi { get; set; } = 96;
    internal (double X, double Y) LeftActivity => left.Activity;
    internal (double X, double Y) RightActivity => right.Activity;

    /// <summary>The two locks of this completion hold opposite corners of one window.</summary>
    internal static bool Fits(GestureCompletion completion) => completion.LeftLock && completion.RightLock &&
        GestureHandCondition.Opposite(GestureHandCondition.Corner(completion.LeftSign), GestureHandCondition.Corner(completion.RightSign));

    internal CornerGrip(GestureCompletion completion, GestureFrame frame)
    {
        if (!Fits(completion)) throw new ArgumentException("Two locked hand frames on opposite corners are needed.", nameof(completion));
        LeftCorner = GestureHandCondition.Corner(completion.LeftSign);
        RightCorner = GestureHandCondition.Corner(completion.RightSign);
        frame = AsSeen(frame);
        left = new GrabTracker(completion with { RightLock = false }, frame, paired: true);
        right = new GrabTracker(completion with { LeftLock = false }, frame, paired: true);
        if (Anchored) Project(frame, reset: true);
        lockPoints = Points();
        lockTime = sampleTime;
    }

    internal WindowCorner LeftCorner { get; }
    internal WindowCorner RightCorner { get; }
    internal GrabHold State { get; private set; } = GrabHold.Held;
    /// <summary>Both hands were in view when the window was held, so both have a starting point.</summary>
    internal bool Anchored => left.Anchored && right.Anchored;
    internal string? ReleaseReason { get; private set; }
    /// <summary>The hand the window waits for, or that let it go; null while both hold it.</summary>
    internal string? Waiting { get; private set; }
    /// <summary>The camera edge the missing hand left through.</summary>
    internal CameraEdge LostEdge { get; private set; }
    // Re-evaluate both axes on each paired observation. Tracking a hand moving toward the
    // lens changes the available range even if the screen-space contact has not moved yet.
    private void Project(GestureFrame frame, bool reset)
    {
        sampleTime = frame.Timestamp100ns;
        if (left.Limits.HasValue && right.Limits.HasValue)
        {
            var targets = scale.Measure(left, right, LeftIsUpper, sampleTime);
            left.Project(frame, null, reset, targets.Left);
            right.Project(frame, null, reset, targets.Right);
        }
        else
        {
            left.Project(frame, null, reset);
            right.Project(frame, null, reset);
        }
    }

    /// <summary>Use the same live map for the lock indicators as for the actual window.</summary>
    internal CameraView? Camera(bool rightHand)
    {
        var tracker = rightHand ? right : left;
        return CameraView.Of(tracker.Mapped,
            tracker.State == GrabHold.Lost ? tracker.LostEdge : CameraEdge.None);
    }

    internal GrabHold Update(GestureFrame frame)
    {
        if (State == GrabHold.Released) return State;
        frame = AsSeen(frame);
        bool covered = Cover(frame.Left.HandRoom, frame.Right.HandRoom);
        var first = left.Update(frame, covered);
        var second = right.Update(frame, covered);
        var next = Worst(first, second);
        if (next == GrabHold.Held) Project(frame, reset: State != GrabHold.Held);
        Waiting = next == GrabHold.Held ? null : first == next ? second == next ? "both hands" : "your left hand" : "your right hand";
        LostEdge = next != GrabHold.Lost ? CameraEdge.None : first == GrabHold.Lost ? left.LostEdge : right.LostEdge;
        if (next == GrabHold.Released)
        {
            string reason = (first == GrabHold.Released ? left : right).ReleaseReason ?? "a hand let go";
            ReleaseReason = reason == "the hand left the camera" ? $"{Waiting} left the camera" : reason;
        }
        return State = next;
    }

    /// <summary>
    /// Place the two opposite corners in the monitor's visible rectangle. At minimum size or for a fixed
    /// dialog keep the midpoint between the hands, shifting the result inward if it crosses a screen edge.
    /// </summary>
    internal Edges Follow(Edges now, Edges area, (double Width, double Height) smallest, bool resizable, bool atLock = false)
    {
        if (State != GrabHold.Held || !Anchored) return now;
        // Windows restores asynchronously. The first placement still uses the validated frame.
        var points = atLock ? lockPoints : Points();
        long time = atLock ? lockTime : sampleTime;
        // A delayed Windows restore still uses the original lock points. A late query
        // must neither advance nor rewind the integrators following the live hands.
        bool original = atLock && sampleTime != lockTime;
        var a = (original ? new GripPhysics() : leftOutput).Map((points.Left, LeftIsUpper ? points.Top : points.Bottom), area, left.Motion, DisplayDpi, time, true);
        var b = (original ? new GripPhysics() : rightOutput).Map((points.Right, LeftIsUpper ? points.Bottom : points.Top), area, right.Motion, DisplayDpi, time, true);
        double x0 = a.X, x1 = b.X, y0 = LeftIsUpper ? a.Y : b.Y, y1 = LeftIsUpper ? b.Y : a.Y;
        double width = resizable ? Math.Max(smallest.Width, x1 - x0) : now.Width;
        double height = resizable ? Math.Max(smallest.Height, y1 - y0) : now.Height;
        double x = (x0 + x1 - width) / 2, y = (y0 + y1 - height) / 2;
        return new Edges(x, y, x + width, y + height).Inside(area);
    }

    private Edges Points()
    {
        var a = left.Mapped;
        var b = right.Mapped;
        return new(a.X, LeftIsUpper ? a.Y : b.Y, b.X, LeftIsUpper ? b.Y : a.Y);
    }

    private bool LeftIsUpper => LeftCorner == WindowCorner.UpperLeft;

    // The corners are the ones the user sees in a mirror, whatever the preview shows: a hand that moves to its own
    // right always takes its corner to the right of the screen.
    private static GestureFrame AsSeen(GestureFrame frame) => frame.Mirror ? frame : frame with { Mirror = true };

    private static GrabHold Worst(GrabHold a, GrabHold b) =>
        a == GrabHold.Released || b == GrabHold.Released ? GrabHold.Released
        : a == GrabHold.Slipping || b == GrabHold.Slipping ? GrabHold.Slipping
        : a == GrabHold.Lost || b == GrabHold.Lost ? GrabHold.Lost : GrabHold.Held;

    /// <summary>The boxes of the two hands, read from the room each has left in the picture, lie over each other.</summary>
    internal static bool Cover(FrameRoom? first, FrameRoom? second) => first is FrameRoom a && second is FrameRoom b &&
        a.Left < 1 - b.Right && b.Left < 1 - a.Right && a.Up < 1 - b.Down && b.Up < 1 - a.Down;
}
