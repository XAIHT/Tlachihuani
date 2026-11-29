// Tlachihuani — Angela López Mendoza · XAIHT
namespace HandGI.App;

// UI-owned camera intent. Stop invalidates every pending enumeration/start, joins that
// request, then tears down the engine. Closing invalidates it without blocking the UI.
internal sealed class CameraStartGate
{
    private CancellationTokenSource? request;
    private Task start = Task.CompletedTask, stop = Task.CompletedTask;
    private bool closed;
    private int revision;
    internal bool Starting { get; private set; }

    internal Task StartAsync(Func<CancellationToken, Task> action)
    {
        if (closed || Starting || !stop.IsCompleted) return start;
        revision++;
        request = new CancellationTokenSource();
        Starting = true;
        return start = RunAsync(action, request);
    }

    private async Task RunAsync(Func<CancellationToken, Task> action, CancellationTokenSource owner)
    {
        try { await action(owner.Token); }
        catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
        finally
        {
            Starting = false;
            if (ReferenceEquals(request, owner)) request = null;
            owner.Dispose();
        }
    }

    internal Task StopAsync(Func<Task> action)
    {
        revision++;
        if (!stop.IsCompleted) return stop;
        request?.Cancel();
        return stop = StopCoreAsync(start, action);
    }

    internal async Task RestartAsync(Func<CancellationToken, Task> action, Func<Task> stopAction)
    {
        var pendingStop = StopAsync(stopAction);
        int intent = revision;
        await pendingStop;
        // A later Stop, Close or camera choice supersedes this choice while teardown runs.
        if (!closed && revision == intent) await StartAsync(action);
    }

    private static async Task StopCoreAsync(Task pending, Func<Task> action)
    {
        // Even a failed startup must not skip teardown.
        try { await pending; }
        finally { await action(); }
    }

    internal void Close()
    {
        closed = true;
        revision++;
        request?.Cancel();
    }
}
