// Tlachihuani — Angela López Mendoza · XAIHT
using System.Text;
using System.Text.Json;
using HandGI.Core.Engine;
using System.Text.Json.Nodes;
using HandGI.Core.Util;
using Tlachihuani.Contracts;

namespace HandGI.App;

// The standalone HandGI kept its choices and the signs its user taught in %LOCALAPPDATA%\HandGI.
// The first time HandGI runs inside Tlachihuani it copies them into its own folder, so nobody has
// to teach a sign twice. The old folder is never changed or deleted.
internal static class LegacyImport
{
    private const string Marker = "imported-from-standalone-handgi.txt";
    private const string Pending = "standalone-import-pending";
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    internal static bool Run() => Run(AppPaths.LegacyDataRoot, AppPaths.DataRoot);

    internal static bool Run(string from, string to)
    {
        string pending = Path.Combine(to, Pending), destination = Path.Combine(to, "settings.json");
        try
        {
            if (File.Exists(Path.Combine(to, Marker))) return true;
            if (!Directory.Exists(from)) return !File.Exists(pending);
            if (!File.Exists(pending) && File.Exists(destination)) return true;
            InitialDataFiles.PublishMissing(pending, "1"u8.ToArray());
            int profiles = 0;
            string oldProfiles = Path.Combine(from, "profiles");
            if (Directory.Exists(oldProfiles))
            {
                string newProfiles = Path.Combine(to, "profiles");
                Directory.CreateDirectory(newProfiles);
                foreach (var file in Directory.GetFiles(oldProfiles, "*.json"))
                {
                    string target = Path.Combine(newProfiles, Path.GetFileName(file));
                    if (File.Exists(target)) continue;
                    InitialDataFiles.PublishMissing(target, File.ReadAllBytes(file));
                    profiles++;
                }
            }
            string oldSettings = Path.Combine(from, "settings.json");
            if (!File.Exists(destination) && File.Exists(oldSettings))
            {
                var settings = JsonNode.Parse(File.ReadAllText(oldSettings))?.AsObject()
                    ?? throw new InvalidDataException("The standalone HandGI settings must be a JSON object.");
                // The last profile pointed into the old folder; point it at the copy.
                RemapLastProfile(settings, from, to);
                InitialDataFiles.PublishMissing(destination, Encoding.UTF8.GetBytes(settings.ToJsonString(Indented)));
            }
            File.WriteAllText(Path.Combine(to, Marker),
                $"HandGI copied the settings and signs of the standalone HandGI from {from} on {DateTime.Now:yyyy-MM-dd HH:mm}.\r\nThat folder was left unchanged.\r\n");
            File.Delete(pending);
            TraceLog.I($"HandGI copied the standalone HandGI's settings and {profiles} sign profile(s) from {from}; that folder was left unchanged");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or InvalidDataException)
        {
            TraceLog.W($"HandGI could not copy the standalone HandGI's settings from {from}: {ex.Message}");
            return false;
        }
    }

    // Keep a shutdown with untouched fallback choices from claiming the settings file while
    // the user's standalone settings are still locked. Explicit changes take precedence.
    internal static bool ShouldSaveOnShutdown(AppSettings settings, string root) =>
        !File.Exists(Path.Combine(root, Pending)) || File.Exists(Path.Combine(root, Marker)) || File.Exists(Path.Combine(root, "settings.json")) ||
        JsonSerializer.Serialize(settings) != JsonSerializer.Serialize(new AppSettings());

    internal static void RemapLastProfile(JsonObject settings, string from, string to)
    {
        if (settings["LastProfile"] is null) return;
        if (settings["LastProfile"] is not JsonValue value || !value.TryGetValue<string>(out var last))
        {
            // A malformed legacy value must not abort HandGI's first startup.
            settings.Remove("LastProfile");
            return;
        }
        string root = Path.GetFullPath(from).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (string.IsNullOrWhiteSpace(last)) return;
        string full = Path.GetFullPath(last);
        if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            settings["LastProfile"] = Path.Combine(to, Path.GetRelativePath(root, full));
    }
}
