// Tlachihuani — Angela López Mendoza · XAIHT
// Camera-free regressions. No real system volume, GPU sessions or service changes.
using System.Runtime.InteropServices;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using HandGI.Core.Audio;
using HandGI.Core.Gestures;
using HandGI.Core.Engine;
using HandGI.Core.Input;
using HandGI.Core.Training;
using HandGI.Core.Vision;

internal static class GestureDecisionChecks
{
    public static int Run(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);
        var cases = new (string Name, Action Run)[]
        {
            ("the ready-made signs: thumbs and V on, the others off and unassigned", SupportedBuiltIns),
            ("retained classifier rows drive the correct thumb actions", ThumbOutputMappings),
            ("legacy built-ins migrate without changing taught gestures", () => LegacyBuiltIns(outputDirectory)),
            ("removed built-ins stay inert in stale profiles", RemovedBuiltInsStayInert),
            ("valid repeat and hand-loss release", ValidRepeat),
            ("Alt+Tab and Ctrl+Tab fire once per sign entry", SwitchOnce),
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

    private static readonly string[] RemovedIds = ["Closed_Fist", "Open_Palm", "Pointing_Up", "Victory", "ILoveYou"];
    private static readonly string[] PalmIds = ["Left_Palm_Up_Hand", "Left_Palm_Down_Hand", "Right_Palm_Up_Hand", "Right_Palm_Down_Hand"];

    private static void SupportedBuiltIns()
    {
        var profile = GestureProfile.CreateDefault();
        string[] ids = ["Thumb_Up", "Thumb_Down", "Peace_Sign", "Open_Hand", "Back_Of_Hand", "Fist_Sign", "Claw_Open", "Claw_Closed",
            "Front_Left_Hand_Frame", "Back_Left_Hand_Frame", "Front_Right_Hand_Frame", "Back_Right_Hand_Frame",
            "Left_Tilted_Palm", "Right_Tilted_Palm", "Left_Tilted_Back_Of_Hand", "Right_Tilted_Back_Of_Hand",
            "Left_Side_Hand", "Right_Side_Hand", .. PalmIds];
        Require(profile.Classes.Count == ids.Length && profile.MineCount == 0 && profile.IsUsable,
            "A new profile must contain exactly the ready-made signs.");
        Require(profile.Classes.Select(c => c.ReadyMadeId).SequenceEqual(ids),
            "The ready-made sign list contains an unsupported entry or changes the visible order.");
        Require(profile.Classes[0].Action == GestureAction.VolumeUp && profile.Classes[1].Action == GestureAction.VolumeDown &&
            profile.Classes[2].Action == GestureAction.MuteToggle && profile.Classes.Take(3).All(c => c.Enabled),
            "Thumb up, Thumb down and the V must start on: volume up, volume down, mute or unmute.");
        Require(profile.Classes.Skip(3).All(c => !c.Enabled && c.Action == GestureAction.None),
            "The other ready-made signs must start off and do nothing.");
        Require(ReadyGestures.All.Where(r => r.Source == ReadySignSource.PalmDirection).Select(r => r.Id).SequenceEqual(PalmIds),
            "The four palm directions must use joint measurements.");
        Require(ReadyGestures.All.Count == HandGraphs.ReadyMadeCount && ReadyGestures.Find("Thumb_Up")?.Label == 2 && ReadyGestures.Find("Thumb_Down")?.Label == 1 &&
            ReadyGestures.Find("Peace_Sign")?.Label == 5 && ReadyGestures.Find("Open_Hand")?.Label == 4 && ReadyGestures.Find("Fist_Sign")?.Label == 3,
            "Classifier signs do not retain their classifier indices.");
        Require(ReadyGestures.All.Select(r => r.Name).SequenceEqual(ReadyGestures.All.Select(r => r.Name).Distinct()) &&
            ReadyGestures.All.All(r => HandGI.App.GestureStateMachine.Signs.Contains(r.Name)) &&
            HandGI.App.GestureStateMachine.Signs.All(s => ReadyGestures.All.Any(r => r.Name == s)),
            "Every sign of the gesture editor needs exactly one ready-made sign of the same name, or its lock cannot be found.");
        Require(RemovedIds.All(id => ReadyGestures.Find(id) is null),
            "A retired classifier id is in the catalog again: settings saved with it long ago would come back.");
        Require(MediaPipeGestureModel.ClassCount == 6 && HandGraphs.ReadyCount == 6 &&
            MediaPipeGestureModel.Labels.SequenceEqual(new[] { "None", "Thumb_Down", "Thumb_Up", "Closed_Fist", "Open_Palm", "Victory" }),
            "The paired-hand sequence classifier must expose the five editor signs and None.");
        Require(new FrameReport().Ready.Length == 6 && new HandObservation().Ready.Length == 6,
            "Frame and tracker buffers must hold all five sequence signs and None.");
        Require(HandGraphs.MaxGestures == HandGraphs.ReadyMadeCount + HandGraphs.MaxOwnGestures && HandGraphs.MaxOwnGestures == 7 && HandGraphs.MaxClasses == 8,
            "The ready-made signs changed the capacity of the independent custom-gesture classifier.");
    }

    private static void ThumbOutputMappings()
    {
        foreach (var (label, id, action) in new[]
        {
            (1, "Thumb_Down", GestureAction.VolumeDown),
            (2, "Thumb_Up", GestureAction.VolumeUp),
        })
        {
            var profile = GestureProfile.CreateDefault();
            var ready = new float[3];
            ready[label] = 1;
            var fused = new float[HandGraphs.MaxGestures];
            new GestureFusion().Fuse(profile, null!, ready, Array.Empty<float>(), Array.Empty<float>(), fused);
            int expected = profile.Classes.FindIndex(c => c.ReadyMadeId == id);
            Require(expected >= 0 && fused[expected] == 1 && fused.Sum() == 1,
                $"Retained output {label} was not mapped exclusively to {id}.");
            var volume = new Volume();
            var events = new List<GestureEvent>();
            var decider = new GestureDecider(profile, volume, () => true);
            for (int frame = 0; frame < 8; frame++) decider.Update(true, fused, .5f, frame * (1000d / 30), 0, events);
            Require(decider.ActiveClass == expected && events.Any(e => e.Kind == GestureEventKind.Action) &&
                events.All(e => e.ClassIndex == expected && e.Action == action), $"Retained output {label} triggered the wrong thumb action.");
            Require(volume.Writes > 0 && (action == GestureAction.VolumeUp ? volume.Level > .25f : volume.Level < .25f),
                $"{id} did not change the inert volume sink in the expected direction.");
        }
    }

    private static void LegacyBuiltIns(string directory)
    {
        var legacy = GestureProfile.CreateDefault();
        legacy.Classes[0].Name = "My up label";
        legacy.Classes[0].Hint = "Saved up hint";
        legacy.Classes[0].Action = GestureAction.MuteToggle;
        legacy.Classes[0].Enabled = false;
        legacy.Classes[1].Action = GestureAction.VolumeLever;
        foreach (string id in RemovedIds)
            legacy.Classes.Add(new GestureClass(id, GestureAction.MuteToggle, "Legacy built-in", GestureSource.ReadyMade, id));
        legacy.AddMine("Closed fist", GestureAction.MuteToggle, "Closed_Fist", "A gesture taught by the user");
        legacy.AddMine("Second custom gesture", GestureAction.VolumeDown);
        legacy.Classes[^1].Enabled = false;
        legacy.Samples.Add(Enumerable.Repeat(.1f, SampleSet.Dimension).ToArray(), 0);
        legacy.Samples.Add(Enumerable.Repeat(.2f, SampleSet.Dimension).ToArray(), 1);
        legacy.Samples.Add(Enumerable.Repeat(.3f, SampleSet.Dimension).ToArray(), 0);
        legacy.Weights = new ClassifierWeights { ClassCount = 3, HandsChecked = true };
        legacy.Weights.W1[3] = .125f;
        legacy.Weights.B3[2] = -.25f;
        legacy.Weights.Centroids[7] = .75f;
        legacy.Weights.MirrorFloors[0] = .8f;
        legacy.Training = new TrainingSummary { Device = "Saved training", Samples = 3, Steps = 12, ValidationAccuracy = .95f };
        Require(legacy.IsTrained, "The migration fixture must contain valid learned custom gestures.");
        string customBefore = JsonSerializer.Serialize(legacy.Classes.Where(c => !c.IsReadyMade));
        string weightsBefore = JsonSerializer.Serialize(legacy.Weights);
        string trainingBefore = JsonSerializer.Serialize(legacy.Training);
        string dataBefore = legacy.Samples.Data;
        var labelsBefore = legacy.Samples.Labels.ToArray();
        var decisionBefore = JsonSerializer.Serialize(legacy.Decision);
        string path = Path.Combine(directory, "legacy-seven-built-ins.json");
        // Write the old format directly; today's Save may normalize the built-in list.
        var saved = JsonSerializer.SerializeToNode(legacy)!;
        var classes = saved["Classes"]!.AsArray();
        foreach (var entry in classes.Where(c => ReadyGestures.Find(c!["ReadyMadeId"]?.GetValue<string>())?.Source
                     is ReadySignSource.SideHand or ReadySignSource.PalmDirection).ToArray())
            classes.Remove(entry);
        string original = saved.ToJsonString();
        File.WriteAllText(path, original);
        var loaded = GestureProfile.Load(path);
        Require(File.ReadAllText(path) == original, "Loading a legacy profile rewrote the user's file.");
        int ready = ReadyGestures.All.Count;
        Require(loaded.Classes.Count == ready + 2 && loaded.Classes.Take(ready).All(c => c.IsReadyMade) &&
            loaded.Classes.Take(ready).Select(c => c.ReadyMadeId).SequenceEqual(ReadyGestures.All.Select(r => r.Id)),
            "Migration did not restore the catalog after removing the five retired built-ins.");
        var added = loaded.Classes.Where(c => c.Ready?.Source == ReadySignSource.SideHand).ToArray();
        Require(added.Length == 2 && added.All(c => !c.Enabled && c.Action == GestureAction.None && c.Decision is null),
            "New side signs must be inserted disabled with no assigned action or custom thresholds.");
        var palms = loaded.Classes.Where(c => c.Ready?.Source == ReadySignSource.PalmDirection).ToArray();
        Require(palms.Length == 4 && palms.All(c => !c.Enabled && c.Action == GestureAction.None && c.Decision is null),
            "New palm directions must be inserted disabled with no assigned action or custom thresholds.");
        Require(loaded.Classes[0].Name == "My up label" && loaded.Classes[0].Hint == "Saved up hint" &&
            loaded.Classes[0].Action == GestureAction.MuteToggle && !loaded.Classes[0].Enabled &&
            loaded.Classes[1].Action == GestureAction.VolumeLever && loaded.Classes[1].Enabled,
            "Migration reset an existing thumb assignment, label or On state.");
        Require(JsonSerializer.Serialize(loaded.Classes.Where(c => !c.IsReadyMade)) == customBefore &&
            loaded.MineIndices.SequenceEqual(new[] { ready, ready + 1 }) && loaded.MineOrdinal(ready) == 0 && loaded.MineOrdinal(ready + 1) == 1,
            "Migration lost, renamed or reordered taught gestures, including a replacement of a retired built-in.");
        Require(loaded.Samples.Data == dataBefore && loaded.Samples.Labels.SequenceEqual(labelsBefore),
            "Migration changed recorded custom samples or their ordinal labels.");
        Require(loaded.IsTrained && JsonSerializer.Serialize(loaded.Weights) == weightsBefore &&
            JsonSerializer.Serialize(loaded.Training) == trainingBefore && JsonSerializer.Serialize(loaded.Decision) == decisionBefore,
            "Migration discarded learned weights, training evidence or decision settings.");
        var runtime = legacy.RuntimeCopy();
        Require(runtime.Classes.Count == ready + 2 && runtime.IsTrained &&
            JsonSerializer.Serialize(runtime.Classes.Where(c => !c.IsReadyMade)) == customBefore,
            "A stale in-memory profile did not produce a normalized runtime copy with its taught gestures intact.");
        loaded.Save(path);
        loaded = GestureProfile.Load(path);
        Require(loaded.Classes.Count == ready + 2 && loaded.IsTrained && loaded.Samples.Data == dataBefore &&
            JsonSerializer.Serialize(loaded.Weights) == weightsBefore, "Saving and reloading the migrated profile changed custom recognition.");
        loaded.RemoveMine(ready);
        Require(!loaded.Classes.Any(c => c.IsReadyMade && RemovedIds.Contains(c.ReadyMadeId!)) && loaded.MineCount == 1,
            "Removing a custom replacement resurrected a retired built-in.");
        Require(loaded.Samples.Count == 1 && loaded.Samples.Labels[0] == 0 && loaded.Samples.Features[0][0] == .2f,
            "Removing that replacement damaged the next taught gesture's samples.");
    }

    private static void RemovedBuiltInsStayInert()
    {
        var profile = GestureProfile.CreateDefault();
        foreach (var c in profile.Classes) c.Enabled = false;
        foreach (string id in RemovedIds)
            profile.Classes.Add(new GestureClass(id, GestureAction.MuteToggle, "Stale entry", GestureSource.ReadyMade, id));
        Require(!profile.HasReadyMade && !profile.IsUsable, "Unsupported stale built-ins still make a profile usable.");
        var fused = new float[HandGraphs.MaxGestures];
        // No custom weights: Fuse must never need a model to reject removed or switched-off rows.
        new GestureFusion().Fuse(profile, null!, new float[] { 0, .25f, .75f }, Array.Empty<float>(), Array.Empty<float>(), fused);
        Require(fused.All(p => p == 0), "A removed or disabled built-in acquired recognition probability.");
        var volume = new Volume();
        var events = new List<GestureEvent>();
        var decider = new GestureDecider(profile, volume, () => true);
        for (int frame = 0; frame < 90; frame++) decider.Update(true, fused, .5f, frame * (1000d / 30), 0, events);
        Require(decider.ActiveClass == -1 && events.Count == 0 && volume.Writes == 0,
            "An unsupported stale built-in started a gesture or wrote audio.");
        profile.Classes[0].Enabled = true;
        Require(profile.IsUsable, "The direct decision guard fixture must have an enabled supported gesture.");
        for (int removed = ReadyGestures.All.Count; removed < profile.Classes.Count; removed++)
        {
            Array.Clear(fused);
            fused[removed] = 1; // A stale producer must not bypass the supported-built-in guard.
            var staleDecider = new GestureDecider(profile, volume, () => true);
            for (int frame = 0; frame < 90; frame++) staleDecider.Update(true, fused, .5f, frame * (1000d / 30), 0, events);
            Require(staleDecider.ActiveClass == -1 && events.Count == 0 && volume.Writes == 0,
                $"Removed built-in {profile.Classes[removed].ReadyMadeId} reached an action from stale probabilities.");
        }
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

    private sealed class Keys : IKeySink
    {
        internal List<GestureAction> Presses { get; } = [];
        public string? Press(GestureAction action) { Presses.Add(action); return null; }
    }

    private static void SwitchOnce()
    {
        foreach (string id in PalmIds.Concat(["Left_Tilted_Palm", "Left_Side_Hand", "Right_Side_Hand"]))
        foreach (var action in new[] { GestureAction.AltTab, GestureAction.CtrlTab })
        foreach (bool armed in new[] { false, true })
        {
            var profile = GestureProfile.CreateDefault();
            var sign = profile.Classes.Single(c => c.ReadyMadeId == id);
            sign.Enabled = true;
            sign.Action = action;
            var loaded = GestureProfile.FromJson(profile.ToJson());
            int index = loaded.Classes.FindIndex(c => c.ReadyMadeId == sign.ReadyMadeId);
            Require(loaded.Classes[index].Action == action, $"{action} was lost on profile reload.");
            var keys = new Keys();
            var volume = new Volume();
            var decider = new GestureDecider(loaded, volume, () => armed, keys);
            var signals = sign.Ready!.Source switch
            {
                ReadySignSource.Tilt => new HandShapeSignals(false, false, false, TiltedSign: sign.Name),
                ReadySignSource.SideHand => new HandShapeSignals(false, false, false, SideSign: sign.Name),
                ReadySignSource.PalmDirection => new HandShapeSignals(false, false, false, PalmDirectionSign: sign.Name),
                _ => throw new InvalidOperationException($"Unexpected pose for {id}.")
            };
            var probs = new float[HandGraphs.MaxGestures];
            new GestureFusion().Fuse(loaded, null!, new float[HandGraphs.ReadyCount], [], [], probs, signals);
            var events = new List<GestureEvent>();
            for (int entry = 1; entry <= 2; entry++)
            {
                int start = entry * 5000;
                for (int ms = 0; ms <= 4000; ms += 40)
                    decider.Update(true, probs, .5f, start + ms, 0, events, signals);
                var actions = events.Where(e => e.Kind == GestureEventKind.Action).ToArray();
                Require(decider.ActiveClass == index && actions.Length == entry &&
                    actions.All(e => e.ClassName == sign.Name && e.Action == action && e.DryRun == !armed) && volume.Writes == 0 &&
                    keys.Presses.Count == (armed ? entry : 0) && keys.Presses.All(key => key == action),
                    $"{sign.Name} / {action} repeated during a hold, reported the wrong sign or sent an incorrect key (entry {entry}, armed {armed}).");
                decider.Update(false, probs, .5f, start + 4040, 0, events);
            }
        }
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
