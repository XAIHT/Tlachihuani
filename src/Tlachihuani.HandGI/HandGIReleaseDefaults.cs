// Tlachihuani — Angela López Mendoza · XAIHT
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Util;
using Tlachihuani.Contracts;

namespace HandGI.App;

/// <summary>Install this release's initial HandGI choices once, after standalone migration and before the controller reads them.</summary>
internal static class HandGIReleaseDefaults
{
    private const string Marker = "release-settings-initialized";
    private const string Library = "gestures.library.json";
    private const string LegacyDiagram = "move-window.gesture.json";

    internal static void Initialize(string? packageDirectory = null)
    {
        try
        {
            if (File.Exists(Path.Combine(AppPaths.DataRoot, Marker))) return;
            if (ReleaseSettings.ReadSection("HandGI", packageDirectory) is JsonElement handgi)
                Apply(handgi, AppPaths.DataRoot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or FormatException
            or ArgumentException or InvalidOperationException or KeyNotFoundException or InvalidDataException or System.Security.SecurityException)
        {
            TraceLog.W($"The initial HandGI settings could not be applied: {ex.Message}");
        }
    }

    internal static void Apply(JsonElement section, string dataRoot)
    {
        string marker = Path.Combine(dataRoot, Marker);
        if (File.Exists(marker)) return;
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var profilesDir = Path.Combine(dataRoot, "profiles");
        foreach (var item in section.GetProperty("Profiles").EnumerateObject())
        {
            string name = FileName(item.Name);
            if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Unsupported HandGI profile name: {name}");
            // Validate with the same migration and type rules used when the user opens it.
            string json = item.Value.GetRawText();
            _ = GestureProfile.FromJson(json);
            files.Add(Path.Combine(profilesDir, name), Encoding.UTF8.GetBytes(json));
        }

        if (section.TryGetProperty("Models", out var models))
        {
            foreach (var item in models.EnumerateObject())
            {
                string name = FileName(item.Name);
                var pinned = ModelCatalog.All.FirstOrDefault(m => string.Equals(m.FileName, name, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException($"The model {name} is outside the HandGI model catalog.");
                byte[] bytes = item.Value.GetBytesFromBase64();
                if (!ModelCatalog.Verify(pinned, bytes).Ok)
                    throw new InvalidDataException($"The shipped HandGI model {name} does not match its expected content.");
                files.Add(Path.Combine(dataRoot, "models", name), bytes);
            }
        }

        var settings = JsonNode.Parse(section.GetProperty("Settings").GetRawText())?.AsObject()
            ?? throw new InvalidDataException("The HandGI release settings must include an object named Settings.");
        var typed = AppSettings.FromJson(settings.ToJsonString());
        if (!Enum.IsDefined(typed.Range) || !Enum.IsDefined(typed.Scheduling) || typed.Adapter < AppSettings.AutoAdapter ||
            typed.PreviewWidth < 0 || !float.IsFinite(typed.PalmThreshold) || typed.PalmThreshold is < 0 or > 1 ||
            !float.IsFinite(typed.PresenceThreshold) || typed.PresenceThreshold is < 0 or > 1)
            throw new InvalidDataException("Invalid camera or recognition values in the HandGI release settings.");
        if (typed.LastProfile is { Length: > 0 } selected)
        {
            string profile = Path.Combine(profilesDir, FileName(selected));
            if (!files.ContainsKey(profile) && !File.Exists(profile))
                throw new InvalidDataException($"The selected release profile {selected} is missing.");
            settings[nameof(AppSettings.LastProfile)] = profile;
        }

        List<GestureDefinition> gestures = section.GetProperty("Gestures").Deserialize<List<GestureDefinition>>()
            ?? throw new InvalidDataException("Missing HandGI gesture definitions.");
        gestures.ForEach(GestureLibrary.Upgrade);
        byte[] snapshot = GestureLibrary.SnapshotBytes(gestures, 1);
        // A retained library (including a deliberately empty one) or a legacy diagram belongs
        // to its owner. GestureLibrary handles its normal recovery and migration on this start.
        if (!HasSavedDiagram(dataRoot, Library) && !HasSavedDiagram(dataRoot, LegacyDiagram))
            files.Add(Path.Combine(dataRoot, Library + ".slot-a"), snapshot);
        files.Add(Path.Combine(dataRoot, "settings.json"), Encoding.UTF8.GetBytes(settings.ToJsonString()));
        foreach (var (destination, bytes) in files) InitialDataFiles.PublishMissing(destination, bytes);
        InitialDataFiles.PublishMissing(marker, "1"u8.ToArray());
    }

    private static bool HasSavedDiagram(string root, string name)
        => File.Exists(Path.Combine(root, name + ".slot-a")) || File.Exists(Path.Combine(root, name + ".slot-b"))
            || File.Exists(Path.Combine(root, name));

    private static string FileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Path.GetFileName(name) != name || name.EndsWith('.') || name.EndsWith(' ') ||
            System.Text.RegularExpressions.Regex.IsMatch(name, @"^(?:CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])(?:\.|$)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant))
            throw new InvalidDataException($"Invalid file name in the HandGI release settings: {name}");
        return name;
    }
}
