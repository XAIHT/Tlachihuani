// Tlachihuani — Angela López Mendoza · XAIHT
// Pure editor-document checks: no camera, recognizer, sound endpoint or Windows action is opened.
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using System.Text;
using HandGI.App;

internal static class GestureStateMachineChecks
{
    public static int Run(string outputDirectory)
    {
        var output = Path.GetFullPath(outputDirectory);
        var profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (output.Equals(profile, StringComparison.OrdinalIgnoreCase) ||
            output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep verification files outside Windows user profiles.");
        var evidence = Path.Combine(output, "gesture-graph-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(evidence);
        var tests = new (string Name, Action Run)[]
        {
            ("all twenty-two signs appear once and hand-specific choices stay on their side", Choices),
            ("one paired stage is a valid complete gesture", SingleState),
            ("either hand can change while the other holds its sign", OneHandChanges),
            ("unselected hands stay editable but cannot be accepted", IncompleteHands),
            ("100 states work; state 101 cannot mutate the graph", Capacity),
            ("branches and cycles retain a route to completion", BranchesAndCycles),
            ("same-pair, self and ambiguous transitions are rejected", RejectAmbiguousTransitions),
            ("missing start, missing finish and disconnected states cannot be accepted", IncompleteGraphs),
            ("dangling links and corrupt node data cannot be accepted", CorruptGraphs),
            ("time limit boundaries and nonfinite values are checked", TimeLimits),
            ("removal clears links and marks a missing start for repair", Removal),
            ("cloning keeps cancelled edits separate", IndependentClone),
            ("saving and reopening preserves the complete diagram", () => RoundTrip(Path.Combine(evidence, "roundtrip"))),
            ("older paired diagrams keep 200 ms holds for both hands", () => OlderPairedHolds(Path.Combine(evidence, "older-paired"))),
            ("invalid Accept never writes or creates a configuration", () => InvalidSave(Path.Combine(evidence, "invalid-save"))),
            ("an interrupted newer snapshot recovers the previous design", () => Recovery(Path.Combine(evidence, "recovery"))),
            ("a changed payload fails its checksum", () => Checksum(Path.Combine(evidence, "checksum"))),
            ("corrupt-only configuration is reported and kept", () => CorruptOnly(Path.Combine(evidence, "corrupt-only"))),
            ("never-saved load stays read-only", () => EmptyStore(Path.Combine(evidence, "empty"))),
            ("oversized snapshot is rejected", () => Oversized(Path.Combine(evidence, "oversized"))),
            ("only two permanent snapshots exist after repeated saves", () => PermanentSnapshots(Path.Combine(evidence, "permanent"))),
            ("legacy one-hand design migrates without rewriting saved files", () => LegacyMigration(Path.Combine(evidence, "legacy"))),
            ("legacy invalid graphs are not disguised as a migrated draft", () => InvalidLegacy(Path.Combine(evidence, "invalid-legacy"))),
            ("unknown and incomplete current formats are rejected on load", () => InvalidCurrentFormat(Path.Combine(evidence, "invalid-format"))),
        };
        int failed = 0;
        foreach (var test in tests)
        {
            try { test.Run(); Console.WriteLine($"PASS {test.Name}"); }
            catch (Exception ex) { failed++; Console.WriteLine($"FAIL {test.Name}: {ex.GetType().Name}: {ex.Message}"); }
        }
        Console.WriteLine($"Gesture state-machine regressions: {tests.Length - failed}/{tests.Length} passed.");
        Console.WriteLine($"Editor configuration evidence: {evidence}");
        return failed == 0 ? 0 : 1;
    }

    private static void Choices()
    {
        Require(GestureStateMachine.Signs.SequenceEqual(new[] { "Peace and love", "Thumb up", "Thumb down", "Closed fist", "Open hand",
                GestureHandCondition.BackOfHand, GestureHandCondition.ClawOpen, GestureHandCondition.ClawClosed,
                "Front Left Hand Frame", "Back Left Hand Frame", "Front Right Hand Frame", "Back Right Hand Frame",
                "Left tilted palm", "Right tilted palm", "Left tilted back of hand", "Right tilted back of hand",
                "Left-side Hand", "Right-side Hand",
                "Left-Palm-Up Hand", "Left-Palm-Down Hand", "Right-Palm-Up Hand", "Right-Palm-Down Hand" }),
            "The editor's sign list differs from the twenty-two built-in signs.");
        foreach (bool right in new[] { false, true })
        {
            var choices = GestureStateMachine.ConditionsFor(right);
            string[] palms = right ? ["Right-Palm-Up Hand", "Right-Palm-Down Hand"] : ["Left-Palm-Up Hand", "Left-Palm-Down Hand"];
            Require(choices.Count(GestureHandCondition.IsSign) == 15 &&
                choices.Where(GestureHandCondition.IsSideHand).SequenceEqual([right ? "Right-side Hand" : "Left-side Hand"]) &&
                choices.Where(GestureHandCondition.IsPalmDirection).SequenceEqual(palms),
                $"Unexpected sign choices for the {(right ? "right" : "left")} hand.");
            Require(palms.All(GestureHandCondition.IsMeasuredPose) && !GestureHandCondition.Overlaps(palms[0], palms[1]),
                "Palm up and palm down must be distinct measured poses.");
        }
        Require(!GestureHandCondition.Overlaps("Open hand", GestureHandCondition.BackOfHand) &&
                GestureHandCondition.Overlaps(GestureHandCondition.ClawOpen, GestureHandCondition.BackOfHand),
            "Open hand and Back of the hand must exclude each other (one face is seen), while an open claw can show with either.");
        var graph = new GestureStateMachine();
        Throws<ArgumentException>(() => graph.AddState("I love you", "Thumb up", 0, 0));
        Throws<ArgumentException>(() => graph.AddState("Thumb up", "I love you", 0, 0));
        Throws<ArgumentException>(() => graph.AddState("Right-side Hand", "Thumb up", 0, 0));
        Throws<ArgumentException>(() => graph.AddState("Thumb up", "Left-side Hand", 0, 0));
        foreach (var palm in GestureStateMachine.Signs.Where(GestureHandCondition.IsPalmDirection))
        {
            if (palm.StartsWith("Left", StringComparison.Ordinal))
                Throws<ArgumentException>(() => graph.AddState("Thumb up", palm, 0, 0));
            else
                Throws<ArgumentException>(() => graph.AddState(palm, "Thumb up", 0, 0));
        }
        Require(graph.States.Count == 0, "An unsupported sign modified the document.");
    }

    private static void SingleState()
    {
        var graph = new GestureStateMachine();
        Require(graph.Validate() is not null, "An empty graph must not look complete.");
        var state = graph.AddState("Thumb up", "Thumb down", 80, 100);
        Require(state.LeftHoldMilliseconds == 200 && state.RightHoldMilliseconds == 200,
            "A new stage changed the established default hold for either hand.");
        Require(graph.StartStateId == state.Id && state.IsFinish && graph.Transitions.Count == 0,
            "The first state is not both the start and finish.");
        Valid(graph);
    }

    private static void OneHandChanges()
    {
        foreach (bool changeLeft in new[] { true, false })
        {
            var graph = new GestureStateMachine();
            var first = graph.AddState("Thumb up", "Open hand", 80, 80);
            var second = graph.AddState(changeLeft ? "Thumb down" : "Thumb up", changeLeft ? "Open hand" : "Closed fist", 80, 200);
            first.IsFinish = false;
            second.IsFinish = true;
            Require(graph.Connect(first.Id, second.Id), "Changing only one hand did not create a transition.");
            Valid(graph);
        }
        var branches = new GestureStateMachine();
        var start = branches.AddState("Closed fist", "Closed fist", 80, 80);
        var leftMatches = branches.AddState("Thumb up", "Thumb down", 80, 200);
        var rightDiffers = branches.AddState("Thumb up", "Open hand", 80, 320);
        start.IsFinish = false;
        leftMatches.IsFinish = rightDiffers.IsFinish = true;
        branches.Connect(start.Id, leftMatches.Id);
        branches.Connect(start.Id, rightDiffers.Id);
        Valid(branches);
    }

    private static void IncompleteHands()
    {
        foreach (var (left, right) in new (string?, string?)[] { (null, null), ("Thumb up", null), (null, "Thumb up") })
        {
            var graph = new GestureStateMachine();
            var first = graph.AddState(left, right, 80, 80);
            var second = graph.AddState(left, right, 80, 200);
            first.IsFinish = false;
            second.IsFinish = true;
            Require(graph.Connect(first.Id, second.Id), "An incomplete draft could not be connected for editing.");
            Require(graph.ValidateStructure() is null && graph.Validate() is not null,
                "Unset hands must remain a valid draft while preventing Accept.");
        }
    }

    private static void Capacity()
    {
        var graph = Chain(100);
        Valid(graph);
        Require(graph.States.Count == 100 && graph.Transitions.Count == 99, "The large sequence is incomplete.");
        var before = JsonSerializer.Serialize(graph);
        Throws<InvalidOperationException>(() => graph.AddState("Thumb up", "Thumb down", 0, 0));
        Require(JsonSerializer.Serialize(graph) == before, "Exceeding the limit changed the graph.");
    }

    private static void BranchesAndCycles()
    {
        var graph = new GestureStateMachine();
        var a = graph.AddState("Closed fist", "Open hand", 0, 0);
        var b = graph.AddState("Thumb up", "Open hand", 200, -100);
        var c = graph.AddState("Thumb down", "Open hand", 200, 100);
        var d = graph.AddState("Open hand", "Open hand", 400, 0);
        a.IsFinish = false;
        d.IsFinish = true;
        graph.Connect(a.Id, b.Id);
        graph.Connect(a.Id, c.Id);
        graph.Connect(b.Id, d.Id);
        graph.Connect(c.Id, d.Id);
        graph.Connect(b.Id, a.Id);
        Valid(graph);
        d.IsFinish = false;
        Require(graph.Validate() is not null, "A loop without a finish was accepted.");
    }

    private static void RejectAmbiguousTransitions()
    {
        var graph = new GestureStateMachine();
        var a = graph.AddState("Closed fist", "Open hand", 0, 0);
        var matching = graph.AddState("Closed fist", "Open hand", 100, 0);
        var b = graph.AddState("Thumb up", "Open hand", 200, 0);
        var duplicateSign = graph.AddState("Thumb up", "Open hand", 300, 0);
        Throws<InvalidOperationException>(() => graph.Connect(a.Id, a.Id));
        Throws<InvalidOperationException>(() => graph.Connect(a.Id, matching.Id));
        Throws<ArgumentException>(() => graph.Connect(a.Id, Guid.NewGuid()));
        Require(graph.Connect(a.Id, b.Id), "A valid transition was rejected.");
        Require(!graph.Connect(a.Id, b.Id), "Repeating a transition should be a no-op.");
        Throws<InvalidOperationException>(() => graph.Connect(a.Id, duplicateSign.Id));
        Require(graph.Transitions.Count == 1, "An invalid connection changed the graph.");
        // Editing an existing node must not bypass the same rules.
        var chain = Chain(3);
        chain.States[1].LeftSign = chain.States[0].LeftSign;
        chain.States[1].RightSign = chain.States[0].RightSign;
        Require(chain.Validate() is not null, "Renaming a node bypassed the sign-change rule.");
    }

    private static void IncompleteGraphs()
    {
        InvalidMutation(graph => graph.StartStateId = null);
        InvalidMutation(graph => graph.StartStateId = Guid.NewGuid());
        InvalidMutation(graph => graph.States.ForEach(state => state.IsFinish = false));
        InvalidMutation(graph => graph.States[0].IsFinish = true);
        InvalidMutation(graph => graph.AddState("Open hand", "Open hand", 500, 500));
        InvalidMutation(graph => graph.Disconnect(graph.States[0].Id, graph.States[1].Id));
        var deadEnd = Chain(2);
        var branch = deadEnd.AddState("Open hand", "Open hand", 300, 200);
        deadEnd.Connect(deadEnd.States[0].Id, branch.Id);
        Require(deadEnd.Validate() is not null, "A reachable dead end without a finish was accepted.");
    }

    private static void CorruptGraphs()
    {
        InvalidMutation(graph => graph.Transitions.Add(new GestureTransition(graph.States[0].Id, Guid.NewGuid())));
        InvalidMutation(graph => graph.Transitions.Add(graph.Transitions[0]));
        InvalidMutation(graph => graph.States[1].Id = graph.States[0].Id);
        InvalidMutation(graph => graph.States[0].Id = Guid.Empty);
        InvalidMutation(graph => graph.States[0].LeftSign = "I love you");
        InvalidMutation(graph => graph.States[0].RightSign = "I love you");
        InvalidMutation(graph => graph.States[0].LeftSign = null);
        InvalidMutation(graph => graph.States[0].RightSign = null);
        InvalidMutation(graph => graph.States[0].X = float.NaN);
        InvalidMutation(graph => graph.States[0].Y = float.PositiveInfinity);
        InvalidMutation(graph => graph.States[0].X = GestureStateMachine.CoordinateLimit + 1);
        foreach (int hold in new[] { int.MinValue, 0, 10_001, int.MaxValue })
        {
            InvalidMutation(graph => graph.States[0].LeftHoldMilliseconds = hold);
            InvalidMutation(graph => graph.States[1].RightHoldMilliseconds = hold);
        }
        InvalidMutation(graph => graph.FormatVersion = 3);
        InvalidMutation(graph => graph.States = null!);
        InvalidMutation(graph => graph.Transitions = null!);
        var ambiguous = Chain(3);
        var same = ambiguous.AddState(ambiguous.States[1].LeftSign, ambiguous.States[1].RightSign, 700, 0);
        same.IsFinish = true;
        ambiguous.Transitions.Add(new GestureTransition(ambiguous.States[0].Id, same.Id));
        Require(ambiguous.Validate() is not null, "A saved ambiguous branch was accepted.");
        var graph = new GestureStateMachine();
        Throws<ArgumentOutOfRangeException>(() => graph.AddState("Thumb up", "Thumb down", float.NaN, 0));
        Require(graph.States.Count == 0, "An invalid position modified the graph.");
    }

    private static void TimeLimits()
    {
        foreach (var limit in new[] { 0.1, 5d, 300d })
        {
            var graph = Chain(1);
            graph.TimeWindowSeconds = limit;
            Valid(graph);
        }
        foreach (var limit in new[] { 0, -1, 0.09, 300.01, double.NaN, double.PositiveInfinity })
            InvalidMutation(graph => graph.TimeWindowSeconds = limit);
    }

    private static void Removal()
    {
        var graph = Chain(3);
        var removed = graph.States[1].Id;
        Require(graph.RemoveState(removed), "The requested node was not removed.");
        Require(graph.Transitions.Count == 0 && graph.States.All(state => state.Id != removed), "Removal left dangling links.");
        Require(!graph.RemoveState(removed), "Removing an absent node did not remain a no-op.");
        graph.RemoveState(graph.StartStateId!.Value);
        Require(graph.StartStateId is null && graph.Validate() is not null, "Removing the start silently selected another start.");
        var linked = Chain(2);
        Require(linked.Disconnect(linked.States[0].Id, linked.States[1].Id), "Unlink failed.");
        Require(!linked.Disconnect(linked.States[0].Id, linked.States[1].Id), "Unlinking a missing edge should be a no-op.");
    }

    private static void IndependentClone()
    {
        var original = Chain(3);
        var before = JsonSerializer.Serialize(original);
        var clone = original.Clone();
        clone.States[0].LeftSign = "Open hand";
        clone.States[0].RightSign = "Closed fist";
        clone.States[0].LeftHoldMilliseconds = 50;
        clone.States[1].RightHoldMilliseconds = 1000;
        clone.States[1].X += 123;
        clone.States[2].IsFinish = false;
        clone.StartStateId = clone.States[1].Id;
        clone.TimeWindowSeconds = 22;
        clone.Transitions.Clear();
        clone.States.RemoveAt(2);
        Require(JsonSerializer.Serialize(original) == before, "Editing a draft changed the original document.");
    }

    private static void RoundTrip(string directory)
    {
        var store = Store(directory);
        var graph = Chain(100);
        graph.TimeWindowSeconds = 42.5;
        graph.WaitWhileOpeningPoseHeld = true;
        Require(graph.Clone().WaitWhileOpeningPoseHeld, "Cloning dropped the enabled opening wait.");
        graph.States[10].X = -120;
        graph.States[20].Y = 340.25f;
        for (int index = 0; index < graph.States.Count; index++)
        {
            graph.States[index].LeftHoldMilliseconds = index + 1;
            graph.States[index].RightHoldMilliseconds = 10_000 - index;
        }
        store.Save(graph);
        Require(JsonSerializer.Serialize(store.Load()) == JsonSerializer.Serialize(graph), "A round trip lost diagram information.");
        graph.TimeWindowSeconds = 25.5;
        store.Save(graph);
        Require(store.Load().TimeWindowSeconds == 25.5, "The previous snapshot was loaded instead of the newest accepted design.");
    }

    private static void OlderPairedHolds(string directory)
    {
        var graph = Chain(3);
        var document = JsonNode.Parse(JsonSerializer.Serialize(graph))!;
        document.AsObject().Remove("WaitWhileOpeningPoseHeld");
        foreach (var state in document["States"]!.AsArray())
        {
            state!.AsObject().Remove("LeftHoldMilliseconds");
            state.AsObject().Remove("RightHoldMilliseconds");
        }
        var store = Store(directory);
        WriteEnvelope(store.BasePath + ".slot-a", document.ToJsonString());
        byte[] before = File.ReadAllBytes(store.BasePath + ".slot-a");
        var loaded = store.Load();
        Require(!loaded.WaitWhileOpeningPoseHeld, "An older diagram silently opted into a different deadline.");
        Require(loaded.States.All(state => state.LeftHoldMilliseconds == 200 && state.RightHoldMilliseconds == 200),
            "An older paired diagram lost the previous 200 ms hold behavior.");
        Require(File.ReadAllBytes(store.BasePath + ".slot-a").SequenceEqual(before), "Loading default holds rewrote the old diagram.");
    }

    private static void InvalidSave(string directory)
    {
        var store = Store(directory);
        var invalid = new GestureStateMachine();
        Throws<InvalidOperationException>(() => store.Save(invalid));
        Require(!Directory.Exists(directory), "Rejecting an invalid first save created a folder.");
        store.Save(Chain(2));
        var before = Directory.GetFiles(directory).ToDictionary(path => path, File.ReadAllBytes);
        Throws<InvalidOperationException>(() => store.Save(invalid));
        Require(Directory.GetFiles(directory).Length == before.Count &&
            before.All(pair => File.ReadAllBytes(pair.Key).SequenceEqual(pair.Value)), "Rejecting an invalid save changed configuration files.");
    }

    private static void Recovery(string directory)
    {
        var store = Store(directory);
        var graph = Chain(3);
        graph.TimeWindowSeconds = 5;
        store.Save(graph);
        graph.TimeWindowSeconds = 9;
        store.Save(graph);
        File.WriteAllText(store.BasePath + ".slot-b", "{\"Revision\":2,");
        Require(store.Load().TimeWindowSeconds == 5, "An interrupted newest write did not recover the last intact design.");
        graph.TimeWindowSeconds = 12;
        store.Save(graph);
        Require(store.Load().TimeWindowSeconds == 12, "Accept could not replace an interrupted snapshot.");
    }

    private static void Checksum(string directory)
    {
        var store = Store(directory);
        store.Save(Chain(2));
        var path = store.BasePath + ".slot-a";
        var original = File.ReadAllText(path);
        var changed = original.Replace("Thumb up", "Open hand", StringComparison.Ordinal);
        Require(changed != original, "Checksum fixture did not modify its payload.");
        File.WriteAllText(path, changed);
        Throws<InvalidDataException>(() => store.Load());
    }

    private static void CorruptOnly(string directory)
    {
        Directory.CreateDirectory(directory);
        var store = Store(directory);
        var path = store.BasePath + ".slot-a";
        const string corrupt = "not a valid saved design";
        File.WriteAllText(path, corrupt);
        Throws<InvalidDataException>(() => store.Load());
        Require(File.ReadAllText(path) == corrupt, "Load rewrote an unreadable saved design.");
    }

    private static void EmptyStore(string directory)
    {
        var graph = Store(directory).Load();
        Require(graph.States.Count == 0 && graph.StartStateId is null && !Directory.Exists(directory),
            "Opening a new editor created files or invented a gesture.");
    }

    private static void Oversized(string directory)
    {
        Directory.CreateDirectory(directory);
        var store = Store(directory);
        File.WriteAllBytes(store.BasePath + ".slot-a", new byte[1_048_577]);
        Throws<InvalidDataException>(() => store.Load());
    }

    private static void PermanentSnapshots(string directory)
    {
        var store = Store(directory);
        var graph = Chain(2);
        for (int index = 0; index < 12; index++)
        {
            graph.TimeWindowSeconds = 2 + index;
            store.Save(graph);
            Require(store.Load().TimeWindowSeconds == 2 + index, "A later accepted edit did not round trip.");
        }
        Require(Directory.GetDirectories(directory).Length == 0, "Saving created a temporary folder.");
        Require(Directory.GetFiles(directory).OrderBy(path => path, StringComparer.Ordinal).SequenceEqual(
            new[] { store.BasePath + ".slot-a", store.BasePath + ".slot-b" }), "Saving created files outside the two permanent snapshots.");
    }

    private static void LegacyMigration(string directory)
    {
        var original = Chain(4);
        original.TimeWindowSeconds = 12.5;
        for (int index = 0; index < original.States.Count; index++)
        {
            original.States[index].X = 600 - index * 150;
            original.States[index].Y = -120 + index * 20;
        }
        var store = Store(directory);
        var originalFile = store.BasePath + ".slot-a";
        WriteEnvelope(originalFile, LegacyPayload(original), revision: 7);
        var originalBytes = File.ReadAllBytes(originalFile);
        var loaded = store.Load();
        Require(loaded.FormatVersion == 2 && loaded.MigrationNotice is not null,
            "A legacy design did not produce an explicit paired-hand migration notice.");
        Require(loaded.States.Select(state => state.Id).SequenceEqual(original.States.Select(state => state.Id)) &&
            loaded.States.Select(state => state.LeftSign).SequenceEqual(original.States.Select(state => state.LeftSign)) &&
            loaded.States.All(state => state.RightSign is null), "Migration changed IDs or assumed a right-hand sign.");
        Require(loaded.States.All(state => state.LeftHoldMilliseconds == 200 && state.RightHoldMilliseconds == 200),
            "Migrating a one-hand diagram changed its established hold duration.");
        Require(loaded.Transitions.SequenceEqual(original.Transitions) && loaded.StartStateId == original.StartStateId &&
            loaded.TimeWindowSeconds == original.TimeWindowSeconds &&
            loaded.States.Select(state => state.IsFinish).SequenceEqual(original.States.Select(state => state.IsFinish)),
            "Migration changed the graph's timing, topology or start/finish markers.");
        Require(loaded.States.Select((state, index) => state.X == 80 && state.Y == 80 + index * 120).All(value => value),
            "Legacy stages were not normalized into shared vertical rows.");
        Require(loaded.ValidateStructure() is null && loaded.Validate() is not null,
            "A migrated draft must be editable but require right-hand choices before Accept.");
        Throws<InvalidOperationException>(() => store.Save(loaded));
        Require(Directory.GetFiles(directory).Length == 1 && File.ReadAllBytes(originalFile).SequenceEqual(originalBytes),
            "Loading or rejecting an incomplete migration rewrote the saved design.");
        var draft = loaded.Clone();
        Require(draft.MigrationNotice == loaded.MigrationNotice, "The editor draft lost its migration notice.");
        draft.States[0].RightSign = "Open hand";
        Require(loaded.States[0].RightSign is null, "Editing the migrated draft changed the loaded snapshot.");
        foreach (var state in draft.States) state.RightSign = "Open hand";
        Valid(draft);
        store.Save(draft);
        var accepted = store.Load();
        Require(accepted.FormatVersion == 2 && accepted.MigrationNotice is null && accepted.States.All(state => state.RightSign == "Open hand"),
            "The completed paired design was not saved as the current format.");
        Require(File.ReadAllBytes(originalFile).SequenceEqual(originalBytes), "Accept overwrote the newest legacy backup instead of the older slot.");
        using var savedJson = JsonDocument.Parse(JsonSerializer.Serialize(accepted));
        Require(!savedJson.RootElement.TryGetProperty("MigrationNotice", out _) &&
            savedJson.RootElement.GetProperty("States").EnumerateArray().All(state =>
                state.TryGetProperty("LeftSign", out _) && state.TryGetProperty("RightSign", out _) && !state.TryGetProperty("Sign", out _)),
            "The paired format retained obsolete sign fields or persisted a stale migration notice.");
    }

    private static void InvalidLegacy(string directory)
    {
        var store = Store(directory);
        var matching = Chain(3);
        matching.States[1].LeftSign = matching.States[0].LeftSign;
        var badSign = Chain(3);
        badSign.States[1].LeftSign = "I love you";
        var dangling = Chain(3);
        dangling.Transitions.Add(new GestureTransition(dangling.States[0].Id, Guid.NewGuid()));
        foreach (var graph in new[] { matching, badSign, dangling })
        {
            var path = store.BasePath + ".slot-a";
            WriteEnvelope(path, LegacyPayload(graph));
            var original = File.ReadAllBytes(path);
            Throws<InvalidDataException>(() => store.Load());
            Require(File.ReadAllBytes(path).SequenceEqual(original), "A rejected legacy payload was overwritten.");
        }
    }

    private static void InvalidCurrentFormat(string directory)
    {
        var store = Store(directory);
        var unsupported = Chain(2);
        unsupported.FormatVersion = 3;
        var incomplete = Chain(2);
        incomplete.States[1].RightSign = null;
        foreach (var payload in new[] { JsonSerializer.Serialize(unsupported), JsonSerializer.Serialize(incomplete), "{}" })
        {
            WriteEnvelope(store.BasePath + ".slot-a", payload);
            Throws<InvalidDataException>(() => store.Load());
        }
    }

    private static string LegacyPayload(GestureStateMachine graph) => JsonSerializer.Serialize(new
    {
        FormatVersion = 1,
        graph.TimeWindowSeconds,
        graph.StartStateId,
        States = graph.States.Select(state => new { state.Id, Sign = state.LeftSign, state.X, state.Y, state.IsFinish }).ToArray(),
        graph.Transitions
    });

    private static void WriteEnvelope(string path, string payload, long revision = 1)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        File.WriteAllText(path, JsonSerializer.Serialize(new { Revision = revision, Payload = payload, Sha256 = hash }));
    }

    private static GestureStateMachineStore Store(string directory) => new(Path.Combine(directory, "move-window.gesture.json"));

    private static GestureStateMachine Chain(int count)
    {
        var graph = new GestureStateMachine();
        // The signs that suit both hands: a hand frame belongs to one.
        var signs = GestureStateMachine.Signs.Where(sign => GestureHandCondition.Suits(sign, false) && GestureHandCondition.Suits(sign, true)).ToArray();
        for (int index = 0; index < count; index++)
        {
            var state = graph.AddState(signs[index % signs.Length], signs[(index + 1) % signs.Length], 80, index * 120 + 80);
            state.IsFinish = index == count - 1;
            if (index > 0) graph.Connect(graph.States[index - 1].Id, state.Id);
        }
        return graph;
    }

    private static void InvalidMutation(Action<GestureStateMachine> mutate)
    {
        var graph = Chain(3);
        mutate(graph);
        Require(graph.Validate() is not null, "An invalid diagram was accepted.");
    }

    private static void Valid(GestureStateMachine graph) => Require(graph.Validate() is null, graph.Validate() ?? "");

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
