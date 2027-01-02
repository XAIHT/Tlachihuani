// Tlachihuani — Angela López Mendoza · XAIHT
using System.Text.Json.Nodes;
using Tlachihuani.Tray;

internal static class ServicesPanelChecks
{
    private static void Require(bool passed, string reason)
    {
        if (!passed) throw new InvalidOperationException(reason);
    }

    private static void CheckErasureRows()
    {
        var item = new JsonObject
        {
            ["location"] = "service", ["path"] = "edition/notes.txt", ["bytes"] = 17L,
            ["absolute_path"] = @"C:\service\job\edition\notes.txt"
        };
        var original = ServiceDialogs.ErasureFileText(item);
        item["location"] = "downloads";
        item["absolute_path"] = @"C:\content_generated\job\edition\notes.txt";
        var copy = ServiceDialogs.ErasureFileText(JsonNode.Parse(item.ToJsonString()));
        Require(original.Contains("Service working copy") && original.Contains("17 bytes")
            && original.EndsWith(@"\service\job\edition\notes.txt", StringComparison.Ordinal)
            && copy.Contains("Delivered copy") && copy.EndsWith(@"C:\content_generated\job\edition\notes.txt", StringComparison.Ordinal),
            "The two reviewed copies must show distinct locations, byte counts and full paths.");
        foreach (var invalid in new string?[] { null, "edition/notes.txt", "C:\\job\\a\nother", "C:\\job\\a\u202Etxt" })
        {
            item["absolute_path"] = invalid;
            try { ServiceDialogs.ErasureFileText(item); }
            catch (InvalidDataException) { continue; }
            throw new InvalidOperationException("An ambiguous erasure path could be authorized.");
        }
    }

    private static JsonObject Running() => new()
    {
        ["provider"] = "torrenter", ["enabled"] = true, ["engine"] = true, ["web"] = true, ["port"] = 12064
    };

    internal static async Task Run()
    {
        CheckErasureRows();
        static Task<string> Host() => Task.FromResult("running");
        static Task<JobsPanelState> Observe(JsonObject status) =>
            JobsPanelState.ObserveAsync(Host, (_, _) => Task.FromResult(status), default);

        var busyReply = Running();
        busyReply["engine_busy"] = true;
        var busy = await JobsPanelState.ObserveAsync(Host, (request, _) =>
        {
            Require((string?)request["op"] == "status" && (bool?)request["include_impact"] == true,
                "The Services panel must use the bounded status request.");
            return Task.FromResult(busyReply);
        }, default);
        Require(busy.EngineLine.Item1 == Mood.Busy && busy.WebLine.Item1 == Mood.Busy &&
            busy.Web && busy.CanRestart && !busy.CanStart && busy.Records is null,
            "A busy engine hid the running workspace, disabled recovery or fabricated a count.");

        var changing = await Observe(new JsonObject
        {
            ["provider"] = "torrenter", ["enabled"] = false, ["engine"] = false,
            ["web"] = false, ["engine_busy"] = true
        });
        Require(!changing.CanStart && changing.WebLine.Item1 == Mood.Busy && changing.EngineLine.Item1 == Mood.Busy,
            "An ongoing restart was treated as an explicit stop.");

        var requests = new List<bool?>();
        var slow = await JobsPanelState.ObserveAsync(Host, (request, _) =>
        {
            requests.Add((bool?)request["include_impact"]);
            if (requests.Count == 1) throw new OperationCanceledException();
            return Task.FromResult(Running());
        }, default);
        Require(requests.SequenceEqual([true, false]) && slow.Engine && slow.Web && slow.Busy && slow.CanRestart,
            "A legacy inventory timeout should fall back to the lightweight provider request once.");

        var unavailable = await JobsPanelState.ObserveAsync(Host, (_, _) => throw new TimeoutException(), default);
        Require(unavailable.Host == "running" && unavailable.Problem is not null && !unavailable.CanStart &&
            unavailable.EngineLine.Item1 == Mood.Problem && unavailable.WebLine.Item1 == Mood.Problem,
            "A pipe timeout incorrectly claimed that the workspace was off.");
        var incomplete = await Observe(new JsonObject { ["provider"] = "torrenter" });
        Require(!incomplete.CanStart && !incomplete.CanRestart && incomplete.Problem is not null,
            "Incomplete status was treated as a disabled engine.");

        var reply = Running();
        reply["impact"] = new JsonObject { ["active"] = 1 };
        var partial = await Observe(reply);
        Require(partial.Web && partial.Records is null && !partial.EngineLine.Item2.Contains("no transfers"),
            "An incomplete count was shown as an empty queue.");
        reply["impact"]!["records"] = 2;
        var recovered = await Observe(reply);
        Require(recovered.EngineLine.Item1 == Mood.On && recovered.WebLine.Item1 == Mood.On &&
            recovered.Active == 1 && recovered.Records == 2 && recovered.Impact.Contains("2 records"),
            "The next poll did not restore transfer totals and normal status.");

        var stopped = await JobsPanelState.ObserveAsync(() => Task.FromResult("stopped"),
            (_, _) => throw new InvalidOperationException("Contacted a stopped service."), default);
        Require(stopped.CanStart && !stopped.CanRestart && stopped.WebLine.Item1 == Mood.Off && stopped.Problem is null,
            "Stopped service handling regressed.");

        using var closing = new CancellationTokenSource();
        int calls = 0;
        try
        {
            await JobsPanelState.ObserveAsync(Host, (_, _) =>
            {
                calls++;
                closing.Cancel();
                throw new OperationCanceledException(closing.Token);
            }, closing.Token);
            throw new InvalidOperationException("Closing the panel swallowed cancellation.");
        }
        catch (OperationCanceledException) when (closing.IsCancellationRequested) { }
        Require(calls == 1, "Closing the panel issued a second request.");
        Console.WriteLine("PASS XT Services: busy, delayed, unavailable, incomplete, recovered, stopped and closing.");
    }
}
