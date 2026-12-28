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
/// Meta and Ultraleap separate the start and stop of a pinch). The contact of each locked hand is
/// followed through a One Euro filter (Casiez et al., CHI 2012): steady at rest, quick in motion.</item>
/// <item>Slipping: the sign is measurably letting go. The grab freezes on that very frame, so the
/// opening fingers can never drag the window (the Heisenberg effect of mid-air selection).</item>
/// <item>Lost: the hand is out of view or the gap cannot be measured. The grab freezes and waits.</item>
/// <item>Released: slipping for <see cref="ReleaseFrames"/> frames spanning <see cref="ReleaseMilliseconds"/>,
/// or lost for <see cref="LostMilliseconds"/> (<see cref="OutOfViewMilliseconds"/> when the hand left through
/// an edge of the camera view, so it has time to come back).</item>
/// </list>
/// Returning to Held restarts the filter at the new observation. Claws use the meeting point of the tips,
/// frames use the index knuckle, and other signs use the palm centre.
/// Each held frame also measures where the camera would stop seeing the grip (<see cref="Limits"/>), from
/// the locked hand's joints, so the window's map can match the camera's edges to the screen's.
/// </summary>
internal sealed class GrabTracker
{
    // Shipped defaults used by the existing regression fixtures. A hold uses its own motion settings.
    /// <summary>Consecutive letting-go frames needed for a release.</summary>
    internal const int ReleaseFrames = 2;
    /// <summary>A release also needs this long since the first letting-go frame (one camera frame is ~33 ms).</summary>
    internal const long ReleaseMilliseconds = 60;
    /// <summary>A hand out of view or unmeasurable for this long ends the grab.</summary>
    internal const long LostMilliseconds = 400;
    /// <summary>A hand that left through an edge of the camera view is waited for this long instead.</summary>
    internal const long OutOfViewMilliseconds = 1200;
    /// <summary>Both tracked hands are still visible, but near contact hides the frame of one of them.</summary>
    internal const long OverlapMilliseconds = 2000;
    /// <summary>
    /// Two hands that hold two corners of one window hide each other for a moment whenever they pass. Letting go must
    /// then show for longer before it counts, and a hand out of view is always waited for as if it left through an edge.
    /// The window stands still meanwhile, so the longer proof costs nothing.
    /// </summary>
    internal const int PairedReleaseFrames = 3;
    internal const long PairedReleaseMilliseconds = 130;
    /// <summary>A hand last held this close (camera widths or heights) to where the camera stops seeing its grip left through that edge.</summary>
    internal const double EdgeZone = .06;
    // Time constants in Hz. The adaptive component uses screen spans per second on each axis.
    internal const double MinimumCutoffHz = 1.25, SpeedCoefficient = 20, DerivativeCutoffHz = 4;

    // A two-sign Move uses the same physical grip point for both locked signs. The
    // filters and the stop timers stay independent, so a glitch on one hand never
    // inherits elapsed time, velocity or confidence from the other.
    private sealed class Lane(string sign, long track, GestureMotionSettings motion, float confidence)
    {
        internal readonly string Sign = sign;
        internal readonly GestureMotionSettings Motion = motion;
        internal readonly float Confidence = motion.Confidence(confidence);
        internal readonly OneEuroFilter Filter = new(motion);
        internal long Track = track;
        internal long SlippingSince = -1, LostSince = -1;
        // Where this lane last held its sign, in raw camera coordinates.
        internal (double X, double Y)? Contact;
        internal int SlippingFrames;
        internal CameraEdge Edge;
        internal bool Recovering;
        internal (double X, double Y) Mapped, Original;
        internal readonly GripPhysics Physics = new();
    }

    private readonly GestureCompletion completion;
    private readonly Lane? left, right;
    private readonly bool paired;
    private bool wasHeld, projected;
    private long lastCapture100ns;
    private double sampleSeconds;

    /// <param name="paired">This tracker follows one of two hands that hold a window together (<see cref="CornerGrip"/>).</param>
    internal GrabTracker(GestureCompletion completion, GestureFrame frame, bool paired = false)
    {
        this.paired = paired;
        this.completion = completion ?? throw new ArgumentNullException(nameof(completion));
        ArgumentNullException.ThrowIfNull(frame);
        if (completion.Holds ? completion.LeftLock : GestureHandCondition.IsSign(completion.LeftSign))
            left = new(completion.LeftSign, completion.LeftTrackId, completion.LeftMotion, completion.MinimumConfidence);
        if (completion.Holds ? completion.RightLock : GestureHandCondition.IsSign(completion.RightSign))
            right = new(completion.RightSign, completion.RightTrackId, completion.RightMotion, completion.MinimumConfidence);
        // One display rectangle needs one response time. Both locks contribute equally,
        // and the earlier of the two duration limits always wins.
        Motion = left is not null && right is not null ? left.Motion with
        {
            DisplayResponseMilliseconds = (left.Motion.DisplayResponseMilliseconds + right.Motion.DisplayResponseMilliseconds) * .5,
            FastResponseMilliseconds = (left.Motion.FastResponseMilliseconds + right.Motion.FastResponseMilliseconds) * .5,
            MaximumGrabSeconds = Math.Min(left.Motion.MaximumGrabSeconds, right.Motion.MaximumGrabSeconds)
        } : left?.Motion ?? right?.Motion ?? GestureMotionSettings.Default;
        Mirror = frame.Mirror;
        if (TryAnchor(frame, out var point))
        {
            if (left is not null) left.Edge = NearestEdge(frame.Left, left);
            if (right is not null) right.Edge = NearestEdge(frame.Right, right);
            Anchored = true;
            Limits = MeasureLimits(frame, point);
            Position = point;
            if (!paired)
            {
                Project(frame, Limits, reset: true);
                if (left is not null) left.Original = left.Mapped;
                if (right is not null) right.Original = right.Mapped;
            }
        }
        wasHeld = Anchored;
        lastCapture100ns = frame.Timestamp100ns;
    }

    internal GestureMotionSettings Motion { get; }
    internal double DisplayDpi { get; set; } = 96;
    internal GrabHold State { get; private set; } = GrabHold.Held;
    internal bool Anchored { get; private set; }
    internal bool Mirror { get; }
    internal string? ReleaseReason { get; private set; }
    internal string LockSign => left?.Sign ?? completion.RightSign;
    /// <summary>Latest unsmoothed camera contact, mirrored as in the preview.</summary>
    internal (double X, double Y) Position { get; private set; }
    /// <summary>Absolute screen fractions after compensating for the current hand span and capture time.</summary>
    internal (double X, double Y) Mapped { get; private set; }
    internal (double X, double Y) Activity => left is not null && right is not null
        ? Midpoint(left.Filter.Activity, right.Filter.Activity) : left?.Filter.Activity ?? right?.Filter.Activity ?? default;
    internal CameraLimits? Limits { get; private set; }
    internal CameraEdge LostEdge { get; private set; }

    /// <param name="covered">The other hand is in front of or behind this one: a sign that cannot be read is then not a release.</param>
    internal GrabHold Update(GestureFrame frame, bool covered = false)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (State == GrabHold.Released || frame.Timestamp100ns <= lastCapture100ns) return State;
        sampleSeconds = (frame.Timestamp100ns - lastCapture100ns) / 1e7;
        lastCapture100ns = frame.Timestamp100ns;
        if (frame.Mirror != Mirror) return Release("the camera orientation changed");
        bool overlap = paired && covered && GestureRuntime.ValidTrack(frame.Left) && GestureRuntime.ValidTrack(frame.Right) &&
            frame.Left.TrackId == (left?.Track ?? completion.LeftTrackId) &&
            frame.Right.TrackId == (right?.Track ?? completion.RightTrackId);
        bool duplicate = (paired || left is not null && right is not null) &&
            GestureRuntime.ValidTrack(frame.Left) && GestureRuntime.ValidTrack(frame.Right) && frame.Left.TrackId == frame.Right.TrackId;
        var a = left is null ? GrabHold.Held : UpdateLane(left, frame.Left, covered, overlap, duplicate);
        if (a == GrabHold.Released) return a;
        var b = right is null ? GrabHold.Held : UpdateLane(right, frame.Right, covered, overlap, duplicate);
        if (b == GrabHold.Released) return b;
        LostEdge = (a == GrabHold.Lost ? left!.Edge : CameraEdge.None) |
                   (b == GrabHold.Lost ? right!.Edge : CameraEdge.None);
        if (a != GrabHold.Held || b != GrabHold.Held || !TryAnchor(frame, out var point))
        {
            wasHeld = false;
            return State = a == GrabHold.Slipping || b == GrabHold.Slipping ? GrabHold.Slipping : GrabHold.Lost;
        }
        Limits = MeasureLimits(frame, point);
        Position = point;
        if (!paired) Project(frame, Limits, reset: !wasHeld || !Anchored);
        Anchored = wasHeld = true;
        return State = GrabHold.Held;
    }

    private GrabHold UpdateLane(Lane lane, GestureHandSample hand, bool covered, bool overlap, bool duplicate)
    {
        var motion = lane.Motion;
        long now = lastCapture100ns;
        switch (duplicate ? GrabHold.Lost : Observe(lane, hand, covered))
        {
            case GrabHold.Held:
                lane.SlippingFrames = 0;
                lane.SlippingSince = lane.LostSince = -1;
                lane.Edge = NearestEdge(hand, lane);
                return GrabHold.Held;
            case GrabHold.Slipping:
                lane.LostSince = -1;
                if (lane.SlippingFrames++ == 0) lane.SlippingSince = now;
                if (lane.SlippingFrames >= (paired ? motion.PairedReleaseFrames : motion.ReleaseFrames) &&
                    now - lane.SlippingSince >= (paired ? motion.PairedReleaseMilliseconds : motion.ReleaseMilliseconds) * 10_000)
                    return Release(lane.Sign == GestureHandCondition.ClawClosed ? "the claw opened" : $"{lane.Sign} was released");
                return GrabHold.Slipping;
            default:
                lane.SlippingFrames = 0;
                lane.SlippingSince = -1;
                if (lane.LostSince < 0) lane.LostSince = now;
                // Overlap can obscure a thumb even with both hands in view. A missing
                // track receives only the normal loss grace for this sign.
                double wait = overlap ? motion.OverlapMilliseconds
                    : paired ? motion.PairedLossMilliseconds
                    : lane.Edge != CameraEdge.None ? motion.OutOfViewMilliseconds : motion.LostMilliseconds;
                if (now - lane.LostSince >= wait * 10_000)
                    return Release(overlap ? "the hands stayed obscured" : "the hand left the camera");
                return GrabHold.Lost;
        }
    }

    // Each hand has its own edge threshold, even when both move the same point.
    private CameraEdge NearestEdge(GestureHandSample hand, Lane lane)
    {
        var (x, y) = Contact(hand, lane.Sign);
        var room = Room(hand, lane.Sign) ?? new FrameRoom((float)x, (float)y, (float)(1 - x), (float)(1 - y));
        if (Mirror) room = room.Mirrored;
        double zone = lane.Motion.EdgeZone;
        var edge = CameraEdge.None;
        if (room.Left <= zone) edge |= CameraEdge.Left;
        if (room.Right <= zone) edge |= CameraEdge.Right;
        if (room.Up <= zone) edge |= CameraEdge.Top;
        if (room.Down <= zone) edge |= CameraEdge.Bottom;
        return edge;
    }

    // Where the camera stops seeing the grip, around the raw contact: the locked hand's room, mirrored like
    // the preview. When both hands hold the grab neither may leave, so the room is what both have.
    private CameraLimits? MeasureLimits(GestureFrame frame, (double X, double Y) point)
    {
        FrameRoom? room = null;
        if (left is not null && !Include(ref room, Room(frame.Left, completion.LeftSign))) return null;
        if (right is not null && !Include(ref room, Room(frame.Right, completion.RightSign))) return null;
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

    private static GrabHold Observe(Lane lane, GestureHandSample hand, bool covered)
    {
        if (!GestureRuntime.ValidTrack(hand)) return GrabHold.Lost;
        string sign = lane.Sign;
        if (hand.TrackId != lane.Track)
        {
            // A new track can restore a lost lane only with fresh and unambiguous evidence.
            // A clear hand that still holds the sign where the lane lost it is the same hand under a new identity.
            if (lane.LostSince >= 0 && (GestureHandCondition.Matches(hand, sign, lane.Confidence) || Returned(lane, hand)))
            {
                lane.Track = hand.TrackId;
                lane.Contact = Contact(hand, sign);
                return GrabHold.Held;
            }
            return GrabHold.Lost;
        }
        if (GestureHandCondition.IsClaw(sign) && !float.IsFinite(hand.PinchRatio)) return GrabHold.Lost;
        if (Keeps(hand, sign, lane.Confidence, (float)(lane.Motion.KeepConfidencePercent / 100)))
        {
            lane.Contact = Contact(hand, sign);
            return GrabHold.Held;
        }
        // A picture too unclear to start a sign cannot prove that this one ended: the hold pauses
        // (the window stays still and the loss wait runs) instead of counting towards a release.
        if (hand.Unclear) return GrabHold.Lost;
        // A hidden thumb is inconclusive. A clear change of face, an open hand or a fist
        // must still end the hold when the hands are close together.
        if (GestureHandCondition.Corner(sign) is var corner && corner != Corner.None)
        {
            if (hand.OpenShape || hand.FistShape || GestureHandCondition.IsExclusivePose(hand.Sign) ||
                hand.Corner != Corner.None && hand.Corner != corner)
                return GrabHold.Slipping;
            if (hand.CornerUnsure || covered) return GrabHold.Lost;
        }
        return GrabHold.Slipping;
    }

    /// <summary>
    /// The grip holds while the locked sign is shown or kept on weaker evidence. A closed claw holds while
    /// the thumb stays on the index fingertip (the keep threshold), even if the other fingers curl.
    /// </summary>
    internal static bool Keeps(GestureHandSample hand, string sign, float minimumConfidence,
        float keepRatio = GestureRuntime.KeepConfidenceRatio) =>
        sign == GestureHandCondition.ClawClosed
            ? GestureRuntime.ValidTrack(hand) && hand.ClawClosedHeld && !GestureHandCondition.IsExclusivePose(hand.Sign)
            : GestureHandCondition.Matches(hand, sign, minimumConfidence) || GestureHandCondition.Sustains(hand, sign, minimumConfidence, keepRatio);

    // Project before filtering: changes in hand size, depth and aspect are part of the observed
    // movement. Paired trackers are projected together, only once both contacts are valid.
    internal void Project(GestureFrame frame, CameraLimits? range, bool reset, (double X, double Y)? target = null)
    {
        double at = frame.Timestamp100ns / 10_000_000d;
        // Filter each contact before sharing the midpoint. Otherwise one hand's
        // shake leaks through the stationary hand's independent filter.
        bool jointMove = left is not null && right is not null;
        var center = Position;
        if (left is not null && right is not null)
        {
            var a = FilterContact(left, frame.Left, out var aRoom);
            var b = FilterContact(right, frame.Right, out var bRoom);
            center = Midpoint(a, b);
            if (aRoom is { } first && bRoom is { } second)
            {
                var room = FrameRoom.Shared(first, second);
                range = new CameraLimits(center.X - room.Left, center.Y - room.Up, center.X + room.Right, center.Y + room.Down);
            }
        }
        if (left is not null) ProjectLane(left);
        if (right is not null) ProjectLane(right);
        Mapped = left is not null && right is not null
            ? Midpoint(left.Mapped, right.Mapped) : left?.Mapped ?? right?.Mapped ?? default;
        projected = true;

        (double X, double Y) FilterContact(Lane lane, GestureHandSample hand, out FrameRoom? room)
        {
            var (x, y) = Contact(hand, lane.Sign);
            if (Mirror) x = 1 - x;
            if (reset) lane.Filter.Reset(at, x, y);
            var filtered = lane.Filter.Filter(at, x, y);
            room = Room(hand, lane.Sign);
            if (room is { } raw)
            {
                // Preserve each hand's measured extents relative to its filtered anchor.
                var r = Mirror ? raw.Mirrored : raw;
                float dx = (float)(filtered.X - x), dy = (float)(filtered.Y - y);
                room = new FrameRoom(r.Left + dx, r.Up + dy, r.Right - dx, r.Down - dy);
            }
            return filtered;
        }

        void ProjectLane(Lane lane)
        {
            var motion = lane.Motion;
            var point = target ?? CameraReach.Normalize(center, range, motion);
            if (reset)
            {
                if (!jointMove) lane.Filter.Reset(at, point.X, point.Y);
                lane.Recovering = projected;
            }
            else if (!jointMove) point = lane.Filter.Filter(at, point.X, point.Y);
            else
            {
                var raw = CameraReach.Normalize(Position, Limits, motion);
                if (raw.X is 0 or 1) point.X = raw.X;
                if (raw.Y is 0 or 1) point.Y = raw.Y;
            }

            // Catch up in measured steps after an occlusion. The first lock jumps immediately.
            if (lane.Recovering)
            {
                double x = point.X - lane.Mapped.X, y = point.Y - lane.Mapped.Y;
                double distance = Math.Max(Math.Abs(x), Math.Abs(y));
                double reach = motion.RecoverySpeed * Math.Min(sampleSeconds, motion.RecoveryIntervalMilliseconds / 1000d);
                if (distance > reach)
                {
                    double fraction = reach / distance;
                    lane.Mapped = (lane.Mapped.X + x * fraction, lane.Mapped.Y + y * fraction);
                    return;
                }
                lane.Recovering = false;
            }
            lane.Mapped = point;
        }
    }

    // Apply calibration and speed limits to each hand before averaging a two-sign Move.
    internal (double X, double Y) ScreenPoint(Edges screen, long time, bool atLock = false)
    {
        (double X, double Y) Place(Lane lane) =>
            lane.Physics.Map(atLock ? lane.Original : lane.Mapped, screen, lane.Motion, DisplayDpi, time);
        return left is not null && right is not null ? Midpoint(Place(left), Place(right)) : Place((left ?? right)!);
    }

    private static (double X, double Y) Midpoint((double X, double Y) a, (double X, double Y) b) =>
        ((a.X + b.X) * .5, (a.Y + b.Y) * .5);

    // How far, as a share of the camera picture, a returning hand may be from where the lane last held its sign.
    internal const double ReturnReach = .2;

    // A hand that left the tracker for a moment (blur, a hand crossing the face) can return under a new
    // identity. It continues the hold only when its picture is clear, it still holds the sign and it is
    // close to where the lane last held it. Any other hand needs the full evidence that starts a sign.
    private static bool Returned(Lane lane, GestureHandSample hand)
    {
        if (hand.Unclear || lane.Contact is not { } last) return false;
        if (GestureHandCondition.IsClaw(lane.Sign) && !float.IsFinite(hand.PinchRatio)) return false;
        if (!Keeps(hand, lane.Sign, lane.Confidence, (float)(lane.Motion.KeepConfidencePercent / 100))) return false;
        var (x, y) = Contact(hand, lane.Sign);
        double dx = x - last.X, dy = y - last.Y;
        return dx * dx + dy * dy <= ReturnReach * ReturnReach;
    }

    // Contacts and the room around them are in raw camera coordinates until the final mirror.
    private bool TryAnchor(GestureFrame frame, out (double X, double Y) point)
    {
        point = default;
        if (left is not null && !GestureRuntime.ValidTrack(frame.Left) || right is not null && !GestureRuntime.ValidTrack(frame.Right) ||
            left is null && right is null) return false;
        var (x, y) = left is not null ? Contact(frame.Left, completion.LeftSign) : Contact(frame.Right, completion.RightSign);
        if (left is not null && right is not null)
        {
            var other = Contact(frame.Right, completion.RightSign);
            x = (x + other.X) * .5;
            y = (y + other.Y) * .5;
        }
        point = (frame.Mirror ? 1 - x : x, y);
        return true;
    }

    private static (double X, double Y) Contact(GestureHandSample hand, string sign)
    {
        (float X, float Y)? contact = GestureHandCondition.IsClaw(sign) ? hand.ClawPoint
            : GestureHandCondition.Corner(sign) != Corner.None ? hand.CornerPoint : null;
        return contact is { X: >= 0 and <= 1, Y: >= 0 and <= 1 } point
            ? point : (hand.CenterX, hand.CenterY);
    }
}

/// <summary>
/// Per-axis One Euro filter with an acceleration term. Camera coordinates already include the
/// current joint extents and are in fractions of a screen axis. Multiplying by the corresponding
/// pixel span scales position, velocity and acceleration together, even on a portrait display.
/// </summary>
internal sealed class OneEuroFilter(GestureMotionSettings settings)
{
    internal OneEuroFilter(double minimumCutoffHz, double speedCoefficient, double derivativeCutoffHz)
        : this(new GestureMotionSettings
        {
            MinimumCutoffHz = minimumCutoffHz, SpeedCoefficient = speedCoefficient, DerivativeCutoffHz = derivativeCutoffHz,
        }) { }

    private bool started;
    private double lastTime;
    private Axis horizontal, vertical;

    internal (double X, double Y) Activity => (horizontal.Activity, vertical.Activity);

    internal void Reset(double timeSeconds, double valueX, double valueY)
    {
        started = true;
        lastTime = timeSeconds;
        horizontal = new(valueX);
        vertical = new(valueY);
    }

    internal (double X, double Y) Filter(double timeSeconds, double valueX, double valueY)
    {
        if (!started) Reset(timeSeconds, valueX, valueY);
        double dt = timeSeconds - lastTime;
        if (!(dt > 0) || !double.IsFinite(valueX) || !double.IsFinite(valueY))
            return (horizontal.Output, vertical.Output);

        lastTime = timeSeconds;
        double blend = 1 - Math.Exp(-2 * Math.PI * settings.DerivativeCutoffHz * dt);
        // A separate time constant slows the output without changing the measured input velocity.
        double inertia = settings.InertiaMilliseconds;
        double response = inertia > 0 ? 1 - Math.Exp(-dt * 1000 / inertia) : 1;
        return (Step(ref horizontal, valueX), Step(ref vertical, valueY));

        double Step(ref Axis axis, double observed)
        {
            // An isolated large jump gives a velocity-adaptive filter the wrong instruction:
            // it would put its highest weight on the worst sample. Check ambiguous interior
            // jumps once. First lock, genuinely fast continuous motion and endpoints stay direct.
            double change = observed - axis.Last;
            if (observed is > 0 and < 1 && settings.SpikeThreshold > 0 &&
                Math.Abs(change) > settings.SpikeThreshold + 2 * Math.Abs(axis.Velocity) * dt &&
                (!axis.Checking || Math.Abs(observed - axis.Suspect) > Math.Abs(change) * .65))
            {
                axis.Suspect = observed;
                axis.Checking = true;
                return axis.Output;
            }
            axis.Checking = false;
            // Estimate shake from small direction reversals rather than from absolute speed.
            // A consistent slow pan escapes the band because distance is measured from
            // the last accepted point, not from the previous noisy observation.
            double rawDelta = observed - axis.Raw;
            double shake = rawDelta * axis.RawDelta < 0 ? Math.Min(Math.Abs(rawDelta), Math.Abs(axis.RawDelta)) : 0;
            axis.Raw = observed;
            axis.RawDelta = rawDelta;
            double memory = 1 - Math.Exp(-1000 * dt / settings.NoiseMemoryMilliseconds);
            axis.Noise += memory * (Math.Min(shake, settings.JitterBand * 3) - axis.Noise);
            double band = settings.JitterBand + axis.Noise * settings.JitterMultiplier;
            if (observed is > 0 and < 1 && Math.Abs(change) < band && Math.Abs(axis.Velocity) * dt < band)
                observed = axis.Last;
            double previous = axis.Velocity;
            double stride = observed - axis.Last;
            axis.Last = observed;
            axis.Velocity += blend * (stride / dt - previous);
            double acceleration = (axis.Velocity - previous) / dt;
            // A sudden reversal can have near-zero filtered velocity. Let acceleration raise
            // the cutoff over a short capture interval without projecting past the hand.
            double interval = Math.Min(dt, settings.AccelerationIntervalMilliseconds / 1000d);
            double boost = Math.Min(settings.AccelerationWeight * Math.Abs(acceleration) * interval, Math.Abs(stride) / dt);
            double pace = Math.Abs(axis.Velocity) + boost;
            double motion = Math.Clamp(pace - settings.NoiseFloor, 0, settings.MaximumSpeed);
            axis.Activity = Math.Min(1, motion);
            double hz = settings.MinimumCutoffHz + settings.SpeedCoefficient * motion;
            double weight = 1 - Math.Exp(-2 * Math.PI * hz * dt);
            // Reaching the usable camera boundary must not require another sample.
            if (observed is 0 or 1) return axis.Output = axis.Position = observed;
            axis.Position += weight * (observed - axis.Position);
            axis.Output = inertia > 0 ? axis.Output + response * (axis.Position - axis.Output) : axis.Position;
            return axis.Output;
        }
    }

    private struct Axis(double initial)
    {
        internal double Raw = initial, RawDelta, Noise, Suspect;
        internal bool Checking;
        internal double Last = initial, Position = initial, Output = initial, Velocity, Activity;
    }
}
