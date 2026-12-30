// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (a request can carry private text, such as the answer to a flow; the parts write what they did)
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Tlachihuani.Windows;

// One request of Tlamatini's agent Tlachihuani-Controller (docs/controller-door.md): one ability of
// the list, its settings, where the person is asking from (chat, phone, flow, flow_pills) and the
// language to answer in. Nothing in it names a program, a command, a process or an approval.
public sealed record AbilityCall(string Id, string Ability, JsonObject Args, string Origin, string Language, bool CheckOnly)
{
    public static readonly IReadOnlyList<string> Origins = ["chat", "phone", "flow", "flow_pills"];

    public static AbilityCall Read(JsonObject request)
    {
        string id = Text(request, "request_id"), ability = Text(request, "ability"), origin = Text(request, "origin");
        if (id.Length is < 8 or > 64 || !id.All(char.IsAsciiHexDigit)) throw new AbilityException("invalid_request", "The request needs its own number.");
        if (!Origins.Contains(origin)) throw new AbilityException("invalid_request", "The request does not say where the person is asking from.");
        if (request["args"] is not (null or JsonObject)) throw new AbilityException("invalid_request", "The settings of an ability are written as an object.");
        return new(id, ability, request["args"]?.DeepClone() as JsonObject ?? [], origin,
            Text(request, "language") == "es" ? "es" : "en", request["check_only"] is JsonValue check && check.GetValueKind() == JsonValueKind.True);
    }

    public JsonObject ToRequest() => new()
    {
        ["op"] = "do", ["request_id"] = Id, ["ability"] = Ability, ["args"] = Args.DeepClone(), ["origin"] = Origin,
        ["language"] = Language, ["check_only"] = CheckOnly
    };

    // The settings, already checked against the list by AbilityList.Check.
    public string Word(string name, string otherwise = "") => Text(Args, name) is { Length: > 0 } text ? text : otherwise;
    public bool Has(string name) => Args[name] is not null;
    public bool Switch(string name) => Args[name] is JsonValue value && value.GetValueKind() == JsonValueKind.True;
    public double Number(string name, double otherwise = 0) => AbilityList.Number(Args[name]) ?? otherwise;

    public static string Text(JsonObject from, string name) =>
        from[name] is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>().Trim()
        : from[name] is JsonValue number && number.GetValueKind() == JsonValueKind.Number ? number.ToJsonString() : "";
}

// What an ability did, read back after doing it.
public sealed record AbilityOutcome(JsonObject Result, bool Changed)
{
    public static AbilityOutcome Of(string message, bool changed = false, string detail = "", JsonNode? value = null,
        string state = "", string nextStep = "", params (string Name, JsonNode? Value)[] more)
    {
        var result = new JsonObject { ["message"] = message };
        if (detail.Length > 0) result["detail"] = detail;
        if (value is not null) result["value"] = value;
        if (state.Length > 0) result["state"] = state;
        if (nextStep.Length > 0) result["next_step"] = nextStep;
        foreach (var (name, item) in more) if (item is not null) result[name] = item;
        return new(result, changed);
    }

    // A list the answer can carry: whole lines, and how many were left out.
    public static string Lines(IEnumerable<string> lines, int limit = 24_000)
    {
        var text = new StringBuilder();
        int left = 0;
        foreach (var line in lines)
        {
            if (left > 0 || text.Length + line.Length > limit) { left++; continue; }
            if (text.Length > 0) text.Append('\n');
            text.Append(line);
        }
        return left == 0 ? text.ToString() : text.Append(CultureInfo.InvariantCulture, $"\n… and {left} more.").ToString();
    }
}

// One ability, understood and ready: what to do, what to call things in the question (the exact names
// that were found), more to say in it, and the answer when the caller only wanted to check.
public sealed record AbilityStep(Func<Task<AbilityOutcome>> Do)
{
    public IReadOnlyDictionary<string, string> Names { get; init; } = new Dictionary<string, string>();
    public string Detail { get; init; } = "";
    public bool AlwaysAsk { get; init; }   // asked in Tlachihuani's window wherever the request comes from
    public bool NothingToDo { get; init; }   // it only says why, so there is nothing to ask about
    public AbilityOutcome? Checked { get; init; }
    public static AbilityStep Now(Func<AbilityOutcome> work) => new(() => Task.FromResult(work()));
}

// Why something was not done, in a sentence for the person, and what to do about it. The codes are
// the ones Tlachihuani-Controller knows: refused, denied, person_needed, not_running, not_installed,
// busy, timeout, failed and invalid_request.
public sealed class AbilityException(string code, string message, string nextStep = "") : Exception(message)
{
    public string Code { get; } = code;
    public string NextStep { get; } = nextStep;
}

// The question Tlachihuani's own window asks before something that needs the person's permission.
public sealed record AbilityQuestion(string Title, string Text, string Yes, string No, bool Permanent, string Language);

// The list of everything this Tlachihuani can do for the agent. abilities.json is the only copy:
// the door answers it, every part checks requests with it, and Tlachihuani.Checks --controller-catalog
// fails when it no longer matches the program.
public static partial class AbilityList
{
    private static readonly byte[] bytes = Read();
    private static readonly JsonObject document = JsonNode.Parse(bytes) as JsonObject ?? throw new InvalidDataException("The ability list is empty.");
    private static readonly Dictionary<string, JsonObject> abilities = (document["abilities"] as JsonArray ?? [])
        .OfType<JsonObject>().ToDictionary(item => (string)item["id"]!, StringComparer.Ordinal);

    // Eight characters that change whenever the list does.
    public static string Fingerprint { get; } = Convert.ToHexString(SHA256.HashData(bytes))[..8].ToLowerInvariant();
    public static IReadOnlyCollection<JsonObject> Abilities => abilities.Values;
    public static JsonObject Copy() => (JsonObject)document.DeepClone();
    public static JsonObject? Find(string ability) => abilities.GetValueOrDefault(ability);
    // An ability without a letter is treated as one that asks.
    public static string Protection(string ability) => (string?)Find(ability)?["protection"] is { Length: 1 } letter && "RCAXU".Contains(letter) ? letter : "A";

    private static byte[] Read()
    {
        using var stream = typeof(AbilityList).Assembly.GetManifestResourceStream("Tlachihuani.abilities.json")
            ?? throw new InvalidDataException("The ability list is missing.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    // Refuses a request that does not fit the list, before any part of Tlachihuani acts on it.
    public static void Check(AbilityCall call)
    {
        var entry = Find(call.Ability) ?? throw new AbilityException("refused", $"This Tlachihuani has no ability called \"{Short(call.Ability)}\".", "Say: list abilities");
        var known = entry["args"] as JsonObject ?? [];
        var unknown = call.Args.Select(item => item.Key).Where(key => !known.ContainsKey(key)).Select(key => Short(key)).ToArray();
        if (unknown.Length > 0) throw new AbilityException("refused", $"{call.Ability} has no setting called {string.Join(", ", unknown)}.");
        foreach (var (name, node) in known)
        {
            var rule = (JsonObject)node!;
            var value = call.Args[name];
            if (value is null || value is JsonValue text && text.GetValueKind() == JsonValueKind.String && string.IsNullOrWhiteSpace(text.GetValue<string>()))
            {
                if (Is(rule["required"])) throw new AbilityException("refused", $"{(string?)entry["title"]}: \"{name}\" is missing.");
                call.Args.Remove(name);
                continue;
            }
            if (Problem(name, rule, value) is { } problem) throw new AbilityException("refused", problem);
        }
        if (Refusal(call) is { } refusal) throw new AbilityException("refused", refusal);
        if (Protection(call.Ability) == "U") throw new AbilityException("person_needed", $"{(string?)entry["title"]}.");
    }

    private static string? Problem(string name, JsonObject rule, JsonNode value)
    {
        string kind = (string?)rule["type"] ?? "";
        if (kind == "switch")
            return value is JsonValue on && on.GetValueKind() is JsonValueKind.True or JsonValueKind.False ? null : $"\"{name}\" can be on or off.";
        if (kind is "stages" or "pill steps") return value is JsonArray { Count: > 0 } ? null : $"\"{name}\" must be a list.";
        if (kind == "number")
        {
            double? low = Number(rule["min"]), high = Number(rule["max"]);
            if (Number(value) is not { } number || !double.IsFinite(number)) return $"\"{name}\" must be a number.";
            return number < low || number > high ? $"\"{name}\" must be {low?.ToString(CultureInfo.InvariantCulture) ?? "…"} to {high?.ToString(CultureInfo.InvariantCulture) ?? "…"}." : null;
        }
        if (value is not JsonValue scalar || scalar.GetValueKind() is not (JsonValueKind.String or JsonValueKind.Number)) return $"\"{name}\" must be text.";
        string words = scalar.GetValueKind() == JsonValueKind.String ? scalar.GetValue<string>() : scalar.ToJsonString();
        if (rule["values"] is JsonArray values && !values.Any(item => string.Equals((string?)item, words, StringComparison.OrdinalIgnoreCase)))
            return $"\"{name}\" can be: {string.Join(", ", values.Select(item => (string?)item))}.";
        int longest = (int)(Number(rule["max"]) ?? 4000);
        if (words.Length > longest) return $"\"{name}\" can have at most {longest:N0} characters.";
        return words.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')) ? $"\"{name}\" has characters that cannot be used." : null;
    }

    // What this caller may not do at all: cut the phone's own connection, do from the phone something
    // that cannot be undone, or close Flow Pills from a flow that runs inside it.
    public static string? Refusal(AbilityCall call)
    {
        if (call.Origin == "phone")
        {
            if (call.Ability is "services.stop_all" or "phone.account.disconnect" or "phone.device.remove"
                || call.Ability is "services.stop" or "services.restart" && call.Word("part") == "remote-controller")
                return "This would cut the phone's own connection. Do it on the computer.";
            if (Protection(call.Ability) == "X") return "This cannot be undone, so it is only done on the computer.";
        }
        if (call.Origin == "flow_pills" && call.Ability is "services.stop_all" or "flows.close" or "flows.restart")
            return "This flow runs inside Flow Pills, so Flow Pills is not closed from here.";
        return null;
    }

    // Null when the person was already asked where they are writing. A caller cannot say that something
    // was approved: what cannot be undone is always asked in Tlachihuani's own window, and so is
    // everything that asks when it comes from a flow, where nobody is reading a chat.
    public static AbilityQuestion? Question(AbilityCall call, AbilityStep? step = null)
    {
        string letter = Protection(call.Ability);
        if (step?.NothingToDo == true) return null;
        if (letter != "X" && step?.AlwaysAsk != true && !(letter == "A" && call.Origin is "flow" or "flow_pills")) return null;
        bool spanish = call.Language == "es";
        var entry = Find(call.Ability);
        string sentence = (string?)entry?["ask"]?[call.Language] ?? (string?)entry?["title"] ?? call.Ability;
        sentence = Slot().Replace(sentence, match => Short(step?.Names.GetValueOrDefault(match.Groups[1].Value) ?? call.Word(match.Groups[1].Value), 200));
        string from = call.Origin is "flow" or "flow_pills" ? spanish ? "Lo pide un flujo de Tlamatini." : "A Tlamatini flow asks for this."
            : spanish ? "Lo pide Tlamatini, desde el chat." : "Tlamatini asks for this, from the chat.";
        if (letter == "X") from += spanish ? " No se puede deshacer." : " It cannot be undone.";
        if (step?.Detail.Length > 0) from = step.Detail + "\n\n" + from;
        return new(sentence, from, spanish ? "Sí, hazlo" : "Yes, do it", "No", letter == "X", call.Language);
    }

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Slot();

    public static double? Number(JsonNode? node) => node is JsonValue value
        ? value.GetValueKind() == JsonValueKind.Number ? value.GetValue<double>()
        : value.GetValueKind() == JsonValueKind.String && double.TryParse(value.GetValue<string>().Trim().TrimEnd('%').Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) ? parsed : null
        : null;

    private static bool Is(JsonNode? node) => node is JsonValue value && value.GetValueKind() == JsonValueKind.True;
    public static string Short(string text) => Short(text, 60);
    private static string Short(string text, int longest)
    {
        text = new string([.. text.Select(c => char.IsControl(c) ? ' ' : c)]);
        return text.Length <= longest ? text : text[..(longest - 1)] + "…";
    }

    // "Left-Palm-Up Hand", "left palm up hand" and "LEFT PALM UP HAND" are the same name.
    public static string Fold(string? text)
    {
        var folded = new StringBuilder();
        foreach (char c in (text ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsLetterOrDigit(c)) folded.Append(char.ToLowerInvariant(c));
            else if (c == '&') folded.Append(folded.Length > 0 && folded[^1] != ' ' ? " and" : "and");
            else if (folded.Length > 0 && folded[^1] != ' ') folded.Append(' ');
        }
        return folded.ToString().TrimEnd();
    }

    // The one item with this name: exact, then folded, then the only one that contains it.
    public static T Pick<T>(IReadOnlyList<T> items, string wanted, Func<T, string> name, string kind, string listStep)
    {
        string fold = Fold(wanted);
        var found = items.Where(item => string.Equals(name(item).Trim(), wanted.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();
        if (found.Length == 0) found = items.Where(item => Fold(name(item)) == fold).ToArray();
        if (found.Length > 0) return found[0];
        if (fold.Length > 0) found = items.Where(item => Fold(name(item)).Contains(fold, StringComparison.Ordinal)).ToArray();
        if (found.Length == 1) return found[0];
        string near = found.Length > 1 ? $" Do you mean {string.Join(" or ", found.Take(4).Select(name))}?" : "";
        throw new AbilityException("refused", $"There is no {kind} called \"{Short(wanted)}\".{near}", listStep);
    }
}
