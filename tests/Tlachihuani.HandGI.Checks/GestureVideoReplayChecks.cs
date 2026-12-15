// Tlachihuani — Angela López Mendoza · XAIHT
// Offline replay uses only the supplied pixels and presentation timestamps.
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Gpu;
using HandGI.Core.Util;
using HandGI.Core.Vision;

internal static class GestureVideoReplayChecks
{
    private sealed record ExpectedClose(decimal Start, decimal End, string Label);
    private sealed record ObservedAction(long Frame, decimal SourceSeconds, string Action, bool Eligible);

    internal static int Run(string[] args)
    {
        bool repeat = args[0] == "--gesture-video-repeat";
        if (repeat ? args.Length < 8 : args.Length < 6 || args.Skip(6).Any(option =>
            option is not ("mirror-input" or "crop-probe" or "slow-device") && !option.StartsWith("gesture-file=", StringComparison.Ordinal) && !IsPictureOption(option)))
        {
            Console.Error.WriteLine("--gesture-video-replay <packed BGRA file> <one PTS in seconds per line> <width> <height> <output folder> [mirror-input] [crop-probe] [gesture-file=<absolute export path> ...] [light=0.4] [grain=12] [blotch=8] [seed=1] [sampling=fine|light|single] [adapter=N, -1 for the processor] [second-hand=N] [every=N pictures, as on a slow computer] [slow-device]");
            Console.Error.WriteLine("--gesture-video-repeat <same five arguments> <positive run count> <start/end seconds TSV> [mirror-input] [fail-fast] [gesture-file=<absolute export path> OR left-hand/hold-ms=N/palm-ms=N/fist-ms=N/confidence=0.51/window-seconds=1]");
            return 2;
        }
        try
        {
            int repeats = repeat ? int.Parse(args[6], CultureInfo.InvariantCulture) : 1;
            if (repeats < 1) throw new ArgumentOutOfRangeException(nameof(repeats));
            var expected = repeat ? ReadExpected(args[7]) : Array.Empty<ExpectedClose>();
            bool flipPixels = false, leftHand = false, failFast = false, probeCrops = false, slowDevice = false;
            int palmHold = 200, fistHold = 200;
            float minimum = .51f;
            double window = 1;
            // Added noise and the averaging against it: how the recognizer copes with a dim room or a noisy camera.
            float light = 1, grain = 0, blotch = 0;
            int? chosenAdapter = null;
            int seed = 1, every = 1, secondHandEvery = 1;
            PictureSampling? sampling = null;
            // Several exported gestures replay together, exactly as one installed library runs them.
            var exportedFiles = new List<string>();
            var options = args.Skip(repeat ? 8 : 6).ToArray();
            foreach (string option in options)
            {
                var pair = option.Split('=', 2);
                switch (pair[0])
                {
                    case "mirror-input" when pair.Length == 1: flipPixels = true; break;
                    case "crop-probe" when !repeat && pair.Length == 1: probeCrops = true; break;
                    case "gesture-file" when pair.Length == 2 && Path.IsPathFullyQualified(pair[1]):
                        exportedFiles.Add(Path.GetFullPath(pair[1])); break;
                    case "left-hand" when pair.Length == 1: leftHand = true; break;
                    case "fail-fast" when pair.Length == 1: failFast = true; break;
                    case "hold-ms" when pair.Length == 2: palmHold = fistHold = int.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "palm-ms" when pair.Length == 2: palmHold = int.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "fist-ms" when pair.Length == 2: fistHold = int.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "confidence" when pair.Length == 2: minimum = float.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "window-seconds" when pair.Length == 2: window = double.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "light" when pair.Length == 2: light = float.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "grain" when pair.Length == 2: grain = float.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "blotch" when pair.Length == 2: blotch = float.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "seed" when pair.Length == 2: seed = int.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "sampling" when pair.Length == 2:
                        sampling = pair[1] switch
                        {
                            "fine" => PictureSampling.Fine, "light" => PictureSampling.Light, "single" => PictureSampling.SinglePoint,
                            _ => throw new ArgumentException("Choose sampling=fine, light or single."),
                        };
                        break;
                    case "slow-device" when pair.Length == 1: slowDevice = true; break;
                    case "every" when pair.Length == 2: every = Math.Max(1, int.Parse(pair[1], CultureInfo.InvariantCulture)); break;
                    case "second-hand" when pair.Length == 2: secondHandEvery = int.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    case "adapter" when pair.Length == 2: chosenAdapter = int.Parse(pair[1], CultureInfo.InvariantCulture); break;
                    default: throw new ArgumentException("Unknown video replay option: " + option);
                }
            }
            string? exported = exportedFiles.FirstOrDefault();
            if (exported is not null && options.Any(option => option is not ("mirror-input" or "crop-probe" or "fail-fast" or "slow-device") &&
                !option.StartsWith("gesture-file=", StringComparison.Ordinal) && !IsPictureOption(option)))
                throw new ArgumentException("An exported gesture defines its own hands, confidence and timing. Remove the preset overrides.");
            int width = int.Parse(args[3], CultureInfo.InvariantCulture);
            int height = int.Parse(args[4], CultureInfo.InvariantCulture);
            var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, width, height);
            string output = Path.GetFullPath(args[5]);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string profiles = Path.GetDirectoryName(profile) ?? profile;
            if (output.Equals(profiles, StringComparison.OrdinalIgnoreCase) ||
                output.StartsWith(profiles + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose a test output folder outside Windows user profiles.");
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new IOException("Choose a fresh output folder for this replay.");
            Directory.CreateDirectory(output);
            var definitions = new List<GestureDefinition>();
            if (exportedFiles.Count != 0)
            {
                // Use the production importer's format and size checks. It persists disabled
                // records only in this evidence folder. Get returns clones, enabled only in RAM.
                var isolated = new GestureLibrary(Path.Combine(output, "imported-gesture.library.json"));
                foreach (string file in exportedFiles)
                {
                    var imported = isolated.Get(isolated.Import(file)) ?? throw new InvalidDataException("The imported gesture could not be read.");
                    imported.Enabled = true;
                    definitions.Add(imported);
                }
            }
            else definitions.Add(DefaultClose(leftHand, palmHold, fistHold, minimum, window));
            foreach (var item in definitions)
                if (GestureLibrary.ValidateDefinition(item) is string problem) throw new InvalidDataException(problem);
            var definition = definitions[0];
            using var pixels = File.OpenRead(args[1]);
            if (pixels.Length == 0 || pixels.Length % layout.ByteLength != 0)
                throw new InvalidDataException("The BGRA file does not contain complete frames at the supplied dimensions.");
            using var log = new HandGiLog(output, echoConsole: true);
            byte[] palmModel = ModelCatalog.LoadVerified(ModelCatalog.Palm);
            byte[] handModel = ModelCatalog.LoadVerified(ModelCatalog.Hand);
            var gestures = ModelCatalog.LoadGestures();
            var gpus = GpuCatalog.Enumerate();
            var gpu = chosenAdapter is int wanted ? gpus.FirstOrDefault(item => item.DxgiIndex == wanted) : GpuCatalog.PickBest(gpus);
            if (chosenAdapter is >= 0 && gpu is null)
                throw new ArgumentException("Available graphics adapters: " + string.Join(", ", gpus.Select(item => $"{item.DxgiIndex} = {item.Name}")));
            int adapter = gpu?.DxgiIndex ?? OrtFactory.CpuAdapter;
            string device = gpu?.Name ?? "CPU";
            HandTracker Prepare(int index)
            {
                var tracker = new HandTracker(palmModel, handModel, gestures,
                    new HandTrackerOptions { DxgiIndex = index, AllowCpuFallback = index < 0, Sampling = sampling }, log);
                try { tracker.Prepare(layout); return tracker; }
                catch { tracker.Dispose(); throw; }
            }
            HandTracker prepared;
            try { prepared = Prepare(adapter); }
            catch (InvalidOperationException error) when (adapter >= 0)
            {
                Console.Error.WriteLine($"DirectML initialization on {device} failed. Replaying on CPU: {error.Message}");
                adapter = OrtFactory.CpuAdapter;
                device = "CPU";
                prepared = Prepare(adapter);
            }
            using var tracker = prepared;
            tracker.SecondHandEvery = secondHandEvery;
            using var candidateProbe = !repeat && Environment.GetEnvironmentVariable("HANDGI_TRACE_TRACKER") == "1"
                ? new GestureCandidateProbe(tracker, Prepare(adapter), output) : null;
            using var cropProbe = probeCrops ? new GestureCropProbe(tracker, output) : null;
            using var frames = File.CreateText(Path.Combine(output, "frames.jsonl"));
            using var events = File.CreateText(Path.Combine(output, "events.jsonl"));
            var primary = new HandObservation();
            var left = new HandObservation();
            var right = new HandObservation();
            var leftFrame = new HandFrame();
            var rightFrame = new HandFrame();
            var (bytes, pinned) = OrtFactory.PinnedBytes(layout.ByteLength);
            using var frameTensor = pinned;
            long frameCount = pixels.Length / layout.ByteLength, worked = (frameCount + every - 1) / every;
            var noise = light < 1 || grain > 0 || blotch > 0 ? new CameraNoise(light, grain, blotch, seed) : null;
            File.WriteAllText(Path.Combine(output, "expected.json"), JsonSerializer.Serialize(expected));
            using var passes = File.CreateText(Path.Combine(output, "passes.jsonl"));
            int passedRuns = 0, completedRuns = 0;
            var allRuns = Stopwatch.StartNew();
            for (int pass = 1; pass <= repeats; pass++)
            {
                var watch = Stopwatch.StartNew();
                tracker.ResetTracking();
                pixels.Position = 0;
                var actions = new List<ObservedAction>();
                var tokens = new HashSet<Guid>();
                var runtime = new GestureRuntime { CountsSlowPictures = slowDevice };
                runtime.Configure(definitions);
                using var timestamps = File.OpenText(args[2]);
                long? origin = null;
                long lastTime = -1;
                int locks = 0, timeouts = 0;
                double trackerMs = 0, palmMs = 0, handMs = 0;
                long modelRuns = 0;
                for (long i = 0; i < frameCount; i++)
                {
                    string? line = timestamps.ReadLine();
                    if (!decimal.TryParse(line, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal seconds))
                        throw new InvalidDataException($"Frame {i} has a missing or invalid presentation timestamp.");
                    long time = checked((long)decimal.Round(seconds * 10_000_000m, 0, MidpointRounding.AwayFromZero));
                    origin ??= time;
                    long elapsed = checked(time - origin.Value);
                    if (elapsed <= lastTime) throw new InvalidDataException($"Frame {i} has a non-increasing timestamp.");
                    lastTime = elapsed;
                    pixels.ReadExactly(bytes);
                    if (i % every != 0) continue; // a slow computer never sees this picture
                    if (flipPixels)
                        for (int y = 0; y < height; y++)
                            MemoryMarshal.Cast<byte, uint>(bytes.AsSpan(y * layout.Stride0, layout.Stride0)).Reverse();
                    noise?.Apply(bytes, width, height, layout.Stride0, i);
                    candidateProbe?.Before(i, seconds);
                    long started = Stopwatch.GetTimestamp();
                    tracker.Process(frameTensor, primary, left, right);
                    trackerMs += Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                    (palmMs, handMs, modelRuns) = (palmMs + primary.PalmMs, handMs + primary.HandMs, modelRuns + primary.GpuRuns);
                    candidateProbe?.After(frameTensor, left, right);
                    cropProbe?.Write(i, seconds, frameTensor, left, right);
                    leftFrame.Set(left, width, height, side: 0);
                    rightFrame.Set(right, width, height, side: 1);
                    var input = new GestureFrame(i + 1, elapsed / 10_000L, Sample(leftFrame), Sample(rightFrame),
                        Mirror: true, HandPresenceUncertain: tracker.HasUnassignedHand, PreciseTimestamp100ns: elapsed);
                    var previous = runtime.LastResult;
                    var result = runtime.Process(input);
                    bool stageLocked = result.MatchCount == 1 && previous.MatchCount == 0;
                    if (stageLocked) locks++;
                    if (result.Completion is { } completion)
                        actions.Add(new(i, seconds, completion.Action.ToString(), definitions.Any(item => item.Id == completion.GestureId) &&
                            tokens.Add(completion.Token) && GestureMotion.MatchesCompletion(completion, input)));
                    if (result.Status == GestureRuntimeStatus.Cancelled && result.RemainingMilliseconds == 0) timeouts++;
                    // Only tracing is sampled. Every pass performs actual inference, on every frame.
                    if (pass != 1) continue;
                    var recognition = new { Status = result.Status.ToString(), result.MatchCount, result.CurrentStateId, result.ExpectedLeft, result.ExpectedRight,
                        result.RemainingMilliseconds, result.Message, StageLocked = stageLocked, Completed = result.Completion is not null,
                        CompletedAction = result.Completion?.Action.ToString(), CompletedGesture = result.Completion?.Name };
                    frames.WriteLine(JsonSerializer.Serialize(new { Frame = i, SourceSeconds = seconds, Elapsed100ns = elapsed,
                        Left = Hand(left, leftFrame), Right = Hand(right, rightFrame), tracker.HasUnassignedHand,
                        PrimarySeen = primary.HasHand, PrimaryRawHandedness = primary.Handedness, PrimaryScores = primary.Ready,
                        primary.PalmScore, Runtime = recognition }));
                    if (result.MatchCount != previous.MatchCount || result.Completion is not null || result.Status != previous.Status)
                        events.WriteLine(JsonSerializer.Serialize(new { Frame = i, SourceSeconds = seconds, Elapsed100ns = elapsed,
                            LeftSign = leftFrame.SignName, LeftConfidence = leftFrame.Confidence,
                            RightSign = rightFrame.SignName, RightConfidence = rightFrame.Confidence, Runtime = recognition }));
                }
                if (timestamps.ReadLine() is not null)
                    throw new InvalidDataException("There are more timestamps than decoded frames.");
                var matched = expected.Select(label => new { label.Label, label.Start, label.End, Actions =
                    actions.Where(action => action.SourceSeconds >= label.Start && action.SourceSeconds <= label.End).ToArray() }).ToArray();
                bool passOk = !repeat || actions.Count == expected.Length && matched.All(label => label.Actions.Length == 1 &&
                    label.Actions[0].Eligible && label.Actions[0].Action == definition.Action.ToString() &&
                    (!Enum.TryParse<GestureDesktopAction>(label.Label, out var expectedAction) || expectedAction == definition.Action));
                if (passOk) passedRuns++;
                completedRuns++;
                var stats = new { Pass = pass, Passed = passOk, FramesProcessed = worked, ProcessingSeconds = watch.Elapsed.TotalSeconds,
                    TrackerMillisecondsPerFrame = trackerMs / worked, StageOneLocks = locks, Timeouts = timeouts, Emitted = actions, Windows = matched };
                passes.WriteLine(JsonSerializer.Serialize(stats)); passes.Flush();
                if (pass == 1) { frames.Flush(); events.Flush(); }
                bool finished = pass == repeats || !passOk && failFast;
                var summary = new {
                    RequestedRuns = repeats, CompletedRuns = completedRuns, PassedRuns = passedRuns, Finished = finished,
                    AllExpectedActionsMatched = repeat ? (bool?)(completedRuns == repeats && passedRuns == repeats) : null,
                    ProcessingSeconds = allRuns.Elapsed.TotalSeconds, FramesInferred = completedRuns * worked,
                    FrameCount = frameCount, FirstSource100ns = origin, DurationBetweenFirstAndLastMs = lastTime / 10_000d,
                    Width = width, Height = height, Device = device, Adapter = adapter, FlippedInputPixels = flipPixels,
                    AddedNoise = new { Light = light, Grain = grain, Blotch = blotch, Seed = seed }, Sampling = sampling?.ToString() ?? "by device", EveryPicture = every, SecondHandEvery = secondHandEvery,
                    TrackerMillisecondsPerFrame = trackerMs / worked, PalmMillisecondsPerFrame = palmMs / worked,
                    HandMillisecondsPerFrame = handMs / worked, ModelRunsPerFrame = (double)modelRuns / worked,
                    PreviewMirror = true, CameraStarted = false, DesktopActionsDispatched = 0,
                    ConfidenceMinimum = definition.MinimumConfidence, definition.Sequence.TimeWindowSeconds, definition.Sequence.WaitWhileOpeningPoseHeld,
                    OpenHandHoldMs = exported is null ? (int?)palmHold : null, ClosedFistHoldMs = exported is null ? (int?)fistHold : null,
                    RequiredSide = exported is null ? leftHand ? "Left" : "Right" : null, OtherSide = exported is null ? "Indifferent" : null,
                    Gesture = new { definition.Name, Action = definition.Action.ToString(), ExportFile = Path.GetFileName(exported),
                        definition.Sequence.StartStateId, States = definition.Sequence.States.Select(s =>
                            new { s.Id, s.LeftSign, s.LeftHoldMilliseconds, s.RightSign, s.RightHoldMilliseconds, s.IsFinish }),
                        definition.Sequence.Transitions },
                    ProbabilityOrder = MediaPipeGestureModel.Labels,
                    RawHandednessMeaning = "Classifier probability of anatomical right on the processed pixels",
                    StageOneLocks = locks, Completions = actions.Count, Timeouts = timeouts,
                    CompletionsByAction = actions.GroupBy(action => action.Action).ToDictionary(group => group.Key, group => group.Count()),
                    AllGestures = definitions.Select(item => new { item.Name, Action = item.Action.ToString(), item.MinimumConfidence,
                        item.Sequence.TimeWindowSeconds, item.Sequence.WaitWhileOpeningPoseHeld }).ToArray()
                };
                string report = Path.Combine(output, "summary.json");
                File.WriteAllText(report + ".next", JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(report + ".next", report, overwrite: true);
                Console.WriteLine($"Replay {pass}/{repeats}: {frameCount} frames, {watch.Elapsed.TotalSeconds:0.00} s on {device}, " +
                    $"{locks} starting-stage locks, {(definitions.Count == 1 ? $"{actions.Count} {definition.Action} completions" : "completions " +
                        string.Join(", ", definitions.Select(item => $"{item.Action}={actions.Count(action => action.Action == item.Action.ToString())}")))}, {timeouts} timeouts" +
                    (repeat ? $", labeled actions {(passOk ? "PASS" : "FAIL")}." : "."));
                if (finished) break;
            }
            return passedRuns == repeats ? 0 : 1;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static GestureDefinition DefaultClose(bool leftHand, int palmHold, int fistHold, float confidence, double window)
    {
        var sequence = new GestureStateMachine { TimeWindowSeconds = window };
        GestureState AddStage(string sign, int row, int hold)
        {
            var stage = sequence.AddState(leftHand ? sign : GestureHandCondition.Indifferent,
                leftHand ? GestureHandCondition.Indifferent : sign, 0, row);
            if (leftHand) stage.LeftHoldMilliseconds = hold;
            else stage.RightHoldMilliseconds = hold;
            return stage;
        }
        var palm = AddStage("Open hand", 0, palmHold);
        palm.IsFinish = false;
        var fist = AddStage("Closed fist", 1, fistHold);
        fist.IsFinish = true;
        sequence.Connect(palm.Id, fist.Id);
        return new GestureDefinition { Name = "Close", Enabled = true, Action = GestureDesktopAction.CloseWindow,
            MinimumConfidence = confidence, Sequence = sequence };
    }

    private static ExpectedClose[] ReadExpected(string path)
    {
        var labels = new List<ExpectedClose>();
        foreach (string line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#')) continue;
            string[] columns = line.Split('\t', StringSplitOptions.TrimEntries);
            if (columns.Length is < 2 or > 3 ||
                !decimal.TryParse(columns[0], NumberStyles.Float, CultureInfo.InvariantCulture, out decimal start) ||
                !decimal.TryParse(columns[1], NumberStyles.Float, CultureInfo.InvariantCulture, out decimal end) ||
                end < start || labels.Count > 0 && start <= labels[^1].End)
                throw new InvalidDataException("Expected chronological, nonoverlapping inclusive Close windows: start seconds, end seconds, and optional description, separated by tabs.");
            labels.Add(new(start, end, columns.Length == 3 ? columns[2] : $"Close {labels.Count + 1}"));
        }
        return labels.ToArray();
    }

    private static bool IsPictureOption(string option) =>
        option.Split('=', 2)[0] is "light" or "grain" or "blotch" or "seed" or "sampling" or "adapter" or "every" or "second-hand";

    // The application's own conversion, so every sign (the faces of the hand and the claws too) replays as it runs.
    private static GestureHandSample Sample(HandFrame hand) => AppController.Sample(GestureObservedHand.From(hand));

    private static object Hand(HandObservation observation, HandFrame hand) => new
    {
        Seen = hand.HasHand, hand.TrackId, Sign = hand.SignName, hand.Confidence, hand.CenterX, hand.CenterY,
        RawHandedness = observation.Handedness, observation.Presence, Scores = hand.Ready,
        hand.OpenPalmGeometrySupport, ScoreSource = hand.OpenPalmGeometrySupport > 0 ? "Open palm geometry + model" : "Model",
        hand.OpenShape, hand.FistShape, hand.NamedSign, hand.NamedScore,
        // Diagnostic offline output only. Flat MediaPipe XYZ triplets in input-pixel units.
        LandmarksXYZ = hand.HasHand ? hand.Landmarks : Array.Empty<float>()
    };
}
