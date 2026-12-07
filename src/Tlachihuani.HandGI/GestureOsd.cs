// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (compact live feedback; completed actions are logged by the coordinator)
using System.Runtime.InteropServices;

namespace HandGI.App;

internal enum GestureNotificationKind { Success, Failure, Paused, Practice }
internal sealed record GestureNotification(Guid Token, string Name, string Message,
    GestureNotificationKind Kind, nint TargetHandle = 0);
internal sealed record GestureLiveFeedback(bool CameraRunning, bool Armed, bool Practice, bool FramesFresh,
    string StateText, string HandsText, string ProgressText, GestureRuntimeStatus Status,
    int EnabledGestures, double Fps, GestureFrame? Frame, long? FrameAgeMilliseconds);

/// <summary>Compact live hand telemetry. One click-through window; never activates the controlled app.</summary>
internal sealed class GestureOsd : Form
{
    private const int NoActivate = 0x08000000, ToolWindow = 0x80, Topmost = 0x8, Transparent = 0x20, Layered = 0x80000;
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 100 };
    private const TextFormatFlags RowFlags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
        TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
    private Font? smallFont, strongFont;
    private int fontDpi, headerHeight, bodyHeight;
    private BannerLayout layout;
    private GestureNotification? notification;
    private GestureLiveFeedback? live;
    private long notificationUntil, stoppedUntil, lastPaint, lastLiveAt;
    private long? lastLiveFrameAge;
    private bool needsPaint;
    internal GestureNotification? CurrentNotification => notification;
    internal GestureLiveFeedback? CurrentLiveFeedback => live;
    internal const int DisplayMilliseconds = 4500;
    internal const int MaximumRefreshPerSecond = 10;

    internal GestureOsd()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(22, 26, 32);
        DoubleBuffered = true;
        AccessibleRole = AccessibleRole.StatusBar;
        refreshTimer.Tick += (_, _) => UpdateDisplay();
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= NoActivate | ToolWindow | Topmost | Transparent | Layered;
            return parameters;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Layered + transparent passes mouse input to other processes, not just this UI thread.
        if (!SetLayeredWindowAttributes(Handle, 0, 255, 0x2))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }

    internal void ShowLiveFeedback(GestureLiveFeedback value)
    {
        if (IsDisposed) return;
        bool stateChanged = live is null || live.CameraRunning != value.CameraRunning || live.StateText != value.StateText;
        live = value;
        lastLiveAt = Environment.TickCount64;
        lastLiveFrameAge = value.FrameAgeMilliseconds;
        if (!value.CameraRunning && stateChanged) stoppedUntil = Environment.TickCount64 + DisplayMilliseconds;
        needsPaint = true;
        if (!refreshTimer.Enabled) refreshTimer.Start();
        UpdateDisplay();
    }

    internal void ShowNotification(GestureNotification value)
    {
        if (IsDisposed) return;
        notification = value;
        notificationUntil = Environment.TickCount64 + (value.Kind == GestureNotificationKind.Failure ? 6500 : DisplayMilliseconds);
        needsPaint = true;
        if (!refreshTimer.Enabled) refreshTimer.Start();
        UpdateDisplay();
    }

    internal void ClearFeedback()
    {
        refreshTimer.Stop();
        notification = null;
        live = null;
        lastLiveFrameAge = null;
        notificationUntil = stoppedUntil = lastPaint = 0;
        if (Visible) Hide();
    }

    private void UpdateDisplay()
    {
        long now = Environment.TickCount64;
        if (live is { CameraRunning: true } current && now - lastLiveAt > GestureRuntime.MaximumFrameGapMilliseconds)
        {
            live = current with { FramesFresh = false, StateText = "Camera feedback stopped", Fps = 0,
                HandsText = $"No new hand feedback for {now - lastLiveAt} ms.",
                ProgressText = "Recognition is waiting for camera updates.",
                FrameAgeMilliseconds = lastLiveFrameAge is long age ? age + now - lastLiveAt : null };
            needsPaint = true;
        }
        if (notification is not null && now >= notificationUntil) { notification = null; needsPaint = true; }
        if (live?.CameraRunning != true && notification is null && now >= stoppedUntil)
        {
            if (Visible) Hide();
            refreshTimer.Stop();
            return;
        }
        if (Visible && now - lastPaint < 1000 / MaximumRefreshPerSecond) return;
        nint window = Handle;
        nint foreground = GetForegroundWindow();
        var area = Screen.FromHandle(foreground != 0 ? foreground : window).WorkingArea;
        PlaceBanner(window, area);
        // Moving our own per-monitor-aware HWND delivers WM_DPICHANGED synchronously.
        // A foreground application may report 96 DPI even on a scaled monitor.
        if (DeviceDpi != fontDpi) PlaceBanner(window, area);
        if (!Visible) { Show(); needsPaint = true; }
        if (!needsPaint) return;
        lastPaint = now;
        needsPaint = false;
        AccessibleName = HeaderText;
        AccessibleDescription = HandsText + ". " + DetailText;
        Invalidate();
    }

    internal readonly record struct BannerLayout(Rectangle Bounds, Rectangle Header, Rectangle Hands, Rectangle Detail, int StripeWidth);

    internal static BannerLayout CalculateLayout(Rectangle workArea, int dpi, int headerLineHeight, int bodyLineHeight)
    {
        int Scale(int logical) => (logical * dpi + 48) / 96;
        int inset = Math.Min(Scale(12), Math.Max(0, (workArea.Width - 1) / 2));
        int width = Math.Min(Scale(620), workArea.Width - inset * 2);
        int pad = Math.Min(Scale(10), width / 2);
        int top = Scale(3), gap = Scale(1);
        int textWidth = width - 2 * pad;
        var header = new Rectangle(pad, top, textWidth, headerLineHeight);
        var hands = new Rectangle(pad, header.Bottom + gap, textWidth, bodyLineHeight);
        var detail = new Rectangle(pad, hands.Bottom + gap, textWidth, bodyLineHeight);
        int height = Math.Min(detail.Bottom + top, workArea.Height);
        int bottomMargin = Math.Min(Scale(8), workArea.Height - height);
        var bounds = new Rectangle(workArea.Left + inset, workArea.Bottom - bottomMargin - height, width, height);
        return new BannerLayout(bounds, header, hands, detail, Scale(3));
    }

    private void PlaceBanner(nint window, Rectangle workArea)
    {
        int dpi = DeviceDpi;
        if (dpi != fontDpi)
        {
            smallFont?.Dispose();
            strongFont?.Dispose();
            float pixels = 11f * dpi / 72f;
            smallFont = new Font("Segoe UI", pixels, FontStyle.Regular, GraphicsUnit.Pixel);
            strongFont = new Font("Segoe UI", pixels, FontStyle.Bold, GraphicsUnit.Pixel);
            bodyHeight = TextRenderer.MeasureText("Ágj", smallFont, Size.Empty, RowFlags).Height;
            headerHeight = TextRenderer.MeasureText("Ágj", strongFont, Size.Empty, RowFlags).Height;
            fontDpi = dpi;
            needsPaint = true;
        }
        var next = CalculateLayout(workArea, dpi, headerHeight, bodyHeight);
        needsPaint |= next != layout;
        layout = next;
        var b = next.Bounds;
        const uint noActivate = 0x0010, keepBounds = 0x0001 | 0x0002;
        SetWindowPos(window, new nint(-1), b.X, b.Y, b.Width, b.Height, Bounds == b ? noActivate | keepBounds : noActivate);
    }

    private string HeaderText => live is { } current
        ? $"HandGI · {current.StateText}" + (current.Fps > 0 && double.IsFinite(current.Fps) ? $" · {current.Fps:0} fps" : "") + $" · {current.EnabledGestures} window gesture(s) on"
        : "HandGI · " + (notification?.Kind switch
        {
            GestureNotificationKind.Failure => "Action failed",
            GestureNotificationKind.Paused => "Paused",
            GestureNotificationKind.Practice => "Practice",
            _ => "Gesture detected"
        });
    private string HandsText => live?.HandsText ?? notification?.Name ?? "Waiting for hand observations";
    private string DetailText => notification is { } notice ? $"{notice.Name} · {notice.Message}" : live?.ProgressText ?? "";
    private Color Accent => notification?.Kind switch
    {
        GestureNotificationKind.Failure => Theme.Danger,
        GestureNotificationKind.Paused => Theme.Warn,
        GestureNotificationKind.Practice => Theme.Info,
        GestureNotificationKind.Success => Theme.Accent,
        _ when live is { CameraRunning: true, FramesFresh: false } => Theme.Danger,
        _ when live is { Practice: true } => Theme.Info,
        _ when live is { Armed: false } => Theme.Warn,
        _ when live?.Status is GestureRuntimeStatus.Cancelled or GestureRuntimeStatus.Ambiguous => Theme.Warn,
        _ => Theme.Accent
    };

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (strongFont is null || smallFont is null) return;
        Color accent = Accent;
        using var border = new Pen(Theme.Border);
        using var stripe = new SolidBrush(accent);
        e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        e.Graphics.FillRectangle(stripe, 0, 0, layout.StripeWidth, Height);
        TextRenderer.DrawText(e.Graphics, HeaderText, strongFont, layout.Header, accent, RowFlags);
        TextRenderer.DrawText(e.Graphics, HandsText, smallFont, layout.Hands, Theme.Text, RowFlags);
        TextRenderer.DrawText(e.Graphics, DetailText, smallFont, layout.Detail, Theme.Text, RowFlags);
    }

    protected override void WndProc(ref Message message)
    {
        if (message.Msg == 0x0021) { message.Result = new nint(3); return; }
        if (message.Msg == 0x0084) { message.Result = new nint(-1); return; }
        base.WndProc(ref message);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { refreshTimer.Dispose(); smallFont?.Dispose(); strongFont?.Dispose(); }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetLayeredWindowAttributes(nint window, uint colorKey, byte alpha, uint flags);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
