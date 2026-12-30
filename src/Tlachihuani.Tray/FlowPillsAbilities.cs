// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (an answer to a flow is private; every run, stop and refusal is written explicitly)
using System.Globalization;
using Tlachihuani.Contracts;
using Tlachihuani.FlowPills;
using Tlachihuani.Windows;

namespace Tlachihuani.Tray;

// What Tlamatini's agent Tlachihuani-Controller can do in the open Flow Pills window
// (docs/controller-door.md). It does what the window's buttons do, and the window shows it. Opening
// or reading a flow never runs it.
internal sealed partial class FlowPillsForm
{
    private ControlPipe? pipe;

    private void OpenPipe()
    {
        var desk = new AbilityDesk(PrepareAsync, (question, wanted) => ApprovalForm.AskAsync(Icon, question, wanted));
        try
        {
            pipe = new ControlPipe("Flow Pills", UserPipe.FlowPills.PipeName(), request => desk.Answer(request) ?? AbilityDesk.Fault(Refused("Flow Pills does not know that request.")),
                SynchronizationContext.Current ?? throw new InvalidOperationException("Flow Pills needs a window message loop."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        { TraceLog.W("Flow Pills works, but Tlamatini cannot ask it anything: " + ex.Message); }
        FormClosed += (_, _) => pipe?.Dispose();
    }

    private static AbilityException Refused(string message, string next = "") => new("refused", message, next);

    private Task<AbilityStep> PrepareAsync(AbilityCall call)
    {
        if (stopping || exiting) throw new AbilityException("busy", "Flow Pills is closing.", "Wait until it has closed, then open it again.");
        AbilityStep step = call.Ability switch
        {
            "flows.list" => AbilityStep.Now(ListFlows),
            "flows.run" => PrepareRun(call),
            "flows.run.pause" => Change(call, run => run.CanPause, run => run.Pause(), "is asked to pause", "cannot be paused now"),
            "flows.run.resume" => Change(call, run => run.CanResume, run => run.Resume(), "goes on", "is not paused"),
            "flows.run.stop" => Change(call, run => run.CanStop, run => run.Stop(), "is asked to stop", "has already ended"),
            "flows.run.answer" => PrepareAnswer(call),
            "flows.runs.list" => AbilityStep.Now(ListRuns),
            "flows.run.read" => ReadRun(call),
            "flows.limits" => AbilityStep.Now(Limits),
            "flows.limit.set" => PrepareLimit(call),
            _ => throw Refused($"Flow Pills does not do \"{call.Ability}\".")
        };
        return Task.FromResult(step);
    }

    private AbilityOutcome ListFlows() => AbilityOutcome.Of(flows.Count == 0 ? "No flow is open in Flow Pills." : $"{flows.Count} flow{(flows.Count == 1 ? " is" : "s are")} open in Flow Pills.",
        detail: AbilityOutcome.Lines(flows.Select(flow => $"{flow.Name} · {flow.KindLabel} · {flow.Nodes.Count} nodes · {flow.FilePath}")),
        nextStep: flows.Count == 0 ? "Say: open flow, or run flow, and its name or path" : "");

    // One of the open flows by its name, or a .flw or .fpmt file on this computer by its whole path.
    private FlowDocument Flow(string wanted)
    {
        if (!IsFlowFile(wanted) || !Path.IsPathFullyQualified(wanted)) return AbilityList.Pick(flows, wanted, flow => flow.Name, "open flow", "Write the whole path of the .flw or .fpmt file.");
        if (wanted.StartsWith(@"\\", StringComparison.Ordinal) || wanted.StartsWith("//", StringComparison.Ordinal) || wanted.IndexOf(':', 2) >= 0) throw Refused("Choose a file on this computer.");
        string path = Path.GetFullPath(wanted);
        try { return flows.FirstOrDefault(flow => string.Equals(flow.FilePath, path, StringComparison.OrdinalIgnoreCase)) ?? FlowDocument.Load(path); }
        catch (FlowPillsException ex) { throw Refused(ex.Message); }
    }

    // What the person approves is what runs: the flow is read once, before the question.
    private AbilityStep PrepareRun(AbilityCall call)
    {
        var flow = Flow(call.Word("flow"));
        TlamatiniInstall tlamatini;
        try { tlamatini = TlamatiniInstall.Discover(settings); }
        catch (FlowPillsException ex) { throw Refused(ex.Message); }
        return AbilityStep.Now(() =>
        {
            if (stopping || exiting) throw new AbilityException("busy", "Flow Pills is closing. Nothing was started.");
            if (!views.ContainsKey(flow)) AddFlow(flow);
            install = tlamatini;
            var run = registry.Submit(flow, tlamatini);
            followedByFlow[flow] = run;
            ShowFlow(flow);
            FollowRun(run, activate: false);
            UpdateRow(run);
            TraceLog.I($"Flow Pills run {run.Id}, asked by Tlamatini ({call.Origin}): {flow.FilePath}");
            return AbilityOutcome.Of($"{flow.Name} started as run {run.Number}.", changed: true, state: run.State.ToString(), nextStep: $"Say: read run {run.Number}",
                more: [("run_id", run.Id), ("flow_path", flow.FilePath)]);
        })
        with { Names = new Dictionary<string, string> { ["flow"] = flow.Name }, Detail = $"{flow.FilePath}\n{flow.KindLabel} · {flow.Nodes.Count} nodes" };
    }

    // "3", the run's own name, "last", or the name of its flow.
    private FlowRun Run(AbilityCall call)
    {
        string wanted = call.Word("run");
        var runs = registry.Runs;
        if (runs.Count == 0) throw Refused("Nothing has run since Flow Pills opened.", "Say: list runs");
        if (AbilityList.Fold(wanted) is "last" or "latest" or "ultimo" or "ultima") return runs[^1];
        if (runs.FirstOrDefault(run => run.Id.Equals(wanted, StringComparison.OrdinalIgnoreCase) || run.Number.ToString(CultureInfo.InvariantCulture) == wanted.TrimStart('#')) is { } exact) return exact;
        string fold = AbilityList.Fold(wanted);
        var named = runs.Where(run => AbilityList.Fold(run.Document.Name) == fold).ToArray();
        if (named.Where(run => !run.IsFinished).ToArray() is { Length: 1 } live) return live[0];
        if (named.Length == 1) return named[0];
        throw Refused(named.Length > 1 ? $"\"{named[0].Document.Name}\" ran several times: {string.Join(", ", named.Select(run => run.Number))}." : $"There is no run called \"{wanted}\".", "Say: list runs");
    }

    private static AbilityOutcome Told(FlowRun run, string message, bool changed, string detail = "")
    {
        var question = (run as PromptFlowRun)?.PendingInput;
        return AbilityOutcome.Of(message, changed, detail, state: question is null ? run.State.ToString() : "waiting_for_reply",
            nextStep: question is null ? "" : question.Kind == "decision" ? $"It asks yes or no: {question.Message}" : $"It asks: {question.Message}",
            more: [("run_id", run.Id), ("flow_path", run.Document.FilePath)]);
    }

    private AbilityStep Change(AbilityCall call, Func<FlowRun, bool> can, Action<FlowRun> work, string done, string cannot)
    {
        var run = Run(call);
        if (!can(run)) throw Refused($"Run {run.Number} ({run.Document.Name}) {cannot}: {run.State}, {run.Status}.");
        return new(async () =>
        {
            if (!can(run)) throw Refused($"Run {run.Number} ({run.Document.Name}) {cannot}: {run.State}, {run.Status}.");
            var before = run.State;
            work(run);
            TraceLog.I($"Flow Pills run {run.Id}: {done}, by Tlamatini");
            await SettleAsync(() => run.State != before);
            return Told(run, $"Run {run.Number} ({run.Document.Name}) {done}. Now: {run.State}.", true);
        });
    }

    // The run works on its own thread; a moment later its window shows what came of the request.
    private static async Task SettleAsync(Func<bool> done)
    {
        for (int i = 0; i < 30 && !done(); i++) await Task.Delay(100);
    }

    private AbilityStep PrepareAnswer(AbilityCall call)
    {
        if (Run(call) is not PromptFlowRun { PendingInput: { } question } run) throw Refused("That run is not waiting for an answer.", "Say: list runs");
        string text = call.Word("text");
        if (question.Kind == "decision")
            text = AbilityList.Fold(text) switch
            {
                "yes" or "si" or "y" or "true" => "yes", "no" or "n" or "false" => "no",
                _ => throw Refused($"This question needs yes or no: {question.Message}")
            };
        return new(async () =>
        {
            if (!run.Reply(question.Id, text)) throw Refused("That question is no longer waiting for an answer.");
            await SettleAsync(() => run.IsFinished || run.PendingInput is { } next && next.Id != question.Id);
            return Told(run, $"Run {run.Number} received the answer.", true);
        });
    }

    private static string Line(FlowRun run) => $"{run.Number} · {run.Document.Name} · {run.State} · {run.Status}"
        + (run.Started is null ? "" : $" · {run.Elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)}") + ((run as PromptFlowRun)?.PendingInput is null ? "" : " · waits for a reply");

    private AbilityOutcome ListRuns()
    {
        var runs = registry.Runs;
        return AbilityOutcome.Of(runs.Count == 0 ? "Nothing has run since Flow Pills opened." : $"{registry.Active} running, {registry.Waiting} waiting, {runs.Count(run => run.IsFinished)} ended.",
            detail: AbilityOutcome.Lines(runs.Reverse().Select(Line)), more: runs.Count == 0 ? [] : [("run_id", runs[^1].Id)]);
    }

    private AbilityStep ReadRun(AbilityCall call)
    {
        var run = Run(call);
        int lines = (int)call.Number("lines", 40);
        return AbilityStep.Now(() =>
        {
            var text = new List<string>();
            foreach (var log in run.Logs)
            {
                if (run.IsFinished) log.Poll();   // a finished run's thread no longer reads its logs
                var last = log.Lines(lines);
                if (last.Length == 0) continue;
                text.Add($"── {log.Name}");
                text.AddRange(last);
            }
            return Told(run, Line(run), false, AbilityOutcome.Lines(text));
        });
    }

    private AbilityOutcome Limits() => AbilityOutcome.Of(registry.Capacity.Describe(registry.Active, registry.Waiting),
        detail: $"max_runs: {registry.Capacity.MaxRuns} ({registry.Capacity.MaxRunsSource})\nreserve_mb: {registry.Capacity.ReserveBytes >> 20} ({registry.Capacity.ReserveSource})\n"
            + $"python: {(settings.Python.Length == 0 ? "the one Tlamatini uses" : settings.Python)}\nagents_root: {(settings.AgentsRoot.Length == 0 ? "the installed Tlamatini" : settings.AgentsRoot)}");

    // python and agents_root name programs that flows will run, so they are always asked in this window.
    private AbilityStep PrepareLimit(AbilityCall call)
    {
        string setting = call.Word("setting").ToLowerInvariant(), value = call.Word("value");
        bool automatic = AbilityList.Fold(value) is "automatic" or "automatico" or "default" or "auto";
        System.Text.Json.Nodes.JsonNode? saved = null;
        if (setting is "max_runs" or "reserve_mb")
        {
            int highest = setting == "max_runs" ? 4096 : 1_048_576, lowest = setting == "max_runs" ? 1 : 0;
            if (!automatic)
                saved = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number >= lowest && number <= highest ? number
                    : throw Refused($"{setting} is a whole number from {lowest} to {highest}, or automatic.");
        }
        else if (!automatic)
        {
            if (!Path.IsPathFullyQualified(value) || value.StartsWith(@"\\", StringComparison.Ordinal) || value.StartsWith("//", StringComparison.Ordinal)) throw Refused("Write a whole path on this computer, or automatic.");
            value = Path.GetFullPath(value);
            if (setting == "python" ? !File.Exists(value) || !Path.GetFileName(value).Equals("python.exe", StringComparison.OrdinalIgnoreCase) : !Directory.Exists(value))
                throw Refused(setting == "python" ? "That is not a python.exe on this computer." : "That folder does not exist.");
            saved = value;
        }
        return AbilityStep.Now(() =>
        {
            FlowPillsSettings.Save(setting, saved);
            TraceLog.I($"Flow Pills setting, asked by Tlamatini: {setting} = {(automatic ? "automatic" : value)}");
            return AbilityOutcome.Of($"{setting} is now {(automatic ? "automatic" : value)}.", changed: true, value: automatic ? "automatic" : value,
                nextStep: "It applies the next time Flow Pills opens. Say: restart flow pills");
        })
        with { AlwaysAsk = setting is "python" or "agents_root", Names = new Dictionary<string, string> { ["value"] = automatic ? "automatic" : value } };
    }
}
