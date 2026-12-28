// Tlachihuani — Angela López Mendoza · XAIHT
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HandGI.App;

/// <summary>A paired-hand state machine shared by the editor and temporal gesture recognizer.</summary>
internal sealed class GestureStateMachine
{
    public GestureStateMachine() { }
    internal const int MaxStates = 100;
    internal const double MinimumSeconds = 0.1;
    internal const double MaximumSeconds = 300;
    internal const float CoordinateLimit = 100_000;
    /// <summary>
    /// How long a sign may disappear without unlocking. Every stage also needs this much
    /// steady sign before its own hold starts counting. One missed camera frame already
    /// lasts about 33 ms; in Angela's 8 December videos the classifier lost a held sign for
    /// 32–128 ms, while her holds lasted 560 ms or more. 150 ms bridges all of those gaps.
    /// </summary>
    internal const int DefaultLockMilliseconds = 150;
    internal const int MaximumLockMilliseconds = 5_000;
    internal static IReadOnlyList<string> Signs { get; } = Array.AsReadOnly(new[]
    {
        "Peace and love", "Thumb up", "Thumb down", "Closed fist", "Open hand", GestureHandCondition.BackOfHand,
        GestureHandCondition.ClawOpen, GestureHandCondition.ClawClosed,
        GestureHandCondition.FrontLeftFrame, GestureHandCondition.BackLeftFrame,
        GestureHandCondition.FrontRightFrame, GestureHandCondition.BackRightFrame,
        GestureHandCondition.LeftTiltedPalm, GestureHandCondition.RightTiltedPalm,
        GestureHandCondition.LeftTiltedBack, GestureHandCondition.RightTiltedBack,
        GestureHandCondition.LeftSideHand, GestureHandCondition.RightSideHand,
        GestureHandCondition.LeftPalmUp, GestureHandCondition.LeftPalmDown,
        GestureHandCondition.RightPalmUp, GestureHandCondition.RightPalmDown
    });
    internal static IReadOnlyList<string> HandConditions { get; } = Array.AsReadOnly(
        Signs.Concat([GestureHandCondition.Present, GestureHandCondition.NotPresent, GestureHandCondition.Indifferent]).ToArray());
    /// <summary>The choices for one hand: omit signs specific to the other anatomical hand.</summary>
    internal static IReadOnlyList<string> ConditionsFor(bool rightHand) =>
        HandConditions.Where(condition => GestureHandCondition.Suits(condition, rightHand)).ToArray();

    public int FormatVersion { get; set; } = 2;
    /// <summary>Time allowed for moving between signs. Holding a sign never uses it up.</summary>
    public double TimeWindowSeconds { get; set; } = 5;
    public int LockMilliseconds { get; set; } = DefaultLockMilliseconds;
    /// <summary>Kept so older files load unchanged. Every stage now pauses the timer while held.</summary>
    public bool WaitWhileOpeningPoseHeld { get; set; }
    public Guid? StartStateId { get; set; }
    public List<GestureState> States { get; set; } = [];
    public List<GestureTransition> Transitions { get; set; } = [];
    [JsonIgnore]
    public string? MigrationNotice { get; set; }

    internal GestureStateMachine Clone() => new()
    {
        FormatVersion = FormatVersion,
        TimeWindowSeconds = TimeWindowSeconds,
        LockMilliseconds = LockMilliseconds,
        WaitWhileOpeningPoseHeld = WaitWhileOpeningPoseHeld,
        StartStateId = StartStateId,
        MigrationNotice = MigrationNotice,
        States = States.Select(state => state.Clone()).ToList(),
        Transitions = Transitions.Select(edge => new GestureTransition(edge.From, edge.To)).ToList()
    };

    internal GestureState AddState(string? leftSign, string? rightSign, float x, float y)
    {
        if (States.Count >= MaxStates) throw new InvalidOperationException("A gesture can contain up to 100 states.");
        if (leftSign is not null && !GestureHandCondition.IsCondition(leftSign)) throw new ArgumentException("Choose a left-hand sign or condition from the list.", nameof(leftSign));
        if (rightSign is not null && !GestureHandCondition.IsCondition(rightSign)) throw new ArgumentException("Choose a right-hand sign or condition from the list.", nameof(rightSign));
        if (!GestureHandCondition.Suits(leftSign, rightHand: false)) throw new ArgumentException(WrongHand(leftSign!), nameof(leftSign));
        if (!GestureHandCondition.Suits(rightSign, rightHand: true)) throw new ArgumentException(WrongHand(rightSign!), nameof(rightSign));
        if (!ValidCoordinate(x) || !ValidCoordinate(y)) throw new ArgumentOutOfRangeException(nameof(x));
        var state = new GestureState { LeftSign = leftSign, RightSign = rightSign, X = x, Y = y, IsFinish = States.Count == 0 };
        if (States.Count == 0) StartStateId = state.Id;
        States.Add(state);
        return state;
    }

    internal bool RemoveState(Guid id)
    {
        if (States.RemoveAll(state => state.Id == id) == 0) return false;
        Transitions.RemoveAll(edge => edge.From == id || edge.To == id);
        if (StartStateId == id) StartStateId = null;
        return true;
    }

    internal bool Connect(Guid from, Guid to)
    {
        var source = States.FirstOrDefault(state => state.Id == from);
        var target = States.FirstOrDefault(state => state.Id == to);
        if (source is null || target is null) throw new ArgumentException("Both states must exist.");
        if (from == to) throw new InvalidOperationException("Connect two different states.");
        if (GestureHandCondition.Repeats(source, target))
            throw new InvalidOperationException("These stages can match the same hands. Require a different sign or presence in at least one hand between stages.");
        if (Transitions.Any(edge => edge.From == from && edge.To == to)) return false;
        if (Transitions.Any(edge => edge.From == from && States.Any(state => state.Id == edge.To && GestureHandCondition.Overlaps(state, target))))
            throw new InvalidOperationException("These branches can match the same hands. Choose non-overlapping signs or conditions for each branch.");
        Transitions.Add(new GestureTransition(from, to));
        return true;
    }

    internal bool Disconnect(Guid from, Guid to) => Transitions.RemoveAll(edge => edge.From == from && edge.To == to) > 0;

    /// <summary>Returns the first problem to fix, or null for a complete, unambiguous graph.</summary>
    internal string? Validate()
    {
        var structure = ValidateStructure();
        if (structure is not null) return structure;
        if (States.Count == 0) return "Add a stage to start designing your gesture.";
        if (States.Any(state => !state.HasSigns)) return "Choose a sign or condition for both the left and right hand in every stage.";
        if (StartStateId is not Guid start || !States.Any(state => state.Id == start))
            return "Choose a start state.";
        if (!States.Any(state => state.IsFinish)) return "Choose at least one finish state.";
        if (States.Any(state => state.IsFinish && Transitions.Any(edge => edge.From == state.Id)))
            return "A finish state ends the gesture. Remove its outgoing transitions or turn off Finish state.";
        if (States.Any(state => (state.HasLock || state.HasModifier) && !state.IsFinish))
            return "Lock holds what the gesture grabbed after it finishes. Tick Lock only in a finish stage.";
        if (States.Select(GestureHandCondition.LockProblem).FirstOrDefault(problem => problem is not null) is string locks) return locks;

        var reachable = Walk([start], reverse: false);
        if (reachable.Count != States.Count) return "Connect every state to the start, or remove the unused states.";
        var finishing = Walk(States.Where(state => state.IsFinish).Select(state => state.Id), reverse: true);
        if (finishing.Count != States.Count) return "Every state needs a path to a finish state.";

        // Absence or presence may prepare a gesture, but no completion path may skip all actual signs.
        var nodes = States.ToDictionary(state => state.Id);
        var passive = new Queue<Guid>(); passive.Enqueue(start);
        var visited = new HashSet<Guid>();
        while (passive.TryDequeue(out var id))
        {
            if (!visited.Add(id)) continue;
            var state = nodes[id];
            if (GestureHandCondition.IsSign(state.LeftSign) || GestureHandCondition.IsSign(state.RightSign)) continue;
            if (state.IsFinish) return "Every path to a finish stage must include a recognized sign in at least one hand. Present, Not present and Indifferent alone cannot trigger an action.";
            foreach (var edge in Transitions.Where(edge => edge.From == id)) passive.Enqueue(edge.To);
        }
        return null;
    }

    // Also used for bounded, defensive deserialization. Incomplete diagrams stay in the editor;
    // persistence accepts only a complete graph through Validate().
    internal string? ValidateStructure()
    {
        if (FormatVersion != 2) return "This gesture was saved by an unsupported editor version.";
        if (!double.IsFinite(TimeWindowSeconds) || TimeWindowSeconds is < MinimumSeconds or > MaximumSeconds)
            return "Set a time limit between 0.1 and 300 seconds.";
        if (LockMilliseconds is < 0 or > MaximumLockMilliseconds)
            return "Set the lock time between 0 and 5,000 milliseconds.";
        if (States is null || Transitions is null) return "The saved gesture is missing its states or transitions.";
        if (States.Count > MaxStates) return "A gesture can contain up to 100 states.";
        if (Transitions.Count > MaxStates * (HandConditions.Count * HandConditions.Count - 1)) return "The gesture contains too many transitions.";

        var nodes = new Dictionary<Guid, GestureState>();
        foreach (var state in States)
        {
            if (state is null || state.Id == Guid.Empty || !nodes.TryAdd(state.Id, state))
                return "Every state needs its own valid identifier.";
            if (state.LeftSign is not null && !GestureHandCondition.IsCondition(state.LeftSign) ||
                state.RightSign is not null && !GestureHandCondition.IsCondition(state.RightSign)) return "Every hand must use a sign or condition from the list.";
            if (!GestureHandCondition.Suits(state.LeftSign, rightHand: false)) return WrongHand(state.LeftSign!);
            if (!GestureHandCondition.Suits(state.RightSign, rightHand: true)) return WrongHand(state.RightSign!);
            if (state.LeftHoldMilliseconds is < 1 or > 10_000 || state.RightHoldMilliseconds is < 1 or > 10_000)
                return "Set each hand's stage hold between 1 and 10,000 milliseconds.";
            if (state.LeftMotion != GestureMotionSettings.Default && state.LeftMotion.Validate() is string left)
                return $"Left hand: {left}";
            if (state.RightMotion != GestureMotionSettings.Default && state.RightMotion.Validate() is string right)
                return $"Right hand: {right}";
            if (!Enum.IsDefined(state.LeftModifier) || !Enum.IsDefined(state.RightModifier))
                return "Choose Alt, Ctrl or no key lock.";
            if (state.HasModifier)
            {
                if (state.HasLock || state.LeftModifier != GestureModifier.None && state.RightModifier != GestureModifier.None)
                    return "Hold one key with one hand. Clear other locks in this stage.";
                if (!GestureHandCondition.NeedsHand(state.LeftModifier != GestureModifier.None ? state.LeftSign : state.RightSign))
                    return "A key lock needs a sign or Present. Indifferent and Not present cannot hold a key.";
            }
            if (state.LeftLock && !GestureHandCondition.IsSign(state.LeftSign) || state.RightLock && !GestureHandCondition.IsSign(state.RightSign))
                return "Lock needs a hand sign to hold. Present, Not present and Indifferent cannot lock.";
            if (!ValidCoordinate(state.X) || !ValidCoordinate(state.Y)) return "A state has an invalid position.";
        }
        var links = new HashSet<(Guid From, Guid To)>();
        var choices = new Dictionary<Guid, List<GestureState>>();
        foreach (var edge in Transitions)
        {
            if (edge is null || !nodes.TryGetValue(edge.From, out var from) || !nodes.TryGetValue(edge.To, out var to))
                return "Every transition must connect two existing states.";
            if (edge.From == edge.To) return "Connect two different states.";
            if (GestureHandCondition.Repeats(from, to)) return "Consecutive stages must require a different sign or presence in at least one hand; Indifferent cannot create a change by itself, a sign already shows that the hand is present, and an open hand also shows Claw open.";
            if (!links.Add((edge.From, edge.To))) return "Remove the repeated transition between these states.";
            if (!choices.TryGetValue(edge.From, out var destinations)) choices[edge.From] = destinations = [];
            if (destinations.Any(other => GestureHandCondition.Overlaps(other, to)))
                return "Each branch must have non-overlapping hand conditions. Indifferent also matches specific signs and Not present; Present also matches every sign; Claw open also matches Open hand.";
            destinations.Add(to);
        }
        return null;
    }

    private HashSet<Guid> Walk(IEnumerable<Guid> seeds, bool reverse)
    {
        var seen = new HashSet<Guid>(seeds);
        var queue = new Queue<Guid>(seen);
        while (queue.TryDequeue(out var current))
        {
            foreach (var edge in Transitions)
            {
                if ((reverse ? edge.To : edge.From) != current) continue;
                var next = reverse ? edge.From : edge.To;
                if (seen.Add(next)) queue.Enqueue(next);
            }
        }
        return seen;
    }

    private static string WrongHand(string sign) =>
        $"{sign} is a {(GestureHandCondition.Suits(sign, rightHand: true) ? "right" : "left")}-hand sign. Choose it for that hand.";

    private static bool ValidCoordinate(float value) => float.IsFinite(value) && Math.Abs(value) <= CoordinateLimit;
}

internal sealed class GestureState
{
    public GestureState() { }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? LeftSign { get; set; }
    public string? RightSign { get; set; }
    public int LeftHoldMilliseconds { get; set; } = GestureRuntime.DwellMilliseconds;
    public int RightHoldMilliseconds { get; set; } = GestureRuntime.DwellMilliseconds;
    // Omit unchanged defaults. Existing release captures must still round-trip field for field.
    [JsonPropertyName("LeftMotion"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GestureMotionSettings? SavedLeftMotion { get; set; }
    [JsonPropertyName("RightMotion"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GestureMotionSettings? SavedRightMotion { get; set; }
    [JsonIgnore]
    public GestureMotionSettings LeftMotion
    {
        get => SavedLeftMotion ?? GestureMotionSettings.Default;
        set => SavedLeftMotion = value == GestureMotionSettings.Default ? null : value;
    }
    [JsonIgnore]
    public GestureMotionSettings RightMotion
    {
        get => SavedRightMotion ?? GestureMotionSettings.Default;
        set => SavedRightMotion = value == GestureMotionSettings.Default ? null : value;
    }
    public float X { get; set; }
    public float Y { get; set; }
    public bool IsFinish { get; set; }
    /// <summary>
    /// Lock, per hand sign: once the gesture finishes on this stage, this hand's sign holds what the
    /// gesture grabbed (with Move window or Resize window, the window) until the hand releases the sign. Files saved
    /// before Lock existed load with both locks off. A lock is written only when it is on, so a
    /// gesture without Lock saves exactly as it did before Lock existed: the release settings file
    /// and its first-run check compare every gesture field by field.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool LeftLock { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool RightLock { get; set; }

    // Omit empty key bindings so older gesture snapshots and their checksums remain valid.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public GestureModifier LeftModifier { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public GestureModifier RightModifier { get; set; }
    internal bool HasModifier => LeftModifier != GestureModifier.None || RightModifier != GestureModifier.None;

    [JsonIgnore]
    public bool HasSigns => LeftSign is not null && RightSign is not null;
    [JsonIgnore]
    internal bool HasLock => LeftLock || RightLock;
    internal int RequiredHoldMilliseconds => Math.Max(
        LeftSign == GestureHandCondition.Indifferent ? 0 : LeftHoldMilliseconds,
        RightSign == GestureHandCondition.Indifferent ? 0 : RightHoldMilliseconds);
    internal bool SameSignsAs(GestureState other)
        => HasSigns && other.HasSigns && LeftSign == other.LeftSign && RightSign == other.RightSign;
    internal GestureState Clone() => new()
    {
        Id = Id, LeftSign = LeftSign, RightSign = RightSign,
        LeftMotion = LeftMotion, RightMotion = RightMotion,
        LeftHoldMilliseconds = LeftHoldMilliseconds, RightHoldMilliseconds = RightHoldMilliseconds,
        X = X, Y = Y, IsFinish = IsFinish, LeftLock = LeftLock, RightLock = RightLock,
        LeftModifier = LeftModifier, RightModifier = RightModifier
    };
}

internal sealed record GestureTransition(Guid From, Guid To);

/// <summary>
/// Two permanent snapshots preserve the last accepted design if a write is interrupted. Nothing
/// is written while editing or cancelling, and serialization uses memory rather than scratch files.
/// </summary>
internal sealed class GestureStateMachineStore
{
    private const int MaximumFileBytes = 1_048_576;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    internal string BasePath { get; }

    internal GestureStateMachineStore(string? path = null)
        => BasePath = Path.GetFullPath(path ?? Path.Combine(AppPaths.DataRoot, "move-window.gesture.json"));

    internal GestureStateMachine Load()
    {
        var first = ReadSlot(0);
        var second = ReadSlot(1);
        var newest = Newest(first, second);
        if (newest is not null) return newest.Document;
        if (!first.Exists && !second.Exists) return new GestureStateMachine();
        throw new InvalidDataException("The saved gesture could not be read. Its files have been kept; create a new design to replace it.");
    }

    internal void Save(GestureStateMachine document)
    {
        var problem = document.Validate();
        if (problem is not null) throw new InvalidOperationException(problem);
        var first = ReadSlot(0);
        var second = ReadSlot(1);
        var newest = Newest(first, second);
        var revision = checked((newest?.Revision ?? 0) + 1);
        // Replace only the older (or absent) snapshot. The newest valid one remains untouched.
        var slot = newest is null ? 0 : 1 - newest.Index;
        var payload = JsonSerializer.Serialize(document);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new SnapshotFile(revision, payload, hash), Json);
        if (bytes.Length > MaximumFileBytes) throw new InvalidDataException("This gesture is too large to save.");
        Directory.CreateDirectory(Path.GetDirectoryName(BasePath)!);
        using var stream = new FileStream(SlotPath(slot), FileMode.Create, FileAccess.Write, FileShare.Read,
            bufferSize: 4096, FileOptions.WriteThrough);
        stream.Write(bytes);
        stream.Flush(flushToDisk: true);
    }

    private string SlotPath(int index) => BasePath + (index == 0 ? ".slot-a" : ".slot-b");

    private Slot ReadSlot(int index)
    {
        byte[] bytes;
        try
        {
            using var stream = new FileStream(SlotPath(index), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (stream.Length is <= 0 or > MaximumFileBytes) return new Slot(true, null);
            bytes = new byte[(int)stream.Length];
            stream.ReadExactly(bytes);
        }
        catch (FileNotFoundException) { return new Slot(false, null); }
        catch (DirectoryNotFoundException) { return new Slot(false, null); }
        catch (EndOfStreamException) { return new Slot(true, null); }

        try
        {
            var saved = JsonSerializer.Deserialize<SnapshotFile>(bytes);
            if (saved is null || saved.Revision <= 0 || saved.Payload is null || saved.Sha256 is null)
                return new Slot(true, null);
            var actualHash = SHA256.HashData(Encoding.UTF8.GetBytes(saved.Payload));
            if (!CryptographicOperations.FixedTimeEquals(actualHash, Convert.FromHexString(saved.Sha256)))
                return new Slot(true, null);
            var document = ReadDocument(saved.Payload);
            if (document is null) return new Slot(true, null);
            return new Slot(true, new Snapshot(index, saved.Revision, document));
        }
        catch (JsonException) { return new Slot(true, null); }
        catch (FormatException) { return new Slot(true, null); }
    }

    private static GestureStateMachine? ReadDocument(string payload)
    {
        using var json = JsonDocument.Parse(payload);
        if (json.RootElement.ValueKind != JsonValueKind.Object ||
            !json.RootElement.TryGetProperty("FormatVersion", out var versionValue) ||
            versionValue.ValueKind != JsonValueKind.Number || !versionValue.TryGetInt32(out int version)) return null;
        if (version == 2)
        {
            var current = JsonSerializer.Deserialize<GestureStateMachine>(payload);
            return current?.Validate() is null ? current : null;
        }
        if (version != 1) return null;

        var legacy = JsonSerializer.Deserialize<LegacyDocument>(payload);
        if (legacy?.States is null || legacy.Transitions is null || legacy.States.Count > GestureStateMachine.MaxStates ||
            legacy.States.Any(state => state is null || state.Sign is null || !GestureStateMachine.Signs.Contains(state.Sign))) return null;
        // Validate the old one-hand graph before migration. Matching the temporary right-hand
        // value to the old sign preserves the old sign-change and branch-uniqueness rules.
        var migrated = new GestureStateMachine
        {
            TimeWindowSeconds = legacy.TimeWindowSeconds,
            StartStateId = legacy.StartStateId,
            States = legacy.States.Select(state => new GestureState
            {
                Id = state.Id, LeftSign = state.Sign, RightSign = state.Sign,
                X = state.X, Y = state.Y, IsFinish = state.IsFinish
            }).ToList(),
            Transitions = legacy.Transitions
        };
        if (migrated.Validate() is not null) return null;
        for (int index = 0; index < migrated.States.Count; index++)
        {
            var state = migrated.States[index];
            state.RightSign = null;
            state.X = 80;
            state.Y = 80 + index * 120;
        }
        migrated.MigrationNotice = "Your earlier one-hand design is shown in Left hand. Choose a Right hand sign for every stage before accepting it. Your saved design has not been changed.";
        return migrated;
    }

    private static Snapshot? Newest(Slot first, Slot second)
        => first.Value is null ? second.Value
            : second.Value is null || first.Value.Revision >= second.Value.Revision ? first.Value : second.Value;

    private sealed record SnapshotFile(long Revision, string Payload, string Sha256);
    private sealed record Snapshot(int Index, long Revision, GestureStateMachine Document);
    private sealed record Slot(bool Exists, Snapshot? Value);

    private sealed class LegacyDocument
    {
        public LegacyDocument() { }
        public double TimeWindowSeconds { get; set; }
        public Guid? StartStateId { get; set; }
        public List<LegacyState>? States { get; set; }
        public List<GestureTransition>? Transitions { get; set; }
    }

    private sealed class LegacyState
    {
        public LegacyState() { }
        public Guid Id { get; set; }
        public string? Sign { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public bool IsFinish { get; set; }
    }
}
