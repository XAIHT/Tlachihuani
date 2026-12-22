// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (moves and animates at display rate while a window is held)
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using HandGI.Core.Vision;

namespace HandGI.App;

/// <summary>
/// The lock shape. A glowing bracket hugs the held corner of the window (the visible top-left one, unless a hand
/// frame holds another), following its rounded corner, with a padlock grip on the corner itself. It snaps in when the grip closes, follows the
/// corner exactly while the window moves, turns amber (padlock opening) while the grip is letting go, dims
/// while the hand is out of view, and bursts away when the window is released.
/// One click-through, never-activated, topmost layered window drawn with per-pixel alpha. Its ticker thread
/// waits for each desktop composition (DwmFlush) and asks the UI thread for one display-rate step, so the
/// held window moves smoothly between camera frames.
/// </summary>
internal sealed class GrabIndicator : Form
{
    private const int NoActivate = 0x08000000, ToolWindow = 0x80, Topmost = 0x8, Transparent = 0x20, Layered = 0x80000;
    private const int TickMessage = 0x8000 + 0x147;
    /// <summary>Length of each bracket arm along the window's top and left edges, in 96-DPI pixels.</summary>
    internal const float ArmLength = 72;
    internal const double GripMilliseconds = 420, ReleaseMilliseconds = 260;
    // At most about 120 display steps a second, whatever the monitor's refresh rate.
    private const double MinimumTickMilliseconds = 7.5;

    internal enum Look { Hidden, Gripping, Held, Slipping, Lost, Releasing }

    private Look look = Look.Hidden;
    private long lookSince = Stopwatch.GetTimestamp();
    private Point corner;
    private WindowCorner held = WindowCorner.UpperLeft, facing = WindowCorner.UpperLeft;
    private Rectangle? movementArea;
    private int cornerRadius, dpi = 96, margin, extent;
    private Thread? ticker;
    private volatile bool ticking;
    private int tickPending;
    private nint window;
    private CameraView? camera;

    /// <summary>Raised on the UI thread once per display step while the shape is visible.</summary>
    internal event Action? Tick;
    internal Look CurrentLook => look;
    /// <summary>The held corner the shape is drawn around (physical pixels).</summary>
    internal Point Corner => corner;
    /// <summary>Which corner of the held window that is.</summary>
    internal WindowCorner HeldCorner => held;
    /// <summary>Where the corner point lies inside this window: its own top-left plus this offset (both ways).</summary>
    internal int CornerOffset => margin;
    /// <summary>Point the map inward when the rest of the window is beyond the monitor.</summary>
    internal Size Offset => new(OnRight(facing) ? extent - margin : margin, Below(facing) ? extent - margin : margin);
    /// <summary>What the camera map shows now; null when there is no map.</summary>
    internal CameraView? Camera => camera;

    internal GrabIndicator()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "HandGI window lock";
        Size = new Size(1, 1);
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

    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }

    protected override void WndProc(ref Message message)
    {
        switch (message.Msg)
        {
            case TickMessage: OnTick(); return;
            case 0x0021: message.Result = new nint(3); return;  // WM_MOUSEACTIVATE: never activate
            case 0x0084: message.Result = new nint(-1); return; // WM_NCHITTEST: clicks pass through
            case 0x02E0: message.Result = 0; return;            // WM_DPICHANGED: this window sizes itself per monitor
        }
        base.WndProc(ref message);
    }

    /// <summary>The grip closes on a window whose held corner, the visible top-left one by default, is at <paramref name="at"/>.</summary>
    internal void Begin(Point at, int windowCornerRadius, WindowCorner which = WindowCorner.UpperLeft, Rectangle? screen = null)
    {
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        corner = at;
        held = which;
        movementArea = screen;
        cornerRadius = Math.Clamp(windowCornerRadius, 0, 24);
        dpi = WindowGestureActions.MonitorDpi(Inside(at));
        facing = Facing(at, dpi / 96f, movementArea, held);
        camera = null;
        SetLook(Look.Gripping);
        if (!Visible) Show();
        Render();
        StartTicker();
    }

    /// <summary>Follows the held corner of the window.</summary>
    internal void Place(Point at)
    {
        if (look == Look.Hidden || at == corner) return;
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        corner = at;
        int monitorDpi = WindowGestureActions.MonitorDpi(Inside(at));
        var nextFacing = Facing(at, monitorDpi / 96f, movementArea, held);
        if (monitorDpi != dpi || nextFacing != facing)
        {
            facing = nextFacing;
            dpi = monitorDpi;
            Render();
            return;
        }
        SetWindowPos(Handle, new nint(-1), corner.X - Offset.Width, corner.Y - Offset.Height, 0, 0, NoSize | NoActivateFlag);
    }

    internal static WindowCorner Facing(Point point, float scale, Rectangle? area, WindowCorner actual)
    {
        if (area is not Rectangle screen) return actual;
        bool right = point.X + 78 * scale > screen.Right && point.X > screen.Left + screen.Width / 2;
        bool bottom = point.Y + 56 * scale > screen.Bottom && point.Y > screen.Top + screen.Height / 2;
        return right ? bottom ? WindowCorner.LowerRight : WindowCorner.UpperRight
                     : bottom ? WindowCorner.LowerLeft : WindowCorner.UpperLeft;
    }

    // The held window's own pixel at that corner: the right and bottom edges are one past the last one.
    private Point Inside(Point at) => new(at.X - (OnRight(held) ? 1 : 0), at.Y - (Below(held) ? 1 : 0));
    private static bool OnRight(WindowCorner corner) => corner is WindowCorner.UpperRight or WindowCorner.LowerRight;
    private static bool Below(WindowCorner corner) => corner is WindowCorner.LowerLeft or WindowCorner.LowerRight;

    internal void SetHold(GrabHold hold)
    {
        var next = hold switch
        {
            GrabHold.Held => look == Look.Gripping ? Look.Gripping : Look.Held,
            GrabHold.Slipping => Look.Slipping,
            GrabHold.Lost => Look.Lost,
            _ => look,
        };
        if (look is Look.Hidden or Look.Releasing || next == look) return;
        SetLook(next);
        Render();
    }

    /// <summary>
    /// Shows where the locked hand is in the camera view: only shapes, never the camera's picture, so nothing
    /// private can reach a shared screen. Redrawn only when the shapes would visibly change.
    /// </summary>
    internal void SetCamera(CameraView? view)
    {
        if (look is Look.Hidden or Look.Releasing) return;
        if (view is CameraView next ? camera is CameraView shown && shown.Looks(next) : camera is null) return;
        camera = view;
        Render();
    }

    /// <summary>The window was released at <paramref name="at"/> (or the grab ended before it moved).</summary>
    internal void Release(Point? at)
    {
        if (look is Look.Hidden or Look.Releasing) return;
        if (at is Point point) corner = point;
        SetLook(Look.Releasing);
        Render();
    }

    private void SetLook(Look value)
    {
        look = value;
        lookSince = Stopwatch.GetTimestamp();
    }

    private void OnTick()
    {
        Interlocked.Exchange(ref tickPending, 0);
        Tick?.Invoke();
        if (IsDisposed) return;
        double age = Stopwatch.GetElapsedTime(lookSince).TotalMilliseconds;
        switch (look)
        {
            case Look.Gripping:
                if (age >= GripMilliseconds) SetLook(Look.Held);
                Render();
                break;
            case Look.Releasing:
                if (age >= ReleaseMilliseconds) Finish();
                else Render();
                break;
            case Look.Slipping:
                Render(); // the amber grip breathes while it lets go
                break;
            case Look.Hidden:
                StopTicker();
                break;
        }
    }

    private void Finish()
    {
        look = Look.Hidden;
        StopTicker();
        if (Visible) Hide();
    }

    private void Render()
    {
        if (look == Look.Hidden || IsDisposed) return;
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        float scale = dpi / 96f;
        margin = (int)Math.Ceiling(38 * scale);
        int size = extent = margin + (int)Math.Ceiling((ArmLength + 22) * scale);
        var style = Style(look, Stopwatch.GetElapsedTime(lookSince).TotalMilliseconds);
        using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.Clear(Color.Transparent);
            DrawGrip(graphics, new PointF(Offset.Width, Offset.Height), scale, cornerRadius, style, look == Look.Releasing ? null : camera, facing);
        }
        Present(bitmap, new Point(corner.X - Offset.Width, corner.Y - Offset.Height));
    }

    /// <summary>How the shape looks at one moment.</summary>
    internal readonly record struct GripStyle(float Arms, float Node, float Ring, float Opacity, Color Light, Color Deep, bool ShackleOpen);

    internal static GripStyle Style(Look look, double ageMilliseconds)
    {
        Color tealLight = Color.FromArgb(94, 234, 212), tealDeep = Color.FromArgb(14, 165, 183);
        float t = (float)Math.Max(0, ageMilliseconds);
        switch (look)
        {
            case Look.Gripping:
                return new(EaseOutCubic(t / 180f), .35f + .65f * EaseOutBack(t / 240f), Math.Clamp(t / (float)GripMilliseconds, 0, 1), 1, tealLight, tealDeep, false);
            case Look.Slipping:
                float breathe = .82f + .18f * MathF.Cos(t / 140f);
                return new(1, 1, 0, breathe, Color.FromArgb(252, 211, 77), Color.FromArgb(217, 119, 6), true);
            case Look.Lost:
                return new(1, .92f, 0, .55f, Color.FromArgb(203, 213, 225), Color.FromArgb(100, 116, 139), false);
            case Look.Releasing:
                float p = Math.Clamp(t / (float)ReleaseMilliseconds, 0, 1);
                return new(1 - EaseInCubic(p), 1 + .35f * EaseOutCubic(p), p, 1 - p, tealLight, tealDeep, true);
            default:
                return new(1, 1, 0, 1, tealLight, tealDeep, false);
        }
    }

    /// <summary>
    /// Draws the lock shape around a window corner: <paramref name="corner"/> is the visible corner point and
    /// <paramref name="held"/> says which one, so the window extends away from it. Shared with Practice, which draws it on its sample window.
    /// With a <paramref name="camera"/> view, the camera map is drawn inside the corner.
    /// </summary>
    internal static void DrawGrip(Graphics g, PointF corner, float scale, int windowCornerRadius, GripStyle style, CameraView? camera = null,
        WindowCorner held = WindowCorner.UpperLeft)
    {
        // A hand that left the camera is the moment the map matters most: it stays clear while the grip dims.
        if (camera is CameraView view)
            DrawCameraMap(g, corner, scale, view, view.Exited != CameraEdge.None ? Math.Max(style.Opacity, .95f) : style.Opacity, held);
        if (style.Opacity <= 0.01f) return;
        float stroke = 4.5f * scale, gap = 4.5f * scale, radius = windowCornerRadius * scale;
        float outer = radius + gap + stroke / 2;
        var center = new PointF(corner.X + radius, corner.Y + radius);
        float top = corner.Y - gap - stroke / 2, left = corner.X - gap - stroke / 2;
        float reach = Math.Max(0, ArmLength * scale * style.Arms - radius);
        int Alpha(float value) => Math.Clamp((int)(value * style.Opacity), 0, 255);
        // The bracket is drawn for the top-left corner and mirrored onto the others; the padlock stays upright.
        int across = OnRight(held) ? -1 : 1, down = Below(held) ? -1 : 1;
        if (reach > .5f || radius > 0)
        {
            var upright = g.Save();
            g.TranslateTransform(corner.X, corner.Y);
            g.ScaleTransform(across, down);
            g.TranslateTransform(-corner.X, -corner.Y);
            using var bracket = new GraphicsPath();
            bracket.AddLine(center.X + reach, top, center.X, top);
            if (outer > 0) bracket.AddArc(center.X - outer, center.Y - outer, outer * 2, outer * 2, 270, -90);
            bracket.AddLine(left, center.Y, left, center.Y + reach);
            foreach (var (width, alpha) in new[] { (14f, 26f), (9f, 44f), (5f, 70f) })
            {
                using var glow = new Pen(Color.FromArgb(Alpha(alpha), style.Light), stroke + width * scale) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawPath(glow, bracket);
            }
            using (var shade = new Pen(Color.FromArgb(Alpha(210), 6, 12, 18), stroke + 3.2f * scale) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawPath(shade, bracket);
            var span = new RectangleF(left - stroke, top - stroke, ArmLength * scale + stroke * 2, ArmLength * scale + stroke * 2);
            using var ink = new LinearGradientBrush(span, Color.FromArgb(Alpha(255), style.Light), Color.FromArgb(Alpha(255), style.Deep), 45f);
            using var line = new Pen(ink, stroke) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawPath(line, bracket);
            g.Restore(upright);
        }
        // The grip itself: a padlock on the corner, on the bracket's diagonal.
        var node = new PointF(corner.X + across * (radius - outer * .7071f), corner.Y + down * (radius - outer * .7071f));
        float nodeRadius = 12.5f * scale * style.Node;
        if (style.Ring > 0 && style.Ring < 1)
        {
            float ring = nodeRadius + 26 * scale * style.Ring;
            using var pulse = new Pen(Color.FromArgb(Math.Clamp((int)(220 * (1 - style.Ring) * (style.Opacity <= 0 ? 0 : 1)), 0, 255), style.Light), 2.4f * scale);
            g.DrawEllipse(pulse, node.X - ring, node.Y - ring, ring * 2, ring * 2);
        }
        if (nodeRadius < .5f) return;
        using (var shadow = new SolidBrush(Color.FromArgb(Alpha(120), 0, 0, 0)))
            g.FillEllipse(shadow, node.X - nodeRadius - .5f * scale, node.Y - nodeRadius + 1.2f * scale, (nodeRadius + .5f * scale) * 2, (nodeRadius + .5f * scale) * 2);
        var disc = new RectangleF(node.X - nodeRadius, node.Y - nodeRadius, nodeRadius * 2, nodeRadius * 2);
        using (var fill = new LinearGradientBrush(disc, Color.FromArgb(Alpha(255), style.Light), Color.FromArgb(Alpha(255), style.Deep), 60f))
            g.FillEllipse(fill, disc);
        using (var rim = new Pen(Color.FromArgb(Alpha(225), 6, 12, 18), 1.6f * scale)) g.DrawEllipse(rim, disc);
        using (var shine = new Pen(Color.FromArgb(Alpha(95), 255, 255, 255), 1.2f * scale))
            g.DrawArc(shine, disc.X + 2.2f * scale, disc.Y + 2.2f * scale, disc.Width - 4.4f * scale, disc.Height - 4.4f * scale, 200, 80);
        float glyph = nodeRadius * 1.18f;
        SignIcons.DrawPadlock(g, new RectangleF(node.X - glyph / 2, node.Y - glyph / 2 - .4f * scale, glyph, glyph),
            Color.FromArgb(Alpha(255), 255, 255, 255), style.ShackleOpen, Color.FromArgb(Alpha(230), 8, 47, 56));
    }

    /// <summary>Where the camera map sits: inside the held window, just past its corner (96-DPI pixels from the corner).</summary>
    internal static RectangleF CameraMapBox(PointF corner, float scale, WindowCorner held = WindowCorner.UpperLeft) =>
        new(corner.X + (OnRight(held) ? -14 - 58 : 14) * scale, corner.Y + (Below(held) ? -14 - 36 : 14) * scale, 58 * scale, 36 * scale);

    /// <summary>
    /// The camera map, inside the held window's corner: where the locked hand is between the places where the
    /// camera stops seeing its grip (the outline). The dashed frame spans the screen; between it and the
    /// outline the dot turns amber, highlighting each edge the grip reaches. An edge the hand left
    /// through turns red. Shapes only: the camera's picture is never drawn.
    /// </summary>
    internal static void DrawCameraMap(Graphics g, PointF corner, float scale, CameraView view, float opacity, WindowCorner held = WindowCorner.UpperLeft)
    {
        if (opacity <= .01f) return;
        int Alpha(float value) => Math.Clamp((int)(value * opacity), 0, 255);
        var box = CameraMapBox(corner, scale, held);
        float round = 6 * scale;
        using (var backdrop = Rounded(RectangleF.Inflate(box, 5 * scale, 5 * scale), round + 3 * scale))
        using (var fill = new SolidBrush(Color.FromArgb(Alpha(200), 8, 13, 20)))
            g.FillPath(fill, backdrop);
        var inner = RectangleF.FromLTRB(box.Left + view.InnerLeft * box.Width, box.Top + view.InnerTop * box.Height,
            box.Left + view.InnerRight * box.Width, box.Top + view.InnerBottom * box.Height);
        using (var dashed = new Pen(Color.FromArgb(Alpha(120), 203, 213, 225), 1f * scale) { DashStyle = DashStyle.Dash })
            g.DrawRectangle(dashed, inner.X, inner.Y, inner.Width, inner.Height);
        using (var outline = Rounded(box, round))
        using (var pen = new Pen(Color.FromArgb(Alpha(185), 226, 232, 240), 1.4f * scale))
            g.DrawPath(pen, outline);
        Color amber = Color.FromArgb(252, 211, 77), red = Color.FromArgb(248, 113, 113), teal = Color.FromArgb(94, 234, 212);
        foreach (var edge in new[] { CameraEdge.Left, CameraEdge.Top, CameraEdge.Right, CameraEdge.Bottom })
        {
            bool exited = view.Exited.HasFlag(edge), pushing = view.Pushing.HasFlag(edge);
            if (!exited && !pushing) continue;
            using var side = new Pen(Color.FromArgb(Alpha(255), exited ? red : amber), 3f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            var (from, to) = Side(box, edge, round);
            g.DrawLine(side, from, to);
        }
        // The hand: teal inside the dashed frame, amber in a band, a red ring once it has left the camera.
        var dot = new PointF(box.Left + view.X * box.Width, box.Top + view.Y * box.Height);
        bool gone = view.Exited != CameraEdge.None;
        bool band = view.X < view.InnerLeft || view.X > view.InnerRight || view.Y < view.InnerTop || view.Y > view.InnerBottom;
        var color = gone ? red : view.Pushing != CameraEdge.None || band ? amber : teal;
        float radius = 3.6f * scale;
        using (var halo = new SolidBrush(Color.FromArgb(Alpha(70), color)))
            g.FillEllipse(halo, dot.X - radius * 2, dot.Y - radius * 2, radius * 4, radius * 4);
        if (gone)
        {
            using var ring = new Pen(Color.FromArgb(Alpha(255), color), 1.6f * scale);
            g.DrawEllipse(ring, dot.X - radius, dot.Y - radius, radius * 2, radius * 2);
        }
        else
        {
            using var fill = new SolidBrush(Color.FromArgb(Alpha(255), color));
            g.FillEllipse(fill, dot.X - radius, dot.Y - radius, radius * 2, radius * 2);
        }
    }

    // One side of the map's outline, kept clear of its rounded corners.
    private static (PointF From, PointF To) Side(RectangleF box, CameraEdge edge, float inset) => edge switch
    {
        CameraEdge.Left => (new(box.Left, box.Top + inset), new(box.Left, box.Bottom - inset)),
        CameraEdge.Right => (new(box.Right, box.Top + inset), new(box.Right, box.Bottom - inset)),
        CameraEdge.Top => (new(box.Left + inset, box.Top), new(box.Right - inset, box.Top)),
        _ => (new(box.Left + inset, box.Bottom), new(box.Right - inset, box.Bottom)),
    };

    private static GraphicsPath Rounded(RectangleF box, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(box.Width, box.Height));
        path.AddArc(box.Left, box.Top, d, d, 180, 90);
        path.AddArc(box.Right - d, box.Top, d, d, 270, 90);
        path.AddArc(box.Right - d, box.Bottom - d, d, d, 0, 90);
        path.AddArc(box.Left, box.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static float EaseOutCubic(float x) { x = Math.Clamp(x, 0, 1); return 1 - MathF.Pow(1 - x, 3); }
    private static float EaseInCubic(float x) { x = Math.Clamp(x, 0, 1); return x * x * x; }
    private static float EaseOutBack(float x)
    {
        x = Math.Clamp(x, 0, 1);
        const float c1 = 1.70158f, c3 = c1 + 1;
        return 1 + c3 * MathF.Pow(x - 1, 3) + c1 * MathF.Pow(x - 1, 2);
    }

    private void Present(Bitmap bitmap, Point at)
    {
        nint screen = GetDC(0), memory = CreateCompatibleDC(screen), picture = 0, previous = 0;
        try
        {
            picture = bitmap.GetHbitmap(Color.FromArgb(0));
            previous = SelectObject(memory, picture);
            var size = new Size(bitmap.Width, bitmap.Height);
            var source = Point.Empty;
            var blend = new BlendFunction { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screen, ref at, ref size, memory, ref source, 0, ref blend, 2);
            // Stay above the held window, which may itself be topmost.
            SetWindowPos(Handle, new nint(-1), 0, 0, 0, 0, NoSize | NoMove | NoActivateFlag);
        }
        finally
        {
            if (previous != 0) SelectObject(memory, previous);
            if (picture != 0) DeleteObject(picture);
            DeleteDC(memory);
            ReleaseDC(0, screen);
        }
    }

    private void StartTicker()
    {
        if (ticking) return;
        window = Handle;
        ticking = true;
        ticker = new Thread(TickLoop) { IsBackground = true, Name = "HandGI grab display steps" };
        ticker.Start();
    }

    private void StopTicker()
    {
        ticking = false;
        var thread = ticker;
        ticker = null;
        if (thread is not null && thread != Thread.CurrentThread) thread.Join(250);
    }

    private void TickLoop()
    {
        long last = Stopwatch.GetTimestamp();
        while (ticking)
        {
            bool composed = DwmFlush() == 0;
            double elapsed = Stopwatch.GetElapsedTime(last).TotalMilliseconds;
            // DwmFlush waits for the next composition; when it returns at once, wait a short step instead.
            if (!composed || elapsed < MinimumTickMilliseconds) Thread.Sleep(Math.Max(1, (int)Math.Ceiling(MinimumTickMilliseconds - elapsed)));
            last = Stopwatch.GetTimestamp();
            if (!ticking) break;
            if (Interlocked.Exchange(ref tickPending, 1) == 0 && !PostMessage(window, TickMessage, 0, 0))
                Interlocked.Exchange(ref tickPending, 0);
        }
    }

    protected override void Dispose(bool disposing)
    {
        StopTicker();
        base.Dispose(disposing);
    }

    private const uint NoSize = 0x0001, NoMove = 0x0002, NoActivateFlag = 0x0010;

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateLayeredWindow(nint window, nint destination, ref Point position, ref Size size, nint source,
        ref Point sourcePosition, int key, ref BlendFunction blend, int flags);
    [DllImport("user32.dll")] private static extern nint GetDC(nint window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint window, nint dc);
    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint item);
    [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteObject(nint item);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool PostMessage(nint window, int message, nint wParam, nint lParam);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
}
