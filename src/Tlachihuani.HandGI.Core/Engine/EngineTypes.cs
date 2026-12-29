// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (runs on every camera frame and in tight GPU and training loops; its own messages reach Tlachihuani.log through the HandGI log bridge)
using HandGI.Core.Gestures;
using HandGI.Core.Vision;

namespace HandGI.Core.Engine;

public enum EngineState { Stopped, Starting, Preparing, Running, Faulted }

/// <summary>How the processing thread is scheduled. Auto decides from the machine; the others are obeyed exactly.</summary>
public enum SchedulingMode { Auto, Realtime, Normal }

public sealed record SchedulingDecision(bool UseMmcss, ThreadPriority Priority, string Reason);

/// <summary>
/// Picks the processing-thread scheduling for the machine it runs on. A small machine (4 logical
/// processors or fewer) keeps Normal priority so the window always has a core to repaint; larger
/// machines join MMCSS "Games" at above-normal priority. An explicit choice is never second-guessed.
/// The core count is a parameter so the self-test can inject hardware this computer does not have.
/// </summary>
public static class SchedulingPolicy
{
    public const int SmallMachineLogicalProcessors = 4;

    public static SchedulingDecision Decide(SchedulingMode mode, int logicalProcessors) => mode switch
    {
        SchedulingMode.Normal => new(false, ThreadPriority.Normal, "Normal priority (chosen in Setup)."),
        SchedulingMode.Realtime => new(true, ThreadPriority.AboveNormal, "MMCSS \"Games\" and above-normal priority (chosen in Setup)."),
        _ when logicalProcessors <= SmallMachineLogicalProcessors => new(false, ThreadPriority.Normal,
            $"{logicalProcessors} logical processors: normal priority, so the window always keeps a core to repaint."),
        _ => new(true, ThreadPriority.AboveNormal,
            $"{logicalProcessors} logical processors: the processing thread joins MMCSS \"Games\" at above-normal priority."),
    };

    /// <summary>Preview width: a smaller preview on small machines halves the window's drawing work.</summary>
    public static (int Width, string Reason) PreviewWidth(int requested, int logicalProcessors, bool explicitChoice)
    {
        if (explicitChoice || logicalProcessors > SmallMachineLogicalProcessors) return (requested, $"Preview {requested} px wide.");
        int width = Math.Min(requested, 640);
        return (width, $"{logicalProcessors} logical processors: preview reduced to {width} px wide (recognition is unchanged).");
    }

    /// <summary>
    /// After both did the same work on the same picture: does the graphics chip keep it? It wins a near tie,
    /// because it leaves the processor to the other programs. NaN means that the chip could not run the models.
    /// </summary>
    internal static bool ChipWins(double chipMs, double processorMs) => double.IsFinite(chipMs) && !(processorMs < chipMs * .8);

    /// <summary>A picture that takes this long is a noticeable load: the engine then rests while there is nothing to see.</summary>
    internal static bool SavesWork(bool processor, double measuredMs) => processor || measuredMs > 12;

    /// <summary>No hand has been in view for a second: the work can move to another device without interrupting a gesture.</summary>
    internal static bool MayMove(long now100ns, long handSeen100ns) => now100ns - handSeen100ns > 10_000_000;

    /// <summary>Pictures between two searches for a second hand while one is tracked, when the engine saves work.</summary>
    internal const int SavingSecondHandEvery = 3;

    /// <summary>
    /// When the engine saves work: with no hand in view for three seconds, ten pictures a second are enough to
    /// notice one. The first hand it sees brings back every picture.
    /// </summary>
    internal static bool Rests(long now100ns, long handSeen100ns, long processed100ns) =>
        now100ns - handSeen100ns > 30_000_000 && now100ns - processed100ns is >= 0 and < 950_000;
}

/// <summary>The adapter that runs the hand models (-1: the processor) and its name.</summary>
public sealed record DeviceInUse(int Adapter, string Name);

public sealed class EngineOptions
{
    /// <summary>DXGI adapter index; with <see cref="Gpu.OrtFactory.CpuAdapter"/> (-1) the processor does the work.</summary>
    public int DxgiIndex { get; set; }
    public string DeviceName { get; set; } = "";
    /// <summary>
    /// HandGI chose this graphics chip by itself and has no figures for it: the processor works from the first picture,
    /// and the chip takes over when it is ready, unless the processor is clearly faster.
    /// </summary>
    public bool CompareWithProcessor { get; set; }
    /// <summary>A graphics chip that is not known to be fast averages the picture the light way (<see cref="PictureSampling.Light"/>).</summary>
    public bool LightSampling { get; set; }
    public bool AllowCpuFallback { get; set; }
    public YuvRange Range { get; set; } = YuvRange.Limited;
    public float PalmThreshold { get; set; } = 0.5f;
    public float PresenceThreshold { get; set; } = 0.5f;
    public bool Preview { get; set; } = true;
    public int PreviewMaxWidth { get; set; } = 960;
    public bool Mirror { get; set; } = true;
    public SchedulingMode Scheduling { get; set; } = SchedulingMode.Auto;

    public EngineOptions Clone() => (EngineOptions)MemberwiseClone();
}

/// <summary>Everything the window or the service host needs to know about one processed frame (a copy).</summary>
/// <summary>One anatomically identified hand in this frame; coordinates are never preview-mirrored.</summary>
public sealed class HandFrame
{
    public bool HasHand;
    public long TrackId;
    public string? SignName;
    public float Confidence;
    public float OpenPalmGeometrySupport;
    internal bool PossiblePalmDown;
    /// <summary>All four fingers point up. Null on reports made without measuring the joints.</summary>
    public bool? Upright;
    /// <summary>The landmarks alone show an open hand (every digit straight). Never changes SignName.</summary>
    public bool OpenShape;
    /// <summary>The landmarks alone show the four fingers folded (a fist or a thumb sign). Never changes SignName.</summary>
    public bool FistShape;
    /// <summary>The joints and the hand's side show its back to the camera (BackOfHandEvidence).</summary>
    public bool BackFacing;
    /// <summary>The joints and the hand's side show its palm to the camera. Neither flag: edge-on or unknown.</summary>
    public bool PalmFacing;
    /// <summary>Thumb tip to index fingertip over the hand's length (see ClawEvidence); NaN when it cannot be measured.</summary>
    public float PinchRatio = float.NaN;
    /// <summary>The joints alone show a closed claw: thumb tip on the index fingertip, other fingers up. Never changes SignName.</summary>
    public bool ClawClosed;
    /// <summary>The joints alone show an open claw: thumb apart from the index fingertip, other fingers up. Never changes SignName.</summary>
    public bool ClawOpen;
    /// <summary>Weaker evidence that keeps a closed claw already held (hysteresis); it never starts one.</summary>
    public bool ClawClosedHeld;
    /// <summary>Weaker evidence that keeps an open claw already held (hysteresis); it never starts one.</summary>
    public bool ClawOpenHeld;
    /// <summary>The window corner this hand clearly frames (see CornerEvidence); None without a hand frame. Never changes SignName.</summary>
    public WindowCorner Corner;
    /// <summary>Weaker evidence that keeps a hand frame already held (hysteresis); it never starts one.</summary>
    public WindowCorner CornerHeld;
    /// <summary>The joints show a straight index finger over folded ones: the classifier's fist and thumb signs are then wrong.</summary>
    public bool Framing;
    /// <summary>The joints that make a hand frame are out of the picture: neither holding nor letting go.</summary>
    public bool CornerUnsure;
    /// <summary>Thumb and index fingertip midpoint in unmirrored frame units while the gap is measurable.</summary>
    public (float X, float Y)? ClawPoint;
    /// <summary>Index knuckle at the bend of a held hand frame, in unmirrored frame units.</summary>
    public (float X, float Y)? CornerPoint;
    /// <summary>How far this hand can move before a held closed claw leaves the picture (FrameRoom); null when unmeasured.</summary>
    public FrameRoom? ClawRoom;
    /// <summary>How far this hand can move before a held hand frame leaves the picture; null when unmeasured.</summary>
    public FrameRoom? CornerRoom;
    /// <summary>How far this hand can move before any of its joints leaves the picture; null when unmeasured.</summary>
    public FrameRoom? HandRoom;
    /// <summary>The classifier's strongest named sign, ignoring "None", and its raw score.</summary>
    public string? NamedSign;
    public float NamedScore;
    public float HandednessConfidence;
    public float Presence;
    /// <summary>The presence a tracked hand needs before its picture can start a sign.</summary>
    public const float ClearPresence = .90f;
    public float CenterX;
    public float CenterY;
    public readonly float[] Landmarks = new float[HandGraphs.LandmarkCount * 3];
    public readonly float[] Ready = new float[HandGraphs.ReadyCount];

    public void Clear()
    {
        HasHand = false;
        TrackId = 0;
        SignName = null;
        Confidence = OpenPalmGeometrySupport = HandednessConfidence = Presence = CenterX = CenterY = 0;
        PossiblePalmDown = false;
        Upright = null;
        OpenShape = FistShape = BackFacing = PalmFacing = false;
        PinchRatio = float.NaN;
        ClawClosed = ClawOpen = ClawClosedHeld = ClawOpenHeld = false;
        Corner = CornerHeld = WindowCorner.None;
        Framing = CornerUnsure = false;
        ClawPoint = CornerPoint = null;
        ClawRoom = CornerRoom = HandRoom = null;
        NamedSign = null;
        NamedScore = 0;
        Array.Clear(Landmarks);
        Array.Clear(Ready);
    }

    public void CopyTo(HandFrame destination)
    {
        destination.HasHand = HasHand;
        destination.TrackId = TrackId;
        destination.SignName = SignName;
        destination.Confidence = Confidence;
        destination.OpenPalmGeometrySupport = OpenPalmGeometrySupport;
        destination.PossiblePalmDown = PossiblePalmDown;
        destination.Upright = Upright;
        destination.OpenShape = OpenShape;
        destination.FistShape = FistShape;
        destination.BackFacing = BackFacing;
        destination.PalmFacing = PalmFacing;
        destination.PinchRatio = PinchRatio;
        destination.ClawClosed = ClawClosed;
        destination.ClawOpen = ClawOpen;
        destination.ClawClosedHeld = ClawClosedHeld;
        destination.ClawOpenHeld = ClawOpenHeld;
        destination.Corner = Corner;
        destination.CornerHeld = CornerHeld;
        destination.Framing = Framing;
        destination.CornerUnsure = CornerUnsure;
        destination.ClawPoint = ClawPoint;
        destination.CornerPoint = CornerPoint;
        destination.ClawRoom = ClawRoom;
        destination.CornerRoom = CornerRoom;
        destination.HandRoom = HandRoom;
        destination.NamedSign = NamedSign;
        destination.NamedScore = NamedScore;
        destination.HandednessConfidence = HandednessConfidence;
        destination.Presence = Presence;
        destination.CenterX = CenterX;
        destination.CenterY = CenterY;
        Landmarks.CopyTo(destination.Landmarks, 0);
        Ready.CopyTo(destination.Ready, 0);
    }

    /// <param name="side">The anatomical hand of this lane: 0 = left, 1 = right, -1 = unknown (no face of the hand is then decided).</param>
    internal void Set(HandObservation observation, int width, int height, int side = -1)
    {
        Clear();
        if (!observation.HasHand || observation.TrackId <= 0) return;
        HasHand = true;
        TrackId = observation.TrackId;
        HandednessConfidence = Math.Max(observation.Handedness, 1 - observation.Handedness);
        Presence = observation.Presence;
        PossiblePalmDown = observation.PalmScores is { First: > 0, Second: > 0 };
        var center = TwoHandIdentityTracker.Center(observation);
        CenterX = Math.Clamp(center.X / Math.Max(1, width), 0, 1);
        CenterY = Math.Clamp(center.Y / Math.Max(1, height), 0, 1);
        observation.Landmarks.CopyTo(Landmarks, 0);
        observation.Ready.CopyTo(Ready, 0);
        bool present = observation.Presence is >= ClearPresence and <= 1f;
        HandRoom = FrameRoom.ForHand(observation.Landmarks, width, height);
        if (present && ExclusivePose(observation, width, height, side) is { } exclusive)
        {
            // Keep the classifier rows for inspection and a measured gap for claw release.
            // Neither the classifier nor any competing hold can claim this pose.
            PinchRatio = ClawEvidence.Measure(observation, width, height).Gap;
            Upright = exclusive.Upright;
            SignName = exclusive.ExclusiveSign;
            Confidence = SignName is null ? 0 : 1;
            return;
        }
        // Sequence recognition applies the confidence saved with each gesture downstream.
        // Preserve the classifier's winner here instead of imposing the static-volume gate.
        // A weak crop can still classify a fist or thumb with high confidence.
        // Keep tracking and hold geometry, but never publish it as a fresh sign.
        if (present) SignName = SequenceSign(Ready, out Confidence);
        var pose = OpenPalmEvidence.Measure(observation, width, height);
        Upright = pose.Upright;
        if (SignName is null or "Open hand")
        {
            float shape = OpenPalmEvidence.Support(observation, pose);
            // Use the weakest measured joint alignment and the raw Open score as
            // equally weighted evidence. Capping the model term at the binary-tie
            // boundary limits this ambiguity correction to .75, and preserves the
            // original neural score wherever it is stronger.
            float combined = (MathF.Min(.5f, Ready[4]) + shape) * .5f;
            if (shape > 0 && combined > Confidence)
            {
                OpenPalmGeometrySupport = shape;
                SignName = "Open hand";
                Confidence = combined;
            }
        }
        // Landmark shapes and the strongest named class, for the gesture runtime's lock only
        // (keeping a lock, vetoing a contradicted sign). They never change SignName or Confidence.
        OpenShape = pose.Alignment > 0;
        FistShape = present && !OpenShape && FistEvidence.Shape(observation, width, height);
        // The claw gap is measured on every tracked hand: a held claw must survive a frame whose
        // presence dips (motion blur), while starting a claw needs the same clear hand as the shapes.
        var claw = ClawEvidence.Measure(observation, width, height);
        PinchRatio = claw.Gap;
        // Measure the contact before the next frame reuses the landmark array. ClawEvidence
        // already checked that both tips (4 and 8) are finite and inside this camera frame.
        if (claw.Measured)
            ClawPoint = ((Landmarks[4 * 3] + Landmarks[8 * 3]) * .5f / width,
                         (Landmarks[4 * 3 + 1] + Landmarks[8 * 3 + 1]) * .5f / height);
        ClawClosed = present && claw.Closed && !FistShape && !OpenShape;
        ClawOpen = present && claw.Open && !FistShape;
        ClawClosedHeld = claw.ClosedHeld;
        ClawOpenHeld = claw.OpenHeld && !FistShape;
        // How far the hand can move before the camera stops seeing a held sign: the window grab maps this
        // room onto the screen, so the hand never runs out of camera before the window reaches an edge.
        ClawRoom = FrameRoom.ForClaw(observation.Landmarks, width, height);
        CornerRoom = FrameRoom.ForCorner(observation.Landmarks, width, height);
        if (present) NamedSign = NamedWinner(Ready, out NamedScore);
        // The classifier's open hand does not say which face the camera sees; the joints and the hand's side do.
        int facing = present ? BackOfHandEvidence.Facing(observation, side) : 0;
        BackFacing = facing > 0;
        PalmFacing = facing < 0;
        // The classifier's Open row is rotation insensitive. Apply direction
        // to both the reported winner and the weaker evidence for a held sign.
        if (!pose.Upright)
        {
            if (SignName == "Open hand") { SignName = null; Confidence = 0; }
            if (NamedSign == "Open hand") { NamedSign = null; NamedScore = 0; }
        }
        else if (BackFacing)
        {
            if (SignName == "Open hand") SignName = BackOfHand;
            if (NamedSign == "Open hand") NamedSign = BackOfHand;
        }
        if (TiltedSign(pose, side, facing) is { } tilt)
        {
            SignName = tilt;
            Confidence = 1;
            // Preserve the measured tilt. A side-on palm can briefly show
            // its back during a sweep. It needs independent flat geometry
            // and all three pairs before it can pause a prior palm's release.
            PossiblePalmDown = observation.PalmScores.Strong && observation.SweepScores.Strong &&
                FlatHandEvidence.PointsDown(observation, width, height, side) &&
                PalmNetworks.OpenGap(observation, side).Strong;
            // The straight fingers and extended thumb also meet the open-claw
            // gap rule. Do not start a grab from a tilt or disturb a held grip.
            ClawOpen = false;
        }
        // The hand frame: which window corner the hand frames, from the joints, its side and the face it shows.
        var corner = CornerEvidence.Measure(observation, width, height, side);
        Corner = present && !FistShape && !OpenShape ? corner.Shown : WindowCorner.None;
        CornerHeld = corner.Held;
        // Joint 5 is the in-frame root of the pointing finger, where the two sides meet.
        // The weaker hold test keeps this same contact through a dip in recognition confidence.
        if (CornerHeld != WindowCorner.None)
            CornerPoint = (Landmarks[5 * 3] / width, Landmarks[5 * 3 + 1] / height);
        Framing = corner.Framing && !FistShape;
        CornerUnsure = corner.Unsure;
        // The classifier takes a framing hand for a thumb sign, and those signs change the sound: the joints decide.
        if (Framing && SignName is "Thumb up" or "Thumb down" or "Closed fist")
        {
            SignName = null;
            Confidence = 0;
        }
    }

    /// <summary>The sign name of an open hand that shows its back to the camera.</summary>
    public const string BackOfHand = "Back of the hand";
    public const string LeftTiltedPalm = "Left tilted palm", RightTiltedPalm = "Right tilted palm",
        LeftTiltedBack = "Left tilted back of hand", RightTiltedBack = "Right tilted back of hand";
    public const string LeftSideHand = "Left-side Hand", RightSideHand = "Right-side Hand";
    public const string LeftPalmUp = "Left-Palm-Up Hand", LeftPalmDown = "Left-Palm-Down Hand",
        RightPalmUp = "Right-Palm-Up Hand", RightPalmDown = "Right-Palm-Down Hand";

    private static string? SideHandSign(int side) => side switch
    {
        0 => LeftSideHand,
        1 => RightSideHand,
        _ => null,
    };

    private static string? TiltedSign(OpenPalmEvidence.Reading pose, int side, int facing) =>
        !pose.Tilted ? null : (side, facing) switch
        {
            (0, -1) => LeftTiltedPalm,
            (1, -1) => RightTiltedPalm,
            (0, 1) => LeftTiltedBack,
            (1, 1) => RightTiltedBack,
            _ => null,
        };

    // Statics and Dynamics must agree when a pose rules out every other built-in sign.
    private static HandShapeSignals? ExclusivePose(HandObservation observation, int width, int height, int side)
    {
        int profileSide = SideHandEvidence.Side(observation, width, height);
        if (profileSide >= 0)
        {
            string? sign = profileSide == side ? SideHandSign(side) : null;
            return new HandShapeSignals(false, false, false, Upright: true, SideSign: sign)
                { UnassignedSideHand = sign is null };
        }
        // A confident model label can veto the lane, but must never assign a sign
        // to the other hand. In that case suppress the apparent open claw as well.
        int observed = TwoHandIdentityTracker.AnatomicalSide(observation.Handedness);
        int measuredSide = observed >= 0 ? observed : side;
        string palm;
        if (PalmDirectionEvidence.Measure(observation, width, height) is { } direction)
        {
            if (direction.Side != measuredSide) return null;
            palm = direction.Name;
        }
        else
        {
            // Only resolve an otherwise unnamed open claw. Conflicting palm
            // directions above and other supported poses keep their veto.
            if (!FlatHandEvidence.PointsDown(observation, width, height, side) ||
                !ClawEvidence.Measure(observation, width, height).Open) return null;
            var pose = OpenPalmEvidence.Measure(observation, width, height);
            if (pose.Upright || pose.Alignment <= 0 && FistEvidence.Shape(observation, width, height) ||
                CornerEvidence.Measure(observation, width, height, side) is not
                    { Framing: false, Held: WindowCorner.None, Shown: WindowCorner.None }) return null;
            // A tilted axis without a visible face has no tilt sign. Only
            // resolve that ambiguity when all three palm checks agree.
            if (pose.Tilted && (BackOfHandEvidence.Facing(observation, side) != 0 ||
                !FlatHandEvidence.ConfirmsOpenGap(observation, side)))
                return null;
            palm = side == 0 ? LeftPalmDown : RightPalmDown;
        }
        // A misleading crop can reverse both handedness and winding. Abstain
        // without redirecting the sign or exposing a competing fist or claw.
        if (palm is LeftPalmDown or RightPalmDown && observation.Ready[0] >= .70f &&
            observation.PalmScores.Opposes(observation.Handedness))
            return new HandShapeSignals(false, false, false) { UnassignedSideHand = true };
        // A foreshortened palm can briefly acquire the other lane at a face
        // crossing. Contradictory handedness is a veto only, never a swap.
        if (palm is LeftPalmUp or RightPalmUp && measuredSide == side &&
            observation.Ready[0] >= .90f && observation.SweepScores is { First: <= -2, Second: <= -2 } &&
            PalmNetworks.Sweep(observation, side, reflect: true).Strong)
            return new HandShapeSignals(false, false, false) { UnassignedSideHand = true };
        return new HandShapeSignals(false, false, false, PalmDirectionSign: measuredSide == side ? palm : null)
            { UnassignedSideHand = measuredSide != side };
    }

    /// <summary>
    /// The static decision uses the same face, finger direction, claw and corner rules as <see cref="Set"/>.
    /// </summary>
    internal static HandShapeSignals Shape(HandObservation observation, int width, int height, int side)
    {
        if (!observation.HasHand || observation.Presence is not (>= ClearPresence and <= 1f)) return default;
        if (ExclusivePose(observation, width, height, side) is { } exclusive) return exclusive;
        var pose = OpenPalmEvidence.Measure(observation, width, height);
        bool open = pose.Alignment > 0;
        bool fist = !open && FistEvidence.Shape(observation, width, height);
        var claw = ClawEvidence.Measure(observation, width, height);
        var corner = CornerEvidence.Measure(observation, width, height, side);
        int facing = BackOfHandEvidence.Facing(observation, side);
        string? tilt = TiltedSign(pose, side, facing);
        return new HandShapeSignals(facing > 0, claw.Open && !fist && tilt is null, claw.Closed && !fist && !open,
            !fist && !open ? corner.Shown : WindowCorner.None, corner.Framing && !fist, pose.Upright, tilt);
    }

    internal static string? SequenceSign(float[]? ready, out float confidence)
        => ClassifierWinner(ready, out confidence, out _);

    /// <summary>A confidence-filtered classifier view; sequence reservations use SequenceSign without these extra cutoffs.</summary>
    internal static string? RecognizedSign(float[]? ready, out float confidence)
    {
        confidence = 0;
        string? sign = ClassifierWinner(ready, out float probability, out float margin);
        if (sign is null || probability < .55f || margin < .10f) return null;
        confidence = probability;
        return sign;
    }

    private static string? ClassifierWinner(float[]? ready, out float confidence, out float margin)
    {
        confidence = 0;
        margin = 0;
        if (ready is null || ready.Length != HandGraphs.ReadyCount) return null;
        foreach (float score in ready)
            if (!float.IsFinite(score) || score is < 0 or > 1) return null;
        int best = 0;
        for (int i = 1; i < ready.Length; i++) if (ready[i] > ready[best]) best = i;
        float runnerUp = 0;
        for (int i = 0; i < ready.Length; i++) if (i != best) runnerUp = Math.Max(runnerUp, ready[i]);
        // None and tied winners do not identify a sign. A unique valid winner is passed
        // through at its actual confidence; the gesture runtime decides whether it is enough.
        if (best == 0 || ready[best] <= runnerUp) return null;
        string? sign = best switch
        {
            1 => "Thumb down", 2 => "Thumb up", 3 => "Closed fist",
            4 => "Open hand", 5 => "Peace and love", _ => null,
        };
        confidence = sign is null ? 0 : ready[best];
        margin = sign is null ? 0 : ready[best] - runnerUp;
        return sign;
    }

    /// <summary>The strongest named sign ignoring "None" (a unique maximum), with its raw score.</summary>
    internal static string? NamedWinner(float[]? ready, out float score)
    {
        score = 0;
        if (ready is null || ready.Length != HandGraphs.ReadyCount) return null;
        foreach (float value in ready)
            if (!float.IsFinite(value) || value is < 0 or > 1) return null;
        int best = 1;
        for (int i = 2; i < ready.Length; i++) if (ready[i] > ready[best]) best = i;
        for (int i = 1; i < ready.Length; i++) if (i != best && ready[i] >= ready[best]) return null;
        string? sign = best switch
        {
            1 => "Thumb down", 2 => "Thumb up", 3 => "Closed fist",
            4 => "Open hand", 5 => "Peace and love", _ => null,
        };
        if (sign is null || ready[best] <= 0) return null;
        score = ready[best];
        return sign;
    }
}

public sealed class FrameReport
{
    public long Sequence;
    /// <summary>QPC frame-arrival time, shared by both hands; not wall-clock time.</summary>
    public long Timestamp100ns;
    public readonly HandFrame LeftHand = new();
    public readonly HandFrame RightHand = new();
    public bool HandPresenceUncertain;
    public int Width;
    public int Height;
    public bool Mirror;
    public bool HasHand;
    public bool Detected;
    public float Presence;
    public float Handedness;
    public float PalmScore;
    public RotatedRect Roi;
    public readonly float[] Landmarks = new float[HandGraphs.LandmarkCount * 3];
    /// <summary>The built-in classifier's six answers: None and the five sequence signs.</summary>
    public readonly float[] Ready = new float[HandGraphs.ReadyCount];
    /// <summary>Your own gestures' head: 0 = "not one of yours", then your gestures in order.</summary>
    public readonly float[] Own = new float[HandGraphs.MaxClasses];
    /// <summary>Cosine similarity of the hand to the centre of each of your gestures.</summary>
    public readonly float[] Similarity = new float[HandGraphs.MaxOwnGestures];
    /// <summary>One probability per gesture of the profile (same order as its list), before smoothing.</summary>
    public readonly float[] Fused = new float[HandGraphs.MaxGestures];
    public readonly float[] Smoothed = new float[HandGraphs.MaxGestures];
    public float OwnShare;
    public int ActiveClass = -1;
    public int CandidateClass = -1;
    public int GpuRuns;
    public double PalmMs;
    public double HandMs;
    /// <summary>Camera timestamp → decision, in ms (NaN when the camera clock is not comparable).</summary>
    public double CameraToDecisionMs = double.NaN;
    /// <summary>Frame handed to HandGI → decision, in ms.</summary>
    public double ArrivalToDecisionMs;
    public double Fps;
    public bool Recording;
    public int RecordedSamples;
    public DateTime When;

    public double GpuMs => PalmMs + HandMs;

    public void CopyTo(FrameReport d)
    {
        d.Sequence = Sequence;
        d.Timestamp100ns = Timestamp100ns;
        LeftHand.CopyTo(d.LeftHand);
        RightHand.CopyTo(d.RightHand);
        d.HandPresenceUncertain = HandPresenceUncertain;
        d.Width = Width;
        d.Height = Height;
        d.Mirror = Mirror;
        d.HasHand = HasHand;
        d.Detected = Detected;
        d.Presence = Presence;
        d.Handedness = Handedness;
        d.PalmScore = PalmScore;
        d.Roi = Roi;
        Array.Copy(Landmarks, d.Landmarks, Landmarks.Length);
        Array.Copy(Ready, d.Ready, Ready.Length);
        Array.Copy(Own, d.Own, Own.Length);
        Array.Copy(Similarity, d.Similarity, Similarity.Length);
        Array.Copy(Fused, d.Fused, Fused.Length);
        Array.Copy(Smoothed, d.Smoothed, Smoothed.Length);
        d.OwnShare = OwnShare;
        d.ActiveClass = ActiveClass;
        d.CandidateClass = CandidateClass;
        d.GpuRuns = GpuRuns;
        d.PalmMs = PalmMs;
        d.HandMs = HandMs;
        d.CameraToDecisionMs = CameraToDecisionMs;
        d.ArrivalToDecisionMs = ArrivalToDecisionMs;
        d.Fps = Fps;
        d.Recording = Recording;
        d.RecordedSamples = RecordedSamples;
        d.When = When;
    }
}

public sealed record LatencySummary(
    int Samples,
    long Frames,
    long Replaced,
    double Fps,
    bool CameraClock,
    double P50,
    double P95,
    double P99,
    double Max,
    double ArrivalP50,
    double ArrivalP95,
    double GpuP50,
    double GpuP95)
{
    public static readonly LatencySummary Empty = new(0, 0, 0, 0, false, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
}

/// <summary>Fixed-size rings of the last N frames' latencies; percentiles on demand (a few times per second).</summary>
internal sealed class LatencyTracker
{
    private readonly object _gate = new();
    private readonly double[] _camera;
    private readonly double[] _arrival;
    private readonly double[] _gpu;
    private int _next;
    private int _count;
    private int _cameraCount;

    public LatencyTracker(int capacity)
    {
        _camera = new double[capacity];
        _arrival = new double[capacity];
        _gpu = new double[capacity];
    }

    public void Clear()
    {
        lock (_gate)
        {
            _next = 0;
            _count = 0;
            _cameraCount = 0;
        }
    }

    public void Add(double cameraMs, double arrivalMs, double gpuMs)
    {
        lock (_gate)
        {
            _camera[_next] = cameraMs;
            _arrival[_next] = arrivalMs;
            _gpu[_next] = gpuMs;
            _next = (_next + 1) % _camera.Length;
            if (_count < _camera.Length) _count++;
            if (!double.IsNaN(cameraMs)) _cameraCount = Math.Min(_cameraCount + 1, _camera.Length);
        }
    }

    public LatencySummary Summarize(long frames, long replaced, double fps)
    {
        double[] camera, arrival, gpu;
        lock (_gate)
        {
            if (_count == 0) return LatencySummary.Empty with { Frames = frames, Replaced = replaced, Fps = fps };
            camera = _camera.Take(_count).Where(v => !double.IsNaN(v)).ToArray();
            arrival = _arrival.Take(_count).ToArray();
            gpu = _gpu.Take(_count).ToArray();
        }
        Array.Sort(camera);
        Array.Sort(arrival);
        Array.Sort(gpu);
        bool clock = camera.Length > arrival.Length / 2;
        var total = clock ? camera : arrival;
        return new LatencySummary(
            arrival.Length, frames, replaced, fps, clock,
            Pct(total, 0.50), Pct(total, 0.95), Pct(total, 0.99), total[^1],
            Pct(arrival, 0.50), Pct(arrival, 0.95),
            Pct(gpu, 0.50), Pct(gpu, 0.95));
    }

    private static double Pct(double[] sorted, double q) =>
        sorted.Length == 0 ? double.NaN : sorted[(int)Math.Round((sorted.Length - 1) * q)];
}
