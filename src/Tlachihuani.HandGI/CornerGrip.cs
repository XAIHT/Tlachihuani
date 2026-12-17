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
/// <para>Every corner follows its own hand, all four edges with the same gain per axis. Both hands together carry the
/// window without changing its size; apart they stretch it and toward each other they shrink it; one hand alone takes
/// only its own corner. The hands start wherever they are: nothing jumps when the window is held, nor when a hidden
/// hand comes back (the map starts again there).</para>
/// <para>The gain makes the hands' room in the camera view reach the edges of the screen, between
/// <see cref="MinimumGain"/> and <see cref="MaximumGain"/> screens per camera width. One gain for both hands keeps
/// the size while the window is carried; the claw, with a single corner, can have a different one toward each side.</para>
/// </summary>
internal sealed class CornerGrip
{
    /// <summary>Screens per camera width or height: never below the first (hands that can spread over 80 % of the view fill the screen), nor above the second.</summary>
    internal const double MinimumGain = 1.25, MaximumGain = 2.5;
    /// <summary>The hand's place where the camera is taken to stop seeing it when its joints cannot tell.</summary>
    private const double UnmeasuredEdge = .08;

    private readonly GrabTracker left, right;
    private Edges start;
    private (double X, double Y) leftStart, rightStart;
    private double gainX, gainY;
    private bool mapped;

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
    }

    internal WindowCorner LeftCorner { get; }
    internal WindowCorner RightCorner { get; }
    internal GrabHold State { get; private set; } = GrabHold.Held;
    /// <summary>False until the first held frame and after every pause: the next <see cref="Follow"/> starts the map again.</summary>
    internal bool Mapped => mapped;
    /// <summary>Both hands were in view when the window was held, so both have a starting point.</summary>
    internal bool Anchored => left.Anchored && right.Anchored;
    internal string? ReleaseReason { get; private set; }
    /// <summary>The hand the window waits for, or that let it go; null while both hold it.</summary>
    internal string? Waiting { get; private set; }
    /// <summary>The camera edge the missing hand left through.</summary>
    internal CameraEdge LostEdge { get; private set; }
    /// <summary>Screens per camera width and height now in use (for the checks).</summary>
    internal (double X, double Y) Gains => (gainX, gainY);

    /// <summary>Where a hand is between the places where the camera stops seeing its frame (0 to 1 each way); null when unmeasured.</summary>
    internal CameraView? Camera(bool rightHand)
    {
        var tracker = rightHand ? right : left;
        if (tracker.Limits is not CameraLimits room || !(room.Right - room.Left > .01) || !(room.Bottom - room.Top > .01)) return null;
        var (x, y) = tracker.Position;
        return new((float)Math.Clamp((x - room.Left) / (room.Right - room.Left), 0, 1), (float)Math.Clamp((y - room.Top) / (room.Bottom - room.Top), 0, 1),
            .03f, .05f, .97f, .95f, CameraEdge.None, tracker.State == GrabHold.Lost ? tracker.LostEdge : CameraEdge.None);
    }

    internal GrabHold Update(GestureFrame frame)
    {
        if (State == GrabHold.Released) return State;
        frame = AsSeen(frame);
        bool covered = Cover(frame.Left.HandRoom, frame.Right.HandRoom);
        var first = left.Update(frame, covered);
        var second = right.Update(frame, covered);
        var next = Worst(first, second);
        // Back from a pause: both hands may have moved meanwhile, so the map starts again where everything is now.
        if (next != GrabHold.Held) mapped = false;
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
    /// Where the hands want the window's edges now. <paramref name="now"/> is where it was last wanted: the map starts
    /// there when it has to. An edge stops at the edge of <paramref name="area"/> while the window is stretched, and no
    /// side gets shorter than <paramref name="smallest"/>; a window that cannot be resized follows the middle of both
    /// hands. Carrying the window can take it past the area: the caller keeps it on a screen.
    /// </summary>
    internal Edges Follow(Edges now, Edges area, (double Width, double Height) smallest, bool resizable)
    {
        if (!mapped) Map(now, area);
        double fromLeft = (left.Position.X - leftStart.X) * gainX, fromRight = (right.Position.X - rightStart.X) * gainX;
        double leftY = (left.Position.Y - leftStart.Y) * gainY, rightY = (right.Position.Y - rightStart.Y) * gainY;
        var (fromTop, fromBottom) = LeftIsUpper ? (leftY, rightY) : (rightY, leftY);
        if (!resizable) return start.Moved((fromLeft + fromRight) / 2, (fromTop + fromBottom) / 2);
        var (x0, x1) = Stretch(start.Left, start.Right, fromLeft, fromRight, area.Left, area.Right, smallest.Width);
        var (y0, y1) = Stretch(start.Top, start.Bottom, fromTop, fromBottom, area.Top, area.Bottom, smallest.Height);
        return new(x0, y0, x1, y1);
    }

    private bool LeftIsUpper => LeftCorner == WindowCorner.UpperLeft;

    private void Map(Edges now, Edges area)
    {
        start = now;
        leftStart = left.Position;
        rightStart = right.Position;
        var (upper, lower) = LeftIsUpper ? (left, right) : (right, left);
        gainX = Gain(area.Width, now.Left - area.Left, left.Position.X - (left.Limits?.Left ?? UnmeasuredEdge),
            area.Right - now.Right, (right.Limits?.Right ?? 1 - UnmeasuredEdge) - right.Position.X);
        gainY = Gain(area.Height, now.Top - area.Top, upper.Position.Y - (upper.Limits?.Top ?? UnmeasuredEdge),
            area.Bottom - now.Bottom, (lower.Limits?.Bottom ?? 1 - UnmeasuredEdge) - lower.Position.Y);
        mapped = true;
    }

    // Enough for either corner to reach its edge of the screen within its hand's room, inside the gain limits.
    private static double Gain(double screen, double lowTravel, double lowRoom, double highTravel, double highRoom)
    {
        double need = MinimumGain * screen;
        foreach (var (travel, room) in new[] { (lowTravel, lowRoom), (highTravel, highRoom) })
            if (travel > 0) need = Math.Max(need, travel / Math.Max(room - CameraReach.Safety, .01));
        return Math.Min(need, MaximumGain * screen);
    }

    /// <summary>
    /// One axis. The part of the movement both hands share carries the window; what is left stretches or shrinks it.
    /// A stretched edge stops at the area's edge (one already past it is left there), and hands that come too close
    /// each give up their share of what would pass the smallest size.
    /// </summary>
    internal static (double Low, double High) Stretch(double low, double high, double lowMoved, double highMoved,
        double areaLow, double areaHigh, double smallest)
    {
        double together = lowMoved * highMoved > 0 ? Math.Sign(lowMoved) * Math.Min(Math.Abs(lowMoved), Math.Abs(highMoved)) : 0;
        double first = lowMoved - together, second = highMoved - together;
        double inward = Math.Max(0, first) + Math.Max(0, -second), room = Math.Max(0, high - low - smallest);
        // Without the shared part the edges never move the same way: both inward, both outward, or one alone.
        if (inward > room)
        {
            first *= room / inward;
            second *= room / inward;
        }
        double x0 = Math.Max(low + first, Math.Min(areaLow, low)), x1 = Math.Min(high + second, Math.Max(areaHigh, high));
        return (x0 + together, x1 + together);
    }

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
