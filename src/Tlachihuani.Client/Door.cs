// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (a request can carry private text; the ability and how it ended are written explicitly)
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Tlachihuani.Contracts;
using Tlachihuani.Core;
using Tlachihuani.Windows;

namespace Tlachihuani.Client;

// The door of Tlamatini's agent Tlachihuani-Controller: Tlachihuani.Control.exe --api reads one JSON
// line, does one ability of the list and writes one JSON line (docs/controller-door.md). It answers
// by itself what this version can do and its guides; HandGI, Flow Pills or XT does everything else
// and asks the person when something needs permission. The door takes no command, path of a program
// or process number, and reading never starts anything.
public static class Door
{
    public const int Version = 1;
    private const int MaximumRequest = 64 * 1024, AbilitiesPerPage = 40;
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(75);   // a person may take their time; the caller gives up earlier
    private static readonly JsonSerializerOptions text = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static readonly string Release = (typeof(Door).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0").Split('+')[0];

    public static async Task<int> RunAsync(Stream input, Stream output, CancellationToken token)
    {
        string id = "", ability = "";
        JsonObject reply;
        string code = "";
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(Longest);
            var request = await ReadAsync(input, limit.Token);
            if (AbilityCall.Text(request, "api") != Version.ToString()) throw new AbilityException("invalid_request", $"This Tlachihuani understands version {Version} of the door.");
            id = AbilityCall.Text(request, "request_id");
            var call = AbilityCall.Read(request);
            ability = call.Ability;
            var outcome = await DoAsync(call, limit.Token);
            reply = new() { ["ok"] = true, ["changed"] = outcome.Changed, ["result"] = outcome.Result };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            var known = AbilityDesk.Understand(ex);
            code = known.Code;
            reply = new() { ["ok"] = false, ["error"] = new JsonObject { ["code"] = code, ["message"] = known.Message, ["next_step"] = known.NextStep } };
        }
        TraceLog.I($"Door: {(ability.Length == 0 ? "a request" : AbilityList.Short(ability))} {(code.Length == 0 ? "was done" : "ended as " + code)}");
        var answer = new JsonObject { ["api"] = Version, ["request_id"] = id };
        foreach (var (key, value) in reply.ToArray()) { reply.Remove(key); answer[key] = value; }
        answer["tlachihuani"] = Release;
        answer["catalog"] = AbilityList.Fingerprint;
        await output.WriteAsync(Encoding.UTF8.GetBytes(answer.ToJsonString(text) + "\n"), CancellationToken.None);
        await output.FlushAsync(CancellationToken.None);
        return code switch { "" => 0, "invalid_request" => 2, "not_installed" => 3, "refused" or "denied" or "person_needed" => 4, "busy" => 5, "timeout" => 6, _ => 8 };
    }

    // One line of at most 64 KB, or everything until the caller closes its end.
    private static async Task<JsonObject> ReadAsync(Stream input, CancellationToken token)
    {
        var bytes = new byte[MaximumRequest + 1];
        int length = 0, end = -1;
        while (end < 0 && length < bytes.Length)
        {
            int read = await input.ReadAsync(bytes.AsMemory(length), token);
            if (read == 0) { end = length; break; }
            end = Array.IndexOf(bytes, (byte)'\n', length, read);
            length += read;
        }
        if (end < 0) throw new AbilityException("invalid_request", "The request is larger than 64 KB.");
        var start = bytes.AsSpan(0, end);
        if (start.StartsWith(Encoding.UTF8.Preamble)) start = start[3..];
        try { return JsonNode.Parse(start) as JsonObject ?? throw new AbilityException("invalid_request", "The request must be a JSON object."); }
        catch (JsonException) { throw new AbilityException("invalid_request", "The request is not valid JSON."); }
    }

    internal static async Task<AbilityOutcome> DoAsync(AbilityCall call, CancellationToken token)
    {
        if (call.Ability == "describe") return await DescribeAsync(call, token);
        AbilityList.Check(call);
        if (call.Ability == "guide.read") return ReadGuide(call.Word("topic").ToLowerInvariant(), call.Language);
        bool reading = AbilityList.Protection(call.Ability) == "R";
        string area = call.Ability.Split('.')[0];
        try
        {
            if (area == "handgi") return await UserPipe.HandGI.DoAsync(call, token);
            if (area == "flows" && call.Ability is not ("flows.close" or "flows.restart"))
            {
                // A flow is run in its window, so asking to run one opens it. Nothing else does.
                if (call.Ability == "flows.run") await XtProgram.OpenAsync(UserPipe.FlowPills, "--flow-pills", token);
                return await UserPipe.FlowPills.DoAsync(call, token);
            }
            if (!reading && !call.CheckOnly && area != "phone") await XtProgram.OpenAsync(UserPipe.XT, "", token);
            return await UserPipe.XT.DoAsync(call, token);
        }
        catch (LifecycleException ex) when (ex.Code == "not_running")
        {
            throw new AbilityException("not_running", ex.Message, area switch
            {
                "handgi" => "Say: start handgi (this turns the camera on)",
                "flows" => "Say: open flow pills",
                _ => "Say: open xt"
            });
        }
    }

    // What this version can do: "about" answers at once; "abilities" and "lists" are read page by page.
    private static async Task<AbilityOutcome> DescribeAsync(AbilityCall call, CancellationToken token)
    {
        string part = call.Word("part", "about");
        int page = (int)Math.Clamp(call.Number("page"), 0, 1000);
        var all = AbilityList.Copy();
        if (part == "about")
            return AbilityOutcome.Of($"Tlachihuani {Release} answers.", more: [("abilities", AbilityList.Abilities.Count), ("handgi", UserPipe.HandGI.IsRunning()), ("flow_pills", UserPipe.FlowPills.IsRunning()), ("xt", UserPipe.XT.IsRunning())]);
        if (part == "abilities")
        {
            var items = AbilityList.Abilities.Skip(page * AbilitiesPerPage).Take(AbilitiesPerPage).Select(item => item.DeepClone()).ToArray();
            bool more = (page + 1) * AbilitiesPerPage < AbilityList.Abilities.Count;
            return AbilityOutcome.Of("The abilities of this Tlachihuani.", more: [("abilities", new JsonArray(items)), ("next_page", more ? page + 1 : null)]);
        }
        if (part != "lists") throw new AbilityException("invalid_request", "The door describes: about, abilities, lists.");
        all.Remove("abilities"); all.Remove("format");
        if (all["signs"] is JsonArray signs) foreach (string taught in await TaughtSignsAsync(call, token)) signs.Add(new JsonObject { ["name"] = taught, ["how"] = "Taught by you.", ["hand"] = "both", ["taught"] = true });
        all["message"] = "The signs, actions and settings of this Tlachihuani.";
        return new(all, false);
    }

    // The person's own signs belong to them, so only a running HandGI knows them. It is not started for this.
    private static async Task<IReadOnlyList<string>> TaughtSignsAsync(AbilityCall call, CancellationToken token)
    {
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(6));
            var list = await UserPipe.HandGI.DoAsync(call with { Ability = "handgi.signs.list", Args = [], Id = Guid.NewGuid().ToString("N") }, limit.Token);
            return [.. (list.Result["taught"] as JsonArray ?? []).Select(item => (string?)item).OfType<string>()];
        }
        catch (Exception ex) when (ex is LifecycleException or AbilityException or TimeoutException or IOException or InvalidOperationException or ProtocolException
            || ex is OperationCanceledException && !token.IsCancellationRequested) { return []; }
    }

    public static IEnumerable<string> Topics => ((AbilityList.Find("guide.read")?["args"]?["topic"]?["values"] as JsonArray) ?? []).Select(item => (string)item!);

    public static string? Guide(string topic, string language)
    {
        using var stream = typeof(Door).Assembly.GetManifestResourceStream($"Tlachihuani.guides.{language}.{topic}.md");
        if (stream is null) return null;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd().Trim();
    }

    private static AbilityOutcome ReadGuide(string topic, string language) =>
        AbilityOutcome.Of($"Guide '{topic}' of Tlachihuani {Release}. Answer only with what it says and use its button names as they are written.",
            detail: Guide(topic, language) ?? Guide(topic, "en") ?? throw new AbilityException("failed", $"The guide '{topic}' is missing."), value: topic);
}
