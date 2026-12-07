// Tlachihuani — Angela López Mendoza · XAIHT
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace HandGI.App;

internal enum GestureDesktopAction
{
    None, MoveWindow, CloseWindow, MinimizeWindow, MaximizeWindow, RestoreWindow, OpenStart
}

internal sealed record GestureLibrarySummary(Guid Id, string Name, bool Enabled, GestureDesktopAction Action, int StageCount);

internal sealed class GestureDefinition
{
    public GestureDefinition() { }
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "New gesture";
    public bool Enabled { get; set; }
    public GestureDesktopAction Action { get; set; }
    public float MinimumConfidence { get; set; } = GestureRuntime.DefaultMinimumConfidence;
    public GestureStateMachine Sequence { get; set; } = new();

    internal GestureDefinition Clone() => new()
    {
        Id = Id, Name = Name, Enabled = Enabled, Action = Action, MinimumConfidence = MinimumConfidence,
        Sequence = Sequence.Clone()
    };
}

/// <summary>
/// Accepted gesture definitions. A failed write leaves both the published in-memory library and
/// the newest valid on-disk snapshot unchanged. The older of two permanent snapshots is replaced;
/// serialization happens in memory and does not create temporary files.
/// </summary>
internal sealed class GestureLibrary
{
    internal const int MaximumGestures = 1000;
    internal const int MaximumNameLength = 80;
    private const int MaximumLibraryBytes = 64 * 1024 * 1024;
    private const int MaximumImportBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, MaxDepth = 32 };
    private readonly object gate = new();
    private List<GestureDefinition> items = [];
    private long revision;
    private int latestSlot = -1;
    internal string BasePath { get; }
    internal string? LastLoadProblem { get; private set; }
    internal event Action? Changed;
    internal IReadOnlyList<GestureDefinition> Items
    { get { lock (gate) return items.Select(item => item.Clone()).ToArray(); } }
    internal IReadOnlyList<GestureLibrarySummary> Summaries
    { get { lock (gate) return items.Select(item => new GestureLibrarySummary(item.Id, item.Name, item.Enabled, item.Action, item.Sequence.States.Count)).ToArray(); } }

    internal GestureLibrary(string? path = null)
    {
        BasePath = Path.GetFullPath(path ?? Path.Combine(AppPaths.DataRoot, "gestures.library.json"));
        try
        {
            var first = ReadSlot(0);
            var second = ReadSlot(1);
            var newest = first.Value is null ? second.Value : second.Value is null || first.Value.Revision >= second.Value.Revision ? first.Value : second.Value;
            if (newest is not null)
            {
                items = newest.Items; revision = newest.Revision; latestSlot = newest.Index;
                if (first.Exists && first.Value is null || second.Exists && second.Value is null)
                    LastLoadProblem = "Recovered the last complete gesture library. An interrupted or damaged snapshot was ignored.";
                return;
            }
            if (first.Exists || second.Exists)
            {
                LastLoadProblem = "The gesture library could not be read. Its files have been kept. No gestures are enabled.";
                return;
            }
            // Preserve the accepted single-diagram editor design without enabling an action.
            // Reading or cancelling the new editor never rewrites the legacy files.
            var legacy = new GestureStateMachineStore(Path.Combine(Path.GetDirectoryName(BasePath)!, "move-window.gesture.json")).Load();
            if (legacy.States.Count > 0)
            {
                items.Add(new GestureDefinition { Id = new Guid("586914cf-7a1d-4a38-a4fa-035fef313c1e"),
                    Name = "Move window", Action = GestureDesktopAction.MoveWindow, Enabled = false, Sequence = legacy });
                LastLoadProblem = legacy.MigrationNotice ?? "Your saved Move window sequence is available. Practice it before switching it on.";
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        { LastLoadProblem = "Could not read saved gestures. " + error.Message; }
    }

    internal GestureDefinition? Get(Guid id)
    { lock (gate) return items.FirstOrDefault(item => item.Id == id)?.Clone(); }

    internal bool ContainsName(string name, Guid? except = null)
    { lock (gate) return items.Any(item => item.Id != except && item.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase)); }

    internal static string Describe(GestureDesktopAction action) => action switch
    {
        GestureDesktopAction.MoveWindow => "Move window",
        GestureDesktopAction.CloseWindow => "Close window",
        GestureDesktopAction.MinimizeWindow => "Minimize window",
        GestureDesktopAction.MaximizeWindow => "Maximize window",
        GestureDesktopAction.RestoreWindow => "Restore window",
        GestureDesktopAction.OpenStart => "Open Start",
        _ => "Does nothing"
    };

    internal void Upsert(GestureDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        lock (gate)
        {
            var problem = ValidateDefinition(definition);
            if (problem is not null) throw new InvalidOperationException(problem);
            var next = items.Select(item => item.Clone()).ToList();
            var copy = definition.Clone(); copy.Name = copy.Name.Trim();
            int index = next.FindIndex(item => item.Id == copy.Id);
            if (index < 0) next.Add(copy); else next[index] = copy;
            Save(next);
        }
        Changed?.Invoke();
    }

    internal void Remove(Guid id)
    {
        lock (gate)
        {
            var next = items.Where(item => item.Id != id).Select(item => item.Clone()).ToList();
            if (next.Count == items.Count) return;
            Save(next);
        }
        Changed?.Invoke();
    }

    internal void SetEnabled(Guid id, bool enabled)
    {
        var item = Get(id) ?? throw new InvalidOperationException("This gesture no longer exists.");
        item.Enabled = enabled; Upsert(item);
    }

    internal void SetAction(Guid id, GestureDesktopAction action)
    {
        var item = Get(id) ?? throw new InvalidOperationException("This gesture no longer exists.");
        item.Action = action;
        if (action == GestureDesktopAction.None) item.Enabled = false;
        Upsert(item);
    }

    internal GestureDefinition Duplicate(Guid id)
    {
        var copy = Get(id) ?? throw new InvalidOperationException("This gesture no longer exists.");
        copy.Id = Guid.NewGuid(); copy.Enabled = false;
        copy.Name = AvailableName(copy.Name + " copy");
        Upsert(copy); return copy.Clone();
    }

    internal string AvailableName(string preferred)
    {
        preferred = preferred.Trim();
        if (preferred.Length == 0) preferred = "New gesture";
        if (preferred.Length > MaximumNameLength - 6) preferred = preferred[..(MaximumNameLength - 6)];
        lock (gate)
        {
            string name = preferred;
            for (int number = 2; items.Any(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)); number++)
                name = preferred + " " + number;
            return name;
        }
    }

    internal Guid Import(string path)
    {
        var bytes = ReadBounded(path, MaximumImportBytes);
        ExportDocument? imported;
        try
        {
            using var header = JsonDocument.Parse(bytes);
            if (!HasVersionOne(header.RootElement)) throw new InvalidDataException("Choose a supported HandGI gesture file.");
            imported = JsonSerializer.Deserialize<ExportDocument>(bytes, Json);
        }
        catch (JsonException error) { throw new InvalidDataException("This is not a HandGI gesture file.", error); }
        if (imported?.FormatVersion != 1 || imported.Gesture is null)
            throw new InvalidDataException("Choose a supported HandGI gesture file.");
        var item = imported.Gesture;
        // A shared file must never turn on desktop actions merely by being imported.
        item.Enabled = false; item.Id = Guid.NewGuid();
        var problem = ValidateDefinition(item);
        if (problem is not null) throw new InvalidDataException(problem);
        item.Name = AvailableName(item.Name);
        Upsert(item); return item.Id;
    }

    internal void Export(Guid id, string path)
    {
        var item = Get(id) ?? throw new InvalidOperationException("This gesture no longer exists.");
        item.Enabled = false;
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new ExportDocument { Gesture = item }, Json);
        if (bytes.Length > MaximumImportBytes) throw new InvalidDataException("This gesture is too large to export.");
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough);
        stream.Write(bytes); stream.Flush(flushToDisk: true);
    }

    internal static string? ValidateDefinition(GestureDefinition item)
    {
        if (item.Id == Guid.Empty) return "Every gesture needs its own identifier.";
        if (string.IsNullOrWhiteSpace(item.Name) || item.Name.Trim().Length > MaximumNameLength || item.Name.Any(char.IsControl))
            return $"Give the gesture a name of 1 to {MaximumNameLength} characters.";
        if (!Enum.IsDefined(item.Action)) return "Choose an action from the list.";
        if (!float.IsFinite(item.MinimumConfidence) || item.MinimumConfidence is < GestureRuntime.MinimumConfidence or > .99f)
            return "Set sign confidence between 25% and 99%.";
        if (item.Sequence is null) return "This gesture is missing its sequence.";
        var problem = item.Sequence.ValidateStructure();
        if (problem is not null) return problem;
        if (!item.Enabled) return null;
        if (item.Action == GestureDesktopAction.None) return "Choose an action before switching the gesture on.";
        return item.Sequence.Validate() ?? ActionProblem(item.Sequence, item.Action) ?? TimingProblem(item.Sequence);
    }

    internal static string? ActionProblem(GestureStateMachine sequence, GestureDesktopAction action)
        => action == GestureDesktopAction.MoveWindow && sequence.States.Any(state => state.IsFinish && state.HasSigns &&
            !GestureHandCondition.IsSign(state.LeftSign) && !GestureHandCondition.IsSign(state.RightSign))
            ? "Move window needs a recognized hand sign in every finish stage. That hand controls the movement."
            : null;

    // A shortest-path bound accommodates branches and loops without pretending that every
    // diagram must visit all its states. Changing stages needs at least one newer frame.
    internal static string? TimingProblem(GestureStateMachine sequence)
    {
        if (sequence.StartStateId is not Guid start || sequence.Validate() is not null) return null;
        var states = sequence.States.ToDictionary(state => state.Id);
        // A passive start waits outside the timed gesture. Consecutive passive stages
        // always overlap, so Validate() guarantees the next stage contains an actual sign.
        var first = states[start];
        // Match the recognizer's 100 ns timestamp unit. A newer frame and strict expiry
        // need one tick per stage; adding a whole millisecond would reject valid short holds.
        long initialCost = GestureHandCondition.IsSign(first.LeftSign) || GestureHandCondition.IsSign(first.RightSign)
            ? first.RequiredHoldMilliseconds * 10_000L + 1 : 0;
        var best = new Dictionary<Guid, long> { [start] = initialCost };
        var queue = new PriorityQueue<Guid, long>(); queue.Enqueue(start, initialCost);
        while (queue.TryDequeue(out var id, out long cost))
        {
            if (best[id] != cost) continue;
            if (states[id].IsFinish)
            {
                // The finish must arrive before the deadline, not exactly at expiry.
                // Each stage weighs the longer required hand hold, not the number of nodes.
                if (sequence.TimeWindowSeconds * 10_000_000d >= cost) return null;
                double minimum = cost / 10_000_000d;
                double editableMinimum = Math.Ceiling(minimum * 10) / 10;
                return $"Allow at least {editableMinimum:0.#} seconds for this sequence. Each stage needs a brief stable hold.";
            }
            foreach (var edge in sequence.Transitions.Where(edge => edge.From == id))
            {
                long next = cost + states[edge.To].RequiredHoldMilliseconds * 10_000L + 1;
                if (best.TryGetValue(edge.To, out long previous) && previous <= next) continue;
                best[edge.To] = next;
                queue.Enqueue(edge.To, next);
            }
        }
        return null;
    }

    private static string? ValidateLibrary(IReadOnlyList<GestureDefinition> definitions)
    {
        if (definitions.Count > MaximumGestures) return "The library can hold up to 1,000 gestures.";
        var ids = new HashSet<Guid>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in definitions)
        {
            if (item is null) return "A saved gesture is missing.";
            var problem = ValidateDefinition(item);
            if (problem is not null) return problem;
            if (!ids.Add(item.Id)) return "Every gesture needs a unique identifier.";
            if (!names.Add(item.Name.Trim())) return "Another gesture already has that name. Choose a different name.";
        }
        return null;
    }

    private void Save(List<GestureDefinition> next)
    {
        var problem = ValidateLibrary(next);
        if (problem is not null) throw new InvalidOperationException(problem);
        long nextRevision = checked(revision + 1);
        int nextSlot = latestSlot == 0 ? 1 : 0;
        // Keep the payload compact: 1,000 full 100-stage sequences fit without paying for
        // indentation twice inside the checksum envelope's escaped JSON string.
        string payload = JsonSerializer.Serialize(new LibraryDocument { Gestures = next });
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload)));
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new SnapshotFile(nextRevision, payload, hash), Json);
        if (bytes.Length > MaximumLibraryBytes) throw new InvalidDataException("The gesture library is too large to save.");
        Directory.CreateDirectory(Path.GetDirectoryName(BasePath)!);
        using (var stream = new FileStream(SlotPath(nextSlot), FileMode.Create, FileAccess.Write, FileShare.Read, 4096, FileOptions.WriteThrough))
        { stream.Write(bytes); stream.Flush(flushToDisk: true); }
        items = next; revision = nextRevision; latestSlot = nextSlot; LastLoadProblem = null;
    }

    private string SlotPath(int index) => BasePath + (index == 0 ? ".slot-a" : ".slot-b");
    private Slot ReadSlot(int index)
    {
        byte[] bytes;
        try { bytes = ReadBounded(SlotPath(index), MaximumLibraryBytes); }
        catch (FileNotFoundException) { return new(false, null); }
        catch (DirectoryNotFoundException) { return new(false, null); }
        catch (InvalidDataException) { return new(true, null); }
        catch (EndOfStreamException) { return new(true, null); }
        catch (IOException) { return new(true, null); }
        catch (UnauthorizedAccessException) { return new(true, null); }
        try
        {
            var file = JsonSerializer.Deserialize<SnapshotFile>(bytes, Json);
            if (file is null || file.Revision <= 0 || file.Payload is null || file.Sha256 is null) return new(true, null);
            var digest = SHA256.HashData(Encoding.UTF8.GetBytes(file.Payload));
            if (!CryptographicOperations.FixedTimeEquals(digest, Convert.FromHexString(file.Sha256))) return new(true, null);
            using var header = JsonDocument.Parse(file.Payload);
            if (!HasVersionOne(header.RootElement) || !header.RootElement.TryGetProperty("Gestures", out var entries) || entries.ValueKind != JsonValueKind.Array)
                return new(true, null);
            var data = JsonSerializer.Deserialize<LibraryDocument>(file.Payload, Json);
            if (data?.FormatVersion != 1 || data.Gestures is null || ValidateLibrary(data.Gestures) is not null) return new(true, null);
            return new(true, new Snapshot(index, file.Revision, data.Gestures));
        }
        catch (JsonException) { return new(true, null); }
        catch (FormatException) { return new(true, null); }
    }

    private static byte[] ReadBounded(string path, int limit)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (stream.Length is <= 0 || stream.Length > limit) throw new InvalidDataException("The gesture file is empty or too large.");
        var bytes = new byte[(int)stream.Length]; stream.ReadExactly(bytes); return bytes;
    }

    private static bool HasVersionOne(JsonElement element) => element.ValueKind == JsonValueKind.Object &&
        element.TryGetProperty("FormatVersion", out var version) && version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out int value) && value == 1;

    private sealed record SnapshotFile(long Revision, string Payload, string Sha256);
    private sealed record Snapshot(int Index, long Revision, List<GestureDefinition> Items);
    private sealed record Slot(bool Exists, Snapshot? Value);
    private sealed class LibraryDocument
    {
        public LibraryDocument() { }
        public int FormatVersion { get; set; } = 1;
        public List<GestureDefinition> Gestures { get; set; } = [];
    }
    private sealed class ExportDocument
    {
        public ExportDocument() { }
        public int FormatVersion { get; set; } = 1;
        public GestureDefinition? Gesture { get; set; }
    }
}
