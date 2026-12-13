using System.Text.Json.Nodes;

namespace Tlachihuani.Jobs;

internal sealed class TorrenterProvider(JobsSettings settings, ILogger log) : IJobProvider
{
    public string Id => "torrenter";
    private readonly WorkerChannel worker = new();
    private readonly SemaphoreSlim lifecycle = new(1, 1);
    private CancellationTokenSource? webStop;
    private Task? webTask;
    private volatile bool webReady;
    private volatile bool enabled;
    private string Disabled => Path.Combine(settings.State, "torrenter.disabled");

    public async Task RunAsync(CancellationToken token)
    {
        enabled = !File.Exists(Disabled);
        while (!token.IsCancellationRequested)
        {
            // Every 2 seconds: written only when the engine or the web part has to be (re)started.
            using var pass = Tlachihuani.Contracts.TraceLog.Pass("Jobs provider check");
            await lifecycle.WaitAsync(token);
            try
            {
                if (enabled && !worker.Running) worker.Start(settings);
                if (enabled && (webTask is null || webTask.IsCompleted))
                {
                    webStop?.Dispose();
                    webStop = CancellationTokenSource.CreateLinkedTokenSource(token);
                    webTask = PumpWeb(webStop.Token);
                }
            }
            catch (Exception ex) { log.LogError("Provider start failed: {Message}", ex.Message); }
            finally { lifecycle.Release(); }
            await Task.Delay(2000, token);
        }
    }
    public async Task Halt()
    {
        await StopWeb();
        worker.Dispose();
    }
    private async Task StopWeb()
    {
        if (webStop is not null) await webStop.CancelAsync();
        if (webTask is not null) await webTask;
        webTask = null;
        webStop?.Dispose(); webStop = null;
    }
    private async Task PumpWeb(CancellationToken token)
    {
        try
        {
            using var web = WorkerChannel.Spawn(Environment.ProcessPath!, ["--web", settings.Port.ToString()]);
            try
            {
                if (await web.StandardOutput.ReadLineAsync(token) != "READY") throw new IOException("Web did not bind its port.");
                webReady = true;
                while (await web.StandardOutput.ReadLineAsync(token) is string line)
                {
                    // One pass per web request, compared with the previous one of the same method and path.
                    using var pass = Tlachihuani.Contracts.TraceLog.Pass("Jobs web request");
                    var req = JsonNode.Parse(line)!.AsObject();
                    pass.Rename("Jobs web request " + (string?)req["method"] + " " + (string?)req["path"]);
                    // Only Windows-authenticated native clients may enter the admin channel.
                    req.Remove("admin"); req.Remove("owner");
                    JsonObject reply;
                    try { reply = await worker.Request(req, token); }
                    catch (Exception ex) when ((ex is TimeoutException or IOException) && !token.IsCancellationRequested)
                    {
                        // One unanswered request gets 503; the web facade and a busy engine stay
                        // up. Closing the facade here restarted both (Angela, 26 November 2026).
                        log.LogWarning("Torrenter engine did not answer {Method} {Path}: {Message}", (string?)req["method"], (string?)req["path"], ex.Message);
                        reply = WorkerChannel.BusyResponse();
                    }
                    await web.StandardInput.WriteLineAsync(reply.ToJsonString().AsMemory(), token);
                }
            }
            finally
            {
                webReady = false;
                web.StandardInput.Close();
                if (!web.WaitForExit(1500)) web.Kill(true);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { log.LogWarning("Web facade unavailable: {Message}", ex.Message); }
    }
    private JsonObject Snapshot() => new()
    {
        ["provider"] = Id, ["enabled"] = enabled, ["engine"] = worker.Running,
        ["web"] = webReady, ["port"] = settings.Port
    };

    public async Task<JsonObject> CommandAsync(JsonObject req, string sid, CancellationToken token)
    {
        var op = (string?)req["op"];
        // Explicit observations never queue behind a lifecycle change. A panel
        // can request best-effort transfer counts while readiness skips them.
        // Legacy status calls without the option still wait for a settled state.
        var observe = op == "status" ? (bool?)req["include_impact"] : null;
        if (observe.HasValue)
        {
            token.ThrowIfCancellationRequested();
            if (!observe.Value) return Snapshot();
            if (!await lifecycle.WaitAsync(0, token))
            {
                var busy = Snapshot();
                busy["engine_busy"] = true;
                return busy;
            }
        }
        else await lifecycle.WaitAsync(token);
        JsonObject reply;
        try
        {
            if (op is "stop" or "restart")
            {
                if (op == "stop") File.WriteAllText(Disabled, "stopped");
                enabled = false;
                await Halt();
            }
            if (op is "start" or "restart") { File.Delete(Disabled); enabled = true; }
            if (op == "restart-web" && enabled) await StopWeb();
            if (op is "status" or "start" or "stop" or "restart" or "restart-web")
            {
                reply = Snapshot();
                if (op == "status" && worker.Running)
                {
                    try
                    {
                        var impact = await worker.Request(new() { ["admin"] = true, ["op"] = "impact", ["owner"] = sid }, token, probe: observe == true);
                        reply["impact"] = impact["body"]?.DeepClone();
                    }
                    catch (IOException) { reply["engine"] = false; }
                    catch (TimeoutException) { reply["engine_busy"] = true; }
                }
            }
            else if (op is "issue" or "approve-delete" or "pending-deletions" or "deletion-details" or "revoke")
            {
                req["admin"] = true; req["owner"] = sid;
                try { reply = await worker.Request(req, token); }
                catch (TimeoutException) { reply = WorkerChannel.BusyResponse(); }
            }
            else reply = new() { ["error"] = "Unknown provider operation." };
        }
        finally { lifecycle.Release(); }
        return reply;
    }
}
