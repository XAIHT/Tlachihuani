// Tlachihuani — Angela López Mendoza · XAIHT
// Pure persistence checks; no camera, process launch or desktop action is used.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using HandGI.App;

internal static class GestureLibraryChecks
{
    internal static int Run(string destination)
    {
        string output = Path.GetFullPath(destination);
        string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (output.Equals(profile, StringComparison.OrdinalIgnoreCase) || output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep verification files outside Windows user profiles.");
        string evidence = Path.Combine(output, "gesture-library-" + Guid.NewGuid().ToString("N"));
        var tests = new (string Name, Action<string> Run)[]
        {
            ("opening an empty library creates no settings", Empty),
            ("Accept persists independent names, actions, enable flags and paired sequences", RoundTrip),
            ("25% confidence and independent per-hand stage holds survive sharing", LowerConfidenceRoundTrip),
            ("sequence time bounds follow the cheapest valid path and each required hand hold", TimingBounds),
            ("unaccepted edits cannot change runtime or saved definitions", Clones),
            ("invalid gestures cannot be enabled or overwrite the accepted library", Validation),
            ("duplicated and imported gestures always start off with unique identity", DuplicateAndImport),
            ("the library supports 1,000 entries and rejects entry 1,001 atomically", Capacity),
            ("damaged newest snapshot recovers the previous accepted library", Recovery),
            ("failed persistence does not publish changes to recognition", FailedSave),
            ("legacy paired diagram is preserved and migrated disabled", Migration),
            ("corrupt-only saved library stays on disk and enables nothing", CorruptOnly),
        };
        int failed = 0;
        for (int index = 0; index < tests.Length; index++)
        {
            try { tests[index].Run(Path.Combine(evidence, index.ToString("00"))); Console.WriteLine("PASS " + tests[index].Name); }
            catch (Exception error) { failed++; Console.WriteLine($"FAIL {tests[index].Name}: {error}"); }
        }
        Console.WriteLine($"Gesture library checks: {tests.Length - failed}/{tests.Length} passed. Evidence: {evidence}");
        return failed == 0 ? 0 : 1;
    }

    private static GestureLibrary Library(string directory) => new(Path.Combine(directory, "gestures.library.json"));
    private static GestureDefinition Definition(string name = "Move window")
    {
        var graph = new GestureStateMachine();
        var start = graph.AddState("Open hand", "Closed fist", 0, 0);
        var finish = graph.AddState("Open hand", "Thumb up", 0, 112);
        start.IsFinish = false; finish.IsFinish = true; graph.Connect(start.Id, finish.Id);
        return new GestureDefinition { Name = name, Sequence = graph, Action = GestureDesktopAction.MoveWindow };
    }

    private static void Empty(string directory)
    {
        var library = Library(directory);
        Require(library.Items.Count == 0 && library.LastLoadProblem is null && !Directory.Exists(directory), "Opening created files or invented a gesture.");
    }

    private static void RoundTrip(string directory)
    {
        var library = Library(directory);
        int changed = 0; library.Changed += () => changed++;
        var first = Definition(); first.MinimumConfidence = .62f; library.Upsert(first);
        var second = Definition("Make big"); second.Action = GestureDesktopAction.MaximizeWindow; library.Upsert(second);
        library.SetEnabled(second.Id, true);
        library.SetAction(first.Id, GestureDesktopAction.OpenStart);
        var reopened = Library(directory);
        Require(reopened.Items.Count == 2 && reopened.Get(second.Id)!.Enabled && reopened.Get(first.Id)!.Action == GestureDesktopAction.OpenStart &&
            JsonSerializer.Serialize(reopened.Get(first.Id)!.Sequence) == JsonSerializer.Serialize(first.Sequence), "Round trip lost accepted settings.");
        Require(changed == 4, "Accepted changes were not published exactly once.");
        Require(Math.Abs(reopened.Get(first.Id)!.MinimumConfidence - .62f) < .0001f, "The gesture confidence did not round trip.");
        library.SetAction(second.Id, GestureDesktopAction.None);
        Require(!library.Get(second.Id)!.Enabled, "Does nothing left an enabled gesture.");
        library.Remove(first.Id);
        Require(Library(directory).Items.Count == 1, "Deletion was not persisted.");
        Require(Directory.GetFiles(directory).Length == 2 && Directory.GetDirectories(directory).Length == 0, "Saving created scratch files or more than two snapshots.");
    }

    private static void Clones(string directory)
    {
        var library = Library(directory); var source = Definition(); library.Upsert(source);
        source.Name = "Unsaved edit"; source.Sequence.States[0].LeftSign = "Thumb down"; source.Sequence.States[0].LeftHoldMilliseconds = 1;
        var returned = library.Items[0]; returned.Sequence.Transitions.Clear(); returned.Enabled = true; returned.Sequence.States[0].RightHoldMilliseconds = 10_000;
        Require(library.Get(source.Id)!.Name == "Move window" && library.Get(source.Id)!.Sequence.States[0].LeftSign == "Open hand" &&
            library.Get(source.Id)!.Sequence.Transitions.Count == 1 &&
            library.Get(source.Id)!.Sequence.States.All(state => state.LeftHoldMilliseconds == 200 && state.RightHoldMilliseconds == 200) &&
            !Library(directory).Get(source.Id)!.Enabled,
            "Editing an input or returned draft modified the accepted library.");
    }

    private static void LowerConfidenceRoundTrip(string directory)
    {
        Require(new GestureDefinition().MinimumConfidence == .55f &&
            new GestureState() is { LeftHoldMilliseconds: 200, RightHoldMilliseconds: 200 },
            "The configurable threshold or hold changed its existing default.");
        var library = Library(directory);
        var original = Definition("Quarter confidence"); original.MinimumConfidence = .25f; original.Enabled = true;
        original.Sequence.States[0].LeftHoldMilliseconds = 50; original.Sequence.States[0].RightHoldMilliseconds = 75;
        original.Sequence.States[1].LeftHoldMilliseconds = 100; original.Sequence.States[1].RightHoldMilliseconds = 25;
        library.Upsert(original);
        var stricter = Definition("Strict confidence"); stricter.MinimumConfidence = .99f; stricter.Enabled = true;
        stricter.Sequence.States.ForEach(state => { state.LeftHoldMilliseconds = 10_000; state.RightHoldMilliseconds = 10_000; });
        stricter.Sequence.TimeWindowSeconds = 30;
        library.Upsert(stricter);
        var brief = Definition("Brief hold"); brief.Enabled = true;
        brief.Sequence.States.ForEach(state => { state.LeftHoldMilliseconds = 1; state.RightHoldMilliseconds = 1; });
        library.Upsert(brief);
        var reopened = Library(directory);
        Require(reopened.Get(original.Id) is { Enabled: true, MinimumConfidence: .25f } && Holds(reopened.Get(original.Id)!) &&
            reopened.Get(stricter.Id) is { Enabled: true, MinimumConfidence: .99f } &&
            reopened.Get(stricter.Id)!.Sequence.States.All(state => state.LeftHoldMilliseconds == 10_000 && state.RightHoldMilliseconds == 10_000) &&
            reopened.Get(brief.Id)!.Enabled && reopened.Get(brief.Id)!.Sequence.States.All(state => state.LeftHoldMilliseconds == 1 && state.RightHoldMilliseconds == 1),
            "Confidence and hold values did not persist as enabled gestures.");
        string export = Path.Combine(directory, "quarter-confidence.handgi.json");
        reopened.Export(original.Id, export);
        using (var json = JsonDocument.Parse(File.ReadAllBytes(export)))
        {
            var gesture = json.RootElement.GetProperty("Gesture");
            var states = gesture.GetProperty("Sequence").GetProperty("States");
            Require(gesture.GetProperty("MinimumConfidence").GetSingle() == .25f &&
                states[0].GetProperty("LeftHoldMilliseconds").GetInt32() == 50 && states[0].GetProperty("RightHoldMilliseconds").GetInt32() == 75 &&
                states[1].GetProperty("LeftHoldMilliseconds").GetInt32() == 100 && states[1].GetProperty("RightHoldMilliseconds").GetInt32() == 25 &&
                !gesture.GetProperty("Enabled").GetBoolean(), "Export changed the confidence, per-hand holds or kept its enabled flag.");
        }
        var receiving = Library(Path.Combine(directory, "receiving"));
        Guid imported = receiving.Import(export);
        Require(receiving.Get(imported) is { Enabled: false, MinimumConfidence: .25f } && Holds(receiving.Get(imported)!) && imported != original.Id,
            "Import changed the threshold/hold, reused identity or enabled an action.");
        receiving.SetEnabled(imported, true);
        var enabled = Library(Path.Combine(directory, "receiving")).Get(imported)!;
        Require(enabled is { Enabled: true, MinimumConfidence: .25f } && Holds(enabled),
            "An imported gesture lost its confidence or independent stage holds when enabled and reopened.");
        var duplicate = receiving.Duplicate(imported);
        Require(!duplicate.Enabled && duplicate.MinimumConfidence == .25f && Holds(duplicate),
            "Duplicate changed the saved threshold/hold or enabled itself.");

        var legacy = JsonNode.Parse(File.ReadAllText(export))!;
        foreach (var state in legacy["Gesture"]!["Sequence"]!["States"]!.AsArray())
        {
            Require(state!.AsObject().Remove("LeftHoldMilliseconds") && state.AsObject().Remove("RightHoldMilliseconds"),
                "The fixture lacked a new per-hand hold setting.");
        }
        File.WriteAllText(export, legacy.ToJsonString());
        Guid legacyId = receiving.Import(export);
        Require(receiving.Get(legacyId) is { Enabled: false, MinimumConfidence: .25f } &&
            receiving.Get(legacyId)!.Sequence.States.All(state => state.LeftHoldMilliseconds == 200 && state.RightHoldMilliseconds == 200),
            "An older shared gesture did not retain the 200 ms default hold.");

        string accepted = JsonSerializer.Serialize(receiving.Items);
        int changes = 0; receiving.Changed += () => changes++;
        var belowMinimum = original.Clone(); belowMinimum.MinimumConfidence = .249f;
        File.WriteAllText(export, JsonSerializer.Serialize(new { FormatVersion = 1, Gesture = belowMinimum }));
        Throws<InvalidDataException>(() => receiving.Import(export));
        Require(JsonSerializer.Serialize(receiving.Items) == accepted && changes == 0 &&
            JsonSerializer.Serialize(Library(Path.Combine(directory, "receiving")).Items) == accepted,
            "A below-25% import changed the accepted library or published an update.");
        foreach (int hold in new[] { 0, 10_001 })
        foreach (bool left in new[] { true, false })
        {
            var badHold = original.Clone();
            if (left) badHold.Sequence.States[0].LeftHoldMilliseconds = hold;
            else badHold.Sequence.States[1].RightHoldMilliseconds = hold;
            File.WriteAllText(export, JsonSerializer.Serialize(new { FormatVersion = 1, Gesture = badHold }));
            Throws<InvalidDataException>(() => receiving.Import(export));
            Require(JsonSerializer.Serialize(receiving.Items) == accepted && changes == 0 &&
                JsonSerializer.Serialize(Library(Path.Combine(directory, "receiving")).Items) == accepted,
                "An invalid hold import changed the accepted library or published an update.");
        }
        static bool Holds(GestureDefinition item) =>
            item.Sequence.States[0] is { LeftHoldMilliseconds: 50, RightHoldMilliseconds: 75 } &&
            item.Sequence.States[1] is { LeftHoldMilliseconds: 100, RightHoldMilliseconds: 25 };
    }

    private static void Validation(string directory)
    {
        var library = Library(directory); var valid = Definition(); library.Upsert(valid);
        var invalid = new GestureDefinition { Name = "Incomplete", Action = GestureDesktopAction.CloseWindow };
        library.Upsert(invalid);
        Throws<InvalidOperationException>(() => library.SetEnabled(invalid.Id, true));
        var duplicateName = Definition(" move WINDOW "); Throws<InvalidOperationException>(() => library.Upsert(duplicateName));
        var unknownAction = Definition("Bad action"); unknownAction.Action = (GestureDesktopAction)999;
        Throws<InvalidOperationException>(() => library.Upsert(unknownAction));
        foreach (float value in new[] { -.1f, 0f, .24f, .249f, .995f, 1f, float.NaN, float.NegativeInfinity, float.PositiveInfinity })
        {
            var invalidConfidence = Definition("Bad confidence"); invalidConfidence.MinimumConfidence = value;
            Throws<InvalidOperationException>(() => library.Upsert(invalidConfidence));
        }
        foreach (int value in new[] { int.MinValue, -1, 0, 10_001, int.MaxValue })
        foreach (bool left in new[] { true, false })
        {
            var invalidHold = Definition("Bad hold");
            if (left) invalidHold.Sequence.States[0].LeftHoldMilliseconds = value;
            else invalidHold.Sequence.States[1].RightHoldMilliseconds = value;
            Throws<InvalidOperationException>(() => library.Upsert(invalidHold));
        }
        var missingSequence = Definition("Missing"); missingSequence.Sequence = null!;
        Throws<InvalidOperationException>(() => library.Upsert(missingSequence));
        library.SetAction(valid.Id, GestureDesktopAction.None);
        Throws<InvalidOperationException>(() => library.SetEnabled(valid.Id, true));
        var tooFast = Definition("Too fast"); tooFast.Sequence.TimeWindowSeconds = .1;
        library.Upsert(tooFast);
        Throws<InvalidOperationException>(() => library.SetEnabled(tooFast.Id, true));
        tooFast.Sequence.States.ForEach(state => { state.LeftHoldMilliseconds = 25; state.RightHoldMilliseconds = 25; });
        library.Upsert(tooFast); library.SetEnabled(tooFast.Id, true);
        Require(library.Get(tooFast.Id)!.Enabled, "A short sequence still used the old fixed 200 ms hold.");
        tooFast.Sequence.States.ForEach(state => { state.LeftHoldMilliseconds = 50; state.RightHoldMilliseconds = 50; });
        Require(GestureLibrary.TimingProblem(tooFast.Sequence) is not null,
            "The sequence deadline omitted the newer-frame allowance at its lower bound.");
        tooFast.Sequence.States.ForEach(state => { state.LeftHoldMilliseconds = 200; state.RightHoldMilliseconds = 200; });
        tooFast.Sequence.TimeWindowSeconds = .5; library.Upsert(tooFast); library.SetEnabled(tooFast.Id, true);
        Require(library.Get(tooFast.Id)!.Enabled, "A sufficient time limit was not accepted.");
        library.Remove(tooFast.Id);
        Require(library.Items.Count == 2 && !library.Get(invalid.Id)!.Enabled && Library(directory).Items.Count == 2, "Rejected changes modified the library.");
    }

    private static void TimingBounds(string _)
    {
        var brief = new GestureStateMachine { TimeWindowSeconds = .1 };
        var first = brief.AddState(GestureHandCondition.Indifferent, "Open hand", 0, 0);
        var last = brief.AddState(GestureHandCondition.Indifferent, "Closed fist", 0, 100);
        first.IsFinish = false; last.IsFinish = true;
        first.RightHoldMilliseconds = 49; last.RightHoldMilliseconds = 50;
        brief.Connect(first.Id, last.Id);
        Require(GestureLibrary.TimingProblem(brief) is null,
            "A feasible 99 ms sequence was rejected by adding whole milliseconds between stages.");
        last.RightHoldMilliseconds = 51;
        Require(GestureLibrary.TimingProblem(brief) is not null,
            "A sequence that can finish only at or after its exact deadline was accepted.");

        var paired = new GestureStateMachine { TimeWindowSeconds = .3 };
        var state = paired.AddState("Thumb up", GestureHandCondition.NotPresent, 0, 0);
        state.LeftHoldMilliseconds = 50; state.RightHoldMilliseconds = 300;
        Require(GestureLibrary.TimingProblem(paired) is not null, "The absent hand's required 300 ms hold was ignored.");
        paired.TimeWindowSeconds = .4;
        Require(GestureLibrary.TimingProblem(paired) is null, "Paired holds were summed instead of using concurrent elapsed time.");
        state.RightSign = GestureHandCondition.Indifferent; state.RightHoldMilliseconds = 10_000;
        paired.TimeWindowSeconds = .1;
        Require(GestureLibrary.TimingProblem(paired) is null, "An indifferent hand imposed a hold requirement.");

        var passive = new GestureStateMachine { TimeWindowSeconds = .1 };
        var waiting = passive.AddState(GestureHandCondition.NotPresent, GestureHandCondition.NotPresent, 0, 0);
        waiting.LeftHoldMilliseconds = waiting.RightHoldMilliseconds = 10_000; waiting.IsFinish = false;
        var active = passive.AddState("Thumb up", GestureHandCondition.Indifferent, 0, 100);
        active.LeftHoldMilliseconds = 50; active.RightHoldMilliseconds = 10_000; active.IsFinish = true;
        passive.Connect(waiting.Id, active.Id);
        Require(GestureLibrary.TimingProblem(passive) is null, "Passive preparation consumed the gesture's time window.");

        var graph = new GestureStateMachine { TimeWindowSeconds = .1 };
        GestureState Add(string sign)
        {
            var added = graph.AddState(sign, GestureHandCondition.Indifferent, 0, graph.States.Count * 100);
            added.LeftHoldMilliseconds = 20; added.RightHoldMilliseconds = 10_000; added.IsFinish = false;
            return added;
        }
        var start = Add("Closed fist");
        var slow = Add("Thumb up"); slow.LeftHoldMilliseconds = 500;
        var fast = Add("Thumb down");
        var later = Add("Peace and love");
        var finish = Add("Open hand"); finish.IsFinish = true;
        graph.Connect(start.Id, slow.Id); graph.Connect(slow.Id, finish.Id);
        graph.Connect(start.Id, fast.Id); graph.Connect(fast.Id, later.Id); graph.Connect(later.Id, finish.Id);
        graph.Connect(later.Id, start.Id);
        Require(graph.Validate() is null && GestureLibrary.TimingProblem(graph) is null,
            "Timing used the shorter but slower branch instead of the cheapest complete path, or could not handle a loop.");
        later.LeftHoldMilliseconds = 80;
        Require(GestureLibrary.TimingProblem(graph) is not null, "An impossible deadline was accepted after all paths became too slow.");
    }

    private static void DuplicateAndImport(string directory)
    {
        var library = Library(directory); var original = Definition(); original.Enabled = true; library.Upsert(original);
        var copy = library.Duplicate(original.Id);
        Require(copy.Id != original.Id && !copy.Enabled && copy.Name != original.Name, "Duplicate kept the original identity or enabled state.");
        string export = Path.Combine(directory, "shared.handgi.json"); library.Export(original.Id, export);
        Guid imported = library.Import(export);
        Require(imported != original.Id && imported != copy.Id && !library.Get(imported)!.Enabled && library.Items.Select(item => item.Name).Distinct().Count() == 3,
            "Import reused an identity/name or enabled a desktop action.");
        string before = JsonSerializer.Serialize(library.Items);
        File.WriteAllText(export, "{\"FormatVersion\":88,\"Gesture\":null}");
        Throws<InvalidDataException>(() => library.Import(export));
        Require(JsonSerializer.Serialize(library.Items) == before, "Bad import changed existing definitions.");
    }

    private static void Capacity(string directory)
    {
        var entries = Enumerable.Range(1, GestureLibrary.MaximumGestures).Select(number => Definition($"Gesture {number:0000}")).ToList();
        // A bounded snapshot fixture avoids 1,000 unnecessary full-library rewrites in this check.
        string path = Path.Combine(directory, "gestures.library.json");
        Envelope(path + ".slot-a", JsonSerializer.Serialize(new { FormatVersion = 1, Gestures = entries }));
        var library = Library(directory);
        Require(library.Items.Count == 1000 && library.LastLoadProblem is null, "1,000 gestures did not load.");
        Throws<InvalidOperationException>(() => library.Upsert(Definition("One too many")));
        library.SetEnabled(entries[^1].Id, true);
        Require(Library(directory).Get(entries[^1].Id)!.Enabled && library.Items.Count == 1000, "Last entry could not be independently enabled.");
        library.Remove(entries[0].Id); library.Upsert(Definition("Replacement"));
        Require(Library(directory).Items.Count == 1000, "Capacity was not reclaimed by deletion.");
    }

    private static void Recovery(string directory)
    {
        var library = Library(directory); var gesture = Definition(); library.Upsert(gesture); library.SetEnabled(gesture.Id, true);
        File.WriteAllText(library.BasePath + ".slot-b", "interrupted write");
        var recovered = Library(directory);
        Require(recovered.Items.Count == 1 && !recovered.Get(gesture.Id)!.Enabled && recovered.LastLoadProblem is not null, "The last complete snapshot was not recovered.");
        recovered.SetEnabled(gesture.Id, true);
        Require(Library(directory).Get(gesture.Id)!.Enabled, "Recovered library could not be saved again.");
    }

    private static void FailedSave(string directory)
    {
        var library = Library(directory); var gesture = Definition(); library.Upsert(gesture);
        int changed = 0; library.Changed += () => changed++;
        Directory.CreateDirectory(library.BasePath + ".slot-b");
        try { library.SetEnabled(gesture.Id, true); throw new InvalidOperationException("Expected an occupied snapshot path to reject writing."); }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
        Require(!library.Get(gesture.Id)!.Enabled && changed == 0 && !Library(directory).Get(gesture.Id)!.Enabled, "A failed write published an enabled gesture.");
    }

    private static void Migration(string directory)
    {
        var store = new GestureStateMachineStore(Path.Combine(directory, "move-window.gesture.json"));
        var original = Definition(); store.Save(original.Sequence);
        byte[] before = File.ReadAllBytes(store.BasePath + ".slot-a");
        var library = Library(directory); var migrated = library.Items.Single();
        Require(!migrated.Enabled && migrated.Action == GestureDesktopAction.MoveWindow && migrated.Name == "Move window" &&
            JsonSerializer.Serialize(migrated.Sequence) == JsonSerializer.Serialize(original.Sequence), "Legacy sequence was lost or automatically enabled.");
        Require(File.ReadAllBytes(store.BasePath + ".slot-a").SequenceEqual(before) && !File.Exists(library.BasePath + ".slot-a"), "Loading modified the legacy design or wrote a library.");
        library.Upsert(migrated);
        Require(Library(directory).Items.Single().Id == migrated.Id && File.ReadAllBytes(store.BasePath + ".slot-a").SequenceEqual(before), "Accept did not keep stable identity and preserve the old file.");
    }

    private static void CorruptOnly(string directory)
    {
        Directory.CreateDirectory(directory); string path = Path.Combine(directory, "gestures.library.json.slot-a");
        const string broken = "not a gesture library"; File.WriteAllText(path, broken);
        var library = Library(directory);
        Require(library.Items.Count == 0 && library.LastLoadProblem is not null && File.ReadAllText(path) == broken, "Corrupt data was hidden, enabled or overwritten during load.");
    }

    private static void Envelope(string path, string payload)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        File.WriteAllText(path, JsonSerializer.Serialize(new { Revision = 1, Payload = payload, Sha256 = hash }));
    }
    private static void Throws<T>(Action action) where T : Exception
    { try { action(); } catch (T) { return; } throw new InvalidOperationException($"Expected {typeof(T).Name}."); }
    private static void Require(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }
}
