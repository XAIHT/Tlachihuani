// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (runs on every camera frame and in tight GPU and training loops; its own messages reach Tlachihuani.log through the HandGI log bridge)
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Gpu;
using HandGI.Core.Util;
using Microsoft.ML.OnnxRuntime;

namespace HandGI.Core.Vision;

internal delegate void HandCandidateProbe(string decision, long trackId, RotatedRect crop, HandObservation? hand, float palmScore);

/// <summary>
/// How many points of the camera picture are averaged for one pixel of a model, per direction: for the picture
/// that finds palms and for the crop that reads a hand. Averaging removes the grain of a dim or noisy camera,
/// which hid hands from the palm detector when it saw one point in forty-four.
/// </summary>
public readonly record struct PictureSampling(int Palm, int Hand, bool Interpolated)
{
    /// <summary>No averaging: one interpolated point. Only tests compare with it.</summary>
    public static readonly PictureSampling SinglePoint = new(1, 1, true);
    /// <summary>Interpolated points, for a fast graphics card.</summary>
    public static readonly PictureSampling Fine = new(4, 3, true);
    /// <summary>Single pixels, for the processor and small graphics chips: nearly as good, and no slower than one interpolated point.</summary>
    public static readonly PictureSampling Light = new(4, 2, false);
}

public sealed class HandTrackerOptions
{
    public int DxgiIndex { get; init; }
    public bool AllowCpuFallback { get; init; }
    public YuvRange Range { get; init; } = YuvRange.Limited;
    public float PalmThreshold { get; init; } = 0.5f;
    public float PresenceThreshold { get; init; } = 0.5f;
    /// <summary>Null chooses by the device: fine on a graphics card, light on the processor.</summary>
    public PictureSampling? Sampling { get; init; }
    internal PictureSampling UsedSampling => Sampling ?? (DxgiIndex < 0 ? PictureSampling.Light : PictureSampling.Fine);
}

/// <summary>What the tracker saw in one frame. Owned by the caller and reused frame after frame.</summary>
public sealed class HandObservation
{
    public bool HasHand;
    public long TrackId;
    public bool Detected;
    public float Presence;
    public float Handedness;
    public float PalmScore;
    public RotatedRect Roi;
    internal float CropAspect = 1f;
    internal bool Enhanced;
    internal bool NoiseRecovery;
    // Assigned only after identity, filtering and crop history have been committed.
    internal PalmNetworks.Scores PalmScores;
    internal PalmNetworks.Scores SweepScores;
    public double PalmMs;
    public double HandMs;
    public int GpuRuns;
    public readonly float[] Landmarks = new float[HandGraphs.LandmarkCount * 3];
    /// <summary>The landmarks in MediaPipe's object-normalised form: what a recorded example stores.</summary>
    public readonly float[] GestureInput = new float[HandGraphs.GestureInputCount];
    /// <summary>Google's 128 numbers describing the hand shape.</summary>
    public readonly float[] Embedding = new float[HandGraphs.EmbeddingSize];
    /// <summary>None and the five signs available to gesture sequences.</summary>
    public readonly float[] Ready = new float[HandGraphs.ReadyCount];
    /// <summary>Your own gestures' head: index 0 = not one of yours, then your gestures in order.</summary>
    public readonly float[] Own = new float[HandGraphs.MaxClasses];

    public void Clear()
    {
        HasHand = false;
        TrackId = 0;
        Detected = false;
        Presence = 0;
        Handedness = 0;
        PalmScore = 0;
        Roi = default;
        CropAspect = 1f;
        Enhanced = false;
        NoiseRecovery = false;
        PalmScores = default;
        SweepScores = default;
        PalmMs = 0;
        HandMs = 0;
        GpuRuns = 0;
        Array.Clear(Landmarks);
        Array.Clear(GestureInput);
        Array.Clear(Embedding);
        Array.Clear(Ready);
        Array.Clear(Own);
    }

    public void CopyTo(HandObservation destination)
    {
        destination.HasHand = HasHand;
        destination.TrackId = TrackId;
        destination.Detected = Detected;
        destination.Presence = Presence;
        destination.Handedness = Handedness;
        destination.PalmScore = PalmScore;
        destination.Roi = Roi;
        destination.CropAspect = CropAspect;
        destination.Enhanced = Enhanced;
        destination.NoiseRecovery = NoiseRecovery;
        destination.PalmScores = PalmScores;
        destination.SweepScores = SweepScores;
        destination.PalmMs = PalmMs;
        destination.HandMs = HandMs;
        destination.GpuRuns = GpuRuns;
        Landmarks.CopyTo(destination.Landmarks, 0);
        GestureInput.CopyTo(destination.GestureInput, 0);
        Embedding.CopyTo(destination.Embedding, 0);
        Ready.CopyTo(destination.Ready, 0);
        Own.CopyTo(destination.Own, 0);
    }
}

/// <summary>
/// Two independent landmark crops from the same camera frame, sharing GPU weights but never output
/// buffers. Palm detection reacquires missing hands while each tracked crop is checked every frame.
/// Anatomical identity and duplicate rejection run before either hand reaches the sequence matcher.
/// </summary>
public sealed class HandTracker : IDisposable
{
    private readonly byte[] _palmModel;
    private readonly byte[] _handModel;
    private readonly MediaPipeGestureModel _gestures;
    private readonly HandTrackerOptions _options;
    private readonly ILog _log;
    private readonly RunOptions _run = new();
    private readonly ImpulseDenoiser _denoiser = new();
    private readonly object _pendingGate = new();

    private readonly (float[] B, OrtValue V) _palmAffine = OrtFactory.PinnedFloat(2, 3);
    private readonly (float[] B, OrtValue V) _palmOut = OrtFactory.PinnedFloat(HandGraphs.Candidates, HandGraphs.CandidateStride);
    private readonly (float[] B, OrtValue V) _roiAffine = OrtFactory.PinnedFloat(2, 3);
    private readonly (float[] B, OrtValue V) _tone = OrtFactory.PinnedFloat(2, 3);
    private readonly (float[] B, OrtValue V) _roiScale = OrtFactory.PinnedFloat(1);
    private readonly (float[] B, OrtValue V) _landmarks = OrtFactory.PinnedFloat(HandGraphs.LandmarkCount, 3);
    private readonly (float[] B, OrtValue V) _presence = OrtFactory.PinnedFloat(1, 1);
    private readonly (float[] B, OrtValue V) _handedness = OrtFactory.PinnedFloat(1, 1);
    private readonly (float[] B, OrtValue V) _gestureInput = OrtFactory.PinnedFloat(1, HandGraphs.GestureInputCount);
    private readonly (float[] B, OrtValue V) _embedding = OrtFactory.PinnedFloat(1, HandGraphs.EmbeddingSize);
    private readonly (float[] B, OrtValue V) _ready = OrtFactory.PinnedFloat(1, HandGraphs.ReadyCount);
    private readonly (float[] B, OrtValue V) _probs = OrtFactory.PinnedFloat(1, HandGraphs.MaxClasses);
    private readonly (float[] B, OrtValue V) _mean = OrtFactory.PinnedFloat(1, HandGraphs.EmbeddingSize);
    private readonly (float[] B, OrtValue V) _invStd = OrtFactory.PinnedFloat(1, HandGraphs.EmbeddingSize);
    private readonly (float[] B, OrtValue V) _w1 = OrtFactory.PinnedFloat(HandGraphs.EmbeddingSize, HandGraphs.Hidden1);
    private readonly (float[] B, OrtValue V) _b1 = OrtFactory.PinnedFloat(1, HandGraphs.Hidden1);
    private readonly (float[] B, OrtValue V) _w2 = OrtFactory.PinnedFloat(HandGraphs.Hidden1, HandGraphs.Hidden2);
    private readonly (float[] B, OrtValue V) _b2 = OrtFactory.PinnedFloat(1, HandGraphs.Hidden2);
    private readonly (float[] B, OrtValue V) _w3 = OrtFactory.PinnedFloat(HandGraphs.Hidden2, HandGraphs.MaxClasses);
    private readonly (float[] B, OrtValue V) _b3 = OrtFactory.PinnedFloat(1, HandGraphs.MaxClasses);
    private readonly (float[] B, OrtValue V) _mask = OrtFactory.PinnedFloat(1, HandGraphs.MaxClasses);

    private InferenceSession? _palm;
    private InferenceSession? _hand;
    private OrtIoBinding? _palmBinding;
    private OrtIoBinding? _handBinding;
    private FrameLayout? _layout;
    private readonly TwoHandIdentityTracker _identities = new();
    // A tracked crop that fails is retried from the last good position of the hand for a few pictures,
    // so a hand lost for a moment (blur, crossing the face) returns with the same identity.
    private const int CoastPictures = 6;
    private readonly int[] _missed = new int[2];
    private readonly int[] _directionRetries = new int[2];
    private readonly bool[] _cropFailed = new bool[2];
    private static readonly float[] RefineScales = [.85f, 1.15f];
    private readonly HandObservation _previousLeft = new();
    private readonly HandObservation _previousRight = new();
    private readonly HandObservation _compatibilityLeft = new();
    private readonly HandObservation _compatibilityRight = new();
    private readonly HandObservation _refinedCrop = new();
    private readonly HandObservation[] _candidates = Enumerable.Range(0, 6).Select(_ => new HandObservation()).ToArray();
    private readonly int[] _palmIndices = new int[6];
    private long _primaryTrackId;

    private ClassifierWeights? _pendingWeights;
    private int _pendingClassCount;
    private bool _hasPending = true;

    public HandTracker(byte[] palmModel, byte[] handModel, MediaPipeGestureModel gestures, HandTrackerOptions options, ILog log)
    {
        _palmModel = palmModel;
        _handModel = handModel;
        _gestures = gestures;
        _options = options;
        _log = log;
    }

    public FrameLayout? Layout => _layout;
    public bool IsTracking => _previousLeft.HasHand || _previousRight.HasHand;
    public double LastBuildMs { get; private set; }

    /// <summary>Builds (or rebuilds) the GPU sessions for a frame layout. Takes ~0.5–2 s the first time.</summary>
    public void Prepare(FrameLayout layout)
    {
        if (_layout == layout && _palm is not null) return;
        DisposeSessions();
        var t0 = QpcClock.Now100ns();

        _palm = OrtFactory.CreateSession(HandGraphs.BuildPalm(_palmModel, layout, _options.Range, _options.UsedSampling), _options.DxgiIndex, _options.AllowCpuFallback, "palm");
        _hand = OrtFactory.CreateSession(HandGraphs.BuildHand(_handModel, layout, _options.Range, _gestures, _options.UsedSampling), _options.DxgiIndex, _options.AllowCpuFallback, "hand");

        // ONNX Runtime copies a CPU input to the GPU at the moment it is bound, so every input is filled
        // before it is bound and bound again whenever it changes (see RunHand and ApplyPendingClassifier).
        HandGeometry.Letterbox(layout.Width, layout.Height, HandGraphs.PalmSize).CopyTo(_palmAffine.B, 0);
        _palmBinding = _palm.CreateIoBinding();
        _palmBinding.BindInput(HandGraphs.PalmAffine, _palmAffine.V);
        _palmBinding.BindOutput(HandGraphs.PalmOut, _palmOut.V);

        _handBinding = _hand.CreateIoBinding();
        _handBinding.BindInput(HandGraphs.RoiAffine, _roiAffine.V);
        _handBinding.BindInput(HandGraphs.RoiScale, _roiScale.V);
        ResetTone(false);
        _handBinding.BindInput(HandGraphs.ClfMean, _mean.V);
        _handBinding.BindInput(HandGraphs.ClfInvStd, _invStd.V);
        _handBinding.BindInput(HandGraphs.ClfW1, _w1.V);
        _handBinding.BindInput(HandGraphs.ClfB1, _b1.V);
        _handBinding.BindInput(HandGraphs.ClfW2, _w2.V);
        _handBinding.BindInput(HandGraphs.ClfB2, _b2.V);
        _handBinding.BindInput(HandGraphs.ClfW3, _w3.V);
        _handBinding.BindInput(HandGraphs.ClfB3, _b3.V);
        _handBinding.BindInput(HandGraphs.ClfMask, _mask.V);
        _handBinding.BindOutput(HandGraphs.OutLandmarks, _landmarks.V);
        _handBinding.BindOutput(HandGraphs.OutPresence, _presence.V);
        _handBinding.BindOutput(HandGraphs.OutHandedness, _handedness.V);
        _handBinding.BindOutput(HandGraphs.OutGestureInput, _gestureInput.V);
        _handBinding.BindOutput(HandGraphs.OutEmbedding, _embedding.V);
        _handBinding.BindOutput(HandGraphs.OutReady, _ready.V);
        _handBinding.BindOutput(HandGraphs.OutProbs, _probs.V);

        _layout = layout;
        ResetTracking();
        lock (_pendingGate) _hasPending = true; // bind the classifier weights to the new session on the next frame
        LastBuildMs = QpcClock.MsSince(t0);
        _log.Info($"Hand models ready for {layout} in {LastBuildMs:0} ms ({(_options.DxgiIndex < 0 ? "processor" : $"DirectML adapter {_options.DxgiIndex}")}; " +
                  $"{_options.UsedSampling.Palm}x{_options.UsedSampling.Palm} and {_options.UsedSampling.Hand}x{_options.UsedSampling.Hand} {(_options.UsedSampling.Interpolated ? "interpolated points" : "pixels")} averaged).");
    }

    /// <summary>Queues new classifier weights; applied at the start of the next frame (thread-safe).</summary>
    public void SetClassifier(ClassifierWeights? weights, int classCount)
    {
        lock (_pendingGate)
        {
            _pendingWeights = weights;
            _pendingClassCount = classCount;
            _hasPending = true;
        }
    }

    public void ResetTracking()
    {
        _identities.Reset();
        _missed[0] = _missed[1] = 0;
        Array.Clear(_directionRetries);
        _cropFailed[0] = _cropFailed[1] = false;
        _previousLeft.Clear();
        _previousRight.Clear();
        _primaryTrackId = 0;
        _picturesSinceSearch = 0;
        _searchUncertain = false;
        _reflectNext = false;
        _filteredMisses = 0;
    }

    /// <summary>A detected hand could not be assigned confidently to an anatomical lane.</summary>
    public bool HasUnassignedHand { get; private set; }
    internal bool WithheldBackground { get; private set; }

    /// <summary>
    /// While one hand is tracked, every Nth picture is searched for a second one (1 = each picture). A slow
    /// computer searches less often; with no tracked hand, every picture is searched.
    /// </summary>
    public int SecondHandEvery { get; set; } = 1;
    private int _picturesSinceSearch;
    private bool _searchUncertain;
    private bool _reflectNext;
    private int _filteredMisses;

    // Offline replay attaches this observer. Production never creates candidate records.
    internal HandCandidateProbe? CandidateProbe { get; set; }

    /// <summary>Compatibility entry point; static gestures and custom learning use one stable primary hand.</summary>
    public void Process(OrtValue frame, HandObservation observation) =>
        Process(frame, observation, _compatibilityLeft, _compatibilityRight);

    /// <summary>Runs both hands on exactly the same raw frame. Output arrays never alias GPU buffers.</summary>
    public void Process(OrtValue frame, HandObservation primary, HandObservation left, HandObservation right)
    {
        if (_layout is null || _palm is null || _hand is null) throw new InvalidOperationException("Call Prepare first.");
        // The median can erase a narrow edge. After two failed filtered
        // acquisitions, give the normal sampler one fresh unfiltered picture.
        // Only after that retry also fails, try smoothing residual grain.
        // Never bypass the filter on a clear track or repeat inference.
        var original = frame;
        bool rawRetry = _filteredMisses == 2;
        if (!rawRetry) frame = _denoiser.Filter(original, _layout, reduceGrain: _filteredMisses == 3);
        primary.Clear();
        left.Clear();
        right.Clear();
        HasUnassignedHand = false;
        foreach (var candidate in _candidates) candidate.Clear();
        ApplyPendingClassifier();
        int count = 0, runs = 0;
        double palmMs = 0, handMs = 0;
        bool detected = false;
        float palmScore = 0;

        // A failed tracked crop is not evidence that the hand changed: its lane keeps a short
        // memory, and a palm detection near the same place reacquires it with its identity.
        // A lane that is retrying after a miss goes last, so its crop can be compared with the hands already found.
        int firstSide = _missed[0] > 0 && _missed[1] == 0 ? 1 : 0;
        for (int turn = 0; turn < 2; turn++)
        {
            int side = turn == 0 ? firstSide : 1 - firstSide;
            _cropFailed[side] = false;
            var previous = side == 0 ? _previousLeft : _previousRight;
            if (!previous.HasHand) continue;
            var roi = HandGeometry.FromLandmarks(previous.Landmarks);
            if (!HandGeometry.IsUsable(roi, _layout.Width, _layout.Height))
            {
                CandidateProbe?.Invoke("unusable-prior-roi", previous.TrackId, roi, previous, previous.PalmScore);
                continue;
            }
            var candidate = _candidates[count];
            bool valid = RunHand(frame, roi, candidate, previous, side);
            // After a miss the old position may show the other hand: that crop is not the hand of this lane.
            bool stray = valid && _missed[side] > 0 && !OwnHand(candidate, side, count);
            CandidateProbe?.Invoke(valid && !stray ? "tracked-crop-valid" : "tracked-crop-rejected", previous.TrackId, roi, candidate, previous.PalmScore);
            handMs += candidate.HandMs;
            runs += candidate.GpuRuns;
            if (stray)
            {
                candidate.Clear();
                _cropFailed[side] = true;
            }
            else if (valid)
            {
                candidate.TrackId = previous.TrackId;
                candidate.PalmScore = previous.PalmScore;
                count++;
            }
            else
            {
                FlagUncertainPresence(candidate.Presence);
                _cropFailed[side] = true;
            }
        }

        // Reacquire a missing hand immediately. Detection continues while there is only one
        // hand, so a newly raised second hand never waits for the first track to be lost.
        bool search = count == 0 || count == 1 && ++_picturesSinceSearch >= SecondHandEvery;
        if (search)
        {
            _picturesSinceSearch = 0;
            detected = true;
            int palms = DetectPalms(frame, 1f, ref palmMs, ref runs, out palmScore);
            float firstScore = palmScore;
            bool wide = palms == 0;
            // Very large or edge-adjacent palms need more space around the image.
            if (wide) palms = DetectPalms(frame, 1.35f, ref palmMs, ref runs, out palmScore);
            for (int i = 0; i < palms && count < 2; i++)
            {
                var palm = _palmOut.B.AsSpan(_palmIndices[i] * HandGraphs.CandidateStride, HandGraphs.CandidateStride);
                bool covered = false;
                for (int j = 0; j < count; j++)
                {
                    var known = _candidates[j];
                    float dx = palm[5] - known.Landmarks[0], dy = palm[6] - known.Landmarks[1];
                    float distance = Math.Max(12, Math.Max(known.Roi.Width, known.Roi.Height) * .20f);
                    if (dx * dx + dy * dy < distance * distance) { covered = true; break; }
                }
                if (covered)
                {
                    CandidateProbe?.Invoke("palm-covered", 0, HandGeometry.FromPalm(palm), null, palm[0]);
                    continue;
                }
                var candidate = _candidates[count];
                var palmRoi = HandGeometry.FromPalm(palm);
                bool valid = RunHand(frame, palmRoi, candidate);
                CandidateProbe?.Invoke(valid ? "palm-crop-valid" : "palm-crop-rejected", 0, palmRoi, candidate, palm[0]);
                handMs += candidate.HandMs;
                runs += candidate.GpuRuns;
                if (!valid) { FlagUncertainPresence(candidate.Presence); continue; }
                bool duplicate = false;
                for (int j = 0; j < count; j++)
                {
                    if (TwoHandIdentityTracker.SamePhysicalHand(candidate, _candidates[j])) { duplicate = true; break; }
                    if (SideHandEvidence.IsFingerFragment(candidate, _candidates[j], _layout.Width, _layout.Height))
                    {
                        HasUnassignedHand = true;
                        duplicate = true;
                        break;
                    }
                }
                if (duplicate)
                {
                    CandidateProbe?.Invoke("duplicate-palm-crop", 0, palmRoi, candidate, palm[0]);
                    candidate.Clear();
                    continue;
                }
                candidate.Detected = true;
                candidate.PalmScore = palm[0];
                count++;
            }
            bool reflect = _reflectNext;
            _reflectNext = false;
            // A narrow hand can split into two palm proposals (fingers and
            // wrist). Count confirmed hands, not overlapping proposals. Never
            // replace a clear hand or bridge a gap between established tracks.
            bool canRetry = reflect
                ? _previousLeft.Presence < HandFrame.ClearPresence && _previousRight.Presence < HandFrame.ClearPresence
                : Math.Max(firstScore, palmScore) >= .25f && !_previousLeft.HasHand && !_previousRight.HasHand;
            bool weak = count == 0 || count == 1 && _candidates[0].Presence < HandFrame.ClearPresence;
            bool uncertain = count == 1 && TwoHandIdentityTracker.AnatomicalSide(_candidates[0].Handedness) < 0;
            bool inconclusive = count == 1 && _candidates[0].Ready[0] > .70f &&
                _candidates[0].Presence is >= HandFrame.ClearPresence and < .96f &&
                HandFrame.Shape(_candidates[0], _layout.Width, _layout.Height,
                    TwoHandIdentityTracker.AnatomicalSide(_candidates[0].Handedness)) is
                    { ExclusiveSign: null, Corner: WindowCorner.None, ClawOpen: false, ClawClosed: false };
            if (canRetry && (weak || uncertain || inconclusive))
            {
                // Keep the established retries. Additional proposal views
                // must not compete with a clear tilt, claw or framing pose.
                bool extendSearch = weak || UnnamedPose(_candidates[0],
                    TwoHandIdentityTracker.AnatomicalSide(_candidates[0].Handedness));
                var fresh = _candidates[1];
                fresh.Clear();
                if ((weak && RecoverProfile(frame, fresh, wide && palms == 1, reflect, ref palmMs, ref runs)) ||
                    (RecoverDirection(frame, fresh, reflect, extendSearch, ref palmMs, ref runs) &&
                     (weak || TwoHandIdentityTracker.SamePhysicalHand(_candidates[0], fresh))))
                {
                    if (count == 1 && !TwoHandIdentityTracker.SamePhysicalHand(_candidates[0], fresh))
                        HasUnassignedHand = true;
                    fresh.CopyTo(_candidates[0]);
                    count = 1;
                    palmScore = fresh.PalmScore;
                }
                else _reflectNext = !reflect;
                handMs += fresh.HandMs;
                runs += fresh.GpuRuns;
            }
        }

        _identities.Update(_candidates, count, _layout.Width, _layout.Height, left, right, CandidateProbe);
        _filteredMisses = _filteredMisses < 3 && (rawRetry || !ReferenceEquals(original, frame)) &&
            left.Presence < HandFrame.ClearPresence &&
            right.Presence < HandFrame.ClearPresence ? _filteredMisses + 1 : 0;
        HasUnassignedHand |= count > (left.HasHand ? 1 : 0) + (right.HasHand ? 1 : 0);
        // A picture without a search proves nothing about a second hand: the last search's doubt stands.
        if (search || count == 2) _searchUncertain = HasUnassignedHand;
        else HasUnassignedHand |= _searchUncertain;
        Remember(0, left, _previousLeft);
        Remember(1, right, _previousRight);
        // Confirm a weak single hand on these pixels only. Keep the original
        // observation for next-frame tracking, identity and noise decisions.
        if (!HasUnassignedHand && left.HasHand != right.HasHand)
            ConfirmFlatHand(frame, left.HasHand ? left : right, left.HasHand ? 0 : 1, ref handMs, ref runs);
        RefinePalms(original, left, right, HasUnassignedHand, ref handMs, ref runs);
        if (count == 0 && !HasUnassignedHand && !left.HasHand && !right.HasHand)
            ReviewMissingPalm(original, left, right, ref handMs, ref runs);
        // Only review final measurements. Never train the next crop on a
        // decision made here, or resurrect a withheld track via the fallback.
        WithheldBackground = ReviewOutput(left, 0, _layout.Width, _layout.Height);
        WithheldBackground |= ReviewOutput(right, 1, _layout.Width, _layout.Height);
        HasUnassignedHand |= WithheldBackground;
        HandObservation? selected = left.HasHand && left.TrackId == _primaryTrackId ? left
            : right.HasHand && right.TrackId == _primaryTrackId ? right
            : right.HasHand ? right : left.HasHand ? left : count == 1 && !WithheldBackground ? _candidates[0] : null;
        if (selected is not null) selected.CopyTo(primary);
        _primaryTrackId = primary.TrackId;
        primary.PalmMs = palmMs;
        primary.HandMs = handMs;
        primary.GpuRuns = runs;
        primary.Detected = detected;
        if (detected) primary.PalmScore = palmScore;
    }

    /// <summary>
    /// What both models say about one picture, without any tracking: the palm scores, then the hand read from the
    /// middle of the picture (joints as shares of that square, presence, side, signs, and the direction of the
    /// numbers that describe its shape). Two devices that work correctly give the same numbers.
    /// </summary>
    internal float[] Answers(OrtValue frame)
    {
        if (_layout is null || _palm is null || _hand is null) throw new InvalidOperationException("Call Prepare first.");
        ApplyPendingClassifier();
        SetPalmContext(1f);
        _palmBinding!.BindInput(HandGraphs.Frame, frame);
        _palm.RunWithBinding(_run, _palmBinding);
        float side = Math.Min(_layout.Width, _layout.Height);
        RunHandCrop(frame, new RotatedRect(_layout.Width / 2f, _layout.Height / 2f, side, side, 0), _refinedCrop);
        var answers = new List<float>();
        for (int i = 0; i < HandGraphs.Candidates; i++) answers.Add(_palmOut.B[i * HandGraphs.CandidateStride]);
        for (int i = 0; i < HandGraphs.LandmarkCount; i++) answers.AddRange([_landmarks.B[i * 3] / side, _landmarks.B[i * 3 + 1] / side]);
        answers.AddRange([_presence.B[0], _handedness.B[0], .. _ready.B]);
        float length = MathF.Sqrt(_embedding.B.Sum(value => value * value));
        answers.AddRange(_embedding.B.Select(value => value / length));
        return answers.ToArray();
    }

    private void FlagUncertainPresence(float presence)
    {
        // A failed crop with a positive/invalid presence result is not a confirmed
        // absence. Low, finite presence is the normal no-hand case.
        HasUnassignedHand |= !float.IsFinite(presence) || presence is < 0 or > 1 ||
            AcceptPresence(presence, _options.PresenceThreshold);
    }

    internal static bool AcceptPresence(float presence, float threshold) =>
        float.IsFinite(presence) && float.IsFinite(threshold) && threshold >= 0 && threshold <= 1f
        && presence >= 0 && presence >= threshold && presence <= 1f;

    internal static bool Finite(ReadOnlySpan<float> values)
    {
        foreach (float value in values) if (!float.IsFinite(value)) return false;
        return true;
    }

    // After a miss, the last position of a lane may now show the other hand or a hand of the other side.
    private bool OwnHand(HandObservation candidate, int side, int count)
    {
        if (TwoHandIdentityTracker.AnatomicalSide(candidate.Handedness) == 1 - side) return false;
        for (int i = 0; i < count; i++)
            if (TwoHandIdentityTracker.SamePhysicalHand(candidate, _candidates[i])) return false;
        return true;
    }

    // Keeps the last good observation of a lane while its own crop is failing, for a few pictures only.
    // The lane reports no hand meanwhile. A hand the identity tracker withheld or dropped is forgotten at once.
    private void Remember(int side, HandObservation current, HandObservation previous)
    {
        // Only an established horizontal palm gets extra tracking attempts.
        // Keep a budget, never a sign or a landmark prediction. This prevents
        // unrelated gestures such as window corners from seeding an extra palm.
        if (!current.HasHand || current.TrackId != previous.TrackId) _directionRetries[side] = 0;
        if (current.HasHand && PalmDirectionEvidence.Sign(current, _layout!.Width, _layout.Height, side) is not null)
            _directionRetries[side] = CoastPictures;
        else if (_directionRetries[side] > 0)
            _directionRetries[side] = current.Presence >= HandFrame.ClearPresence && !UnnamedPose(current, side)
                ? 0 : _directionRetries[side] - 1;
        if (!current.HasHand && _cropFailed[side] && previous.HasHand && ++_missed[side] <= CoastPictures) return;
        _missed[side] = 0;
        current.CopyTo(previous);
    }

    private int DetectPalms(OrtValue frame, float context, ref double elapsed, ref int runs, out float score,
        int quarterTurn = 0)
    {
        SetPalmContext(context, quarterTurn);
        long start = QpcClock.Now100ns();
        _palmBinding!.BindInput(HandGraphs.Frame, frame);
        _palm!.RunWithBinding(_run, _palmBinding);
        elapsed += QpcClock.MsSince(start);
        runs++;
        score = float.IsFinite(_palmOut.B[0]) ? _palmOut.B[0] : 0;
        if (context < 0 || quarterTurn != 0)
        {
            // Reflections and quarter turns reverse one box axis. Keypoints were already
            // mapped into the original image by the detector's affine.
            var boxes = _palmOut.B;
            for (int i = quarterTurn < 0 ? 2 : 1; i < boxes.Length; i += HandGraphs.CandidateStride)
                (boxes[i], boxes[i+2]) = (boxes[i+2], boxes[i]);
        }
        return TwoHandIdentityTracker.SelectPalms(_palmOut.B, _palmIndices,
            _options.PalmThreshold, _layout!.Width, _layout.Height);
    }

    private void SetPalmContext(float factor, int quarterTurn = 0)
    {
        var layout = _layout!;
        float scale = Math.Max(layout.Width, layout.Height) / (float)HandGraphs.PalmSize * factor;
        float half = HandGraphs.PalmSize * .5f;
        float turn = scale * quarterTurn;
        ReadOnlySpan<float> affine = quarterTurn == 0
            ? [scale, 0, layout.Width * .5f - scale * half, 0, MathF.Abs(scale), layout.Height * .5f - MathF.Abs(scale) * half]
            : [0, -turn, layout.Width * .5f + turn * half, turn, 0, layout.Height * .5f - turn * half];
        affine.CopyTo(_palmAffine.B);
        _palmBinding!.BindInput(HandGraphs.PalmAffine, _palmAffine.V);
    }

    // On a weak acquisition, try a wider crop with small rotations in either
    // direction. A tracked hand gets just one retry at the last successful
    // rectangle. In both cases the pixels and all evidence come from this frame.
    private static readonly (float Rotation, float Scale)[] ProfileCrops =
        [(0, 1.4f), (-.24f, 1.2f), (.24f, 1.2f), (-.24f, 1.65f), (.24f, 1.65f)];

    // All offsets and scales are relative to the detected palm. A negative
    // aspect reflects the crop. Each view still needs independent confirmation
    // of hand presence, anatomy, thumb direction and upright finger geometry.
    private readonly record struct ProfileView(float Angle, float Zoom, float X = 0, float Y = 0,
        float Aspect = 1, bool Highlights = false);
    private static readonly ProfileView[] EdgeViews =
    [
        new(0, 1.4f),
        new(-.25f, 1.65f, .13f, 0, -.8f), new(.25f, 1.65f, -.13f, 0, -.8f)
    ];
    private static readonly ProfileView[] TipViews =
    [
        new(0, 1.4f), new(-.24f, 1.2f), new(.24f, 1.2f),
        new(-.25f, 1.95f, -.13f, .60f, .8f), new(.25f, 1.95f, .13f, .60f, .8f),
        new(-.25f, 1.65f, .13f, .60f, .8f), new(.25f, 1.65f, -.13f, .60f, .8f)
    ];
    private static readonly ProfileView[] TightViews = [new(.24f, 1.2f), new(-.24f, 1.2f)];
    private static readonly ProfileView[] HighlightViews =
    [
        new(-.084f, 2.08f, -.156f, 1.025f, .885f, true),
        new(.084f, 2.08f, .156f, 1.025f, .885f, true)
    ];
    private static readonly ProfileView[] NarrowViews = [new(-.24f, 1.65f), new(.24f, 1.65f)];

    private bool TryViews(OrtValue frame, HandObservation fresh, ProfileView[] views, bool reflect)
    {
        var palm = _palmOut.B.AsSpan(_palmIndices[0] * HandGraphs.CandidateStride, HandGraphs.CandidateStride);
        var roi = HandGeometry.FromPalm(palm);
        if (MathF.Abs(roi.Rotation) > .65f) return false;
        int orientation = reflect ? -1 : 1;
        foreach (var view in views)
        {
            var crop = new RotatedRect(roi.Cx + orientation * view.X * roi.Width, roi.Cy + view.Y * roi.Height,
                view.Zoom * roi.Width, view.Zoom * roi.Height, orientation * view.Angle);
            if (!ReadProfile(frame, crop, fresh, fresh, -1, orientation * view.Aspect, view.Highlights)) continue;
            fresh.Detected = true;
            fresh.PalmScore = palm[0];
            return true;
        }
        return false;
    }

    // Retry only during acquisition. If the first search was inconclusive,
    // the next frame can try the reflected palm model on fresh pixels.
    private bool RecoverProfile(OrtValue frame, HandObservation fresh, bool wide, bool reflect,
        ref double palmMs, ref int runs)
    {
        if (wide && !reflect && TryViews(frame, fresh, HighlightViews, false)) return true;
        double elapsed = 0;
        int calls = 0;
        bool Search(float context, ProfileView[] views)
        {
            int found = DetectPalms(frame, reflect ? -context : context, ref elapsed, ref calls, out _);
            if (found == 0 || !TryViews(frame, fresh, views, reflect)) return false;
            if (found > 1) HasUnassignedHand = true;
            return true;
        }
        bool accepted = Search(.95f, EdgeViews) || Search(.90f, TipViews) || Search(1.15f, TightViews)
            || reflect && (Search(1f, NarrowViews) || Search(1.35f, HighlightViews));
        palmMs += elapsed;
        runs += calls;
        return accepted;
    }

    private bool TryProfileCrop(OrtValue frame, RotatedRect roi, HandObservation observation)
    {
        if (MathF.Abs(roi.Rotation) > .65f) return false;
        foreach (var (angle, scale) in ProfileCrops)
        {
            var adjusted = roi with { Width = roi.Width * scale, Height = roi.Height * scale, Rotation = angle };
            if (ReadProfile(frame, adjusted, observation, observation, -1)) return true;
        }
        return false;
    }

    private void ConfirmFlatHand(OrtValue frame, HandObservation hand, int side, ref double handMs, ref int runs)
    {
        int width = _layout!.Width, height = _layout.Height;
        if (!FlatHandEvidence.NeedsConfirmation(hand, width, height, side)) return;
        // Bring the foreshortened fingers into view with one narrower crop.
        // Reflect the angle with the lane. Do not invert the original image.
        var roi = HandGeometry.FromLandmarks(hand.Landmarks);
        var crop = roi with { Rotation = roi.Rotation + (side == 0 ? -.25f : .25f) };
        bool valid = RunHandCrop(frame, crop, _refinedCrop, aspect: .82f);
        // Both views came from the same frame, before the filter counter advanced.
        _refinedCrop.NoiseRecovery = hand.NoiseRecovery;
        handMs += _refinedCrop.HandMs;
        runs += _refinedCrop.GpuRuns;
        hand.HandMs += _refinedCrop.HandMs;
        hand.GpuRuns += _refinedCrop.GpuRuns;
        if (!valid || !FlatHandEvidence.Confirms(hand, _refinedCrop, width, height, side)) return;

        _refinedCrop.TrackId = hand.TrackId;
        _refinedCrop.Detected = hand.Detected;
        _refinedCrop.PalmScore = hand.PalmScore;
        _refinedCrop.PalmMs = hand.PalmMs;
        _refinedCrop.HandMs = hand.HandMs;
        _refinedCrop.GpuRuns = hand.GpuRuns;
        _refinedCrop.CopyTo(hand);
    }

    // This last pass cannot feed its own prediction back into the next crop.
    // Use the raw picture for a second look at fingers lost to the median.
    internal void RefinePalms(OrtValue original, HandObservation left, HandObservation right,
        bool uncertain, ref double handMs, ref int runs)
    {
        if (left.HasHand) left.PalmScores = PalmNetworks.Evaluate(left, 0);
        if (right.HasHand) right.PalmScores = PalmNetworks.Evaluate(right, 1);
        if (uncertain || left.HasHand && right.HasHand) return;

        // If a tracked crop just failed, its box may guide a new measurement.
        // Never coast on a withheld identity, an unresolved second hand or the
        // result of this retry. No predicted point is published.
        bool missing = !left.HasHand && !right.HasHand;
        if (missing && (_previousLeft.HasHand == _previousRight.HasHand)) return;
        int side = (missing ? _previousLeft : left).HasHand ? 0 : 1;
        var output = side == 0 ? left : right;
        var source = missing ? (side == 0 ? _previousLeft : _previousRight) : output;
        if (missing)
        {
            if (_missed[side] is < 1 or > 2 || !PalmNetworks.Evaluate(source, side).Supports) return;
        }
        else if (source.Presence >= HandFrame.ClearPresence || !source.PalmScores.Supports) return;

        int width = _layout!.Width, height = _layout.Height;
        if (source.TrackId <= 0 || !FlatHandEvidence.SuitableForReview(source, width, height, side)) return;
        var roi = HandGeometry.FromLandmarks(source.Landmarks);
        if (!HandGeometry.IsUsable(roi, width, height)) return;
        // A lost track has already failed at this angle. Reflect the model
        // input for that case. RunHandCrop maps the side back to camera space.
        bool valid = RunHandCrop(original, roi, _refinedCrop, aspect: missing ? -.72f : .82f);
        handMs += _refinedCrop.HandMs;
        runs += _refinedCrop.GpuRuns;
        if (!missing)
        {
            output.HandMs += _refinedCrop.HandMs;
            output.GpuRuns += _refinedCrop.GpuRuns;
        }
        if (!valid || _refinedCrop.Presence < HandFrame.ClearPresence) return;
        _refinedCrop.NoiseRecovery |= source.NoiseRecovery;
        _refinedCrop.PalmScores = PalmNetworks.Evaluate(_refinedCrop, side);
        if (!_refinedCrop.PalmScores.Supports ||
            !FlatHandEvidence.Confirms(source, _refinedCrop, width, height, side)) return;
        _refinedCrop.TrackId = source.TrackId;
        if (!missing)
        {
            _refinedCrop.Detected = source.Detected;
            _refinedCrop.PalmScore = source.PalmScore;
            _refinedCrop.PalmMs = source.PalmMs;
            _refinedCrop.HandMs = source.HandMs;
            _refinedCrop.GpuRuns = source.GpuRuns;
        }
        _refinedCrop.CopyTo(output);
    }

    // A failed crop still has a location for up to CoastPictures. Take at most
    // two fresh views, only on an empty, undisputed frame. Never seed another
    // retry, extend the lifetime of a track or publish the previous joints.
    private void ReviewMissingPalm(OrtValue original, HandObservation left, HandObservation right,
        ref double handMs, ref int runs)
    {
        if (_previousLeft.HasHand == _previousRight.HasHand) return;
        int side = _previousLeft.HasHand ? 0 : 1;
        var prior = side == 0 ? _previousLeft : _previousRight;
        if (_missed[side] is < 1 or > CoastPictures || prior.TrackId <= 0 ||
            !PalmNetworks.Evaluate(prior, side).Supports || !PalmNetworks.Sweep(prior, side).Supports) return;
        int width = _layout!.Width, height = _layout.Height;
        var roi = HandGeometry.FromLandmarks(prior.Landmarks);
        if (!HandGeometry.IsUsable(roi, width, height)) return;

        bool uncertain = false;
        for (int view = 0; view < 2; view++)
        {
            float turn = (side == 0 ? .30f : -.30f) * (view == 0 ? 1 : -1);
            var crop = roi with { Rotation = roi.Rotation + turn };
            var fresh = _refinedCrop;
            bool valid = RunHandCrop(original, crop, fresh, aspect: view == 0 ? -1f : -.76f);
            handMs += fresh.HandMs;
            runs += fresh.GpuRuns;
            if (!valid) continue;
            fresh.NoiseRecovery |= prior.NoiseRecovery;
            if (!FlatHandEvidence.SuitableForReview(fresh, width, height, side) ||
                !TwoHandIdentityTracker.SamePhysicalHand(prior, fresh)) continue;
            fresh.PalmScores = PalmNetworks.Evaluate(fresh, side);
            fresh.SweepScores = PalmNetworks.Sweep(fresh, side);
            if (!fresh.PalmScores.Supports || !fresh.SweepScores.Supports ||
                !PalmNetworks.OpenGap(fresh, side).Supports) continue;

            if (fresh.Presence < HandFrame.ClearPresence)
            {
                uncertain = true;
                continue;
            }
            if (!FlatHandEvidence.Confirms(prior, fresh, width, height, side)) continue;
            fresh.TrackId = prior.TrackId;
            fresh.CopyTo(side == 0 ? left : right);
            return;
        }
        // The current image can disprove absence without proving a sign.
        if (uncertain) HasUnassignedHand = true;
    }

    internal static bool ReviewOutput(HandObservation hand, int side, int width, int height)
    {
        if (!hand.HasHand || hand.TrackId <= 0) return false;
        hand.SweepScores = PalmNetworks.Sweep(hand, side);
        // An empty scene can produce a persistent, high-presence skeleton.
        // Abstain only on a weak detector proposal with no sign of its own.
        if (hand.PalmScore is not (> 0 and < .65f) || hand.Ready[0] < .90f ||
            !hand.SweepScores.Opposes(hand.Handedness) || !hand.PalmScores.Opposes(hand.Handedness) ||
            !PalmNetworks.Background(hand, side).Supports) return false;
        for (int i = 1; i < hand.Own.Length; i++)
            if (hand.Own[i] >= hand.Own[0] && hand.Own[i] > 0) return false;
        if (HandFrame.Shape(hand, width, height, side) is not
            { ExclusiveSign: null, Corner: WindowCorner.None, ClawOpen: false, ClawClosed: false,
              Framing: false, Upright: false, TiltedSign: null, UnassignedSideHand: false }) return false;
        hand.Clear();
        return true;
    }

    private bool UnnamedPose(HandObservation hand, int lane) =>
        hand.Ready[0] > .70f && HandFrame.Shape(hand, _layout!.Width, _layout.Height, lane) is
            { ExclusiveSign: null, Corner: WindowCorner.None, ClawOpen: false, ClawClosed: false,
              Framing: false, Upright: false, TiltedSign: null, UnassignedSideHand: false };

    // A foreshortened hand can confuse the detector's wrist angle. Check a
    // wider view along that angle and a level one. Alternate contexts across
    // pictures so a difficult acquisition has a bounded cost per frame.
    private bool RecoverDirection(OrtValue frame, HandObservation fresh, bool reflect, bool extendSearch,
        ref double elapsed, ref int runs)
    {
        // A hand pointing at the lens can collapse to a row of fingertips.
        // Rotate only the proposal sampler. Landmark geometry, handedness
        // and every final presence check still use camera coordinates.
        ReadOnlySpan<(float Scale, int Turn)> contexts = reflect
            ? [(-1f, 0), (1.35f, 0), (.85f, -1), (1f, 1)]
            : [(1f, 0), (.9f, 0), (.85f, 0), (.85f, 1)];
        foreach (var (context, turn) in contexts)
        {
            bool alternate = context == .85f || turn != 0;
            if (alternate && !extendSearch) break;
            int count = DetectPalms(frame, context, ref elapsed, ref runs, out float score, turn);
            if (count == 0 && score < (alternate ? .18f : .35f)) continue;
            int index = count > 0 ? _palmIndices[0] : 0;
            var palm = _palmOut.B.AsSpan(index * HandGraphs.CandidateStride, HandGraphs.CandidateStride);
            var roi = HandGeometry.FromPalm(palm);
            if (!HandGeometry.IsUsable(roi, _layout!.Width, _layout.Height)) continue;
            var wide = roi with { Width = roi.Width * 1.45f, Height = roi.Height * 1.45f };
            var medium = roi with { Width = roi.Width * 1.25f, Height = roi.Height * 1.25f };
            var large = roi with { Width = roi.Width * 1.7f, Height = roi.Height * 1.7f };
            static RotatedRect Shift(RotatedRect crop, float distance) => crop with
            {
                Cx = crop.Cx + MathF.Sin(crop.Rotation) * distance,
                Cy = crop.Cy - MathF.Cos(crop.Rotation) * distance,
            };
            var extended = roi with { Width = roi.Width * 1.4f, Height = roi.Height * 1.4f };
            bool accepted = context switch
            {
                .85f when turn > 0 => ReadDirection(frame, roi with { Rotation = 0 }, fresh, -1, alternate: true),
                .85f when turn < 0 => ReadDirection(frame, extended with { Rotation = 0 }, fresh, 1, alternate: true)
                    || ReadDirection(frame, roi, fresh, 1, alternate: true),
                .85f => ReadDirection(frame, roi, fresh, -1, alternate: true)
                    || ReadDirection(frame, roi, fresh, 1, alternate: true),
                1f when turn > 0 => ReadDirection(frame, roi, fresh, 1, alternate: true),
                1f => ReadDirection(frame, wide, fresh, -1) || ReadDirection(frame, large with { Rotation = 0 }, fresh, -1)
                    || ReadDirection(frame, wide, fresh, 1)
                    || extendSearch && ReadDirection(frame, extended, fresh, 1, alternate: true),
                .9f => ReadDirection(frame, roi, fresh, -1) || ReadDirection(frame, wide with { Rotation = 0 }, fresh, -1)
                    || ReadDirection(frame, medium, fresh, -1),
                -1f => ReadDirection(frame, medium, fresh, -1) || ReadDirection(frame, roi with { Rotation = 0 }, fresh, 1)
                    || ReadDirection(frame, Shift(large, .30f * roi.Width), fresh, -1),
                _ => ReadDirection(frame, wide with { Rotation = 0 }, fresh, 1)
                    || ReadDirection(frame, Shift(medium, -.30f * roi.Width), fresh, 1)
            };
            if (!accepted) continue;
            if (count > 1) HasUnassignedHand = true;
            fresh.Detected = true;
            fresh.PalmScore = palm[0];
            return true;
        }
        return false;
    }

    private bool ReadDirection(OrtValue frame, RotatedRect roi, HandObservation observation, float aspect,
        HandObservation? previous = null, int lane = -1, bool alternate = false)
    {
        bool valid = RunHandCrop(frame, roi, _refinedCrop, aspect);
        observation.HandMs += _refinedCrop.HandMs;
        observation.GpuRuns += _refinedCrop.GpuRuns;
        if (!valid) return false;
        // An alternate view must not displace a confident ready sign. When
        // both lanes exist, a second crop of the same fingertips can also look
        // like the opposite palm. Require independent support before refinement.
        if (alternate)
        {
            if (_refinedCrop.Ready[0] < .60f) return false;
            if (lane >= 0 && _previousLeft.HasHand && _previousRight.HasHand &&
                TwoHandIdentityTracker.AnatomicalSide(_refinedCrop.Handedness) != lane) return false;
            // A rotated detector may propose extrapolated fingertips outside
            // the camera. Require a fully observed hand for a new acquisition.
            if (previous is null)
            {
                var points = _refinedCrop.Landmarks;
                for (int i = 0; i < points.Length; i += 3)
                    if (points[i] < 0 || points[i] >= _layout!.Width ||
                        points[i+1] < 0 || points[i+1] >= _layout.Height) return false;
            }
        }
        if (!PalmDirectionEvidence.RefineSide(_refinedCrop, _layout!.Width, _layout.Height, lane) ||
            previous is not null && !TwoHandIdentityTracker.SamePhysicalHand(previous, _refinedCrop)) return false;
        _refinedCrop.HandMs = observation.HandMs;
        _refinedCrop.GpuRuns = observation.GpuRuns;
        _refinedCrop.CopyTo(observation);
        return true;
    }

    private bool ReadProfile(OrtValue frame, RotatedRect roi, HandObservation observation, HandObservation reference, int laneSide, float aspect = 1f, bool enhance = false)
    {
        bool valid = RunHandCrop(frame, roi, _refinedCrop, aspect, enhance);
        observation.HandMs += _refinedCrop.HandMs;
        observation.GpuRuns += _refinedCrop.GpuRuns;
        if (!valid || !ConfirmProfile(_refinedCrop, laneSide)) return false;
        if (reference.HasHand && !TwoHandIdentityTracker.SamePhysicalHand(reference, _refinedCrop)) return false;
        _refinedCrop.HandMs = observation.HandMs;
        _refinedCrop.GpuRuns = observation.GpuRuns;
        _refinedCrop.CopyTo(observation);
        return true;
    }

    private bool ConfirmProfile(HandObservation observation, int laneSide)
    {
        int side = SideHandEvidence.Side(observation, _layout!.Width, _layout.Height);
        if (side < 0 || laneSide >= 0 && laneSide != side) return false;
        int predicted = TwoHandIdentityTracker.AnatomicalSide(observation.Handedness);
        if (predicted >= 0) return predicted == side;
        // The thumb and depth both have to identify the same profile. Give an
        // ambiguous model label only the minimum weight needed for this lane.
        const float minimum = TwoHandIdentityTracker.MinimumHandednessConfidence;
        observation.Handedness = side == 1 ? minimum : 1 - minimum;
        return true;
    }

    private bool RunHand(OrtValue frame, RotatedRect roi, HandObservation observation, HandObservation? previous = null, int laneSide = -1)
    {
        bool valid = RunHandCrop(frame, roi, observation);
        if (valid && ConfirmProfile(observation, laneSide)) return true;
        if (valid && PalmDirectionEvidence.RefineSide(observation, _layout!.Width, _layout.Height, laneSide)) return true;
        if (previous is not null && PalmDirectionEvidence.Sign(previous, _layout!.Width, _layout.Height, laneSide) is not null)
        {
            if (ReadDirection(frame, previous.Roi, observation, previous.CropAspect, previous, laneSide)) return true;
            // A hand approaching the lens can outgrow the last crop. Check the
            // predicted region once with more context, on the original track.
            if (!valid || observation.Presence < HandFrame.ClearPresence || observation.Ready[0] > .70f)
            {
                var wider = roi with { Width = roi.Width * 1.25f, Height = roi.Height * 1.25f };
                if (ReadDirection(frame, wider, observation, previous.CropAspect, previous, laneSide)) return true;
            }
        }
        if (observation.Presence is >= 0 and < HandFrame.ClearPresence)
        {
            if (previous is null)
            {
                if (observation.Presence >= .15f && TryProfileCrop(frame, roi, observation)) return true;
            }
            else if (SideHandEvidence.Side(previous, _layout!.Width, _layout.Height) == laneSide &&
                ReadProfile(frame, previous.Roi, observation, previous, laneSide, previous.CropAspect, previous.Enhanced)) return true;
        }
        if (previous is not null && _directionRetries[laneSide] > 0 &&
            (!valid || observation.Presence < HandFrame.ClearPresence ||
            UnnamedPose(observation, laneSide)))
        {
            var level = roi with { Rotation = 0 };
            if (ReadDirection(frame, roi, observation, -1, previous, laneSide, alternate: true) ||
                ReadDirection(frame, level, observation, -1, previous, laneSide, alternate: true) ||
                ReadDirection(frame, level, observation, 1, previous, laneSide, alternate: true)) return true;
        }
        if (!valid) return false;
        float best = observation.Ready.Max();
        TiltEvidence.RefineSide(observation, _layout!.Width, _layout.Height);
        double elapsed = observation.HandMs;
        int runs = observation.GpuRuns;
        int originalSide = TwoHandIdentityTracker.AnatomicalSide(observation.Handedness);
        // The lane a tracked crop was cut from is its side; a previous frame's own label may
        // have been unclear while the lane kept the hand.
        int trackedSide = originalSide < 0 && previous is not null && laneSide is 0 or 1 &&
            TwoHandIdentityTracker.SamePhysicalHand(previous, observation)
            ? laneSide : -1;
        if (best >= .75f && trackedSide < 0) return true;
        float sideSupport = observation.Handedness;
        bool contradictsTrack = false;
        int originalSign = Array.IndexOf(observation.Ready, best);
        foreach (float factor in RefineScales)
        {
            var adjusted = roi with { Width = roi.Width * factor, Height = roi.Height * factor };
            bool refined = RunHandCrop(frame, adjusted, _refinedCrop);
            elapsed += _refinedCrop.HandMs;
            runs += _refinedCrop.GpuRuns;
            float confidence = _refinedCrop.Ready.Max();
            int refinedSide = TwoHandIdentityTracker.AnatomicalSide(_refinedCrop.Handedness);
            // Multi-crop agreement refines a borderline score using real model evidence. The
            // original landmarks always own tracking: feeding an enlarged crop's landmarks
            // back into the next ROI can cause runaway crop growth on edge-adjacent hands.
            bool sameHand = refined && refinedSide >= 0 && TwoHandIdentityTracker.SamePhysicalHand(observation, _refinedCrop);
            if (sameHand && trackedSide >= 0)
            {
                if (refinedSide != trackedSide) contradictsTrack = true;
                else if (Math.Abs(_refinedCrop.Handedness - .5f) > Math.Abs(sideSupport - .5f))
                    sideSupport = _refinedCrop.Handedness;
            }
            if (sameHand && Array.IndexOf(_refinedCrop.Ready, confidence) == originalSign &&
                (originalSide < 0 || originalSide == refinedSide) && confidence > best)
            {
                _refinedCrop.Ready.CopyTo(observation.Ready, 0);
                best = confidence;
            }
        }
        // A large palm can give an ambiguous side on one crop of a clear tracked hand.
        // Use a confident current-frame view of the same hand, retaining the original
        // pose, landmarks and geometry. An opposite-side observation vetoes the rescue.
        if (trackedSide >= 0 && !contradictsTrack && TwoHandIdentityTracker.AnatomicalSide(sideSupport) == trackedSide)
        {
            observation.Handedness = sideSupport;
            CandidateProbe?.Invoke("tracked-side-corroborated", previous!.TrackId, roi, observation, previous.PalmScore);
        }
        observation.HandMs = elapsed;
        observation.GpuRuns = runs;
        return valid;
    }

    private void ResetTone(bool enhance)
    {
        var values = _tone.B;
        values[0] = values[1] = values[2] = enhance ? 1.80f : 1;
        values[3] = enhance ? -1.06f : 0;
        values[4] = enhance ? -.97f : 0;
        values[5] = enhance ? -.82f : 0;
        _handBinding!.BindInput(HandGraphs.RoiTone, _tone.V);
    }

    private bool RunHandCrop(OrtValue frame, RotatedRect roi, HandObservation observation, float aspect = 1f, bool enhance = false)
    {
        observation.Clear();
        var (affine, scale) = HandGeometry.CropAffine(roi, HandGraphs.HandSize);
        // Scale across the fingers around the crop center. Negative aspect
        // reflects only the model input, never the preview or cursor.
        if (aspect != 1f)
        {
            float offset = .5f * HandGraphs.HandSize * (1f - aspect);
            affine[2] += affine[0] * offset;
            affine[5] += affine[3] * offset;
            affine[0] *= aspect;
            affine[3] *= aspect;
        }
        affine.CopyTo(_roiAffine.B, 0);
        _roiScale.B[0] = scale;
        if (enhance != (_tone.B[0] > 1)) ResetTone(enhance);
        observation.Enhanced = enhance;
        observation.NoiseRecovery = _filteredMisses == 2 || _denoiser.IsFiltered(frame);
        long t0 = QpcClock.Now100ns();
        _handBinding!.BindInput(HandGraphs.RoiAffine, _roiAffine.V);
        _handBinding.BindInput(HandGraphs.RoiScale, _roiScale.V);
        _handBinding.BindInput(HandGraphs.Frame, frame);
        _hand!.RunWithBinding(_run, _handBinding);
        observation.HandMs = QpcClock.MsSince(t0);
        observation.GpuRuns = 1;
        observation.Presence = _presence.B[0];
        // The affine maps landmarks back to the original camera pixels.
        // Handedness alone still describes the reflected network input.
        observation.Handedness = aspect < 0 ? 1 - _handedness.B[0] : _handedness.B[0];
        observation.CropAspect = aspect;
        observation.Roi = roi;
        if (!AcceptPresence(observation.Presence, _options.PresenceThreshold) ||
            !Finite(_landmarks.B) || !Finite(_gestureInput.B) || !Finite(_embedding.B) ||
            !Finite(_ready.B) || !Finite(_probs.B) || !float.IsFinite(observation.Handedness) ||
            observation.Handedness < 0 || observation.Handedness > 1)
        {
            CandidateProbe?.Invoke(!AcceptPresence(observation.Presence, _options.PresenceThreshold) ? "reject-presence" : "reject-nonfinite-model-output-or-handedness", 0, roi, observation, 0);
            return false;
        }
        _landmarks.B.CopyTo(observation.Landmarks, 0);
        _gestureInput.B.CopyTo(observation.GestureInput, 0);
        _embedding.B.CopyTo(observation.Embedding, 0);
        _ready.B.CopyTo(observation.Ready, 0);
        _probs.B.CopyTo(observation.Own, 0);
        if (!HandGeometry.IsUsable(HandGeometry.FromLandmarks(observation.Landmarks), _layout!.Width, _layout.Height))
        {
            CandidateProbe?.Invoke("reject-implied-landmark-roi", 0, roi, observation, 0);
            return false;
        }
        observation.HasHand = true;
        return true;
    }

    private void ApplyPendingClassifier()
    {
        ClassifierWeights? weights;
        int classCount;
        lock (_pendingGate)
        {
            if (!_hasPending) return;
            weights = _pendingWeights;
            classCount = _pendingClassCount;
            _hasPending = false;
        }

        if (weights is null)
        {
            Array.Clear(_mean.B);
            Array.Fill(_invStd.B, 1f);
            Array.Clear(_w1.B);
            Array.Clear(_b1.B);
            Array.Clear(_w2.B);
            Array.Clear(_b2.B);
            Array.Clear(_w3.B);
            Array.Clear(_b3.B);
        }
        else
        {
            weights.Mean.CopyTo(_mean.B, 0);
            weights.InvStd.CopyTo(_invStd.B, 0);
            weights.W1.CopyTo(_w1.B, 0);
            weights.B1.CopyTo(_b1.B, 0);
            weights.W2.CopyTo(_w2.B, 0);
            weights.B2.CopyTo(_b2.B, 0);
            weights.W3.CopyTo(_w3.B, 0);
            weights.B3.CopyTo(_b3.B, 0);
        }

        int active = Math.Clamp(classCount, 1, HandGraphs.MaxClasses);
        for (int i = 0; i < HandGraphs.MaxClasses; i++) _mask.B[i] = i < active ? 0f : -1e4f;

        // The weights changed on the CPU: bind them again so the GPU copy is refreshed.
        var b = _handBinding;
        if (b is null) return;
        b.BindInput(HandGraphs.ClfMean, _mean.V);
        b.BindInput(HandGraphs.ClfInvStd, _invStd.V);
        b.BindInput(HandGraphs.ClfW1, _w1.V);
        b.BindInput(HandGraphs.ClfB1, _b1.V);
        b.BindInput(HandGraphs.ClfW2, _w2.V);
        b.BindInput(HandGraphs.ClfB2, _b2.V);
        b.BindInput(HandGraphs.ClfW3, _w3.V);
        b.BindInput(HandGraphs.ClfB3, _b3.V);
        b.BindInput(HandGraphs.ClfMask, _mask.V);
    }

    private void DisposeSessions()
    {
        _palmBinding?.Dispose();
        _handBinding?.Dispose();
        _palm?.Dispose();
        _hand?.Dispose();
        _palmBinding = _handBinding = null;
        _palm = _hand = null;
        _layout = null;
    }

    public void Dispose()
    {
        DisposeSessions();
        _denoiser.Dispose();
        _run.Dispose();
        foreach (var v in new[] { _palmAffine, _palmOut, _roiAffine, _roiScale, _tone, _landmarks, _presence, _handedness, _gestureInput, _embedding, _ready, _probs, _mean, _invStd, _w1, _b1, _w2, _b2, _w3, _b3, _mask })
            v.V.Dispose();
    }
}

/// <summary>Renders the camera preview on the GPU (scaled, mirrored, BGRA) so the window never converts pixels on the CPU.</summary>
public sealed class PreviewRenderer : IDisposable
{
    private readonly InferenceSession _session;
    private readonly OrtIoBinding _binding;
    private readonly RunOptions _run = new();
    private readonly (float[] B, OrtValue V) _affine = OrtFactory.PinnedFloat(2, 3);
    private readonly (byte[] B, OrtValue V) _pixels;

    public int Width { get; }
    public int Height { get; }
    public FrameLayout Layout { get; }
    public byte[] Pixels => _pixels.B;

    public PreviewRenderer(FrameLayout layout, int maxWidth, bool mirror, HandTrackerOptions options)
    {
        Layout = layout;
        Width = Math.Min(maxWidth, layout.Width) & ~1;
        Height = Math.Max(2, (int)Math.Round(Width * (double)layout.Height / layout.Width) & ~1);
        _pixels = OrtFactory.PinnedBytes(Height, Width, 4);
        HandGeometry.Preview(layout.Width, layout.Height, Width, Height, mirror).CopyTo(_affine.B, 0);
        _session = OrtFactory.CreateSession(HandGraphs.BuildPreview(layout, Width, Height, options.Range), options.DxgiIndex, options.AllowCpuFallback, "preview");
        _binding = _session.CreateIoBinding();
        _binding.BindInput(HandGraphs.PreviewAffine, _affine.V);
        _binding.BindOutput(HandGraphs.PreviewOut, _pixels.V);
    }

    public void SetMirror(bool mirror)
    {
        HandGeometry.Preview(Layout.Width, Layout.Height, Width, Height, mirror).CopyTo(_affine.B, 0);
        _binding.BindInput(HandGraphs.PreviewAffine, _affine.V); // CPU inputs reach the GPU when bound
    }

    public void Render(OrtValue frame)
    {
        _binding.BindInput(HandGraphs.Frame, frame);
        _session.RunWithBinding(_run, _binding);
    }

    public void Dispose()
    {
        _binding.Dispose();
        _session.Dispose();
        _run.Dispose();
        _affine.V.Dispose();
        _pixels.V.Dispose();
    }
}
