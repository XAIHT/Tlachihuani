// Tlachihuani — Angela López Mendoza · XAIHT
using System.Text.Json.Nodes;

namespace Tlachihuani.Tray;

// One observation paints both lines and controls. A missing count is different from a
// stopped provider, and SCM running alone cannot tell us whether the web process is up.
internal sealed record JobsPanelState(string Host, string? Problem = null, bool Enabled = false,
    bool Engine = false, bool Web = false, bool Busy = false, int? Active = null, int? Records = null)
{
    internal static JsonObject StatusRequest(bool includeImpact) =>
        new() { ["op"] = "status", ["include_impact"] = includeImpact };

    internal static async Task<JobsPanelState> ObserveAsync(Func<Task<string>> query,
        Func<JsonObject, TimeSpan, Task<JsonObject>> call, CancellationToken token)
    {
        string host = "unknown";
        try
        {
            host = await query();
            if (host != "running") return new(host);
            JsonObject status;
            bool delayed = false;
            try
            {
                status = await call(StatusRequest(true), TimeSpan.FromSeconds(4));
            }
            catch (Exception ex) when (!token.IsCancellationRequested && ex is OperationCanceledException or TimeoutException)
            {
                // Older hosts may still be waiting for the inventory. Only retry the read,
                // using the independent provider observation that skips the worker queue.
                delayed = true;
                status = await call(StatusRequest(false), ServiceProbes.ProbeBudget);
            }
            if ((string?)status["provider"] != "torrenter" || (bool?)status["enabled"] is not bool enabled ||
                (bool?)status["engine"] is not bool engine || (bool?)status["web"] is not bool web)
                throw new InvalidDataException("Incomplete Torrenter status.");

            bool busy = delayed || (bool?)status["engine_busy"] == true;
            if (!busy && status["impact"] is JsonObject counts &&
                counts["active"] is JsonValue a && a.TryGetValue<int>(out int active) && active >= 0 &&
                counts["records"] is JsonValue r && r.TryGetValue<int>(out int records) && records >= 0)
                return new(host, null, enabled, engine, web, false, active, records);
            return new(host, null, enabled, engine, web, busy);
        }
        catch (Exception ex) when (!token.IsCancellationRequested && ex is not OutOfMemoryException)
        {
            return new(host, ex is OperationCanceledException or TimeoutException ? "Status timed out" : ex.Message);
        }
    }

    internal bool CanStart => Host == "stopped" || (Host == "running" && Problem is null && !Enabled && !Busy);
    internal bool CanRestart => Host == "running" && Enabled;

    internal string Impact => Records is null ? "Transfer counts are unavailable."
        : $"{Active} active transfers across {Records} records.";

    internal (Mood, string) EngineLine => Host switch
    {
        "not_installed" => (Mood.Off, "Not installed   ·   comes with the Jobs host"),
        "running" when Problem is not null => (Mood.Problem, "Status unavailable   ·   retrying…"),
        "running" when !Enabled && Busy => (Mood.Busy, "Updating status…"),
        "running" when !Enabled => (Mood.Off, "Stopped"),
        "running" when !Engine => (Mood.Busy, "Getting ready…"),
        "running" when Busy => (Mood.Busy, "Busy   ·   checking transfer counts…"),
        "running" when Records is null => (Mood.Busy, "Running   ·   counts unavailable"),
        "running" => (Mood.On, "Ready   ·   " + (Records == 0 ? "no transfers"
            : Active == 0 ? $"none active of {Records} transfers" : $"{Active} active of {Records} transfers")),
        "start_pending" => (Mood.Busy, "Waiting for the Jobs host…"),
        "stop_pending" => (Mood.Busy, "Stopping…"),
        "stopped" => (Mood.Off, "Stopped   ·   Start also starts the Jobs host"),
        _ => (Mood.Problem, "Status unavailable")
    };

    internal (Mood, string) WebLine => Host switch
    {
        "running" when Problem is not null => (Mood.Problem, "Status unavailable   ·   retrying…"),
        "running" when Web && (Busy || !Engine) => (Mood.Busy, "Listening   ·   waiting for the engine"),
        "running" when Web => (Mood.On, "Ready   ·   127.0.0.1:12064"),
        "running" when Enabled => (Mood.Busy, "Getting ready…"),
        "running" when Busy => (Mood.Busy, "Updating status…"),
        "not_installed" => (Mood.Off, "Not installed   ·   comes with the Jobs host"),
        "start_pending" => (Mood.Busy, "Waiting for the Jobs host…"),
        "stop_pending" => (Mood.Busy, "Stopping…"),
        "running" or "stopped" => (Mood.Off, "Off   ·   runs with the Torrent engine"),
        _ => (Mood.Problem, "Status unavailable")
    };
}
