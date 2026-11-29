// Tlachihuani — Angela López Mendoza · XAIHT
// Camera-free regressions. No real system volume, GPU sessions or service changes.
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text.Json.Nodes;
using HandGI.Core.Audio;
using HandGI.Core.Gestures;
using HandGI.Core.Training;
using HandGI.Core.Vision;

internal static class GestureDecisionChecks
{
    public static int Run(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var cases = new (string Name, Action Run)[]
        {
            ("valid repeat and hand-loss release", ValidRepeat),
            ("dry run never writes system volume", DryRun),
            ("NaN probability releases active repeat", () => InvalidFrame(float.NaN, false)),
            ("infinite probability releases active repeat", () => InvalidFrame(float.PositiveInfinity, false)),
            ("short probability buffer releases active repeat", () => InvalidFrame(0, true)),
            ("nonfinite wrist releases active lever", InvalidWrist),
            ("invalid settings cannot execute an action", InvalidSettings),
            ("failed replacement preserves ready-made gesture", ReplacementCapacity),
            ("packed samples reject trailing bytes transactionally", () => InvalidSamples(false)),
            ("packed samples reject nonfinite values transactionally", () => InvalidSamples(true)),
            ("null weight arrays are invalid without crashing", NullWeights),
            ("nonfinite weight arrays are invalid", NonfiniteWeights),
            ("profile rejects misaligned labels", () => InvalidProfile(outputDirectory, "labels", root => root["Samples"]!["Labels"] = new JsonArray(0))),
            ("profile rejects null classes", () => InvalidProfile(outputDirectory, "classes", root => root["Classes"] = null)),
            ("profile rejects null samples", () => InvalidProfile(outputDirectory, "samples", root => root["Samples"] = null)),
            ("profile rejects null decision settings", () => InvalidProfile(outputDirectory, "decision", root => root["Decision"] = null)),
            ("profile rejects unknown future format", () => InvalidProfile(outputDirectory, "future", root => root["Version"] = GestureProfile.CurrentVersion + 1)),
            ("valid profile preserves samples and removal alignment", () => ValidProfile(outputDirectory)),
            ("nonfinite ROI is empty", InvalidRoi),
            ("packed subsampled frames reject odd dimensions", InvalidPackedFrame),
            ("training holdout retains a training example", () => TrainingSplit(.999f)),
            ("zero holdout preserves all training examples", () => TrainingSplit(0)),
            ("training rejects misaligned samples before GPU setup", () => TrainingPreflight("samples")),
            ("training rejects complete holdout before GPU setup", () => TrainingPreflight("fraction-one")),
            ("training rejects NaN holdout before GPU setup", () => TrainingPreflight("fraction-nan")),
            ("training rejects invalid learning rate before GPU setup", () => TrainingPreflight("learning-rate")),
            ("cancelled training stops before GPU setup", () => TrainingPreflight("cancelled")),
        };
        int failed = 0;
        foreach (var test in cases)
        {
            try { test.Run(); Console.WriteLine($"PASS {test.Name}"); }
            catch (Exception ex) { failed++; Console.WriteLine($"FAIL {test.Name}: {ex.GetType().Name}: {ex.Message}"); }
        }
        Console.WriteLine($"Gesture decision regressions: {cases.Length - failed}/{cases.Length} passed.");
        return failed == 0 ? 0 : 1;
    }

    private static (GestureProfile Profile, GestureDecider Decider, Volume Volume, List<GestureEvent> Events, float[] Probabilities) Active(GestureAction action = GestureAction.VolumeUp, bool armed = true)
    {
        var profile = GestureProfile.CreateDefault();
        profile.Decision.Smoothing = 1;
        profile.Classes[0].Action = action;
        var volume = new Volume();
        var decider = new GestureDecider(profile, volume, () => armed);
        var events = new List<GestureEvent>();
        var probabilities = new float[profile.Classes.Count];
        probabilities[0] = 1;
        decider.Update(true, probabilities, .5f, 0, 0, events);
        decider.Update(true, probabilities, .5f, 40, 0, events);
        Require(decider.ActiveClass == 0, "Valid gesture did not enter.");
        return (profile, decider, volume, events, probabilities);
    }

    private static void ValidRepeat()
    {
        var t = Active();
        Require(t.Volume.Writes == 1, "Entry should produce one write.");
        t.Decider.Update(true, t.Probabilities, .5f, 400, 0, t.Events);
        Require(t.Volume.Writes == 2, "A held gesture should repeat.");
        t.Decider.Update(false, t.Probabilities, .5f, 800, 0, t.Events);
        Require(t.Decider.ActiveClass == -1 && t.Volume.Writes == 2, "Lost hand must stop the action.");
    }

    private static void DryRun()
    {
        var t = Active(armed: false);
        t.Decider.Update(true, t.Probabilities, .5f, 400, 0, t.Events);
        Require(t.Volume.Writes == 0 && t.Events.Where(e => e.Kind == GestureEventKind.Action).All(e => e.DryRun), "Dry run changed volume.");
    }

    private static void InvalidFrame(float invalid, bool shortBuffer)
    {
        var t = Active();
        t.Probabilities[0] = invalid;
        int writes = t.Volume.Writes;
        var snapshot = t.Decider.Update(true, shortBuffer ? new float[] { 1 } : t.Probabilities, .5f, 400, 0, t.Events);
        Require(snapshot.ActiveClass == -1 && t.Volume.Writes == writes && snapshot.Smoothed.All(float.IsFinite), "Invalid frame retained an active/stale action.");
        t.Probabilities[0] = 1;
        t.Decider.Update(true, t.Probabilities, .5f, 800, 0, t.Events);
        Require(t.Decider.ActiveClass == -1, "Recovery must require the full entry dwell again.");
        t.Decider.Update(true, t.Probabilities, .5f, 840, 0, t.Events);
        Require(t.Decider.ActiveClass == 0, "Valid frames could not recover after invalid input.");
    }

    private static void InvalidWrist()
    {
        var t = Active(GestureAction.VolumeLever);
        t.Decider.Update(true, t.Probabilities, float.NaN, 400, 0, t.Events);
        Require(t.Decider.ActiveClass == -1 && t.Volume.Writes == 0, "Invalid wrist retained the active lever.");
    }

    private static void InvalidSettings()
    {
        var t = Active();
        int writes = t.Volume.Writes;
        t.Profile.Decision.MaxVolume = -1;
        t.Decider.Update(true, t.Probabilities, .5f, 400, 0, t.Events);
        Require(t.Decider.ActiveClass == -1 && t.Volume.Writes == writes, "Invalid settings retained the active gesture.");
    }

    private static void ReplacementCapacity()
    {
        var profile = GestureProfile.CreateDefault();
        for (int i = 0; i < HandGraphs.MaxOwnGestures; i++) profile.AddMine($"Mine {i}", GestureAction.None);
        try { profile.ReplaceWithMine(0); throw new Exception("Expected capacity rejection."); }
        catch (InvalidOperationException) { }
        Require(profile.Classes[0].Enabled, "Failed replacement disabled the original gesture.");
    }

    private static void InvalidSamples(bool nonfinite)
    {
        var samples = new SampleSet();
        samples.Add(new float[SampleSet.Dimension], 0);
        string original = samples.Data;
        byte[] bytes;
        if (nonfinite)
        {
            var row = new float[SampleSet.Dimension];
            row[5] = float.NaN;
            bytes = MemoryMarshal.AsBytes(row.AsSpan()).ToArray();
        }
        else bytes = new byte[SampleSet.Dimension * sizeof(float) + 1];
        bool rejected = false;
        try { samples.Data = Convert.ToBase64String(bytes); }
        catch (InvalidDataException) { rejected = true; }
        Require(rejected, "Invalid packed data was accepted.");
        Require(samples.Data == original && samples.Count == 1, "Failed assignment destroyed the previous examples.");
    }

    private static void NullWeights()
    {
        var weights = new ClassifierWeights { ClassCount = 2, Mean = null! };
        Require(!weights.IsValid(), "Null arrays were accepted.");
    }

    private static void NonfiniteWeights()
    {
        var weights = new ClassifierWeights { ClassCount = 2 };
        weights.W1[0] = float.NaN;
        Require(!weights.IsValid(), "NaN classifier weights were accepted.");
    }

    private static void InvalidProfile(string directory, string name, Action<JsonNode> change)
    {
        string path = Path.Combine(directory, $"invalid-{name}.json");
        GestureProfile.CreateDefault().Save(path);
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        change(root);
        string original = root.ToJsonString();
        File.WriteAllText(path, original);
        bool rejected = false;
        try { GestureProfile.Load(path); }
        catch (InvalidDataException) { rejected = true; }
        Require(rejected, "Malformed profile was not rejected with an actionable data error.");
        Require(File.ReadAllText(path) == original, "Loading rewrote the original profile.");
    }

    private static void ValidProfile(string directory)
    {
        var profile = GestureProfile.CreateDefault();
        int first = profile.AddMine("First", GestureAction.None);
        profile.AddMine("Second", GestureAction.None);
        profile.Samples.Add(Enumerable.Repeat(.1f, SampleSet.Dimension).ToArray(), 0);
        profile.Samples.Add(Enumerable.Repeat(.2f, SampleSet.Dimension).ToArray(), 1);
        string path = Path.Combine(directory, "valid.json");
        profile.Save(path);
        var loaded = GestureProfile.Load(path);
        loaded.RemoveMine(first);
        Require(loaded.Samples.Count == 1 && loaded.Samples.Labels[0] == 0 && loaded.Samples.Features[0][0] == .2f, "Removing a class lost sample/label correspondence.");
    }

    private static void InvalidRoi()
    {
        Require(new RotatedRect(0, 0, float.NaN, 1, 0).IsEmpty, "NaN width is a usable ROI.");
        Require(new RotatedRect(float.PositiveInfinity, 0, 1, 1, 0).IsEmpty, "Infinite center is a usable ROI.");
        Require(new RotatedRect(0, 0, 1, 1, float.NaN).IsEmpty, "NaN rotation is a usable ROI.");
        Require(!new RotatedRect(0, 0, 1, 1, 0).IsEmpty, "Valid ROI rejected.");
    }

    private static void InvalidPackedFrame()
    {
        foreach (var kind in new[] { PixelLayoutKind.Nv12, PixelLayoutKind.Yuy2 })
        {
            bool rejected = false;
            try { FrameLayout.Packed(kind, 3, 2); }
            catch (ArgumentException) { rejected = true; }
            Require(rejected, $"Odd {kind} width was accepted.");
        }
        Require(FrameLayout.Packed(PixelLayoutKind.Gray8, 3, 3).ByteLength == 9, "Odd non-subsampled dimensions must remain valid.");
    }

    private static void TrainingSplit(float fraction)
    {
        var method = typeof(GpuTrainer).GetMethod("Split", BindingFlags.NonPublic | BindingFlags.Static)!;
        var labels = Enumerable.Repeat(0, 8).Concat(Enumerable.Repeat(1, 8)).ToList();
        var (train, validation) = ((List<int>, List<int>))method.Invoke(null, new object[] { labels, 2, fraction, new Random(7) })!;
        Require(train.Count > 0 && train.Any(i => labels[i] == 0) && train.Any(i => labels[i] == 1), "Holdout consumed all examples of a class.");
        Require(train.Count + validation.Count == labels.Count && !train.Intersect(validation).Any(), "Training and validation partition is not disjoint and complete.");
        if (fraction == 0) Require(validation.Count == 0, "Zero holdout still removed training samples.");
    }

    private static void TrainingPreflight(string scenario)
    {
        var samples = new SampleSet();
        for (int i = 0; i < 3; i++) samples.Add(new float[SampleSet.Dimension], 0);
        var options = new TrainingOptions();
        var token = CancellationToken.None;
        Type expected = typeof(ArgumentOutOfRangeException);
        switch (scenario)
        {
            case "samples": samples.Features.Clear(); expected = typeof(InvalidDataException); break;
            case "fraction-one": options.ValidationFraction = 1; break;
            case "fraction-nan": options.ValidationFraction = float.NaN; break;
            case "learning-rate": options.LearningRate = float.PositiveInfinity; break;
            case "cancelled": token = new CancellationToken(true); expected = typeof(OperationCanceledException); break;
        }
        // Deliberately no model: preflight must reject these requests before graph/model access.
        // The baseline reaches a null model while emitting nodes, before any GPU session exists.
        try { GpuTrainer.Train(samples, 1, null!, options, -1, false, cancellationToken: token); }
        catch (Exception ex) when (expected.IsInstanceOfType(ex)) { return; }
        throw new InvalidOperationException($"Training preflight did not reject {scenario}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Volume : IVolumeSink
    {
        public float Level { get; private set; } = .25f;
        public bool Muted { get; private set; }
        public int Writes { get; private set; }
        public event Action<float, bool>? Changed;
        public void SetLevel(float value) { Writes++; Level = value; Changed?.Invoke(Level, Muted); }
        public void ToggleMute() { Writes++; Muted = !Muted; Changed?.Invoke(Level, Muted); }
    }
}
