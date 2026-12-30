// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (requests can carry private text; what is asked, approved and done is written explicitly)
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json.Nodes;
using Tlachihuani.Contracts;

namespace Tlachihuani.Windows;

// The side of HandGI, Flow Pills and XT that serves the door. Every request is checked against the
// ability list here again, because any program of the same Windows user can open these pipes. What
// needs the person's permission is asked in a window of the program that will do it, so no caller can
// say that it was approved, and the question names exactly what was found (AbilityStep), not the
// words of the request. Everything runs on the window thread, where the pipes deliver it.
//
//   do      starts one ability; the answer is its result, or "pending" while it works or asks
//   result  asks for a pending one again; a question nobody waits for closes by itself
public sealed class AbilityDesk(Func<AbilityCall, Task<AbilityStep>> prepare, Func<AbilityQuestion, Func<bool>, Task<bool>> ask)
{
    private const int MaximumJobs = 64;
    private static readonly TimeSpan Forgotten = TimeSpan.FromSeconds(8), Kept = TimeSpan.FromMinutes(5);
    private sealed class Job(string ability) { internal string Ability => ability; internal Task<AbilityOutcome> Work = null!; internal long Asked = Stopwatch.GetTimestamp(); internal bool Told; }
    private readonly Dictionary<string, Job> jobs = new(StringComparer.Ordinal);
    private bool asking;

    // Null when the request is not for the desk.
    public JsonObject? Answer(JsonObject request)
    {
        try
        {
            switch ((string?)request["op"])
            {
                case "do":
                    var call = AbilityCall.Read(request);
                    if (jobs.TryGetValue(call.Id, out var again)) return Reply(call.Id, again);   // a repeated request is the same one
                    AbilityList.Check(call);
                    foreach (var old in jobs.Where(item => item.Value.Work.IsCompleted && Stopwatch.GetElapsedTime(item.Value.Asked) > Kept).Select(item => item.Key).ToArray()) jobs.Remove(old);
                    if (jobs.Count >= MaximumJobs)
                    {
                        // Only work that goes on fills the desk: the oldest answer already given, or that nobody came for, makes room.
                        string? oldest = jobs.Where(item => item.Value.Work.IsCompleted && (item.Value.Told || Stopwatch.GetElapsedTime(item.Value.Asked) > Forgotten))
                            .OrderBy(item => item.Value.Asked).Select(item => item.Key).FirstOrDefault();
                        if (oldest is null) throw new AbilityException("busy", "Tlachihuani is still doing other things for Tlamatini.", "Try again in a moment.");
                        jobs.Remove(oldest);
                    }
                    var job = new Job(call.Ability);
                    job.Work = RunAsync(call, job);
                    jobs[call.Id] = job;
                    return Reply(call.Id, job);
                case "result":
                    string id = (string?)request["request_id"] ?? "";
                    return jobs.TryGetValue(id, out var known) ? Reply(id, known)
                        : Fault(new AbilityException("failed", "Tlachihuani no longer knows this request."));
                default: return null;
            }
        }
        catch (Exception ex) when (ex is AbilityException or InvalidOperationException or FormatException) { return Fault(ex); }
    }

    private async Task<AbilityOutcome> RunAsync(AbilityCall call, Job job)
    {
        var step = await prepare(call);
        if (call.CheckOnly) return step.Checked ?? AbilityOutcome.Of("This can be done. Nothing was changed.");
        if (AbilityList.Question(call, step) is { } question)
        {
            if (asking) throw new AbilityException("busy", "Tlachihuani is already asking the person something.", "Answer that window first.");
            asking = true;
            bool yes;
            TraceLog.I($"Tlamatini asks for {call.Ability}; Tlachihuani asks the person in its own window");
            try { yes = await ask(question, () => Stopwatch.GetElapsedTime(job.Asked) < Forgotten); }
            finally { asking = false; }
            TraceLog.I($"{call.Ability}: the person {(yes ? "said yes" : "did not say yes")}");
            if (!yes) throw new AbilityException("denied", "The person did not allow this in Tlachihuani's window, so nothing was done.");
        }
        var outcome = await step.Do();
        if (outcome.Changed) TraceLog.I($"Tlamatini ({call.Origin}): {call.Ability} done");
        return outcome;
    }

    private static JsonObject Reply(string id, Job job)
    {
        job.Asked = Stopwatch.GetTimestamp();
        if (!job.Work.IsCompleted) return new() { ["ok"] = true, ["pending"] = id };
        job.Told = true;
        if (job.Work.IsCompletedSuccessfully)
            return new() { ["ok"] = true, ["changed"] = job.Work.Result.Changed, ["result"] = job.Work.Result.Result.DeepClone() };
        return Fault(job.Work.Exception?.InnerException ?? new AbilityException("timeout", "Tlachihuani did not finish in time."), job.Ability);
    }

    public static JsonObject Fault(Exception error, string ability = "")
    {
        var known = Understand(error);
        if (error is not AbilityException) TraceLog.W($"{(ability.Length > 0 ? ability : "A request of Tlamatini")} was not done ({known.Code}): {error.GetType().Name}: {error.Message}");
        return new() { ["ok"] = false, ["error"] = new JsonObject { ["code"] = known.Code, ["message"] = known.Message, ["next_step"] = known.NextStep } };
    }

    // Tlachihuani's own sentences ("Choose at least one finish state.") reach the person as they are.
    public static AbilityException Understand(Exception error) => error switch
    {
        AbilityException known => known,
        AggregateException { InnerExceptions.Count: 1 } one => Understand(one.InnerException!),
        Tlachihuani.Core.LifecycleException life => new(life.Code is "not_running" or "not_installed" or "busy" or "timeout" ? life.Code
            : life.Code is "access_denied" or "invalid_request" ? "refused" : "failed", life.Message),
        TimeoutException or OperationCanceledException => new("timeout", error is TimeoutException ? error.Message : "Tlachihuani did not finish in time."),
        UnauthorizedAccessException or Win32Exception { NativeErrorCode: 5 } => new("refused", "Windows did not allow it: " + error.Message),
        InvalidDataException or InvalidOperationException or ArgumentException => new("refused", error.Message),
        _ => new("failed", error.Message)
    };
}
