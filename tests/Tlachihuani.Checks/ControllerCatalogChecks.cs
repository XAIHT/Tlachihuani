// Tlachihuani — Angela López Mendoza · XAIHT
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tlachihuani.Client;
using Tlachihuani.Tray;
using Tlachihuani.Windows;

// Tlamatini's agent knows exactly what src/Tlachihuani.Windows/abilities.json says (docs/controller-door.md).
// Tlachihuani.Checks --controller-catalog HANDGI.EXE fails while a sign, action, setting, service request or page of
// this version is missing from it, or has no description, protection, example or guide in both languages.
internal static partial class ControllerCatalogChecks
{
    private const int LongestGuide = 6 * 1024;
    private static readonly string[] languages = ["en", "es"];
    private static readonly List<string> problems = [];
    private static int checks;

    // Every native request of Remote-Controller: the ability that covers it, or why Tlamatini never sends it.
    private static readonly Dictionary<string, string> requests = new()
    {
        ["status"] = "phone.check", ["hosted-status"] = "phone.check", ["accounts"] = "phone.accounts", ["xaiht-accounts"] = "phone.accounts",
        ["devices"] = "phone.devices", ["pending-enrollments"] = "phone.device.approve", ["approve"] = "phone.device.approve", ["decline"] = "phone.device.approve",
        ["invite"] = "phone.device.approve", ["revoke"] = "phone.device.remove", ["set-device-scopes"] = "phone.device.approve",
        ["xaiht-set-accounts"] = "phone.account.allow", ["erase-accounts"] = "phone.accounts.erase", ["configuration"] = "phone.network", ["configure"] = "phone.network.change",
        ["hosted-configure"] = "phone.network.change", ["hosted-disconnect"] = "phone.network.change",
        ["xaiht-revoke-connection"] = "-XT withdraws a refused website key", ["xaiht-command"] = "-carries the phone's own prompts", ["xaiht-operation"] = "-carries the phone's own prompts",
        ["xaiht-content-authorize"] = "-carries the phone's own answers", ["bind-account"] = "-Tlamatini opens an account", ["unbind-account"] = "-Tlamatini closes an account",
        ["adapter-heartbeat"] = "-between programs", ["adapter-status"] = "-between programs", ["broker-application-status"] = "-between programs", ["adapter-next"] = "-between programs",
        ["adapter-progress"] = "-between programs", ["adapter-complete"] = "-between programs", ["broker-next"] = "-between programs", ["broker-complete"] = "-between programs",
    };
    private static readonly Dictionary<string, string> handGIRequests = new()
    { ["status"] = "tlachihuani.status", ["arm"] = "handgi.control", ["disarm"] = "handgi.control", ["show"] = "handgi.show", ["stop"] = "handgi.stop" };

    internal static int Run(string handGI)
    {
        string root = Root();
        Abilities(root);
        Guides();
        Desk();
        Requests("Remote-Controller", Path.Combine(root, "src/Tlachihuani.RC.Server/RcRuntime.cs"), NativeRequest(), requests);
        Requests("HandGI", Path.Combine(root, "src/Tlachihuani.HandGI/HandGIService.cs"), PipeRequest(), handGIRequests);
        HandGI(handGI);
        foreach (string problem in problems) Console.WriteLine("FAIL " + problem);
        Console.WriteLine($"{checks - problems.Count} of {checks} catalog checks passed for Tlachihuani {Door.Release}, catalog {AbilityList.Fingerprint}.");
        return problems.Count == 0 ? 0 : 1;
    }

    private static void Require(bool value, string problem) { checks++; if (!value) problems.Add(problem); }

    private static string Root()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, "Tlachihuani.slnx"))) return folder.FullName;
        throw new InvalidOperationException("Run this check from the source checkout.");
    }

    // ---- many quick requests never fill the desk; only work that goes on does ---------------------

    private static void Desk()
    {
        var work = new List<TaskCompletionSource<AbilityOutcome>>();
        bool slow = false;
        var desk = new AbilityDesk(_ => Task.FromResult(new AbilityStep(() =>
        {
            if (!slow) return Task.FromResult(AbilityOutcome.Of("Done."));
            work.Add(new());
            return work[^1].Task;
        })), (_, _) => Task.FromResult(true));
        int number = 0;
        JsonObject Ask() => desk.Answer(new JsonObject { ["op"] = "do", ["request_id"] = $"{++number:x8}", ["ability"] = "flows.runs.list", ["origin"] = "chat" })!;
        JsonObject Result(int request) => desk.Answer(new JsonObject { ["op"] = "result", ["request_id"] = $"{request:x8}" })!;
        static bool Good(JsonObject answer) => (bool?)answer["ok"] == true;

        Require(Enumerable.Range(0, 300).All(_ => Good(Ask())), "300 quick requests in a row are not all answered");
        slow = true;
        int first = number + 1;
        Require(Enumerable.Range(0, 64).All(_ => Good(Ask())), "Finished requests leave no room for new work");
        Require((string?)Ask()["error"]?["code"] == "busy", "64 unfinished requests do not make the desk busy");
        work[0].SetResult(AbilityOutcome.Of("Done."));
        Require(!Good(Ask()), "An answer that nobody has read yet was thrown away");
        Require(Good(Result(first)) && Good(Ask()), "An answer that was read leaves no room");
        Require(Result(first + 1)["pending"] is not null, "Work that goes on was forgotten");
    }

    // ---- every ability is complete, and exactly the ones of the list exist in the programs --------

    private static void Abilities(string root)
    {
        var topics = Door.Topics.ToHashSet();
        foreach (var ability in AbilityList.Abilities)
        {
            string id = (string)ability["id"]!, protection = (string?)ability["protection"] ?? "";
            var args = ability["args"] as JsonObject ?? [];
            Require(((string?)ability["title"] ?? "").Length > 8, $"{id} has no description");
            Require(protection is "R" or "C" or "A" or "X" or "U", $"{id} has no protection");
            Require(topics.Contains((string?)ability["guide"] ?? ""), $"{id} has no guide");
            Require(args.Count == 0 || ability["example"] is JsonObject example && example.All(item => args.ContainsKey(item.Key))
                && args.All(item => (bool?)item.Value?["required"] != true || example.ContainsKey(item.Key)), $"{id} has no complete example");
            Require(protection is not ("A" or "X") || languages.All(language => ((string?)ability["ask"]?[language] ?? "").Length > 8), $"{id} does not say in both languages what it asks");
        }
        var written = new[] { "src/Tlachihuani.HandGI/HandGIAbilities.cs", "src/Tlachihuani.Tray/FlowPillsAbilities.cs", "src/Tlachihuani.Tray/TrayAbilities.cs" }
            .SelectMany(file => AbilityName().Matches(File.ReadAllText(Path.Combine(root, file))).Select(match => match.Groups[1].Value)).ToHashSet();
        written.Add("guide.read");
        foreach (string id in written) Require(AbilityList.Find(id) is not null, $"{id} is in the program but not in the list");
        foreach (var ability in AbilityList.Abilities.Where(item => (bool?)item["door"] != false))
            Require(written.Contains((string)ability["id"]!), $"{ability["id"]} is in the list but no program does it");
        var accounts = AbilityList.Copy()["limits"]?["xaiht_accounts"];
        Require((int?)accounts == XaihtLinks.Maximum, $"The list says {accounts} xaiht.org accounts and XT keeps {XaihtLinks.Maximum}");
    }

    private static void Guides()
    {
        var list = AbilityList.Copy();
        foreach (string language in languages)
        {
            var texts = Door.Topics.ToDictionary(topic => topic, topic => Door.Guide(topic, language) ?? "");
            foreach (var (topic, text) in texts)
                Require(text.Length > 0 && Encoding.UTF8.GetByteCount(text) <= LongestGuide, $"The guide {language}/{topic} is missing or larger than 6 KB");
            string everything = string.Join('\n', texts.Values);
            void Mentioned(string kind, IEnumerable<string> names)
            { foreach (string name in names) Require(everything.Contains(name, StringComparison.OrdinalIgnoreCase), $"No {language} guide mentions the {kind} \"{name}\""); }
            Mentioned("sign", Names(list["signs"]));
            Mentioned("condition", Names(list["conditions"]));
            Mentioned("page", Values("xt.open", "page"));
        }
    }

    private static void Requests(string program, string file, Regex pattern, Dictionary<string, string> known)
    {
        var found = pattern.Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value).ToHashSet();
        Require(found.Count >= known.Count, $"The requests of {program} could not be read");
        foreach (string request in found)
            Require(known.TryGetValue(request, out var ability) && (ability[0] == '-' || AbilityList.Find(ability) is not null), $"{program}'s request \"{request}\" has no ability and no reason to be left out");
    }

    // ---- HandGI writes what it has; the list must say the same ------------------------------------

    private static void HandGI(string executable)
    {
        string file = Path.Combine(Path.GetTempPath(), $"tlachihuani-abilities-{Guid.NewGuid():N}.json");
        try
        {
            using var process = Process.Start(new ProcessStartInfo(executable) { ArgumentList = { "abilities", file }, UseShellExecute = false })!;
            if (!process.WaitForExit(TimeSpan.FromSeconds(60))) { process.Kill(); throw new InvalidOperationException("HandGI did not write its lists in a minute."); }
            Require(process.ExitCode == 0 && File.Exists(file), "HandGI did not write its lists");
            if (!File.Exists(file)) return;
            var real = JsonNode.Parse(File.ReadAllText(file))!.AsObject();
            var list = AbilityList.Copy();
            Same("sign", real["signs"], list["signs"], ["how", "hand", "default_action", "default_on"]);
            Same("condition", real["conditions"], list["conditions"], []);
            Same("gesture action", real["gesture_actions"], list["gesture_actions"], [], "id");
            Same("static action", real["static_actions"], list["static_actions"], [], "id");
            Same("setting of a sign", real["static_settings"], list["static_settings"], ["how", "unit", "min", "max"]);
            Same("motion setting", real["motion_settings"], list["motion_settings"], ["how", "unit", "min", "max", "step"], group: "group");
            Same("setting of HandGI", real["settings"], list["settings"], []);
            Same("page of HandGI", real["pages"], new JsonArray([.. Values("handgi.show", "page").Select(page => (JsonNode)page)]), []);
            foreach (string sign in Names(real["gesture_signs"])) Require(Names(list["signs"]).Contains(sign), $"The gesture sign \"{sign}\" is not in the list of signs");
            foreach (string kind in new[] { "static_settings", "motion_settings", "settings" })
                foreach (var item in list[kind]!.AsArray()) Require(((string?)item!["how"] ?? "").Length > 8, $"\"{item["name"]}\" in {kind} has no description");
            foreach (var (name, value) in real["limits"]!.AsObject())
                Require(Equal(value, list["limits"]?[name]), $"The limit {name} is {value?.ToJsonString()} in HandGI and {list["limits"]?[name]?.ToJsonString() ?? "missing"} in the list");
        }
        finally { File.Delete(file); }
    }

    private static void Same(string kind, JsonNode? real, JsonNode? listed, string[] fields, string key = "name", string group = "")
    {
        string Key(JsonNode item) => item is JsonValue ? (string)item! : (group.Length > 0 ? (string?)item[group] + " · " : "") + (string?)item[key];
        var known = listed!.AsArray().ToDictionary(item => Key(item!), item => item!);
        var names = real!.AsArray().Select(item => Key(item!)).ToArray();
        foreach (var item in real.AsArray())
        {
            string name = Key(item!);
            Require(known.ContainsKey(name), $"The {kind} \"{name}\" is new: it is not in the list");
            if (!known.TryGetValue(name, out var same)) continue;
            foreach (string field in fields) Require(Equal(item![field], same[field]), $"The {kind} \"{name}\" has {field} {item[field]?.ToJsonString()} and the list says {same[field]?.ToJsonString() ?? "nothing"}");
        }
        foreach (string name in known.Keys.Except(names)) Require(false, $"The {kind} \"{name}\" is in the list and no longer in HandGI");
    }

    private static bool Equal(JsonNode? one, JsonNode? other) => one is JsonArray left && other is JsonArray right
        ? left.Count == right.Count && left.Zip(right).All(pair => Equal(pair.First, pair.Second))
        : AbilityList.Number(one) is { } number && AbilityList.Number(other) is { } same ? Math.Abs(number - same) < 1e-6 : one?.ToJsonString() == other?.ToJsonString();

    private static IReadOnlyList<string> Names(JsonNode? items) => [.. (items as JsonArray ?? []).Select(item => item is JsonObject named ? (string)named["name"]! : (string)item!)];
    private static IReadOnlyList<string> Values(string ability, string setting) => Names(AbilityList.Find(ability)?["args"]?[setting]?["values"]);

    [GeneratedRegex("\"((?:handgi|flows|xt|services|phone)\\.[a-z_.]+)\" =>")] private static partial Regex AbilityName();
    [GeneratedRegex("^\\s+\"([a-z][a-z-]*)\" => ", RegexOptions.Multiline)] private static partial Regex NativeRequest();
    [GeneratedRegex("^\\s+case \"([a-z]+)\":", RegexOptions.Multiline)] private static partial Regex PipeRequest();

    // ---- an ability of a later Tlachihuani ---------------------------------------------------------

    // Tlachihuani.Checks --api is the door of an invented later version: everything is this version's, plus one ability that
    // neither Tlachihuani nor Tlamatini has. The agent must find it and use it without any change in Tlamatini.
    // Use it with TLACHIHUANI_CONTROL_EXE. It writes one line in its answer and touches nothing.
    internal static async Task<int> InventedDoor()
    {
        using var input = Console.OpenStandardInput();
        using var output = Console.OpenStandardOutput();
        string line = await new StreamReader(input, new UTF8Encoding(false)).ReadLineAsync() ?? "";
        JsonObject? request = null;
        try { request = JsonNode.Parse(line) as JsonObject; } catch (JsonException) { }
        const string invented = "handgi.lamp.colour";
        JsonObject answer;
        int code = 0;
        if ((string?)request?["ability"] == invented)
        {
            string colour = (string?)request["args"]?["colour"] ?? "";
            bool known = colour is "green" or "purple";
            answer = new()
            {
                ["api"] = 1, ["request_id"] = (string?)request["request_id"] ?? "", ["ok"] = known,
                [known ? "result" : "error"] = known ? new JsonObject { ["message"] = $"The HandGI lamp is {colour}.", ["state"] = colour }
                    : new JsonObject { ["code"] = "refused", ["message"] = "The lamp can be green or purple.", ["next_step"] = "" },
            };
            if (known) answer["changed"] = true;
            answer["tlachihuani"] = Door.Release;
            code = known ? 0 : 4;
        }
        else
        {
            using var reply = new MemoryStream();
            code = await Door.RunAsync(new MemoryStream(Encoding.UTF8.GetBytes(line + "\n")), reply, CancellationToken.None);
            answer = JsonNode.Parse(reply.ToArray())!.AsObject();
            // The last page of abilities also carries the new one.
            if (answer["result"]?["abilities"] is JsonArray abilities && answer["result"]!["next_page"] is null)
                abilities.Add(new JsonObject
                {
                    ["id"] = invented, ["area"] = "handgi", ["since"] = 1, ["protection"] = "C", ["title"] = "Change the colour of the HandGI lamp", ["guide"] = "camera", ["door"] = true,
                    ["args"] = new JsonObject { ["colour"] = new JsonObject { ["required"] = true, ["values"] = new JsonArray("green", "purple") } }, ["example"] = new JsonObject { ["colour"] = "green" },
                });
        }
        answer["catalog"] = "1a7e57ab";
        output.Write(Encoding.UTF8.GetBytes(answer.ToJsonString() + "\n"));
        return code;
    }
}
