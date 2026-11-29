// Tlachihuani — Angela López Mendoza · XAIHT
using HandGI.App;
using HandGI.Core.Engine;

internal static class GestureHostChecks
{
    private static void Require(bool value, string message)
    { if (!value) throw new InvalidOperationException(message); }

    internal static async Task Run()
    {
        int actions = 0, stops = 0;
        var gate = new CameraStartGate();
        var enumerated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var starting = gate.StartAsync(async token =>
        {
            await enumerated.Task.WaitAsync(token);
            token.ThrowIfCancellationRequested();
            actions++;
        });
        var duplicate = gate.StartAsync(_ => { actions += 100; return Task.CompletedTask; });
        Require(ReferenceEquals(starting, duplicate), "Repeated Start launched a second enumeration.");
        await gate.StopAsync(() => { stops++; return Task.CompletedTask; });
        enumerated.SetResult(); await starting;
        Require(actions == 0 && stops == 1 && !gate.Starting, "Camera started after Stop canceled its enumeration.");
        Console.WriteLine("PASS camera intent: duplicate Start coalesces; Stop invalidates pending enumeration before camera launch.");

        await gate.StartAsync(_ => { actions++; return Task.CompletedTask; });
        Require(actions == 1, "An explicit restart after Stop was lost.");
        var delayed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        starting = gate.StartAsync(async token => { await delayed.Task.WaitAsync(token); actions++; });
        gate.Close(); delayed.SetResult(); await starting;
        await gate.StartAsync(_ => { actions += 100; return Task.CompletedTask; });
        Require(actions == 1, "Closing resurrected camera activity.");
        Console.WriteLine("PASS camera intent: explicit restart works; closure cancels pending and rejects future starts.");

        var failed = new CameraStartGate();
        try { await failed.StartAsync(_ => throw new IOException("enumeration failed")); }
        catch (IOException) { }
        try { await failed.StopAsync(() => { stops++; return Task.CompletedTask; }); }
        catch (IOException) { }
        Require(stops == 2 && !failed.Starting, "Failed startup prevented teardown.");
        Console.WriteLine("PASS camera intent: failed startup still tears down and releases its gate.");

        var switching = new CameraStartGate();
        var draining = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int switched = 0;
        var change = switching.RestartAsync(_ => { switched++; return Task.CompletedTask; }, () => draining.Task);
        var requestedStop = switching.StopAsync(() => Task.CompletedTask);
        draining.SetResult(); await Task.WhenAll(change, requestedStop);
        Require(switched == 0, "A camera choice restarted capture after a later Stop.");
        await switching.RestartAsync(_ => { switched++; return Task.CompletedTask; }, () => Task.CompletedTask);
        Require(switched == 1, "A new explicit camera choice did not start.");
        Console.WriteLine("PASS camera switching: later Stop supersedes a pending change; an explicit later change works.");

        var state = EngineState.Faulted;
        int code = await Tools.FinishRunAsync(state, () => { state = EngineState.Stopped; return Task.CompletedTask; });
        Require(code == 1 && state == EngineState.Stopped, "CLI lost a runtime fault when cleanup changed state to Stopped.");
        Require(await Tools.FinishRunAsync(EngineState.Running, () => Task.CompletedTask) == 0, "Normal CLI completion failed.");
        Console.WriteLine("PASS command-line run: cleanup preserves failure exit code; ordinary completion succeeds.");
    }
}
