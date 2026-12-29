// Tlachihuani — Angela López Mendoza · XAIHT
// Synthetic frames and transport only: these regressions never open a camera or audio endpoint.
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using HandGI.App;
using HandGI.Core.Audio;
using HandGI.Core.Capture;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Gpu;
using HandGI.Core.Util;
using HandGI.Core.Vision;

internal static class GestureEngineChecks
{
    private static readonly ILog Log = new QuietLog();

    public static async Task Run()
    {
        CheckFrameOwnership();
        CheckInvalidInference();
        CheckSequenceClassifierConfidence();
        OpenPalmEvidenceChecks.Run();
        FlatHandEvidenceChecks.Run();
        HandIdentityChecks.Run();
        await CheckSequenceSignReservations();
        await CheckLowConfidenceSequenceReservations();
        CheckAudioShutdown();
        await CheckCanceledStartup();
        await CheckArmingDuringCaptureChanges();
        await CheckHungWorkerOwnership();
        await CheckChipProvesItself();
        await CheckChipJoinsLater();
        await CheckModelDownloads();
        Console.WriteLine("PASS Gesture engine: frame validation, inference clearing, audio shutdown, lifecycle cancellation/ownership and verified bounded downloads.");
    }

    private static void CheckFrameOwnership()
    {
        using var slot = new LatestFrameSlot();
        var layout = FrameLayout.Packed(PixelLayoutKind.Gray8, 2, 2);
        slot.Publish([1, 2, 3, 4], layout, 10);
        var first = slot.Take(0) ?? throw new Exception("First frame missing.");
        slot.Return(first);
        Throws<ArgumentException>(() => slot.Publish([9, 9, 9], layout, 20));
        Require(slot.Published == 1 && slot.Take(0) is null, "Truncated data must not reuse stale tail pixels.");
        slot.Publish([5, 6, 7, 8], layout, 30);
        Throws<ArgumentException>(() => slot.Publish([1], layout, 40));
        var pending = slot.Take(0) ?? throw new Exception("Invalid frame destroyed the pending valid frame.");
        Require(pending.Data.SequenceEqual(new byte[] { 5, 6, 7, 8 }) && pending.CameraTime100ns == 30,
            "A rejected frame must leave the latest complete frame unchanged.");
        slot.Return(pending);
        Throws<ArgumentException>(() => slot.Publish([], layout with { ByteLength = GestureEngine.MaxFrameBytes + 1 }, 50));
        Throws<ArgumentException>(() => slot.Publish([1, 2, 3, 4], layout with { Stride0 = 3 }, 60));
        slot.Publish([1, 1, 1, 1], layout, 70);
        slot.Publish([2, 2, 2, 2], layout, 80);
        var newest = slot.Take(0) ?? throw new Exception("Newest frame missing.");
        Require(newest.Data.All(b => b == 2) && slot.Replaced == 1, "The newest complete frame must win.");
        slot.Dispose();
        slot.Return(newest);
        slot.Wake();
        Require(slot.Take(0) is null, "Shutdown must tolerate a late consumer wake/take.");
        Console.WriteLine("PASS Complete frames survive malformed input; newest-frame ownership and shutdown remain safe.");
    }

    private static void CheckInvalidInference()
    {
        Require(!HandTracker.AcceptPresence(float.NaN, .5f) && !HandTracker.AcceptPresence(float.PositiveInfinity, .5f),
            "Non-finite presence must never be accepted as a detected hand.");
        Require(!HandTracker.AcceptPresence(1.5f, .5f) && HandTracker.AcceptPresence(.75f, .5f), "Presence must be a valid probability.");
        Require(!HandTracker.Finite([1f, float.NaN]) && !HandTracker.Finite([float.NegativeInfinity]) && HandTracker.Finite([1f, 2f]),
            "Malformed landmark/classifier output must be rejected.");
        var observation = new HandObservation { HasHand = true };
        foreach (var values in new[] { observation.Landmarks, observation.GestureInput, observation.Ready, observation.Own, observation.Embedding })
            Array.Fill(values, .8f);
        observation.Clear();
        Require(!observation.HasHand && new[] { observation.Landmarks, observation.GestureInput, observation.Ready, observation.Own, observation.Embedding }
            .All(a => a.All(v => v == 0)), "No-hand reports must not contain the last hand's coordinates or classifier scores.");
        Console.WriteLine("PASS Non-finite inference is rejected and no-hand reports clear previous observations.");
        var report = new FrameReport { HandPresenceUncertain = true };
        var copied = new FrameReport(); report.CopyTo(copied);
        Require(copied.HandPresenceUncertain, "Copying a camera report lost uncertain hand presence.");
        report.HandPresenceUncertain = false; report.CopyTo(copied);
        Require(!copied.HandPresenceUncertain, "A later certain frame retained an old uncertainty flag.");
    }

    private static void CheckSequenceClassifierConfidence()
    {
        float[] quarter = [.20f, .19f, .25f, .14f, .12f, .10f];
        Require(HandFrame.SequenceSign(quarter, out float score) == "Thumb up" && score == .25f,
            "A unique 25% classifier winner was discarded before the saved gesture threshold could see it.");
        Require(Completes(quarter, .25f), "Classifier output through HandFrame.Set did not complete a 25% gesture.");
        Require(!Completes(quarter), "A 25% classifier winner bypassed the unchanged 55% default.");
        float[] below = [.20f, .191f, .249f, .14f, .12f, .10f];
        Require(HandFrame.SequenceSign(below, out score) == "Thumb up" && score == .249f && !Completes(below, .25f),
            "The classifier score was rounded up or a below-threshold sign completed a gesture.");
        Require(Completes([.20f, .10f, .55f, .05f, .05f, .05f]), "The default 55% threshold rejected its boundary.");
        Require(Completes([.002f, .002f, .99f, .002f, .002f, .002f], .99f), "The 99% threshold rejected its boundary.");
        Require(!Completes([.003f, .002f, .989f, .002f, .002f, .002f], .99f), "The saved 99% threshold was ignored.");

        string[] labels = ["Thumb down", "Thumb up", "Closed fist", "Open hand", "Peace and love"];
        for (int index = 1; index <= labels.Length; index++)
        {
            float[] values = [.15f, .15f, .15f, .15f, .15f, .15f];
            values[index] = .25f;
            Require(HandFrame.SequenceSign(values, out score) == labels[index - 1] && score == .25f,
                "The classifier winner changed its sign label or confidence.");
        }

        List<float[]?> invalid =
        [
            null, [], new float[HandGraphs.ReadyCount - 1], new float[HandGraphs.ReadyCount + 1],
            new float[HandGraphs.ReadyCount],
            [.10f, .30f, .30f, .10f, .10f, .10f], // Tied named signs.
            [0f, .60f, .60f, 0f, 0f, 0f],
            [.30f, .10f, .30f, .10f, .10f, .10f], // None tied with a named sign.
            [.40f, .10f, .20f, .10f, .10f, .10f]  // None is the unique winner.
        ];
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, -.01f, 1.01f })
        {
            foreach (int index in new[] { 2, 5 })
            {
                float[] values = [.01f, .01f, .95f, .01f, .01f, .01f];
                values[index] = bad;
                invalid.Add(values); // Validate nonwinning scores as well as the apparent winner.
            }
        }
        foreach (float[]? values in invalid)
        {
            Require(HandFrame.SequenceSign(values, out score) is null && score == 0,
                "Malformed, tied or None classifier output became a sequence sign.");
            Require(HandFrame.RecognizedSign(values, out score) is null && score == 0,
                "Malformed, tied or None classifier output entered the confidence-filtered classifier view.");
            if (values?.Length == HandGraphs.ReadyCount)
                Require(!Completes(values, .25f), "Invalid classifier output completed a low-confidence gesture.");
        }

        Require(HandFrame.RecognizedSign(quarter, out score) is null && score == 0,
            "The lower sequence threshold changed the separate confidence-filtered classifier view.");
        Require(HandFrame.RecognizedSign([.20f, .10f, .54f, .06f, .05f, .05f], out score) is null && score == 0,
            "The confidence-filtered classifier view no longer requires 55% confidence.");
        Require(HandFrame.RecognizedSign([.20f, .10f, .55f, .05f, .05f, .05f], out score) == "Thumb up" && score == .55f,
            "The confidence-filtered classifier view rejected its existing 55% boundary.");
        Require(HandFrame.RecognizedSign([.10f, .55f, .60f, .05f, .05f, .05f], out score) is null && score == 0,
            "The confidence-filtered classifier view lost its existing 10-point margin.");
        Console.WriteLine("PASS Classifier → HandFrame.Set → gesture runtime honors 25% through 99% configuration, keeps the 55% sequence default, and rejects invalid, tied and None scores (camera OFF).");

        static bool Completes(float[] values, float? minimumConfidence = null)
        {
            var sequence = new GestureStateMachine();
            sequence.AddState("Thumb up", GestureHandCondition.Indifferent, 0, 0);
            var definition = new GestureDefinition
            {
                Name = "Classifier confidence check", Enabled = true,
                Action = GestureDesktopAction.CloseWindow, Sequence = sequence
            };
            if (minimumConfidence.HasValue) definition.MinimumConfidence = minimumConfidence.Value;
            var runtime = new GestureRuntime(); runtime.Configure([definition]);
            var observation = new HandObservation { HasHand = true, TrackId = 7, Presence = .95f, Handedness = .95f };
            var hand = new HandFrame();
            observation.Ready[2] = .95f;
            hand.Set(observation, 640, 480);
            Require(hand.SignName == "Thumb up", "A valid initial classifier frame was not identified.");
            values.CopyTo(observation.Ready, 0);
            hand.Set(observation, 640, 480); // Reuse a frame to detect stale valid signs after invalid inference.
            Require(hand.SignName == HandFrame.SequenceSign(values, out float expectedScore) && hand.Confidence == expectedScore,
                "HandFrame.Set retained a previous sign or applied an extra confidence cutoff.");
            var sample = new GestureHandSample(hand.HasHand, hand.TrackId, hand.SignName, hand.Confidence, hand.CenterX, hand.CenterY);
            var absent = new GestureHandSample(false, 0, null, 0, 0, 0);
            Require(runtime.Process(new GestureFrame(1, 1000, sample, absent)).Completion is null,
                "A classifier frame bypassed the gesture hold.");
            // A stage needs at least the lock time plus its hold.
            return runtime.Process(new GestureFrame(2, 1000 + sequence.LockMilliseconds + GestureRuntime.DwellMilliseconds,
                sample, absent)).Completion is not null;
        }
    }

    private static async Task CheckSequenceSignReservations()
    {
        await using var engine = Engine();
        engine.Armed = true;
        var left = (HandObservation)Field(engine, "_leftHand")!;
        var right = (HandObservation)Field(engine, "_rightHand")!;
        bool Armed() => (bool)typeof(GestureEngine).GetMethod("ActionsArmed", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(engine, null)!;
        void Sign(HandObservation hand, int classifierIndex)
        { hand.Clear(); hand.HasHand = true; hand.Ready[classifierIndex] = .95f; }
        string[] reservedLeft = ["Thumb up"];
        engine.ReserveSequenceSigns(reservedLeft, ["Thumb down"]);
        reservedLeft[0] = "Thumb down";
        Sign(left, 2);
        Require(!Armed(), "A reserved left thumb also permitted volume control, or its snapshot followed a caller mutation.");
        Sign(left, 1);
        Require(Armed(), "An unreserved left thumb was suppressed by a right-hand reservation.");
        left.Clear(); Sign(right, 1);
        Require(!Armed(), "A reserved right thumb also permitted volume control.");
        Sign(right, 2);
        Require(Armed(), "An unreserved right thumb was suppressed by a left-hand reservation.");
        left.Clear(); right.Clear();
        var unassigned = (HandObservation)Field(engine, "_obs")!;
        Sign(unassigned, 2);
        Require(!Armed(), "An anatomically unassigned thumb bypassed the left-hand sequence reservation.");
        Sign(unassigned, 1);
        Require(!Armed(), "An anatomically unassigned thumb bypassed the right-hand sequence reservation.");
        engine.ReserveSequenceSigns([], []);
        Require(Armed(), "Clearing reservations retained the unassigned-hand static-action block.");
        unassigned.Clear();
        Sign(right, 1);
        Require(Armed(), "Removing sequence reservations did not restore static volume eligibility.");
        Require(!engine.IsRunning, "Reservation checks started a camera worker.");
        using var failedFrame = new FrameBuffer(FrameLayout.Packed(PixelLayoutKind.Gray8, 2, 2))
        { Sequence = 1, ArrivedTime100ns = 10_000 };
        Invoke(engine, "HandleError", new InvalidDataException("Synthetic inference failure"), failedFrame);
        var errorReport = new FrameReport(); long lastSequence = 0;
        Require(engine.TryGetReport(errorReport, ref lastSequence) && errorReport.HandPresenceUncertain &&
            !errorReport.LeftHand.HasHand && !errorReport.RightHand.HasHand,
            "An inference-error report could be mistaken for confirmed hand absence.");
        Console.WriteLine("PASS one-hand sequence reservations suppress only their assigned anatomical thumb signs; clearing reservations restores static eligibility (no camera/audio endpoint).");
        Console.WriteLine("PASS unassigned hand crops honor either lane's reservation and inference-error reports cannot certify absence.");
    }

    private static async Task CheckLowConfidenceSequenceReservations()
    {
        await using var engine = Engine();
        engine.Armed = true;
        var left = (HandObservation)Field(engine, "_leftHand")!;
        var right = (HandObservation)Field(engine, "_rightHand")!;
        var unassigned = (HandObservation)Field(engine, "_obs")!;
        bool Reserved() => (bool)typeof(GestureEngine).GetMethod("SequenceOwnsStaticSign", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(engine, null)!;
        bool Armed() => (bool)typeof(GestureEngine).GetMethod("ActionsArmed", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(engine, null)!;
        void Scores(HandObservation hand, float[] values)
        { hand.Clear(); hand.HasHand = true; values.CopyTo(hand.Ready, 0); }

        // Both are legitimate sequence winners. Neither satisfies the former .55/
        // .10 reservation gate; the first also lies above the static exit threshold.
        float[][] lowWinners = [[.47f, 0, .53f, 0, 0, 0], [.20f, .19f, .25f, .14f, .12f, .10f]];
        foreach (float[] scores in lowWinners)
        {
            engine.ReserveSequenceSigns([], ["Thumb up"]);
            Scores(right, scores);
            Require(Reserved() && !Armed(), "A reserved right thumb below 55% also permitted sound actions.");
            right.Clear(); Scores(left, scores);
            Require(!Reserved() && Armed(), "A right-hand reservation blocked the unreserved left thumb.");
            left.Clear(); Scores(unassigned, scores);
            Require(Reserved() && !Armed(), "An unassigned low-confidence thumb bypassed its sequence reservation.");
            engine.ReserveSequenceSigns([], []);
            Require(!Reserved() && Armed(), "Removing a low-confidence reservation did not restore static control.");
            unassigned.Clear();
        }

        engine.ReserveSequenceSigns([], ["Thumb up"]);
        Scores(right, lowWinners[0]);
        var profile = GestureProfile.CreateDefault();
        profile.Decision.Smoothing = 1;
        profile.Decision.EnterThreshold = .45f;
        profile.Decision.ExitThreshold = .20f;
        profile.Decision.EnterFrames = 1;
        var volume = new CountingVolume();
        var decider = new GestureDecider(profile, volume, Armed);
        var probabilities = new float[HandGraphs.MaxGestures];
        int thumb = profile.Classes.FindIndex(item => item.Ready?.Label == 2);
        Require(thumb >= 0, "The static thumb-up class is missing.");
        probabilities[thumb] = .53f;
        var events = new List<GestureEvent>();
        // Use the production staticHand reservation condition and action callback.
        decider.Update(!Reserved(), probabilities, .5f, 1000, 0, events);
        Require(volume.Changes == 0 && !events.Any(item => item.Kind == GestureEventKind.Action),
            "A reserved thumb changed sound through the configurable static decider.");
        engine.ReserveSequenceSigns([], []);
        decider.Update(!Reserved(), probabilities, .5f, 1200, 0, events);
        Require(volume.Changes == 1 && events.Any(item => item.Kind == GestureEventKind.Action && !item.DryRun),
            "Disabling the sequence reservation did not restore the same static thumb's sound action.");
        Scores(left, lowWinners[0]);
        Require(!Armed(), "Two tracked hands no longer suppress static sound actions.");

        // Measured side and horizontal hands supersede even a reserved classifier winner.
        left.Clear();
        engine.ReserveSequenceSigns([], ["Thumb up"]);
        Require(Reserved() && !Armed(), "The Thumb up reservation fixture is invalid.");
        foreach (var (hand, signs) in new[]
        {
            (right, new[] { HandFrame.RightSideHand, HandFrame.RightPalmUp, HandFrame.RightPalmDown }),
            (left, new[] { HandFrame.LeftSideHand, HandFrame.LeftPalmUp, HandFrame.LeftPalmDown })
        })
        foreach (string sign in signs)
        {
            left.Clear();
            right.Clear();
            SetField(engine, "_staticExclusiveSign", sign);
            engine.ReserveSequenceSigns(["Thumb up"], ["Thumb up"]);
            Require(Reserved() && !Armed(), $"{sign} was eligible without a matching hand.");
            Scores(hand, lowWinners[0]);
            Require(!Reserved() && Armed(), $"Thumb up incorrectly reserved a measured {sign}.");
            if (hand == left) engine.ReserveSequenceSigns([sign], []);
            else engine.ReserveSequenceSigns([], [sign]);
            Require(Reserved() && !Armed(), $"A reserved {sign} bypassed its lock via the Thumb up classifier.");
        }
        Require(!engine.IsRunning, "Low-confidence reservation checks started a camera worker.");
        Console.WriteLine("PASS side hands and palm directions take precedence over the raw Thumb up row for static reservations.");
        Console.WriteLine("PASS 25% and 53% sequence thumbs reserve only their assigned hand, uncertain crops cannot bypass them, and disabling the reservation restores real decider output (fake audio; camera OFF).");
    }

    private sealed class CountingVolume : IVolumeSink
    {
        public float Level { get; private set; } = .5f;
        public bool Muted => false;
        internal int Changes { get; private set; }
        public void SetLevel(float value) { Level = value; Changes++; }
        public void ToggleMute() => throw new Exception("This thumb test must not mute.");
        public event Action<float, bool>? Changed { add { } remove { } }
    }

    private static void CheckAudioShutdown()
    {
        using var audio = new VolumeController(Log, startWorker: false);
        Throws<ArgumentOutOfRangeException>(() => audio.SetLevel(float.NaN));
        Throws<ArgumentOutOfRangeException>(() => audio.SetLevel(float.PositiveInfinity));
        Parallel.Invoke(() => { for (int i = 0; i < 2000; i++) audio.SetLevel(.4f); },
            () => { for (int i = 0; i < 2000; i++) audio.ToggleMute(); }, audio.Dispose);
        audio.Dispose();
        audio.SetLevel(.5f);
        audio.ToggleMute();
        Console.WriteLine("PASS Audio enqueue/close races and repeated disposal do not escape into gesture processing (no endpoint opened).");
    }

    private static GestureEngine Engine() => new([], [], null!, new FakeVolume(), Log);

    private static async Task CheckCanceledStartup()
    {
        await using var engine = Engine();
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        var camera = new CameraInfo("synthetic-never-open", "Synthetic", "none", CameraKind.Color);
        await ThrowsAsync<OperationCanceledException>(() => engine.StartAsync(camera, null, false, new EngineOptions(), canceled.Token));
        await ThrowsAsync<OperationCanceledException>(() => CameraCapture.OpenAsync(camera, null, false, Log, canceled.Token));

        // Hold the lifecycle gate to model an in-flight native close. Stop arrives after Start is
        // queued; startup must cancel before model allocation or any WinRT camera API is reached.
        var gate = (SemaphoreSlim)Field(engine, "_lifecycle")!;
        await gate.WaitAsync();
        engine.Armed = true;
        var start = engine.StartAsync(camera, null, false, new EngineOptions());
        var stop = engine.StopAsync();
        Require(!engine.Armed, "Stop must disarm synchronously before waiting for native work.");
        gate.Release();
        await ThrowsAsync<OperationCanceledException>(() => start);
        await stop;
        Require(!engine.IsRunning && !engine.Armed, "A canceled start must not launch or re-arm a camera afterward.");

        engine.Armed = true;
        Invoke(engine, "OnCameraFailed", "synthetic camera disconnection");
        Require(engine.State == EngineState.Faulted && !engine.Armed, "A camera failure must disarm and fault the pipeline.");
        Invoke(engine, "SetState", EngineState.Running, "late GPU preparation");
        Require(engine.State == EngineState.Faulted, "Late GPU preparation must not hide a camera failure.");
        Console.WriteLine("PASS Canceled and stop-superseded startup never reaches camera access; camera faults cannot re-arm or become Running.");
    }

    private static async Task CheckArmingDuringCaptureChanges()
    {
        // A real lifecycle call waits for a synthetic previous worker. Cancellation
        // is issued before releasing it, so startup never reaches model/camera code.
        foreach (bool finalIntent in new[] { false, true })
        await using (var engine = Engine())
        using (var release = new ManualResetEventSlim())
        using (var cancel = new CancellationTokenSource())
        {
            var worker = new Thread(() => release.Wait()) { IsBackground = true };
            worker.Start(); SetField(engine, "_thread", worker);
            engine.Armed = true;
            var camera = new CameraInfo("synthetic-never-open", "Synthetic", "none", CameraKind.Color);
            var gate = new CameraStartGate();
            Task start = gate.StartAsync(async token =>
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, cancel.Token);
                await engine.StartAsync(camera, null, false, new EngineOptions(), linked.Token);
            });
            Task replacement = Task.CompletedTask;
            bool? replacementIntent = null;
            try
            {
                Require(engine.Armed, "Internal startup teardown erased the initial hand-control intent.");
                engine.Armed = false;
                Require(!engine.Armed, "Pause during blocked startup was ignored.");
                engine.Armed = finalIntent;
                Require(engine.Armed == finalIntent, "The latest Pause/Arm during blocked startup was ignored.");
                Require(!engine.ActionsEnabled, "Desktop action permission stayed on during blocked startup teardown.");
                Require(!(bool)typeof(GestureEngine).GetMethod("ActionsArmed", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(engine, null)!,
                    "A control intent enabled actions while capture teardown was blocked.");
                replacement = gate.RestartAsync(_ =>
                {
                    replacementIntent = engine.Armed;
                    return Task.CompletedTask; // Observe replacement intent; never initialize a camera/model.
                }, () => engine.StopAsync(preserveHandControl: true));
            }
            finally { cancel.Cancel(); release.Set(); }
            await Task.WhenAll(start, replacement);
            Require(replacementIntent == finalIntent && engine.Armed == finalIntent && !engine.ActionsEnabled &&
                Field(engine, "_camera") is null && Field(engine, "_tracker") is null,
                "Superseding a startup lost the newest Arm intent, enabled actions, or reached camera/model initialization.");
            await engine.StopAsync();
            Require(!engine.Armed, "Explicit Stop did not disarm after a superseded startup.");
        }

        foreach (bool latest in new[] { false, true })
        {
            await using var engine = Engine();
            using var release = new ManualResetEventSlim();
            var worker = new Thread(() => release.Wait()) { IsBackground = true };
            worker.Start(); SetField(engine, "_thread", worker);
            engine.Armed = !latest;
            Task change = engine.StopAsync(preserveHandControl: true);
            try
            {
                Require(engine.Armed == !latest, "A camera change replaced the existing control intent.");
                engine.Armed = latest;
                Require(!engine.ActionsEnabled, "Camera-change teardown permitted desktop actions.");
            }
            finally { release.Set(); }
            await change;
            Require(engine.Armed == latest && !engine.IsRunning, "Camera teardown overwrote the latest Pause/Arm.");
            await engine.StopAsync();
            Require(!engine.Armed, "The ordinary Stop overload stopped disarming control.");
        }
        Console.WriteLine("PASS blocked/superseded startup and camera changes retain the newest Pause/Arm; teardown/cancellation suppress action delivery, explicit Stop disarms, and no camera/model is opened.");
    }

    private static async Task CheckHungWorkerOwnership()
    {
        await using var engine = Engine();
        using var release = new ManualResetEventSlim();
        var worker = new Thread(() => release.Wait()) { IsBackground = true, Name = "HandGI synthetic blocked worker" };
        worker.Start();
        SetField(engine, "_thread", worker);
        engine.Armed = true;
        try
        {
            await ThrowsAsync<TimeoutException>(() => engine.StopAsync());
            Require(!engine.Armed && engine.IsRunning && ReferenceEquals(Field(engine, "_thread"), worker),
                "Timed-out shutdown must retain the live worker instead of replacing its resources on restart.");
            Require(engine.State == EngineState.Faulted, "A blocked worker must be reported as a fault.");
        }
        finally
        {
            release.Set();
            await engine.StopAsync();
        }
        Require(!engine.IsRunning, "An exited retained worker must remain recoverable by a subsequent stop.");
        Console.WriteLine("PASS Five-second blocked-worker shutdown preserves ownership and later cleanup succeeds.");
    }

    /// <summary>
    /// Every chip of this computer reads the test picture as the processor does; one that reads it differently, here
    /// with the colours of another camera range, stays out.
    /// </summary>
    private static async Task CheckChipProvesItself()
    {
        byte[] palm = ModelCatalog.LoadVerified(ModelCatalog.Palm), hand = ModelCatalog.LoadVerified(ModelCatalog.Hand);
        var gestures = ModelCatalog.LoadGestures();
        var chips = GpuCatalog.Enumerate().Where(g => g.CheckSupport().Supported).ToList();
        foreach (var layout in new[] { FrameLayout.Packed(PixelLayoutKind.Nv12, 1280, 720), FrameLayout.Packed(PixelLayoutKind.Yuy2, 640, 480) })
        {
            using var processor = Tracker(OrtFactory.CpuAdapter, YuvRange.Limited);
            processor.Prepare(layout);
            var (bytes, picture) = OrtFactory.PinnedBytes(layout.ByteLength);
            using var owned = picture;
            ChipTrial.DrawTest(bytes);
            float[] expected = processor.Answers(picture);
            Require(ChipTrial.Difference(expected, processor.Answers(picture)) == 0 && expected.All(float.IsFinite), "The processor must repeat its own answers.");
            foreach (var chip in chips)
            {
                using var tracker = Tracker(chip.DxgiIndex, YuvRange.Limited);
                tracker.Prepare(layout);
                float apart = ChipTrial.Difference(tracker.Answers(picture), expected);
                Require(apart <= ChipTrial.LargestDifference, $"{chip.Name} reads the {layout} test picture differently from the processor: {apart:0.0000}.");
                Console.WriteLine($"PASS {chip.Name} reads the {layout} test picture as the processor does (largest difference {apart:0.0e0}, allowed {ChipTrial.LargestDifference:0.0e0}).");
            }

            int device = chips.FirstOrDefault()?.DxgiIndex ?? OrtFactory.CpuAdapter;
            using var wrong = Tracker(device, YuvRange.Full);
            wrong.Prepare(layout);
            float different = ChipTrial.Difference(wrong.Answers(picture), expected);
            var trial = new ChipTrial(Tracker(device, YuvRange.Full), Tracker(OrtFactory.CpuAdapter, YuvRange.Limited), new HandTrackerOptions(),
                "A chip that reads colours wrongly", layout, Log);
            for (int i = 0; i < 600 && !trial.Ready; i++) await Task.Delay(100);
            Require(trial.Ready && double.IsNaN(trial.PictureMs), $"A chip whose answers are {different:0.000} away from the processor's was accepted.");
            trial.Abandon();
            Console.WriteLine($"PASS A chip that reads the {layout} test picture with the wrong colours ({different:0.000} away) stays out.");
        }
        Require(!(ChipTrial.Difference([.5f, float.NaN], [.5f, .5f]) <= ChipTrial.LargestDifference) &&
            !(ChipTrial.Difference([float.PositiveInfinity], [.5f]) <= ChipTrial.LargestDifference) &&
            !(ChipTrial.Difference([.5f], [.5f, .5f]) <= ChipTrial.LargestDifference), "Answers that are not numbers must never pass.");

        HandTracker Tracker(int adapter, YuvRange range) => new(palm, hand, gestures,
            new HandTrackerOptions { DxgiIndex = adapter, AllowCpuFallback = adapter < 0, Sampling = PictureSampling.Light, Range = range }, Log);
    }

    /// <summary>
    /// A graphics chip that HandGI chose by itself: the processor works from the first picture, the chip takes over
    /// when it is ready or stays out, pictures keep coming, and a stop never waits for it.
    /// </summary>
    private static async Task CheckChipJoinsLater()
    {
        byte[] palm = ModelCatalog.LoadVerified(ModelCatalog.Palm), hand = ModelCatalog.LoadVerified(ModelCatalog.Hand);
        var gestures = ModelCatalog.LoadGestures();
        var layout = FrameLayout.Packed(PixelLayoutKind.Yuy2, 640, 480);
        var picture = new byte[layout.ByteLength];
        var supported = GpuCatalog.Enumerate().Where(g => g.CheckSupport().Supported).ToList();
        var chip = supported.FirstOrDefault(g => !g.IsNvidia) ?? supported.FirstOrDefault();

        if (chip is null) Console.WriteLine("SKIP A chip takes over from the processor: this computer has no graphics chip for HandGI.");
        else await Joins(chip.DxgiIndex, chip.Name, takesOver: true);
        await Joins(99, "a chip that cannot run the models", takesOver: false);

        await using var stopping = new GestureEngine(palm, hand, gestures, new FakeVolume(), Log);
        long reports = 0;
        stopping.ReportPublished += () => Interlocked.Increment(ref reports);
        stopping.StartProcessing(Options(chip?.DxgiIndex ?? 99, "chip"), "Checks");
        await Feed(stopping, () => Interlocked.Read(ref reports) > 0, 10, "The first picture was not processed.");
        var clock = Stopwatch.StartNew();
        await stopping.StopAsync();
        Require(clock.Elapsed < TimeSpan.FromSeconds(3) && stopping.State == EngineState.Stopped, $"A stop waited {clock.Elapsed.TotalSeconds:0.0} s for a chip that was still getting ready.");
        long before = Interlocked.Read(ref reports);
        // A camera restart can overlap an edit. Only the published sign may reach the worker.
        var edited = stopping.Profile;
        var thumb = edited.Classes.First(c => c.Action == GestureAction.VolumeUp);
        thumb.Decision = new DecisionSettings { EnterFrames = 4 };
        stopping.SetProfile(edited);
        thumb.Decision.EnterFrames = 7;
        stopping.StartProcessing(Options(OrtFactory.CpuAdapter, "processor"), "Checks");
        GestureClass ActiveThumb() => ((GestureProfile)Field(stopping, "_active")!).Classes.First(c => c.Action == GestureAction.VolumeUp);
        Require(ActiveThumb().Decision?.EnterFrames == 4, "Restart copied an unpublished sign edit from the UI.");
        stopping.SetProfile(edited);
        thumb.Decision.EnterFrames = 9;
        await Feed(stopping, () => Interlocked.Read(ref reports) > before, 10, "HandGI did not start again after the stop.");
        Require(ActiveThumb().Decision?.EnterFrames == 7, "Restart lost a published sign or used a subsequent unfinished edit.");
        Console.WriteLine($"PASS A stop while a chip gets ready takes {clock.ElapsedMilliseconds} ms, and HandGI starts again.");

        EngineOptions Options(int adapter, string name) => new()
        {
            DxgiIndex = adapter, DeviceName = name, CompareWithProcessor = true, LightSampling = true, Preview = false,
        };

        async Task Joins(int adapter, string name, bool takesOver)
        {
            await using var engine = new GestureEngine(palm, hand, gestures, new FakeVolume(), Log);
            long seen = 0, last = 0;
            double longest = 0;
            engine.ReportPublished += () =>
            {
                long now = QpcClock.Now100ns();
                if (last != 0) longest = Math.Max(longest, QpcClock.ToMs(now - last));
                last = now;
                Interlocked.Increment(ref seen);
            };
            var start = Stopwatch.StartNew();
            engine.StartProcessing(Options(adapter, name), "Checks");
            await Feed(engine, () => Interlocked.Read(ref seen) > 0, 10, "The processor did not process the first picture.");
            long first = start.ElapsedMilliseconds;
            Require(engine.Device is { Adapter: OrtFactory.CpuAdapter } && Field(engine, "_trial") is not null,
                "The processor must do the work while the chip gets ready.");
            // An endless time for the processor decides for the chip; a chip that cannot run the models always loses.
            await Feed(engine, () => Field(engine, "_trial") is null, 90, "The chip was never decided.",
                () => { if (takesOver) SetField(engine, "_searchMs", double.PositiveInfinity); });
            long settled = Interlocked.Read(ref seen);
            await Feed(engine, () => Interlocked.Read(ref seen) > settled + 5, 10, "Pictures stopped after the decision.");
            Require(engine.State == EngineState.Running && engine.Device!.Adapter == (takesOver ? adapter : OrtFactory.CpuAdapter),
                $"{name}: the work is done by {engine.Device?.Name} in state {engine.State}.");
            Require(settled > 5 && longest < 1000, $"{name}: {settled} pictures while it got ready, with a gap of {longest:0} ms.");
            Console.WriteLine($"PASS {name}: the first picture after {first} ms on the processor, {settled} pictures while the chip got ready " +
                              $"(longest gap {longest:0} ms), then {engine.Device?.Name} works.");
        }

        async Task Feed(GestureEngine engine, Func<bool> until, int seconds, string failure, Action? each = null)
        {
            var slot = (LatestFrameSlot)Field(engine, "_slot")!;
            var limit = Stopwatch.StartNew();
            while (!until())
            {
                Require(limit.Elapsed < TimeSpan.FromSeconds(seconds) && engine.State != EngineState.Faulted, $"{failure} {engine.StateMessage}");
                each?.Invoke();
                slot.Publish(picture, layout, QpcClock.Now100ns());
                await Task.Delay(33);
            }
        }
    }

    private static async Task CheckModelDownloads()
    {
        string root = Path.Combine(AppContext.BaseDirectory, "gesture-engine-checks", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            byte[] data = [10, 20, 30, 40];
            var model = new ModelFile("Synthetic", "model.onnx", data.Length, Convert.ToHexString(SHA256.HashData(data)), "https://unit.invalid/model", "test");
            string target = Path.Combine(root, model.FileName);
            using var valid = Client(data);
            await Task.WhenAll(ModelCatalog.DownloadAsync(model, target, valid, null, default), ModelCatalog.DownloadAsync(model, target, valid, null, default));
            Require(File.ReadAllBytes(target).SequenceEqual(data), "Concurrent downloads must publish the exact verified model.");
            foreach (var malformed in new[] { new byte[] { 10, 20 }, new byte[] { 10, 20, 30, 40, 50 }, new byte[] { 99, 99, 99, 99 } })
            {
                using var http = Client(malformed);
                await ThrowsAsync<InvalidDataException>(() => ModelCatalog.DownloadAsync(model, target, http, null, default));
                Require(File.ReadAllBytes(target).SequenceEqual(data), "A rejected download must preserve a previously verified model.");
            }
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();
            await ThrowsAsync<OperationCanceledException>(() => ModelCatalog.DownloadAsync(model, target, valid, null, canceled.Token));
            using var duringTransfer = new CancellationTokenSource();
            await ThrowsAsync<OperationCanceledException>(() => ModelCatalog.DownloadAsync(model, target, valid,
                new InlineProgress(() => duringTransfer.Cancel()), duringTransfer.Token));
            Require(File.ReadAllBytes(target).SequenceEqual(data), "Cancellation during transfer must preserve the existing model.");
            using var excessive = Client(new byte[512]);
            await ThrowsAsync<InvalidDataException>(() => ModelCatalog.DownloadAsync(model, Path.Combine(root, "rejected.onnx"), excessive, null, default));
            Require(Directory.GetFiles(root).Length == 1 && !Directory.EnumerateFiles(root, "*.partial").Any(),
                "Canceled, oversized and rejected downloads must not leave scratch files or partial models.");
            Console.WriteLine("PASS Bounded model transport: complete, concurrent, truncated, oversized, wrong hash and canceled downloads; no profile scratch files.");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static HttpClient Client(byte[] data) => new(new MemoryHandler(data));
    private sealed class InlineProgress(Action report) : IProgress<(long Done, long Total)>
    {
        public void Report((long Done, long Total) value) => report();
    }
    private sealed class MemoryHandler(byte[] data) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new UnknownLengthContent(data) });
        }
    }
    private sealed class UnknownLengthContent(byte[] data) : HttpContent
    {
        protected override bool TryComputeLength(out long length) { length = 0; return false; }
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(data).AsTask();
        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult<Stream>(new MemoryStream(data, writable: false));
    }
    private sealed class FakeVolume : IVolumeSink
    {
        public float Level => .5f;
        public bool Muted => false;
        public void SetLevel(float value) => throw new Exception("Synthetic lifecycle checks must never change audio.");
        public void ToggleMute() => throw new Exception("Synthetic lifecycle checks must never change audio.");
        public event Action<float, bool>? Changed { add { } remove { } }
    }
    private sealed class QuietLog : ILog { public void Write(LogLevel level, string message) { } }
    private static object? Field(object instance, string name) => instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(instance);
    private static void SetField(object instance, string name, object value) => instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(instance, value);
    private static void Invoke(object instance, string name, params object[] args) => instance.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(instance, args);
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
    private static async Task ThrowsAsync<T>(Func<Task> action) where T : Exception
    {
        try { await action(); } catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }
}
