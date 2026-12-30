// Tlachihuani — Angela López Mendoza · XAIHT
using System.Reflection;
using Tlachihuani.Client;
using Tlachihuani.Contracts;

namespace Tlachihuani.Tray;

internal sealed partial class TrayContext : ApplicationContext
{
    private readonly Controller controller = new();
    private readonly ITrayServices services;
    private readonly SemaphoreSlim serial = new(1);
    private readonly CancellationTokenSource closing = new();
    private readonly NotifyIcon tray;
    private readonly Icon icon;
    private readonly Icon grayIcon;
    private readonly StatusForm form;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 3000 };
    private readonly TrayMenu menu;
    private readonly WindowActivation activation;
    private bool changing;
    private bool exitDialogOpen, ending;
    private CancellationTokenSource? mutationCancellation;
    private Task currentMutation = Task.CompletedTask;
    private readonly Func<CancellationToken, Task>[] backgroundWork;
    private CancellationTokenSource residents = new();
    private Task[] backgroundTasks = [];
    private string progress = "";
    private bool resourcesDisposed;
    private ControlReply? last;
    private JobsState? jobs;
    private RemoteControllerState? remoteController;

    internal TrayContext(bool show, EventWaitHandle showSignal, ITrayServices? serviceOverride = null,
        Func<CancellationToken, Task>[]? backgroundOverride = null)
    {
        services = serviceOverride ?? new TrayServices(controller);
        backgroundWork = backgroundOverride ?? [t => new RcApplicationBroker().RunAsync(t), t => XaihtLinks.Shared.RunAsync(t)];
        using var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("Tlachihuani.XT.ico")!;
        icon = new Icon(resource);
        grayIcon = TrayIcons.Grayscale(icon);
        form = new StatusForm(icon);
        form.MaintenanceExitRequested += ExitForMaintenance;
        // A tray started without --show still needs a top-level HWND for Restart Manager.
        // Creating its handle does not show or activate the overview.
        _ = form.Handle;
        activation = new WindowActivation(form, showSignal, ShowPanel);
        form.Requested += operation => _ = RunAsync(operation);
        form.ExitRequested += RequestExit;
        menu = new TrayMenu(ShowPanel, ShowRemoteController, ShowFlowPills, RunAsync, RequestExit);
        tray = new NotifyIcon { Icon = grayIcon, Text = "Tlachihuani — Checking services", ContextMenuStrip = menu, Visible = true };
        // WinForms NotifyIcon handles Explorer's TaskbarCreated message and adds the icon again.
        tray.DoubleClick += (_, _) => ShowPanel();
        UiTrace.Attach(menu, "tray menu");
        tray.MouseClick += (_, e) => UiTrace.Log($"tray icon clicked ({e.Button})");
        tray.MouseDoubleClick += (_, e) => UiTrace.Log($"tray icon double-clicked ({e.Button})");
        tray.BalloonTipShown += (_, _) => UiTrace.Log($"tray balloon shown: {tray.BalloonTipTitle} {tray.BalloonTipText}");
        tray.BalloonTipClicked += (_, _) => UiTrace.Log("tray balloon clicked");
        logCopier.Start();
        timer.Tick += (_, _) => _ = RunAsync("status"); timer.Start();
        if (show) ShowPanel();
        _ = RunAsync("status");
        TlachihuaniLog.Info("xt", $"XT started (version {Application.ProductVersion.Split('+')[0]}, Windows user {Environment.UserName}).");
        StartResidents();
        if (serviceOverride is null) OpenPipe();
    }

    internal bool IconVisible => tray.Visible;
    private void ShowPanel()
    {
        tray.Visible = true;
        WindowActivation.Show(form);
    }

    private void StartResidents()
    {
        var token = residents.Token;
        backgroundTasks = backgroundWork.Select(work => Task.Run(() => work(token))).ToArray();
    }

    private void ShowRemoteController() => RemoteControllerLauncher.Open(form.Visible ? form : null);

    private void ShowFlowPills() => FlowPillsLauncher.Open(form.Visible ? form : null);

    private void ExitForMaintenance()
    {
        if (closing.IsCancellationRequested) return;
        ending = true;
        mutationCancellation?.Cancel();
        // Windows Installer owns service stop/removal. Do not keep this executable mapped
        // for the normal 75-second recovery guard after Windows confirms maintenance exit.
        Tlachihuani.Windows.ForcedStop.CancelRestartGuards();
        TraceLog.I("Windows Restart Manager confirmed maintenance shutdown; XT is exiting.");
        ExitThread();
    }

    internal async void RequestExit()
    {
        if (exitDialogOpen || ending || closing.IsCancellationRequested) return;
        exitDialogOpen = true;
        DialogResult choice;
        try
        {
            // XT itself always has resident monitoring/broker threads, even with all SCM
            // services stopped. Never silently end those connections on an Exit Tray click.
            using var dialog = new ExitTrayForm(icon);
            choice = form.Visible ? dialog.ShowDialog(form) : dialog.ShowDialog();
        }
        finally { exitDialogOpen = false; }
        if (choice == DialogResult.Yes)
        {
            form.Hide(); tray.Visible = false;
            TraceLog.I("XT icon hidden; all services and XT background connections continue. Launch XT to restore it.");
            return;
        }
        if (choice != DialogResult.No) return;
        ending = true;
        ShowPanel();
        progress = "Ending all activity";
        Render();
        try
        {
            // Stop a Start already accepted, then await its completion before issuing stops.
            // No late start is allowed to race past the user's decision to end everything.
            mutationCancellation?.Cancel();
            await currentMutation;
            residents.Cancel();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(150));
            var shutdown = Task.Run(() => services.EndAllAsync(deadline.Token), deadline.Token);
            // Resident cancellation must not prevent the independent services being stopped.
            try { await Task.WhenAll(backgroundTasks).WaitAsync(TimeSpan.FromSeconds(10)); }
            catch (OperationCanceledException) when (residents.IsCancellationRequested) { }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            { TraceLog.W("XT background task did not finish cleanly during exit: " + ex.Message); }
            await shutdown;
            ExitThread();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (residents.IsCancellationRequested && backgroundTasks.All(t => t.IsCompleted))
            {
                residents.Dispose(); residents = new(); StartResidents();
            }
            ending = false;
            ShowPanel(); Render();
            ServiceDialogs.Failure(form, ServiceErrorReport.Create("end-all-and-exit", ex,
                new(last, jobs, remoteController)));
        }
    }

    internal Task RunAsync(string operation) => RunAsync(operation, null);

    // report receives a failure instead of XT's error window; Tlamatini tells it to the person.
    private Task RunAsync(string operation, Action<Exception>? report)
    {
        if (ending || changing || closing.IsCancellationRequested) return Task.CompletedTask;
        if (operation == "status") return RunCoreAsync(operation, closing.Token);
        mutationCancellation?.Dispose();
        mutationCancellation = CancellationTokenSource.CreateLinkedTokenSource(closing.Token);
        return currentMutation = RunCoreAsync(operation, mutationCancellation.Token, report);
    }

    private async Task RunCoreAsync(string operation, CancellationToken token, Action<Exception>? report = null)
    {
        // The status check every 3 seconds is written only when something it sees changes;
        // a Start/Stop the user asked for is always written in full.
        using var pass = operation == "status" ? TraceLog.Pass("XT status check") : default;
        if (changing || closing.IsCancellationRequested) return;
        bool mutation = operation != "status";
        if (!mutation && !serial.Wait(0)) return;
        if (mutation)
        {
            changing = true;
            progress = operation switch
            {
                "start-services" => "Starting services", "stop-services" => "Stopping services", _ => "Updating service"
            };
            Render();
            // A click during a periodic observation must run after it rather than disappear.
            try { await serial.WaitAsync(token); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { changing = false; return; }
        }
        Exception? error = null;
        var startedAt = DateTimeOffset.Now;
        ServiceSnapshot? observation = null;
        try
        {
            if (mutation)
            {
                try
                {
                    if (operation == "start-services") observation = await Task.Run(() => services.StartAsync(token), token);
                    else if (operation == "stop-services")
                    {
                        await Task.Run(() => services.StopAsync(token), token);
                        observation = await Task.Run(() => ServiceReadiness.WaitForStopAsync(
                            services.ObserveAsync, TimeSpan.FromSeconds(10), token), token);
                    }
                    else
                    {
                        var result = await Task.Run(() => controller.ExecuteAsync(operation, token), token);
                        if (!result.Ok) error = new ServiceReadinessException(result.Error?.Message ?? "The service operation failed.", new(result, null, null), []);
                    }
                }
                catch (Exception ex) when (!token.IsCancellationRequested && ex is not OutOfMemoryException) { error = ex; }
            }
            // Successful Start and Stop already returned a confirmed snapshot.
            observation ??= await Task.Run(() => services.ObserveAsync(token), token);
            last = observation.Main; jobs = observation.Jobs; remoteController = observation.RemoteController;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            jobs = null;
            remoteController = null;
            if (mutation) error = error is null ? ex : new AggregateException("The service action and its final status check failed.", error, ex);
        }
        finally
        {
            if (mutation) changing = false;
            serial.Release();
            if (!token.IsCancellationRequested) Render();
        }
        if (error is not null && report is not null) report(error);
        else if (error is not null && !token.IsCancellationRequested && !ending && tray.Visible)
            ServiceDialogs.Failure(form, ServiceErrorReport.Create(operation, error, observation, startedAt));
    }

    private bool Ready => new ServiceSnapshot(last, jobs, remoteController).Ready;
    private bool Stopped => new ServiceSnapshot(last, jobs, remoteController).Stopped;

    private void Render()
    {
        menu.UpdateActions(last, Ready, Stopped, changing || ending);
        if (last is not null) form.Render(last, jobs, changing || ending);
        form.SetEnding(ending);
        menu.SetState(StatusForm.Pretty(last?.Service?.ScmState ?? "unavailable"));
        tray.Icon = !changing && !ending && Ready ? icon : grayIcon;
        var text = changing || ending ? progress : Ready ? remoteController?.Ready == true ? "Services ready · RC available" : "Services ready · RC off"
            : Stopped ? "Services stopped" : jobs is null || last is null ? "Service status unavailable"
            : last.Service?.ScmState != "running" ? "Main service " + StatusForm.Pretty(last.Service?.ScmState ?? "unavailable")
            : jobs.State != "running" ? "Jobs " + StatusForm.Pretty(jobs.State) : !jobs.ApiReady ? "Torrenter API unavailable"
            : "Remote-Controller " + StatusForm.Pretty(remoteController?.State ?? "unavailable");
        tray.Text = "Tlachihuani — " + text;
        var iconName = !changing && Ready ? "color" : "gray";
        if (tray.Text != lastTip || iconName != lastIcon)
        {
            UiTrace.Log($"tray state: \"{tray.Text}\", icon {iconName}; main service {last?.Service?.ScmState ?? "unknown"}, " +
                $"Jobs {jobs?.State ?? "unknown"} (API {(jobs?.ApiReady == true ? "ready" : "not ready")}), " +
                $"Remote-Controller {remoteController?.State ?? "unknown"} (ready {remoteController?.Ready.ToString() ?? "unknown"}), " +
                $"ready {Ready}, stopped {Stopped}, changing {changing}");
            lastTip = tray.Text; lastIcon = iconName;
        }
    }
    private string lastTip = "", lastIcon = "";
    private readonly ServiceLogCopier logCopier = new();

    protected override void ExitThreadCore()
    {
        ClosePipe();
        closing.Cancel(); residents.Cancel(); timer.Stop(); tray.Visible = false; form.AllowExit = true; form.Close();
        logCopier.Dispose();
        TlachihuaniLog.Info("xt", "XT exited.");
        TraceLog.Flush(TimeSpan.FromSeconds(3));
        base.ExitThreadCore();
    }
    protected override void Dispose(bool disposing)
    {
        // Application.Run disposes its context; the caller's using scope can dispose it again.
        if (disposing && !resourcesDisposed)
        {
            resourcesDisposed = true;
            closing.Cancel(); residents.Cancel(); mutationCancellation?.Cancel();
            timer.Dispose(); activation.Dispose(); tray.Dispose(); menu.Dispose(); form.Dispose(); grayIcon.Dispose(); icon.Dispose();
            logCopier.Dispose(); mutationCancellation?.Dispose(); residents.Dispose(); closing.Dispose();
        }
        base.Dispose(disposing);
    }
}
