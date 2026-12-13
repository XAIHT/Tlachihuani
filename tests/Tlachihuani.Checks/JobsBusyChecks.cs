// Tlachihuani — Angela López Mendoza · XAIHT
using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.Extensions.Logging.Abstractions;
using Tlachihuani.Jobs;

internal static class JobsBusyChecks
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

    internal static async Task Run()
    {
        var provider = new TorrenterProvider(new("fixture", "fixture", ".", 12064, true), NullLogger.Instance);
        var lifecycle = (SemaphoreSlim)typeof(TorrenterProvider).GetField("lifecycle", Fields)!.GetValue(provider)!;
        var worker = (WorkerChannel)typeof(TorrenterProvider).GetField("worker", Fields)!.GetValue(provider)!;
        // The echo subprocess exposes exactly which commands were written. Feed
        // replies separately to simulate a stalled tick without sleeping or
        // accessing any installed Jobs service, credentials or transfers.
        var start = new ProcessStartInfo(Path.ChangeExtension(typeof(JobsBusyChecks).Assembly.Location, ".exe"))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true };
        start.ArgumentList.Add("--worker-channel-echo");
        using var child = Process.Start(start)!;
        var replies = Channel.CreateUnbounded<string>();
        typeof(WorkerChannel).GetField("process", Fields)!.SetValue(worker, child);
        typeof(WorkerChannel).GetField("replies", Fields)!.SetValue(worker, replies);
        typeof(TorrenterProvider).GetField("enabled", Fields)!.SetValue(provider, true);
        typeof(TorrenterProvider).GetField("webReady", Fields)!.SetValue(provider, true);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var token = deadline.Token;
        Task<JsonObject> Panel() => provider.CommandAsync(new() { ["op"] = "status", ["include_impact"] = true }, "fixture", token);
        async Task<JsonNode> Written() => JsonNode.Parse((await child.StandardOutput.ReadLineAsync(token))!)!;
        try
        {
            await lifecycle.WaitAsync(token);
            try
            {
                CheckBusy(await Panel().WaitAsync(TimeSpan.FromSeconds(1)));
                Require(lifecycle.CurrentCount == 0, "The panel released another caller's lifecycle lock.");
            }
            finally { lifecycle.Release(); }
            Console.WriteLine("PASS Jobs: observing a lifecycle change neither blocks nor takes over the lifecycle");

            var write = worker.Request(new() { ["id"] = "mutation", ["method"] = "POST" }, token);
            Require((string?)(await Written())["id"] == "mutation", "Expected the mutation on the wire.");
            var panel = Panel();
            await RequireBusyRead(worker);
            CheckBusy(await panel.WaitAsync(TimeSpan.FromSeconds(3)));
            Require(!write.IsCompleted, "A timed-out observation interrupted the in-flight write.");
            await replies.Writer.WriteAsync("""{"id":"receipt"}""", token);
            Require((string?)(await write)["id"] == "receipt", "The mutation lost its own reply.");
            Console.WriteLine("PASS Jobs: queued reads and transfer counts return busy while a write retains its reply");

            var slow = Panel();
            Require((string?)(await Written())["op"] == "impact", "A rejected read reached the worker.");
            CheckBusy(await slow.WaitAsync(TimeSpan.FromSeconds(3)));
            await RequireBusyRead(worker);
            Require(worker.Running, "A missing optional count killed a live worker.");
            await replies.Writer.WriteAsync("""{"body":{"active":0,"records":99}}""", token);
            var recovered = Panel();
            Require((string?)(await Written())["op"] == "impact", "Another request was sent while a reply was owed.");
            await replies.Writer.WriteAsync("""{"body":{"active":1,"records":2}}""", token);
            var status = await recovered;
            Require((int?)status["impact"]?["active"] == 1 && (int?)status["impact"]?["records"] == 2
                && !status.ContainsKey("engine_busy"), "A stale count was reported after worker recovery.");
            Console.WriteLine("PASS Jobs: overdue probe returns busy, discards only its late reply, then reports fresh counts");
        }
        finally
        {
            await deadline.CancelAsync();
            await provider.Halt();
        }
    }

    private static async Task RequireBusyRead(WorkerChannel worker)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try { await worker.Request(new() { ["method"] = "GET", ["path"] = "torrents" }, deadline.Token); }
        catch (TimeoutException) { return; }
        throw new InvalidOperationException("A blocked GET must report busy.");
    }

    private static void CheckBusy(JsonObject status) =>
        Require((bool?)status["enabled"] == true && (bool?)status["engine"] == true && (bool?)status["web"] == true
            && (bool?)status["engine_busy"] == true && !status.ContainsKey("impact"),
            "An unavailable inventory must not report a stopped engine, offline web facade or invented counts.");

    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}
