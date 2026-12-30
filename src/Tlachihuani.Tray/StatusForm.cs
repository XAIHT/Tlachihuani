// Tlachihuani — Angela López Mendoza · XAIHT
using Tlachihuani.Contracts;

namespace Tlachihuani.Tray;

internal sealed class StatusForm : StudioForm
{
    private readonly Label state = Studio.Label("Checking…", Studio.Heading, Studio.Text);
    private readonly Label health = Studio.Label("Waiting for the service", Studio.Regular);
    private readonly Label version = Studio.Label("—", Studio.Metric, Studio.Text);
    private readonly Label pid = Studio.Label("—", Studio.Metric, Studio.Text);
    private readonly Label uptime = Studio.Label("—", Studio.Metric, Studio.Text);
    private readonly Label api = Studio.Label("Checking…", Studio.Strong, Studio.Muted);
    private readonly Label note = Studio.Label("", Studio.Small, Studio.Muted);
    private readonly StudioButton start, stop, restart;
    internal event Action<string>? Requested;
    internal event Action? ExitRequested;
    internal event Action? MaintenanceExitRequested;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    internal bool AllowExit { get; set; }

    public StatusForm(Icon icon) : base(icon, "Tlachihuani", "XAIHT   /   Tlachihuani", "Service overview", new(706, 434), new(620, 420),
        $"Version {Application.ProductVersion.Split('+')[0]}") // XT's own version: known also while every service is stopped
    {
        StartPosition = FormStartPosition.CenterScreen;
        var services = Command("Services…", () => ShowPage("services"));
        services.AccessibleName = "Manage Tlachihuani services"; HeaderCommands.Controls.Add(services);

        var content = Studio.Grid([-1], [25, 65, 8, 66, 15, 36, -1]);
        content.Controls.Add(Studio.Label("PRIMARY SERVICE", Studio.Caption, Studio.Muted), 0, 0);
        var summary = Studio.Grid([-1.45f, -1], [-1]);
        var signal = Studio.Grid([-1], [0, -1]);
        signal.RowStyles[0].SizeType = SizeType.AutoSize;
        state.AutoSize = true; state.AutoEllipsis = false;
        signal.Controls.Add(state, 0, 0); signal.Controls.Add(health, 0, 1);
        summary.Controls.Add(signal, 0, 0);
        var endpoint = Studio.Grid([-1], [21, -1]);
        endpoint.Controls.Add(Studio.Label("TORRENTER API", Studio.Caption, Studio.Muted), 0, 0);
        endpoint.Controls.Add(api, 0, 1);
        summary.Controls.Add(Studio.Card(endpoint, new Padding(12, 5, 8, 6)), 1, 0);
        content.Controls.Add(summary, 0, 1);
        var metrics = Studio.Grid([-1, -1, -1], [-1]);
        void Metric(int column, string title, Label value)
        {
            var group = Studio.Grid([-1], [21, -1]); group.Controls.Add(Studio.Label(title, Studio.Caption, Studio.Muted), 0, 0);
            group.Controls.Add(value, 0, 1);
            var card = Studio.Card(group, new Padding(12, 5, 8, 6));
            card.Margin = new Padding(0, 0, column == 2 ? 0 : 8, 0); metrics.Controls.Add(card, column, 0);
        }
        Metric(0, "SERVICE VERSION", version); Metric(1, "PROCESS ID", pid); Metric(2, "UPTIME", uptime);
        content.Controls.Add(metrics, 0, 3);
        start = Command("Start", () => Requested?.Invoke("start"), ButtonTone.Primary);
        stop = Command("Stop", () => Requested?.Invoke("stop"));
        restart = Command("Restart", () => Requested?.Invoke("restart"));
        start.Enabled = stop.Enabled = restart.Enabled = false;
        content.Controls.Add(Studio.Actions(start, stop, restart), 0, 5);
        content.Controls.Add(note, 0, 6); BodyArea.Controls.Add(content);
        var close = Command("Close", Hide);
        Commands.Controls.AddRange([close, Command("Refresh", () => Requested?.Invoke("status")), Command("Exit tray", () => ExitRequested?.Invoke())]);
        CancelButton = close;
        FormClosing += (_, e) => { if (!AllowExit && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
    }

    // The Services window at one of its pages, or the log. It waits until the person closes it.
    internal void ShowPage(string page)
    {
        if (page == "log") { using var viewer = new LogViewerForm(Icon); viewer.ShowDialog(this); return; }
        using var panel = new ServicesForm(Icon!);
        if (page != "services") panel.Shown += (_, _) => panel.BeginInvoke(() => panel.ShowPage(page));
        panel.ShowDialog(this);
    }

    protected override void WndProc(ref Message message)
    {
        // A direct WM_CLOSE (without SC_CLOSE first) is labelled TaskManagerClosing
        // by WinForms. Keep the resident overview's HWND alive in either case, even
        // when it has never been shown. Explicit exit sets AllowExit before Close().
        if (message.Msg == 0x0010 && !AllowExit)
        {
            Hide();
            message.Result = IntPtr.Zero;
            return;
        }
        // Restart Manager asks first; the query itself and a cancelled shutdown must not
        // change resident activity. Only the confirmed ENDSESSION_CLOSEAPP closes XT.
        // Ordinary WM_CLOSE continues to hide the overview, as before.
        if ((message.LParam.ToInt64() & 0x1) != 0)
        {
            if (message.Msg == 0x0011) // WM_QUERYENDSESSION
            {
                message.Result = new IntPtr(1);
                return;
            }
            if (message.Msg == 0x0016) // WM_ENDSESSION
            {
                message.Result = IntPtr.Zero;
                if (message.WParam != IntPtr.Zero) MaintenanceExitRequested?.Invoke();
                return;
            }
        }
        base.WndProc(ref message);
    }

    internal void Render(ControlReply result, JobsState? jobs, bool busy)
    {
        var service = result.Service;
        state.Text = Pretty(service?.ScmState ?? "unavailable");
        state.ForeColor = service?.Health == "healthy" ? Studio.AccentHover : Studio.Text;
        api.Text = jobs is null ? "Unknown" : jobs.ApiReady ? "Ready   ·   12064" : "Offline";
        api.ForeColor = jobs?.ApiReady == true ? Studio.AccentHover : Studio.Muted;
        health.Text = service?.Health == "healthy" ? "Healthy · heartbeat received" : service?.ScmState switch
        {
            "not_installed" => "Waiting for service installation", "stopped" => "No heartbeat while the service is stopped",
            "start_pending" => "Waiting for the service to become ready", "stop_pending" => "The service is shutting down", _ => "Health unavailable"
        };
        version.Text = service?.Version ?? "—"; pid.Text = service?.Pid?.ToString() ?? "—";
        uptime.Text = service?.UptimeSeconds is double seconds ? TimeSpan.FromSeconds(seconds).ToString(@"d\.hh\:mm\:ss") : "—";
        note.Text = result.Error?.Message ?? (service?.ScmState == "not_installed" ? "Install Tlachihuani to enable these controls." : "Use Services… to manage Torrenter and Remote-Controller independently.");
        note.ForeColor = result.Error is null ? Studio.Muted : Studio.Danger;
        FooterNote.Text = busy ? "Working…" : $"Observed {result.ObservedAtUtc.ToLocalTime():HH:mm:ss}";
        start.Enabled = !busy && result.Capabilities?.Start == true && service?.ScmState == "stopped";
        stop.Enabled = !busy && result.Capabilities?.Stop == true && service?.ScmState is "running" or "paused";
        restart.Enabled = !busy && result.Capabilities?.Restart == true && service?.ScmState == "running";
    }

    internal void SetEnding(bool ending)
    {
        HeaderCommands.Enabled = Commands.Enabled = !ending;
        if (ending) FooterNote.Text = "Ending all Tlachihuani activity. Waiting for service recovery checks…";
    }

    internal static string Pretty(string value) => value switch
    {
        "not_installed" => "Not installed", "stopped" => "Stopped", "start_pending" => "Starting…", "running" => "Running",
        "stop_pending" => "Stopping…", "paused" => "Paused", _ => "Unavailable"
    };
}
