// Tlachihuani — Angela López Mendoza · XAIHT
using System.Text.Json;
using System.Text.Json.Nodes;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Util;

internal static class HandGIReleaseDefaultsChecks
{
    internal static int Run(string output, string? releaseFile = null)
    {
        string parent = Path.GetFullPath(output);
        string user = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (Path.GetRelativePath(user, parent) is var relative && !Path.IsPathRooted(relative)
            && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Use a verification directory outside the Windows user profile.");
        string evidence = Path.Combine(parent, "handgi-release-" + Guid.NewGuid().ToString("N"));
        string data = Path.Combine(evidence, "user");
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", data);
        Require(string.Equals(AppPaths.DataRoot, Path.Combine(data, "HandGI"), StringComparison.OrdinalIgnoreCase),
            "The verification process must only open its isolated HandGI data root.");
        string component = Path.Combine(evidence, "package", "HandGI");
        string setup = Path.Combine(evidence, "package", "Setup");
        Directory.CreateDirectory(component);
        Directory.CreateDirectory(setup);
        string package = Path.Combine(setup, ReleaseSettings.FileName);
        if (releaseFile is null) File.WriteAllText(package, Fixture().ToJsonString());
        else
        {
            string original = Directory.Exists(releaseFile) ? Path.Combine(releaseFile, ReleaseSettings.FileName) : releaseFile;
            File.Copy(original, package);
        }
        JsonElement section = ReleaseSettings.ReadSection("HandGI", component) ?? throw new InvalidDataException("Missing HandGI section.");
        bool useInstalledLayout = releaseFile is not null;
        if (useInstalledLayout)
        {
            var normal = ReleaseSettings.ReadSection("HandGI") ?? throw new InvalidDataException("The normal package lookup failed.");
            Same(section, normal, "The package installed alongside HandGI has the supplied defaults.");
        }
        HandGIReleaseDefaults.Initialize(useInstalledLayout ? null : component);
        CheckEffectiveSettings(section);
        if (releaseFile is null)
        {
            PreserveExistingData(evidence, section);
            KeepMigratedDiagram(evidence, section);
            RetryLockedMigration(evidence);
            RejectInvalidConfiguration(evidence, section);
        }
        Console.WriteLine($"PASS: HandGI effective settings, {section.GetProperty("Profiles").EnumerateObject().Count()} complete profiles, " +
            $"{section.GetProperty("Gestures").GetArrayLength()} desktop gestures, model bytes and saved overrides. Camera off.");
        return 0;
    }

    private static void CheckEffectiveSettings(JsonElement section)
    {
        var expected = AppSettings.FromJson(section.GetProperty("Settings").GetRawText());
        if (!string.IsNullOrEmpty(expected.LastProfile))
            expected.LastProfile = Path.Combine(AppPaths.ProfilesDir, expected.LastProfile);
        using var log = new HandGiLog(null);
        var controller = new AppController(log);
        try
        {
            Require(controller.Engine is null && controller.Cameras.Count == 0, "Loading release configuration started hardware.");
            Same(expected, controller.Settings, "Every effective camera, audio and banner setting must match the release.");
            CheckGestures(section.GetProperty("Gestures"), controller.GestureLibrary.Items);
            foreach (var profile in section.GetProperty("Profiles").EnumerateObject())
            {
                string file = Path.Combine(AppPaths.ProfilesDir, profile.Name);
                string json = File.ReadAllText(file);
                Same(profile.Value, JsonNode.Parse(json), "The complete profile on disk must match.");
                Same(GestureProfile.FromJson(profile.Value.GetRawText()), GestureProfile.Load(file), "The profile must be usable by HandGI.");
                if (string.Equals(expected.LastProfile, file, StringComparison.OrdinalIgnoreCase))
                    Same(GestureProfile.Load(file), controller.Profile, "The controller selected a different profile.");
            }
            if (section.TryGetProperty("Models", out var models))
                foreach (var model in models.EnumerateObject())
                    Require(File.ReadAllBytes(Path.Combine(AppPaths.UserModelsDir, model.Name)).SequenceEqual(model.Value.GetBytesFromBase64()), "Model content changed.");
            // Save a real edit and remove a captured gesture. Opening again must preserve both decisions.
            controller.Settings.ShowGestureBanner = !expected.ShowGestureBanner;
            if (controller.GestureLibrary.Items.FirstOrDefault() is { } gesture)
                controller.GestureLibrary.Remove(gesture.Id);
        }
        finally { controller.Shutdown(); }
        HandGIReleaseDefaults.Apply(section, AppPaths.DataRoot);
        Require(AppSettings.Load(log).ShowGestureBanner != expected.ShowGestureBanner, "Release defaults overwrote an edited setting.");
        Require(new GestureLibrary().Items.Count == Math.Max(0, section.GetProperty("Gestures").GetArrayLength() - 1),
            "A deleted gesture reappeared.");
    }

    private static void CheckGestures(JsonElement captured, IReadOnlyList<GestureDefinition> loaded)
    {
        Require(captured.GetArrayLength() == loaded.Count, "The number of gestures changed on first use.");
        for (int i = 0; i < loaded.Count; i++)
        {
            // Compare the original JSON so extra fields, missing fields and reordered transitions cannot disappear
            // in a typed round trip. Only the old two-corner Move action changes on first use.
            var expected = JsonNode.Parse(captured[i].GetRawText())!.AsObject();
            if (captured[i].GetProperty("Action").GetInt32() == (int)GestureDesktopAction.MoveWindow &&
                GestureLibrary.ResizesWindow(captured[i].GetProperty("Sequence").Deserialize<GestureStateMachine>()!))
                expected["Action"] = (int)GestureDesktopAction.ResizeWindow;
            Same(expected, loaded[i], $"HandGI.Gestures[{i}] changed on first use. Check its fields and ordered transitions.");
        }
    }

    private static void PreserveExistingData(string evidence, JsonElement section)
    {
        string existing = Path.Combine(evidence, "existing");
        Directory.CreateDirectory(Path.Combine(existing, "profiles"));
        File.WriteAllText(Path.Combine(existing, "settings.json"), "{\"Mirror\":false}");
        File.WriteAllText(Path.Combine(existing, "profiles", "active.json"), "User-owned bytes");
        // An existing library with no enabled gestures is an explicit user choice.
        byte[] empty = GestureLibrary.SnapshotBytes([], 4);
        File.WriteAllBytes(Path.Combine(existing, "gestures.library.json.slot-b"), empty);
        HandGIReleaseDefaults.Apply(section, existing);
        Require(File.ReadAllText(Path.Combine(existing,"settings.json")) == "{\"Mirror\":false}" &&
            File.ReadAllText(Path.Combine(existing,"profiles","active.json")) == "User-owned bytes", "Existing preferences or profiles changed.");
        Require(!File.Exists(Path.Combine(existing,"gestures.library.json.slot-a")) &&
            File.ReadAllBytes(Path.Combine(existing,"gestures.library.json.slot-b")).SequenceEqual(empty), "Existing library was replaced.");
        Require(File.Exists(Path.Combine(existing,"profiles",".other.handgi.json")), "Missing release profile was not supplied.");
    }

    private static void KeepMigratedDiagram(string evidence, JsonElement section)
    {
        string legacy = Path.Combine(evidence, "legacy");
        var original = section.GetProperty("Gestures")[0].Deserialize<GestureDefinition>()!;
        var store = new GestureStateMachineStore(Path.Combine(legacy, "move-window.gesture.json"));
        store.Save(original.Sequence);
        var historical = File.ReadAllBytes(store.BasePath + ".slot-a");
        HandGIReleaseDefaults.Apply(section, legacy);
        var selected = new GestureLibrary(Path.Combine(legacy, "gestures.library.json")).Items.Single();
        Require(!selected.Enabled && selected.Action == GestureDesktopAction.MoveWindow, "The existing Move diagram must migrate disabled.");
        Same(original.Sequence, selected.Sequence, "The legacy sequence was replaced by release defaults.");
        Require(File.ReadAllBytes(store.BasePath + ".slot-a").SequenceEqual(historical), "The legacy snapshot was altered.");
    }

    private static void RetryLockedMigration(string evidence)
    {
        string before = Path.Combine(evidence, "standalone"), after = Path.Combine(evidence, "retry");
        Directory.CreateDirectory(Path.Combine(before, "profiles"));
        string originalProfile = Path.Combine(before, "profiles", "chosen.json");
        File.WriteAllText(originalProfile, GestureProfile.CreateDefault().ToJson());
        string originalSettings = Path.Combine(before, "settings.json");
        File.WriteAllText(originalSettings, JsonSerializer.Serialize(new AppSettings { Mirror = false, LastProfile = originalProfile }));
        using (File.Open(originalSettings, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Require(!LegacyImport.Run(before, after), "A locked source must keep the migration pending.");
            Require(!LegacyImport.ShouldSaveOnShutdown(new AppSettings(), after), "Closing with fallback settings blocked the next migration attempt.");
            Require(LegacyImport.ShouldSaveOnShutdown(new AppSettings { Mirror = false }, after), "A deliberate change must still be savable.");
            Require(!File.Exists(Path.Combine(after, "settings.json")), "A failed migration fabricated a local settings file.");
        }
        Require(LegacyImport.Run(before, after), "Migration did not resume when the lock was released.");
        string chosen = Path.Combine(after, "profiles", "chosen.json");
        var restored = AppSettings.FromJson(File.ReadAllText(Path.Combine(after, "settings.json")));
        Require(restored.LastProfile == chosen && !restored.Mirror && File.Exists(chosen), "Retry lost the selected profile or its settings.");
        Require(File.ReadAllBytes(chosen).SequenceEqual(File.ReadAllBytes(originalProfile)), "Retry changed the standalone profile.");
        Require(LegacyImport.ShouldSaveOnShutdown(restored, after), "Normal settings persistence did not resume.");
    }

    private static void RejectInvalidConfiguration(string evidence, JsonElement section)
    {
        var invalid = JsonNode.Parse(section.GetRawText())!;
        invalid["Settings"]!["LastProfile"] = "../outside.handgi.json";
        CheckRejected(invalid, Path.Combine(evidence, "unsafe-profile"));
        foreach (string name in new[] { "unknown.onnx", ModelCatalog.Palm.FileName })
        {
            var badModel = JsonNode.Parse(section.GetRawText())!;
            badModel["Models"] = new JsonObject { [name] = Convert.ToBase64String([1, 2, 3, 4]) };
            CheckRejected(badModel, Path.Combine(evidence, "invalid-" + name));
        }
    }

    private static void CheckRejected(JsonNode invalid, string root)
    {
        try { HandGIReleaseDefaults.Apply(JsonSerializer.SerializeToElement(invalid), root); }
        catch (InvalidDataException)
        {
            Require(!Directory.Exists(root), "An invalid bundle published partial data.");
            return;
        }
        throw new InvalidOperationException("An invalid release configuration was accepted.");
    }

    private static JsonObject Fixture()
    {
        var active = GestureProfile.CreateDefault();
        active.Name = "Left hand teaching";
        active.AddMine("My quiet sign", GestureAction.MuteToggle);
        var sample = new float[SampleSet.Dimension];
        sample[0] = 0.25f;
        active.Samples.Add(sample, 0);
        active.Decision.EnterThreshold = 0.72f;
        var other = GestureProfile.CreateDefault();
        other.Name = "Alternate profile";
        other.Classes[0].Enabled = false;
        var seq = new GestureStateMachine { TimeWindowSeconds = 0.4, LockMilliseconds = 25 };
        var first = seq.AddState("Indifferent", "Present", 80, 80);
        var second = seq.AddState("Indifferent", "Open hand", 80, 180);
        var final = seq.AddState("Indifferent", "Closed fist", 80, 280);
        first.IsFinish = false;
        final.IsFinish = true;
        foreach (var state in seq.States) state.RightHoldMilliseconds = 100;
        seq.Connect(first.Id, second.Id);
        seq.Connect(second.Id, final.Id);
        var gesture = new GestureDefinition { Name = "Close sample", Enabled = true,
            Action = GestureDesktopAction.CloseWindow, MinimumConfidence = .6f, Sequence = seq };
        var legacy = new GestureDefinition { Name = "Two-hand hold", Enabled = true, Action = GestureDesktopAction.MoveWindow };
        var grip = legacy.Sequence.AddState(GestureHandCondition.FrontLeftFrame, GestureHandCondition.BackRightFrame, 0, 0);
        grip.LeftLock = grip.RightLock = true;
        var move = new GestureDefinition { Name = "Claw move", Enabled = true, Action = GestureDesktopAction.MoveWindow };
        move.Sequence.AddState(GestureHandCondition.Indifferent, GestureHandCondition.ClawClosed, 0, 0).RightLock = true;
        var settings = new AppSettings { CameraGroupId = "fixture-group", CameraSourceId = "fixture-source", Adapter = -1,
            Mirror = false, AllowCpuFallback = true, StartArmed = true, ShowOsd = false, ShowGestureBanner = false,
            PreviewWidth = 800, LastProfile = "active.json" };
        return new JsonObject { ["FormatVersion"] = 1, ["HandGI"] = new JsonObject {
            ["Settings"] = JsonSerializer.SerializeToNode(settings),
            ["Profiles"] = new JsonObject {
                ["active.json"] = JsonNode.Parse(active.ToJson()),
                [".other.handgi.json"] = JsonNode.Parse(other.ToJson()) },
            ["Gestures"] = JsonSerializer.SerializeToNode(new[] { gesture, legacy, move }),
            ["Models"] = new JsonObject() } };
    }

    private static void Same<T,U>(T a, U b, string message) =>
        Require(JsonNode.DeepEquals(JsonSerializer.SerializeToNode(a), JsonSerializer.SerializeToNode(b)), message);

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }
}
