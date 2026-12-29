// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (runs on every camera frame and in tight GPU and training loops; its own messages reach Tlachihuani.log through the HandGI log bridge)
using System.Collections.Concurrent;
using HandGI.Core.Audio;
using HandGI.Core.Capture;
using HandGI.Core.Gestures;
using HandGI.Core.Input;
using HandGI.Core.Util;
using HandGI.Core.Vision;

namespace HandGI.Core.Engine;

public delegate void PreviewSink(ReadOnlySpan<byte> bgra, int width, int height);

/// <summary>
/// The real-time pipeline, independent of any window:
/// camera → latest-frame slot → GPU (palm detection, then independent landmark/sign crops for up to
/// two hands) → frame report and static volume decision. The desktop app and a future Windows service host
/// the same engine; nothing in here touches UI.
/// </summary>
public sealed class GestureEngine : IAsyncDisposable
{
    /// <summary>float32 holds every integer below 2^24 exactly; the GPU sampler computes byte offsets in float.</summary>
    public const int MaxFrameBytes = 1 << 24;

    private const int EventQueueLimit = 512;

    private readonly byte[] _palmModel;
    private readonly byte[] _handModel;
    private readonly MediaPipeGestureModel _gestures;
    private readonly IVolumeSink _volume;
    private readonly ILog _log;
    /// <summary>Static key presses are sent off the processing thread.</summary>
    private readonly IKeySink _keys;
    private long _decisionGeneration;
    private volatile bool _staticHand;
    private string? _staticExclusiveSign;
    private readonly object _stateGate = new();
    private readonly object _reportGate = new();
    private readonly GestureObservationBuffer _gestureObservations = new();
    private long _gestureCutoff100ns;
    private long _gestureGeneration;
    public const int GestureObservationCapacity = GestureObservationBuffer.Capacity;
    private readonly object _previewGate = new();
    private readonly object _recordGate = new();
    private readonly SemaphoreSlim _lifecycle = new(1, 1);
    private long _stopGeneration;
    private readonly ConcurrentQueue<GestureEvent> _eventQueue = new();
    private readonly List<GestureEvent> _events = new();
    private readonly HandObservation _obs = new();
    private readonly HandObservation _leftHand = new();
    private readonly HandObservation _rightHand = new();
    private readonly LatencyTracker _latency = new(600);
    private readonly List<float[]> _recorded = new();
    private readonly GestureFusion _fusion = new();
    private readonly float[] _fused = new float[HandGraphs.MaxGestures];

    private EngineOptions _options = new();
    private HandTrackerOptions _trackerOptions = new();
    // Publish both references together. Camera startup must neither copy a profile the UI
    // is editing nor clear a newer edit that arrived while the tracker was starting.
    private sealed record ProfileSnapshot(GestureProfile Original, GestureProfile Runtime);
    private ProfileSnapshot _publishedProfile;
    /// <summary>The processing thread's own copy of the profile (see <see cref="GestureProfile.RuntimeCopy"/>).</summary>
    private GestureProfile _active;
    private GestureDecider? _decider;
    private HandTracker? _tracker;
    private PreviewRenderer? _preview;
    private LatestFrameSlot? _slot;
    private CameraCapture? _camera;
    private Thread? _thread;
    private volatile bool _stop;
    private volatile bool _faulted;
    private volatile bool _armed;
    private volatile bool _suppressActions;
    private SequenceSigns _sequenceSigns = new([], []);
    private volatile bool _mirror = true;
    private volatile bool _mirrorChanged;
    private volatile bool _previewWanted = true;
    private int _recordLabel = -1;
    // The processor or a small graphics chip does the work: the engine then saves what nobody would notice.
    private volatile bool _saving;
    private long _handSeen100ns, _processed100ns;
    // A graphics chip HandGI chose by itself: it gets ready beside the processor, which works from the first picture.
    private HandTrackerOptions? _chipOptions;
    private ChipTrial? _trial;
    private double _searchMs; // the usual time for one picture without a hand, where the work is done now

    private FrameReport _reportBack = new();
    private FrameReport _reportFront = new();
    private long _reportSeq;
    private byte[] _previewFront = Array.Empty<byte>();
    private int _previewWidth;
    private int _previewHeight;
    private long _previewSeq;

    private long _frames;
    private double _intervalEma;
    private double _lastFrameMs = double.NaN;
    private const long LiveLogEvery100ns = 15 * 10_000_000L;
    private long _liveAt100ns;
    private long _liveArrived;
    private long _liveFrames;
    private int _consecutiveErrors;
    private long _lastErrorLog;
    private bool _cameraClockWarned;
    private EngineState _state = EngineState.Stopped;
    private string _stateMessage = "Stopped.";

    public GestureEngine(byte[] palmModel, byte[] handModel, MediaPipeGestureModel gestures, IVolumeSink volume, ILog log, GestureProfile? profile = null,
        Func<GestureAction, nint, Func<bool>, bool>? shortcut = null)
    {
        _palmModel = palmModel;
        _handModel = handModel;
        _gestures = gestures;
        _volume = volume;
        _log = log;
        _keys = new PageKeys(log, shortcut, () => (_decisionGeneration, _processed100ns), AllowsStaticKey);
        profile ??= GestureProfile.CreateDefault();
        _active = profile.RuntimeCopy();
        _publishedProfile = new ProfileSnapshot(profile, _active);
    }

    /// <summary>Classes of the own-gesture head the GPU must score: "not one of yours" + your learned gestures.</summary>
    private static int HeadClasses(GestureProfile profile) => profile.IsTrained ? profile.MineCount + 1 : 1;

    /// <summary>
    /// The static hand's joints for geometry-based signs. Its side is its lane's when the
    /// tracker placed it, else the hand model's own reading.
    /// </summary>
    private HandShapeSignals StaticShape(FrameLayout layout)
    {
        int side = _rightHand.HasHand && !_leftHand.HasHand ? 1
            : _leftHand.HasHand && !_rightHand.HasHand ? 0
            : TwoHandIdentityTracker.AnatomicalSide(_obs.Handedness);
        return HandFrame.Shape(_obs, layout.Width, layout.Height, side);
    }

    /// <summary>Raised on whichever thread changed the state (UI code must marshal).</summary>
    public event Action<EngineState, string>? StateChanged;

    /// <summary>Raised on the processing thread; keep handlers short. Windows drain <see cref="TryDequeueEvent"/> instead.</summary>
    public event Action<GestureEvent>? GestureRaised;

    /// <summary>
    /// Raised on the processing thread after each frame's report is published, so a window can read it at once
    /// instead of at its next timer tick. A handler only posts a message to its own thread.
    /// </summary>
    public event Action? ReportPublished;

    /// <summary>The processor or a small graphics chip does the work: pictures can come slower than the camera takes them.</summary>
    public bool SavesWork => _saving;

    /// <summary>What does the work now; null until the first picture has settled it.</summary>
    public DeviceInUse? Device { get; private set; }

    public EngineState State
    {
        get { lock (_stateGate) return _state; }
    }

    public string StateMessage
    {
        get { lock (_stateGate) return _stateMessage; }
    }

    public string? LastError { get; private set; }
    public string CameraDescription { get; private set; } = "";
    public bool CpuDecode { get; private set; }
    public SchedulingDecision? Scheduling { get; private set; }
    public EngineOptions Options => _options;
    public GestureProfile Profile => Volatile.Read(ref _publishedProfile).Original;
    public bool IsRunning => _thread is not null;
    public long FramesProcessed => Interlocked.Read(ref _frames);
    public double Fps => _intervalEma > 0 ? 1000.0 / _intervalEma : 0;

    /// <summary>When false every decision is a dry run: events are reported, the volume never changes.</summary>
    public bool Armed
    {
        get => _armed;
        set
        {
            lock (_reportGate)
            {
                if (_armed == value) return;
                _armed = value;
                ResetGestureDeliveryLocked();
            }
        }
    }

    /// <summary>Practice/editing can inhibit actions without changing the user's armed setting.</summary>
    public bool SuppressActions
    {
        get => _suppressActions;
        set
        {
            lock (_reportGate)
            {
                if (_suppressActions == value) return;
                _suppressActions = value;
                ResetGestureDeliveryLocked();
            }
        }
    }

    /// <summary>Effective permission during capture; separate from the user's remembered Armed intent.</summary>
    public bool ActionsEnabled => _armed && !_suppressActions && !_stop && !_faulted;

    /// <summary>Signs assigned to an enabled one-hand sequence must not also change sound volume.</summary>
    public void ReserveSequenceSigns(IEnumerable<string> left, IEnumerable<string> right)
        => Volatile.Write(ref _sequenceSigns, new SequenceSigns(left.ToHashSet(StringComparer.Ordinal), right.ToHashSet(StringComparer.Ordinal)));

    private sealed record SequenceSigns(HashSet<string> Left, HashSet<string> Right);

    private bool SequenceOwnsStaticSign()
    {
        var reserved = Volatile.Read(ref _sequenceSigns);
        // Reserve an exclusive joint-based pose by its own name, even if the model
        // called it Open hand, a thumb or None. Require a matching anatomical lane.
        if (_staticExclusiveSign is { } sign)
            return sign is HandFrame.LeftSideHand or HandFrame.LeftPalmUp or HandFrame.LeftPalmDown
                ? !_leftHand.HasHand || reserved.Left.Contains(sign)
                : !_rightHand.HasHand || reserved.Right.Contains(sign);
        // Static recognition can retain an unassigned primary crop while anatomical
        // tracking is uncertain. Do not let that fallback bypass a sequence reservation.
        if (_obs.HasHand && ((!_leftHand.HasHand && !_rightHand.HasHand) || _tracker?.HasUnassignedHand == true) &&
            HandFrame.SequenceSign(_obs.Ready, out _) is string unassigned &&
            (reserved.Left.Contains(unassigned) || reserved.Right.Contains(unassigned))) return true;
        // Reservation is assignment, not a second recognition threshold. A sequence
        // may deliberately accept a 25% winner; the static decider's configurable
        // thresholds/hysteresis must not let that same thumb also change volume.
        return _leftHand.HasHand && HandFrame.SequenceSign(_leftHand.Ready, out _) is string left && reserved.Left.Contains(left) ||
            _rightHand.HasHand && HandFrame.SequenceSign(_rightHand.Ready, out _) is string right && reserved.Right.Contains(right);
    }

    /// <summary>The window sets this to false while minimised: no preview work at all.</summary>
    public bool PreviewWanted
    {
        get => _previewWanted;
        set => _previewWanted = value;
    }

    public bool IsRecording => Volatile.Read(ref _recordLabel) >= 0;

    public int RecordedCount
    {
        get { lock (_recordGate) return _recorded.Count; }
    }

    // ------------------------------------------------------------------ lifecycle

    public async Task StartAsync(CameraInfo camera, CameraFormat? format, bool shared, EngineOptions options, CancellationToken token = default)
    {
        long generation = Interlocked.Read(ref _stopGeneration);
        await _lifecycle.WaitAsync(token).ConfigureAwait(false);
        try { await StartCoreAsync(camera, format, shared, options, generation, token).ConfigureAwait(false); }
        finally { _lifecycle.Release(); }
    }

    private async Task StartCoreAsync(CameraInfo camera, CameraFormat? format, bool shared, EngineOptions options, long generation, CancellationToken token)
    {
        await StopCoreAsync().ConfigureAwait(false);
        CheckStartup(generation, token);

        try
        {
            StartProcessing(options, $"Opening {camera.DisplayName}...");

            CheckStartup(generation, token);
            var capture = await CameraCapture.OpenAsync(camera, format, shared, _log, token).ConfigureAwait(false);
            capture.FrameArrived += OnFrame;
            capture.Failed += OnCameraFailed;
            _camera = capture;
            lock (_stateGate)
            {
                CheckStartup(generation, token);
                if (_faulted || capture.FailureMessage is not null)
                    throw new InvalidOperationException(capture.FailureMessage ?? LastError ?? "The camera failed during startup.");
                // Armed is the latest user intent, including a Pause/Arm received
                // while teardown or camera opening awaited. Never restore a snapshot.
            }
            CameraDescription = capture.Description;
            CpuDecode = capture.CpuDecode;
            if (capture.CpuDecode)
                _log.Warn("This camera mode is compressed (MJPEG): Windows decodes it on the CPU before HandGI sees it. Pick an NV12 or YUY2 mode for the lowest latency.");
            SetStateIf(EngineState.Starting, EngineState.Preparing, "Waiting for the first camera frame...");
        }
        catch (OperationCanceledException)
        {
            // A replacement camera choice cancels the previous startup. Keep the
            // latest user intent; teardown disables action delivery. Explicit Stop
            // and faults disarm independently, and no old snapshot is restored.
            await StopCoreAsync().ConfigureAwait(false);
            LastError = null;
            SetState(EngineState.Stopped, "Camera startup cancelled.");
            throw;
        }
        catch (Exception ex)
        {
            _armed = false;
            LastError = ex.Message;
            await StopCoreAsync().ConfigureAwait(false);
            SetState(EngineState.Faulted, ex.Message);
            throw;
        }
    }

    /// <summary>Everything before the camera: a fresh state and the thread that waits for pictures. Checks use it without a camera.</summary>
    internal void StartProcessing(EngineOptions options, string message)
    {
        _options = options.Clone();
        _faulted = false;
        LastError = null;
        _mirror = options.Mirror;
        _mirrorChanged = false;
        _previewWanted = true;
        Interlocked.Exchange(ref _frames, 0);
        _intervalEma = 0;
        _lastFrameMs = double.NaN;
        _consecutiveErrors = 0;
        _cameraClockWarned = false;
        _liveAt100ns = 0;
        _latency.Clear();
        lock (_reportGate)
        {
            _reportSeq = 0;
            ResetGestureDeliveryLocked();
            _gestureObservations.ResetStatistics();
        }
        lock (_previewGate) _previewSeq = 0;
        while (_eventQueue.TryDequeue(out _)) { }

        Scheduling = SchedulingPolicy.Decide(options.Scheduling, Environment.ProcessorCount);
        _log.Info($"Scheduling: {Scheduling.Reason}");

        bool beside = options.CompareWithProcessor && options.DxgiIndex >= 0;
        _chipOptions = beside ? TrackerOptions(options, options.DxgiIndex) : null;
        _trackerOptions = TrackerOptions(options, beside ? Gpu.OrtFactory.CpuAdapter : options.DxgiIndex);
        Device = null;
        _saving = false;
        _searchMs = 0;
        _handSeen100ns = _processed100ns = 0;
        _tracker = new HandTracker(_palmModel, _handModel, _gestures, _trackerOptions, _log);
        var profile = Volatile.Read(ref _publishedProfile).Runtime;
        _active = profile;
        _tracker.SetClassifier(profile.IsTrained ? profile.Weights : null, HeadClasses(profile));
        _decider = new GestureDecider(profile, _volume, ActionsArmed, _keys);
        _slot = new LatestFrameSlot();
        _stop = false;

        SetState(EngineState.Starting, message);
        var worker = new Thread(Loop) { IsBackground = true, Name = "HandGI engine" };
        worker.Start();
        _thread = worker;
    }

    private static HandTrackerOptions TrackerOptions(EngineOptions options, int adapter) => new()
    {
        DxgiIndex = adapter,
        AllowCpuFallback = options.AllowCpuFallback || adapter < 0,
        Range = options.Range,
        PalmThreshold = options.PalmThreshold,
        PresenceThreshold = options.PresenceThreshold,
        Sampling = options.LightSampling ? PictureSampling.Light : null,
    };

    public Task StopAsync() => StopAsync(preserveHandControl: false);

    /// <summary>Camera changes preserve the latest control intent; an explicit Stop still disarms.</summary>
    public async Task StopAsync(bool preserveHandControl)
    {
        // Suppress decisions before the first asynchronous camera/driver operation, including
        // when another lifecycle request owns the gate. A stopped driver may still deliver a frame.
        lock (_stateGate)
        {
            Interlocked.Increment(ref _stopGeneration);
            if (!preserveHandControl) _armed = false;
            _stop = true;
        }
        _slot?.Wake();
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try { await StopCoreAsync().ConfigureAwait(false); }
        finally { _lifecycle.Release(); }
    }

    private async Task StopCoreAsync()
    {
        // Internal capture teardown never overwrites a later Pause/Arm. _stop
        // suppresses every action; explicit Stop and startup faults disarm separately.
        _stop = true;
        _slot?.Wake();
        var capture = Interlocked.Exchange(ref _camera, null);
        if (capture is not null)
        {
            capture.FrameArrived -= OnFrame;
            capture.Failed -= OnCameraFailed;
            try
            {
                await capture.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.Warn($"Camera close: {ex.Message}");
            }
        }

        var thread = _thread;
        if (thread is not null)
        {
            // A graphics chip that you chose can need many seconds to get ready the first time.
            int seconds = State == EngineState.Preparing ? 30 : 5;
            bool joined = await Task.Run(() => thread.Join(TimeSpan.FromSeconds(seconds))).ConfigureAwait(false);
            if (!joined)
            {
                // The live worker still owns these fields. Clearing them allowed a restart to
                // replace its tracker/slot while it was using them: retain ownership and refuse.
                string message = $"The processing thread did not stop within {seconds} seconds. Restart is unavailable until that worker exits; close HandGI if its driver remains blocked.";
                _armed = false;
                _faulted = true;
                LastError = message;
                SetState(EngineState.Faulted, message);
                throw new TimeoutException(message);
            }
            _thread = null;
        }

        _preview?.Dispose();
        _tracker?.Dispose();
        _trial?.Abandon();
        _slot?.Dispose();
        _preview = null;
        _tracker = null;
        _trial = null;
        _slot = null;
        if (State != EngineState.Faulted && State != EngineState.Stopped) SetState(EngineState.Stopped, "Stopped.");
    }

    public ValueTask DisposeAsync() => new(StopAsync());

    private void CheckStartup(long generation, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (generation != Interlocked.Read(ref _stopGeneration))
            throw new OperationCanceledException("A stop request superseded camera startup.");
    }

    // ------------------------------------------------------------------ live controls

    /// <summary>Hot-swaps the gesture profile (classes, trained weights, decision rules) at the next frame.</summary>
    public void SetProfile(GestureProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var snapshot = new ProfileSnapshot(profile, profile.RuntimeCopy());
        lock (_reportGate)
        {
            Volatile.Write(ref _publishedProfile, snapshot);
            // Discard queued input and in-flight frames using the previous action map.
            // Keep any completed pose latched until the user releases it.
            ResetGestureDeliveryLocked(newControlSession: false);
        }
    }

    public void SetMirror(bool mirror)
    {
        if (_mirror == mirror) return;
        _mirror = mirror;
        _mirrorChanged = true;
        ResetGestureDelivery();
    }

    /// <summary>Starts collecting the 63 hand-shape numbers of every frame with a hand, for your gesture number <paramref name="label"/> (0, 1, 2…). Actions are suppressed meanwhile.</summary>
    public void BeginRecording(int label)
    {
        lock (_recordGate)
        {
            _recorded.Clear();
            Volatile.Write(ref _recordLabel, label);
            ResetGestureDelivery();
        }
    }

    public List<float[]> EndRecording()
    {
        lock (_recordGate)
        {
            Volatile.Write(ref _recordLabel, -1);
            ResetGestureDelivery();
            var result = new List<float[]>(_recorded);
            _recorded.Clear();
            return result;
        }
    }

    public bool TryGetReport(FrameReport into, ref long lastSequence)
    {
        lock (_reportGate)
        {
            if (_reportSeq == 0 || _reportSeq == lastSequence) return false;
            _reportFront.CopyTo(into);
            lastSequence = _reportSeq;
            return true;
        }
    }

    public void ResetGestureDelivery()
    {
        lock (_reportGate) ResetGestureDeliveryLocked();
    }

    private void ResetGestureDeliveryLocked(bool newControlSession = true)
    {
        _gestureGeneration++;
        _gestureCutoff100ns = QpcClock.Now100ns();
        _gestureObservations.Reset(newControlSession);
    }

    public int DrainGestureObservations(Span<GestureObservation> destination, out bool lostContinuity, out bool newControlSession, out long generation)
    {
        lock (_reportGate)
        {
            generation = _gestureGeneration;
            return _gestureObservations.Drain(destination, out lostContinuity, out newControlSession);
        }
    }

    public bool AllowsGestureDispatch(long generation)
    {
        lock (_reportGate) return _gestureGeneration == generation && ActionsEnabled;
    }

    // The keyboard worker only reads published eligibility, never the tracker's
    // mutable classifier buffers while the next frame is being processed.
    private bool AllowsStaticKey(long generation, long captured100ns)
    {
        lock (_reportGate)
            return _gestureGeneration == generation && captured100ns >= _gestureCutoff100ns &&
                ActionsEnabled && _staticHand && !IsRecording;
    }

    internal void PublishReport(FrameReport report)
    {
        lock (_reportGate)
        {
            _reportBack = _reportFront;
            _reportFront = report;
            _reportSeq = report.Sequence;
            if (report.Timestamp100ns >= _gestureCutoff100ns && _gestureObservations.Publish(GestureObservation.From(report)))
                _gestureGeneration++;
        }
        ReportPublished?.Invoke();
    }

    /// <summary>Hands the newest GPU-rendered BGRA preview to <paramref name="sink"/> (under a lock: copy, do not keep).</summary>
    public bool TryCopyPreview(ref long lastSequence, PreviewSink sink)
    {
        lock (_previewGate)
        {
            if (_previewSeq == 0 || _previewSeq == lastSequence || _previewFront.Length == 0) return false;
            lastSequence = _previewSeq;
            sink(_previewFront, _previewWidth, _previewHeight);
            return true;
        }
    }

    public bool TryDequeueEvent(out GestureEvent gestureEvent) => _eventQueue.TryDequeue(out gestureEvent!);

    public LatencySummary GetLatency() => _latency.Summarize(FramesProcessed, _slot?.Replaced ?? 0, Fps);

    // ------------------------------------------------------------------ processing thread

    private bool ActionsArmed() => ActionsEnabled &&
        !(_leftHand.HasHand && _rightHand.HasHand) && !SequenceOwnsStaticSign() && Volatile.Read(ref _recordLabel) < 0;

    private void OnFrame(ReadOnlySpan<byte> data, FrameLayout layout, long timestamp100ns) =>
        _slot?.Publish(data, layout, timestamp100ns);

    private void OnCameraFailed(string message)
    {
        lock (_stateGate)
        {
            _armed = false;
            _faulted = true;
            _stop = true;
        }
        _slot?.Wake();
        LastError = message;
        _log.Error($"Camera failed: {message}");
        SetState(EngineState.Faulted, $"The camera stopped: {message}");
    }

    private void Loop()
    {
        var decision = Scheduling ?? SchedulingPolicy.Decide(SchedulingMode.Normal, Environment.ProcessorCount);
        IntPtr mmcss = IntPtr.Zero;
        try
        {
            Thread.CurrentThread.Priority = decision.Priority;
            if (decision.UseMmcss)
            {
                mmcss = Native.EnterMmcss("Games");
                if (mmcss == IntPtr.Zero) _log.Warn("MMCSS registration was refused; running at thread priority only.");
            }
            Native.DisableThreadPowerThrottling();
        }
        catch (Exception ex)
        {
            _log.Warn($"Real-time scheduling unavailable: {ex.Message}");
        }

        try
        {
            var slot = _slot!;
            while (!_stop)
            {
                var frame = slot.Take(250);
                if (frame is null) continue;
                try
                {
                    if (!_faulted && !Resting(frame))
                    {
                        ProcessFrame(frame);
                        _consecutiveErrors = 0;
                    }
                }
                catch (Exception ex)
                {
                    HandleError(ex, frame);
                }
                finally
                {
                    slot.Return(frame);
                }
            }
        }
        finally
        {
            if (mmcss != IntPtr.Zero) Native.LeaveMmcss(mmcss);
        }
    }

    /// <summary>A picture nobody misses: no window shows the camera, no hand has been in view for a while, and the last look was a moment ago.</summary>
    private bool Resting(FrameBuffer frame) => _saving && !(_previewWanted && _preview is not null) && Volatile.Read(ref _recordLabel) < 0 &&
        SchedulingPolicy.Rests(frame.ArrivedTime100ns, _handSeen100ns, _processed100ns);

    private void ProcessFrame(FrameBuffer frame)
    {
        var tracker = _tracker!;
        var layout = frame.Layout;
        if (tracker.Layout != layout)
        {
            lock (_reportGate) ResetGestureDeliveryLocked(newControlSession: false);
            Prepare(tracker, layout);
        }
        else if (_trial is { Ready: true } && _searchMs > 0 && Volatile.Read(ref _recordLabel) < 0 &&
            SchedulingPolicy.MayMove(frame.ArrivedTime100ns, _handSeen100ns))
        {
            SettleTrial();
            tracker = _tracker!;
        }
        if (_mirrorChanged)
        {
            _mirrorChanged = false;
            _preview?.SetMirror(_mirror);
        }
        // Pin the generation before reading the profile and running inference.
        // A pause/resume or profile edit during inference invalidates this frame.
        _decisionGeneration = Interlocked.Read(ref _gestureGeneration);
        ApplyPendingProfile();

        long start = QpcClock.Now100ns();
        double startMs = QpcClock.ToMs(start);
        if (!double.IsNaN(_lastFrameMs))
        {
            double interval = startMs - _lastFrameMs;
            if (interval > 0 && interval < 1000) _intervalEma = _intervalEma <= 0 ? interval : _intervalEma * 0.9 + interval * 0.1;
        }
        _lastFrameMs = startMs;

        // Both ROI crops consume this same raw frame; no result from an older frame is carried forward.
        tracker.Process(frame.Value, _obs, _leftHand, _rightHand);
        long afterGpu = QpcClock.Now100ns();
        _processed100ns = frame.ArrivedTime100ns;
        if (_obs.HasHand || _handSeen100ns == 0) _handSeen100ns = frame.ArrivedTime100ns;
        if (!_obs.HasHand)
        {
            double searched = QpcClock.ToMs(afterGpu - start);
            _searchMs = _searchMs <= 0 ? searched : _searchMs * 0.8 + searched * 0.2;
        }

        // Hand presence and the classifier's preference for a shape are independent.
        // Do not teach a blurred crop or let it contribute to static smoothing.
        bool clearHand = _obs.HasHand && _obs.Presence is >= HandFrame.ClearPresence and <= 1f;
        bool recording;
        int recorded;
        lock (_recordGate)
        {
            recording = _recordLabel >= 0;
            if (recording && clearHand) _recorded.Add((float[])_obs.GestureInput.Clone());
            recorded = _recorded.Count;
        }

        // Your gestures first, then Google's ready-made ones with whatever share yours leave.
        var active = _active;
        // Withholding a doubtful second track must not enable a one-hand action.
        bool singleHand = clearHand && !tracker.WithheldBackground && !(_leftHand.HasHand && _rightHand.HasHand);
        var shape = singleHand ? StaticShape(layout) : default;
        _staticExclusiveSign = shape.ExclusiveSign;
        bool staticHand = singleHand && !shape.UnassignedSideHand && !SequenceOwnsStaticSign();
        _staticHand = staticHand;
        if (staticHand) _fusion.Fuse(active, _gestures, _obs.Ready, _obs.Own, _obs.Embedding, _fused, shape);
        else Array.Clear(_fused);

        double cameraMs = CameraLatency(frame.CameraTime100ns, afterGpu);
        double sinceFrame = double.IsNaN(cameraMs) ? QpcClock.ToMs(afterGpu - frame.ArrivedTime100ns) : cameraMs;
        float wristY = _obs.HasHand ? Math.Clamp(_obs.Landmarks[1] / Math.Max(1, layout.Height), 0f, 1f) : 0.5f;
        _events.Clear();
        var snapshot = _decider!.Update(staticHand, _fused, wristY, QpcClock.ToMs(afterGpu), sinceFrame, _events, shape);
        long decided = QpcClock.Now100ns();

        foreach (var e in _events) Publish(e);

        double cameraToDecision = double.IsNaN(cameraMs) ? double.NaN : QpcClock.ToMs(decided - frame.CameraTime100ns);
        double arrivalToDecision = QpcClock.ToMs(decided - frame.ArrivedTime100ns);
        _latency.Add(cameraToDecision, arrivalToDecision, _obs.PalmMs + _obs.HandMs);
        long frames = Interlocked.Increment(ref _frames);
        if (decided - _liveAt100ns >= LiveLogEvery100ns) LogLive(decided, frames);

        var r = _reportBack;
        r.Sequence = frame.Sequence;
        r.Timestamp100ns = frame.ArrivedTime100ns;
        r.LeftHand.Set(_leftHand, layout.Width, layout.Height, side: 0);
        r.RightHand.Set(_rightHand, layout.Width, layout.Height, side: 1);
        r.HandPresenceUncertain = tracker.HasUnassignedHand;
        r.Width = layout.Width;
        r.Height = layout.Height;
        r.Mirror = _mirror;
        r.HasHand = _obs.HasHand;
        r.Detected = _obs.Detected;
        r.Presence = _obs.Presence;
        r.Handedness = _obs.Handedness;
        r.PalmScore = _obs.PalmScore;
        r.Roi = _obs.Roi;
        Array.Copy(_obs.Landmarks, r.Landmarks, r.Landmarks.Length);
        Array.Copy(_obs.Ready, r.Ready, r.Ready.Length);
        Array.Copy(_obs.Own, r.Own, r.Own.Length);
        Array.Copy(_fusion.Similarity, r.Similarity, r.Similarity.Length);
        Array.Copy(_fused, r.Fused, r.Fused.Length);
        r.OwnShare = staticHand ? _fusion.OwnShare : 0;
        Array.Clear(r.Smoothed);
        Array.Copy(snapshot.Smoothed, r.Smoothed, Math.Min(snapshot.Smoothed.Length, r.Smoothed.Length));
        r.ActiveClass = snapshot.ActiveClass;
        r.CandidateClass = snapshot.CandidateClass;
        r.GpuRuns = _obs.GpuRuns;
        r.PalmMs = _obs.PalmMs;
        r.HandMs = _obs.HandMs;
        r.CameraToDecisionMs = cameraToDecision;
        r.ArrivalToDecisionMs = arrivalToDecision;
        r.Fps = Fps;
        r.Recording = recording;
        r.RecordedSamples = recorded;
        r.When = DateTime.Now;
        PublishReport(r);

        // The preview is rendered after the decision, so it never delays an action.
        if (_preview is not null && _previewWanted) RenderPreview(frame);

        if (frames == 1)
            _log.Info($"First frame processed: models {_obs.PalmMs + _obs.HandMs:0.0} ms (first run, includes warm-up); it waited {arrivalToDecision:0} ms for the one-time graph build. Live figures follow every 15 s.");
    }

    /// <summary>Every 15 s while running: what the camera delivers versus what HandGI processes, and where the time goes.</summary>
    private void LogLive(long now100ns, long frames)
    {
        var camera = _camera;
        long arrived = camera?.FramesArrived ?? 0;
        if (_liveAt100ns == 0)
        {
            _liveAt100ns = now100ns;
            _liveArrived = arrived;
            _liveFrames = frames;
            return;
        }
        double seconds = (now100ns - _liveAt100ns) / 1e7;
        double cameraFps = (arrived - _liveArrived) / seconds;
        double processedFps = (frames - _liveFrames) / seconds;
        _liveAt100ns = now100ns;
        _liveArrived = arrived;
        _liveFrames = frames;

        var l = GetLatency();
        long busy = camera?.FramesSkippedBusy ?? 0;
        long dropped;
        int largest;
        lock (_reportGate) { dropped = _gestureObservations.Dropped; largest = _gestureObservations.LargestBatch; }
        string total = l.CameraClock
            ? $"camera → decision p50 {l.P50:0.0} ms (p95 {l.P95:0.0}), of which inside HandGI p50 {l.ArrivalP50:0.0} ms (p95 {l.ArrivalP95:0.0})"
            : $"arrival → decision p50 {l.ArrivalP50:0.0} ms (p95 {l.ArrivalP95:0.0})";
        _log.Info($"Live: the camera delivers {cameraFps:0.0} fps, HandGI processes {processedFps:0.0} fps " +
                  $"({l.Replaced} skipped for a newer frame{(busy > 0 ? $", {busy} while copying" : "")}); {total}; models p50 {l.GpuP50:0.0} ms (p95 {l.GpuP95:0.0}). " +
                  $"Gesture delivery since camera start: largest batch {largest}, {dropped} classified observations lost to overflow.");
    }

    private void Prepare(HandTracker tracker, FrameLayout layout)
    {
        if (layout.ByteLength > MaxFrameBytes)
        {
            throw new NotSupportedException(
                $"The camera mode {layout} needs {layout.ByteLength / 1048576.0:0.0} MB per frame; the GPU sampler reads up to 16 MB. Choose 1920x1080 or smaller.");
        }
        SetState(EngineState.Preparing, $"Preparing the hand models for {layout}...");
        _preview?.Dispose();
        _preview = null;
        tracker.Prepare(layout);
        SaveWork(tracker, _trackerOptions.DxgiIndex < 0);
        _trial?.Abandon();
        _trial = _chipOptions is { } chip
            ? new ChipTrial(new HandTracker(_palmModel, _handModel, _gestures, chip, _log), new HandTracker(_palmModel, _handModel, _gestures, _trackerOptions, _log),
                chip, DeviceName(chip.DxgiIndex), layout, _log)
            : null;
        if (_options.Preview)
        {
            try
            {
                _preview = new PreviewRenderer(layout, _options.PreviewMaxWidth, _mirror, _trackerOptions);
            }
            catch (Exception ex)
            {
                _log.Warn($"Preview disabled: {ex.Message}");
            }
        }
        _intervalEma = 0;
        _lastFrameMs = double.NaN;
        ShowRunning(tracker);
    }

    private void ShowRunning(HandTracker tracker)
    {
        string name = DeviceName(_trackerOptions.DxgiIndex);
        Device = new DeviceInUse(_trackerOptions.DxgiIndex, name);
        SetState(EngineState.Running, $"Running on {name} · {tracker.Layout} · ready in {tracker.LastBuildMs:0} ms" +
            (_trial is null ? "" : $" · getting {_trial.Name} ready"));
    }

    private string DeviceName(int adapter) => adapter < 0 ? "the processor"
        : string.IsNullOrEmpty(_options.DeviceName) ? $"GPU adapter {adapter}" : _options.DeviceName;

    /// <summary>
    /// The chip is ready: it takes over unless the processor is clearly faster for the same work, one picture
    /// without a hand. No hand is in view now, so no gesture is interrupted.
    /// </summary>
    private void SettleTrial()
    {
        var trial = _trial!;
        _trial = null;
        _chipOptions = null; // settled until the next start
        double chipMs = trial.PictureMs;
        bool wins = SchedulingPolicy.ChipWins(chipMs, _searchMs);
        if (double.IsFinite(chipMs)) // otherwise the trial has already said why
            _log.Info($"One picture without a hand takes {chipMs:0.0} ms on {trial.Name} and {_searchMs:0.0} ms on the processor: HandGI uses {(wins ? trial.Name : "the processor")}.");
        if (wins)
        {
            lock (_reportGate) ResetGestureDeliveryLocked(newControlSession: false);
            _tracker!.Dispose();
            _tracker = trial.Tracker;
            _trackerOptions = trial.Options;
            _tracker.SetClassifier(_active.IsTrained ? _active.Weights : null, HeadClasses(_active));
            SaveWork(_tracker, SchedulingPolicy.SavesWork(processor: false, chipMs));
        }
        else trial.Abandon();
        ShowRunning(_tracker!);
    }

    private void SaveWork(HandTracker tracker, bool saving)
    {
        _saving = saving;
        tracker.SecondHandEvery = saving ? SchedulingPolicy.SavingSecondHandEvery : 1;
    }

    private void ApplyPendingProfile()
    {
        var profile = Volatile.Read(ref _publishedProfile).Runtime;
        if (ReferenceEquals(profile, _active)) return;
        _active = profile;
        // Keep model output indices and action mappings on the same profile for every frame.
        _tracker?.SetClassifier(profile.IsTrained ? profile.Weights : null, HeadClasses(profile));
        _decider = new GestureDecider(profile, _volume, ActionsArmed, _keys);
        int readyOn = profile.Classes.Count(c => c.IsReadyMade && c.Enabled && !c.Locked);
        string mine = profile.MineCount == 0 ? "none of your own"
            : $"{profile.MineCount} of your own ({(profile.IsTrained ? "learned" : "not learned yet")})";
        _log.Info($"Profile '{profile.Name}' active: {readyOn} ready-made gestures on, {mine}.");
    }

    private void RenderPreview(FrameBuffer frame)
    {
        var preview = _preview!;
        try
        {
            preview.Render(frame.Value);
        }
        catch (Exception ex)
        {
            _log.Warn($"Preview stopped: {ex.Message}");
            preview.Dispose();
            _preview = null;
            return;
        }

        var pixels = preview.Pixels;
        lock (_previewGate)
        {
            if (_previewFront.Length != pixels.Length) _previewFront = new byte[pixels.Length];
            Buffer.BlockCopy(pixels, 0, _previewFront, 0, pixels.Length);
            _previewWidth = preview.Width;
            _previewHeight = preview.Height;
            _previewSeq = frame.Sequence;
        }
    }

    private double CameraLatency(long cameraTime100ns, long now100ns)
    {
        double ms = QpcClock.ToMs(now100ns - cameraTime100ns);
        if (ms >= 0 && ms < 5000) return ms;
        if (!_cameraClockWarned)
        {
            _cameraClockWarned = true;
            _log.Warn($"Camera timestamps are not on the QPC clock (offset {ms:0} ms); latency is measured from frame arrival instead.");
        }
        return double.NaN;
    }

    private void Publish(GestureEvent e)
    {
        _eventQueue.Enqueue(e);
        while (_eventQueue.Count > EventQueueLimit && _eventQueue.TryDequeue(out _)) { }
        if (e.Kind == GestureEventKind.Action)
            _log.Info($"Gesture {e.ClassName}: {e.Description}{(e.DryRun ? " (dry run)" : "")} · {e.FrameToDecisionMs:0} ms after capture");
        try
        {
            GestureRaised?.Invoke(e);
        }
        catch (Exception ex)
        {
            _log.Warn($"Gesture handler failed: {ex.Message}");
        }
    }

    private void HandleError(Exception ex, FrameBuffer frame)
    {
        var layout = frame.Layout;
        _tracker?.ResetTracking();
        _leftHand.Clear();
        _rightHand.Clear();
        _obs.Clear();
        lock (_reportGate) ResetGestureDeliveryLocked(newControlSession: false);
        PublishReport(new FrameReport
        {
            Sequence = frame.Sequence, Timestamp100ns = frame.ArrivedTime100ns,
            Width = layout.Width, Height = layout.Height, Mirror = _mirror, When = DateTime.Now,
            HandPresenceUncertain = true, // Failed inference cannot prove that a hand is absent.
        });
        if (_tracker is null || _tracker.Layout != layout)
        {
            _faulted = true;
            LastError = ex.Message;
            _log.Error($"Could not prepare the hand models for {layout}", ex);
            _log.Debug(ex.ToString());
            SetState(EngineState.Faulted, ex.Message);
            return;
        }

        _consecutiveErrors++;
        long now = Environment.TickCount64;
        if (now - _lastErrorLog > 3000)
        {
            _lastErrorLog = now;
            _log.Error("Frame processing failed", ex);
            _log.Debug(ex.ToString());
        }
        if (_consecutiveErrors >= 30)
        {
            _faulted = true;
            LastError = ex.Message;
            SetState(EngineState.Faulted, $"Processing keeps failing: {ex.Message}");
        }
    }

    private void SetState(EngineState state, string message)
    {
        lock (_stateGate)
        {
            if (_stop && (state is EngineState.Running or EngineState.Preparing)) return;
            _state = state;
            _stateMessage = message;
        }
        RaiseState(state, message);
    }

    private void SetStateIf(EngineState expected, EngineState state, string message)
    {
        lock (_stateGate)
        {
            if (_state != expected) return;
            _state = state;
            _stateMessage = message;
        }
        RaiseState(state, message);
    }

    private void RaiseState(EngineState state, string message)
    {
        _log.Info($"Engine {state}: {message}");
        try
        {
            StateChanged?.Invoke(state, message);
        }
        catch (Exception ex)
        {
            _log.Warn($"State handler failed: {ex.Message}");
        }
    }
}
