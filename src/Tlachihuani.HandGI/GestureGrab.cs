// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame grip tracking shared by practice and native window control)
using Corner = HandGI.Core.Vision.WindowCorner;
using FrameRoom = HandGI.Core.Vision.FrameRoom;

namespace HandGI.App;

/// <summary>Where a grab stands after one camera frame.</summary>
internal enum GrabHold
{
    /// <summary>Every locked hand keeps its sign: the grabbed window follows the hand.</summary>
    Held,
    /// <summary>A locked hand is measured but no longer keeps its sign: the window stops at once.</summary>
    Slipping,
    /// <summary>A locked hand is out of view or cannot be measured: the window waits where it is.</summary>
    Lost,
    /// <summary>The grip has let go. The window stays where it was last held.</summary>
    Released
}

/// <summary>
/// One grab, held by the locked sign(s) of a completed gesture, decided again on every camera frame.
/// <list type="bullet">
/// <item>Held: each locked hand keeps its sign, judged by the looser keep threshold (hysteresis, as
/// Meta and Ultraleap separate the start and stop of a pinch). The palm of the locked hand(s) is
/// followed through a One Euro filter (Casiez et al., CHI 2012): steady at rest, quick in motion.</item>
/// <item>Slipping: the sign is measurably letting go. The grab freezes on that very frame, so the
/// opening fingers can never drag the window (the Heisenberg effect of mid-air selection).</item>
/// <item>Lost: the hand is out of view or the gap cannot be measured. The grab freezes and waits.</item>
/// <item>Released: slipping for <see cref="ReleaseFrames"/> frames spanning <see cref="ReleaseMilliseconds"/>,
/// or lost for <see cref="LostMilliseconds"/> (<see cref="OutOfViewMilliseconds"/> when the hand left through
/// an edge of the camera view, so it has time to come back).</item>
/// </list>
/// Returning to Held re-anchors the hand, so the grab never jumps by the movement made while frozen.
/// The palm centre (wrist and four knuckles) moves the grab: opening or closing the fingers barely moves it.
/// Each held frame also measures where the camera would stop seeing the grip (<see cref="Limits"/>), from
/// the locked hand's joints, so the window's map can match the camera's edges to the screen's.
/// </summary>
internal sealed class GrabTracker
{
    /// <summary>Consecutive letting-go frames needed for a release.</summary>
    internal const int ReleaseFrames = 2;
    /// <summary>A release also needs this long since the first letting-go frame (one camera frame is ~33 ms).</summary>
    internal const long ReleaseMilliseconds = 60;
    /// <summary>A hand out of view or unmeasurable for this long ends the grab.</summary>
    internal const long LostMilliseconds = 400;
    /// <summary>A hand that left through an edge of the camera view is waited for this long instead.</summary>
    internal const long OutOfViewMilliseconds = 1200;
    /// <summary>
    /// Two hands that hold two corners of one window hide each other for a moment whenever they pass. Letting go must
    /// then show for longer before it counts, and a hand out of view is always waited for as if it left through an edge.
    /// The window stands still meanwhile, so the longer proof costs nothing.
    /// </summary>
    internal const int PairedReleaseFrames = 3;
    internal const long PairedReleaseMilliseconds = 130;
    /// <summary>A hand last held this close (camera widths or heights) to where the camera stops seeing its grip left through that edge.</summary>
    internal const double EdgeZone = .06;
    // One Euro filter in frame-width units: about 1 Hz at rest, about 6 Hz at half a frame per second.
    internal const double MinimumCutoffHz = 1.0, SpeedCoefficient = 10.0, DerivativeCutoffHz = 1.0;

    private readonly GestureCompletion completion;
    private readonly bool left, right, paired;
    private bool covered;
    private long leftTrack, rightTrack;
    private readonly OneEuroFilter filter = new(MinimumCutoffHz, SpeedCoefficient, DerivativeCutoffHz);
    private (double X, double Y) anchor, lastPoint;
    private CameraLimits? limits;
    private bool anchored, wasHeld;
    private int slippingFrames;
    private long slippingSince = -1, lostSince = -1, lastTimestamp = -1;

    /// <param name="paired">This tracker follows one of two hands that hold a window together (<see cref="CornerGrip"/>).</param>
    internal GrabTracker(GestureCompletion completion, GestureFrame frame, bool paired = false)
    {
        this.paired = paired;
        this.completion = completion ?? throw new ArgumentNullException(nameof(completion));
        ArgumentNullException.ThrowIfNull(frame);
        // A gesture without a lock follows every hand assigned a sign, as Move window always has.
        left = completion.Holds ? completion.LeftLock : GestureHandCondition.IsSign(completion.LeftSign);
        right = completion.Holds ? completion.RightLock : GestureHandCondition.IsSign(completion.RightSign);
        leftTrack = completion.LeftTrackId;
        rightTrack = completion.RightTrackId;
        Mirror = frame.Mirror;
        if (TryAnchor(frame, out var point))
        {
            Reanchor(frame, point);
            limits = MeasureLimits(frame, point);
            lastPoint = point;
        }
        wasHeld = anchored;
        lastTimestamp = frame.TimestampMilliseconds;
    }

    internal GrabHold State { get; private set; } = GrabHold.Held;
    /// <summary>The locked hand was in view when the grab began, so it has a starting point.</summary>
    internal bool Anchored => anchored;
    internal bool Mirror { get; }
    /// <summary>Accumulated movement while held, in camera-frame widths and heights (mirrored like the preview).</summary>
    internal double OffsetX { get; private set; }
    internal double OffsetY { get; private set; }
    /// <summary>Why the grab let go; null while it holds.</summary>
    internal string? ReleaseReason { get; private set; }
    /// <summary>The locked sign that holds the grab (the first locked hand's).</summary>
    internal string LockSign => left ? completion.LeftSign : completion.RightSign;
    /// <summary>Where the locked hand is now (One Euro filtered), in camera widths and heights, mirrored like the preview.</summary>
    internal (double X, double Y) Position => anchor;
    /// <summary>
    /// Counts the starting points: the grab began, the hand came back after a pause, or the grab was rebased.
    /// Whatever maps the hand onto the screen starts again at each one, so the window never jumps.
    /// </summary>
    internal int Anchors { get; private set; }
    /// <summary>Where the camera stops seeing the grip, in the units of <see cref="Position"/>; null when the joints cannot tell.</summary>
    internal CameraLimits? Limits => limits;
    /// <summary>The camera edge a lost hand left through; None while it is held, or when it was not near an edge.</summary>
    internal CameraEdge LostEdge { get; private set; }

    /// <summary>Starts the accumulated movement, and any map of the hand, again from here (after Windows restored a maximized window).</summary>
    internal void Rebase() { OffsetX = OffsetY = 0; Anchors++; }

    /// <param name="covered">The other hand is in front of or behind this one: a sign that cannot be read is then not a release.</param>
    internal GrabHold Update(GestureFrame frame, bool covered = false)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (State == GrabHold.Released) return State;
        this.covered = covered;
        long now = frame.TimestampMilliseconds;
        if (now <= lastTimestamp) return State;
        lastTimestamp = now;
        if (frame.Mirror != Mirror) return Release("the camera orientation changed");
        var leftState = left ? Lane(frame.Left, completion.LeftSign, ref leftTrack) : GrabHold.Held;
        var rightState = right ? Lane(frame.Right, completion.RightSign, ref rightTrack) : GrabHold.Held;
        var hold = leftState == GrabHold.Slipping || rightState == GrabHold.Slipping ? GrabHold.Slipping
            : leftState == GrabHold.Lost || rightState == GrabHold.Lost ? GrabHold.Lost : GrabHold.Held;
        switch (hold)
        {
            case GrabHold.Held:
                slippingFrames = 0; slippingSince = -1; lostSince = -1; LostEdge = CameraEdge.None;
                if (!TryAnchor(frame, out var point)) { State = GrabHold.Lost; Lose(now); wasHeld = false; return State; }
                limits = MeasureLimits(frame, point);
                lastPoint = point;
                if (!wasHeld || !anchored) Reanchor(frame, point);
                else
                {
                    var smooth = filter.Filter(frame.Timestamp100ns / 1e7, point.X, point.Y);
                    OffsetX += smooth.X - anchor.X;
                    OffsetY += smooth.Y - anchor.Y;
                    anchor = smooth;
                }
                wasHeld = true;
                return State = GrabHold.Held;
            case GrabHold.Slipping:
                wasHeld = false; lostSince = -1; LostEdge = CameraEdge.None;
                if (slippingFrames++ == 0) slippingSince = now;
                if (slippingFrames >= (paired ? PairedReleaseFrames : ReleaseFrames) &&
                    now - slippingSince >= (paired ? PairedReleaseMilliseconds : ReleaseMilliseconds))
                    return Release(GestureHandCondition.IsJointSign(LockSign) && LockSign == GestureHandCondition.ClawClosed
                        ? "the claw opened" : $"{LockSign} was released");
                return State = GrabHold.Slipping;
            default:
                wasHeld = false; slippingFrames = 0; slippingSince = -1;
                Lose(now);
                if (now - lostSince >= (LostEdge == CameraEdge.None && !paired ? LostMilliseconds : OutOfViewMilliseconds))
                    return Release("the hand left the camera");
                return State = GrabHold.Lost;
        }
    }

    // The hand is out of view or unmeasurable: the grab waits, and remembers the camera edge the hand most
    // likely left through. A hand that left through an edge is given longer to come back.
    private void Lose(long now)
    {
        if (lostSince >= 0) return;
        lostSince = now;
        LostEdge = NearestEdge();
    }

    // A hand last held this close to where the camera stops seeing its grip left through that edge. Without
    // a measurement of the joints, the palm centre itself near the picture's border tells the same.
    private CameraEdge NearestEdge()
    {
        if (!anchored) return CameraEdge.None;
        var (x, y) = lastPoint;
        var (minX, minY, maxX, maxY) = limits is CameraLimits measured
            ? (measured.Left, measured.Top, measured.Right, measured.Bottom) : (0d, 0d, 1d, 1d);
        var edge = CameraEdge.None;
        if (x - minX <= EdgeZone) edge |= CameraEdge.Left;
        if (maxX - x <= EdgeZone) edge |= CameraEdge.Right;
        if (y - minY <= EdgeZone) edge |= CameraEdge.Top;
        if (maxY - y <= EdgeZone) edge |= CameraEdge.Bottom;
        return edge;
    }

    // Where the camera stops seeing the grip, around the raw palm centre: the locked hand's room, mirrored like
    // the preview. When both hands hold the grab neither may leave, so the room is what both have.
    private CameraLimits? MeasureLimits(GestureFrame frame, (double X, double Y) point)
    {
        FrameRoom? room = null;
        if (left && !Include(ref room, Room(frame.Left, completion.LeftSign))) return null;
        if (right && !Include(ref room, Room(frame.Right, completion.RightSign))) return null;
        if (room is not FrameRoom found) return null;
        if (frame.Mirror) found = found.Mirrored;
        return new CameraLimits(point.X - found.Left, point.Y - found.Up, point.X + found.Right, point.Y + found.Down);
    }

    // A claw is held while its gap can be measured, a hand frame while its thumb and index finger can; any other sign
    // while the whole hand can be read.
    private static FrameRoom? Room(GestureHandSample hand, string sign) =>
        GestureHandCondition.IsClaw(sign) ? hand.ClawRoom : GestureHandCondition.IsJointSign(sign) ? hand.CornerRoom : hand.HandRoom;

    private static bool Include(ref FrameRoom? room, FrameRoom? hand)
    {
        if (hand is not FrameRoom measured) return false;
        room = room is FrameRoom other ? FrameRoom.Shared(other, measured) : measured;
        return true;
    }

    private GrabHold Release(string reason)
    {
        ReleaseReason = reason;
        return State = GrabHold.Released;
    }

    private GrabHold Lane(GestureHandSample hand, string sign, ref long track)
    {
        if (!GestureRuntime.ValidTrack(hand)) return GrabHold.Lost;
        if (hand.TrackId != track)
        {
            // The tracker may lose and find the same hand again under a new identity. While this lane
            // waits, a hand may take it over only by plainly showing the locked sign (the strict test).
            if (lostSince >= 0 && GestureHandCondition.Matches(hand, sign, completion.MinimumConfidence))
            {
                track = hand.TrackId;
                return GrabHold.Held;
            }
            return GrabHold.Lost;
        }
        // A claw whose gap cannot be measured this frame (a fingertip out of view) is not a release.
        if (GestureHandCondition.IsClaw(sign) && !float.IsFinite(hand.PinchRatio)) return GrabHold.Lost;
        if (Keeps(hand, sign, completion.MinimumConfidence)) return GrabHold.Held;
        // Neither is a hand frame whose thumb or index finger is out of the picture, nor a hand hidden by the other
        // one, unless it plainly shows an open hand or a fist.
        if (GestureHandCondition.Corner(sign) != Corner.None && hand.CornerUnsure || covered && !hand.OpenShape && !hand.FistShape)
            return GrabHold.Lost;
        return GrabHold.Slipping;
    }

    /// <summary>
    /// The grip holds while the locked sign is shown or kept on weaker evidence. A closed claw holds while
    /// the thumb stays on the index fingertip (the keep threshold), even if the other fingers curl.
    /// </summary>
    internal static bool Keeps(GestureHandSample hand, string sign, float minimumConfidence) =>
        sign == GestureHandCondition.ClawClosed
            ? GestureRuntime.ValidTrack(hand) && hand.ClawClosedHeld
            : GestureHandCondition.Matches(hand, sign, minimumConfidence) || GestureHandCondition.Sustains(hand, sign, minimumConfidence);

    private void Reanchor(GestureFrame frame, (double X, double Y) point)
    {
        filter.Reset(frame.Timestamp100ns / 1e7, point.X, point.Y);
        anchor = point;
        anchored = true;
        Anchors++;
    }

    // The palm centre of the locked hand(s), mirrored like the preview the user watches.
    private bool TryAnchor(GestureFrame frame, out (double X, double Y) point)
    {
        point = default;
        if (left && !GestureRuntime.ValidTrack(frame.Left) || right && !GestureRuntime.ValidTrack(frame.Right) || !left && !right) return false;
        double x = left && right ? (frame.Left.CenterX + frame.Right.CenterX) * .5 : left ? frame.Left.CenterX : frame.Right.CenterX;
        double y = left && right ? (frame.Left.CenterY + frame.Right.CenterY) * .5 : left ? frame.Left.CenterY : frame.Right.CenterY;
        point = (frame.Mirror ? 1 - x : x, y);
        return true;
    }
}

/// <summary>
/// The One Euro filter (Casiez, Roussel and Vogel, CHI 2012) for a 2-D point: a low-pass filter whose
/// cutoff rises with speed, so a still hand stays still and a moving hand is followed with little lag.
/// </summary>
internal sealed class OneEuroFilter(double minimumCutoffHz, double speedCoefficient, double derivativeCutoffHz)
{
    private bool started;
    private double lastTime, rawX, rawY, x, y, dx, dy;

    internal void Reset(double timeSeconds, double valueX, double valueY)
    {
        started = true;
        lastTime = timeSeconds;
        rawX = x = valueX;
        rawY = y = valueY;
        dx = dy = 0;
    }

    internal (double X, double Y) Filter(double timeSeconds, double valueX, double valueY)
    {
        if (!started) { Reset(timeSeconds, valueX, valueY); return (x, y); }
        double dt = timeSeconds - lastTime;
        if (!(dt > 0) || !double.IsFinite(valueX) || !double.IsFinite(valueY)) return (x, y);
        lastTime = timeSeconds;
        double derivativeAlpha = Alpha(derivativeCutoffHz, dt);
        dx += derivativeAlpha * ((valueX - rawX) / dt - dx);
        dy += derivativeAlpha * ((valueY - rawY) / dt - dy);
        rawX = valueX;
        rawY = valueY;
        double alpha = Alpha(minimumCutoffHz + speedCoefficient * Math.Sqrt(dx * dx + dy * dy), dt);
        x += alpha * (valueX - x);
        y += alpha * (valueY - y);
        return (x, y);
    }

    private static double Alpha(double cutoffHz, double dt)
    {
        double tau = 1 / (2 * Math.PI * cutoffHz);
        return 1 / (1 + tau / dt);
    }
}
