// Tlachihuani — Angela López Mendoza · XAIHT
using Tlachihuani.Contracts;

namespace Tlachihuani.Tray;

// An explicit Start Services is an attempt at every component. No opt-in setting, missing
// installation or failed dependency in one branch may prevent the other branches starting.
internal sealed record TrayStartActions(
    Func<CancellationToken, Task> Primary,
    Func<CancellationToken, Task> Jobs,
    Func<CancellationToken, Task> RemoteController,
    Func<CancellationToken, Task> HandGI,
    Func<CancellationToken, Task> FlowPills)
{
    internal async Task StartAsync(CancellationToken token)
    {
        var actions = new (string Name, Func<CancellationToken, Task> Start)[]
        {
            ("Tlachihuani", Primary), ("Tlachihuani.Jobs / Torrenter", Jobs),
            ("Remote-Controller", RemoteController), ("HandGI", HandGI), ("Flow Pills", FlowPills)
        };
        var failures = await Task.WhenAll(actions.Select(action => Task.Run(async () =>
        {
            token.ThrowIfCancellationRequested();
            TraceLog.I($"Start Services: attempting {action.Name}");
            try
            {
                await action.Start(token);
                TraceLog.I($"Start Services: {action.Name} started or already running");
                return (Exception?)null;
            }
            catch (Exception ex) when (!token.IsCancellationRequested && ex is not OutOfMemoryException)
            {
                TraceLog.E($"Start Services: {action.Name} failed", ex);
                return new InvalidOperationException($"{action.Name}: {ex.Message}", ex);
            }
        }, token)));
        token.ThrowIfCancellationRequested();
        var failed = failures.OfType<Exception>().ToArray();
        if (failed.Length > 0)
            throw new AggregateException("Every component was attempted. Could not start: "
                + string.Join("; ", failed.Select(e => e.Message)), failed);
    }
}

internal interface ITrayServices
{
    Task<ServiceSnapshot> ObserveAsync(CancellationToken token);
    Task<ServiceSnapshot> StartAsync(CancellationToken token);
    Task StopAsync(CancellationToken token);
    Task EndAllAsync(CancellationToken token);
}
