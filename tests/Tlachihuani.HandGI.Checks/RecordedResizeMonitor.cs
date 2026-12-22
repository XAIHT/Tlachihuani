// Tlachihuani — Angela López Mendoza · XAIHT
// Test-only, non-activating replay of the exact BGRA pictures sent through the tracker.
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using HandGI.App;

internal sealed class RecordedResizeMonitor : Form
{
    private readonly FileStream source;
    private readonly byte[] pixels;
    private readonly Bitmap picture;
    private readonly Font title = new("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly Font data = new("Consolas", 17, FontStyle.Bold, GraphicsUnit.Pixel);
    private readonly Rectangle screen;
    private string state = "WAITING", time = "", actual = "", requested = "";
    private int cycles;
    private long loaded = -1;
    private PointF? leftContact, rightContact;
    private Rectangle visible;
    private Color status = Color.Gold;

    internal RecordedResizeMonitor(string file, Size frameSize, Rectangle area)
    {
        source = File.OpenRead(file);
        screen = area;
        pixels = new byte[checked(frameSize.Width * frameSize.Height * 4)];
        picture = new Bitmap(frameSize.Width, frameSize.Height, PixelFormat.Format32bppRgb);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        AutoScaleMode = AutoScaleMode.None;
        int w = Math.Clamp(area.Width / 3, 435, 720);
        ClientSize = new Size(w, 170 + w * frameSize.Height / frameSize.Width);
        Location = new Point(area.Right - Width - 18, area.Top + 20);
        BackColor = Color.FromArgb(14, 24, 36);
        Text = "HandGI · Recorded hand tracking";
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x00000080; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return p;
        }
    }

    internal void ReadPicture(long index, Span<byte> destination)
    {
        LoadPicture(index);
        pixels.CopyTo(destination);
    }

    private void LoadPicture(long index)
    {
        if (index == loaded) return;
        long offset = checked(index * pixels.Length);
        if (source.Position != offset) source.Position = offset;
        source.ReadExactly(pixels);
        loaded = index;
    }

    internal void Present(long index, long elapsed, string phase, int count, Rectangle measured, Edges? target, GestureFrame input)
    {
        LoadPicture(index);
        PointF? PointOf(GestureHandSample hand) => hand.CornerPoint is { } p
            ? new PointF(p.X * ClientSize.Width, 40 + p.Y * (ClientSize.Height - 170)) : null;
        leftContact = PointOf(input.Left);
        rightContact = PointOf(input.Right);
        var bmp = picture.LockBits(new Rectangle(Point.Empty, picture.Size), ImageLockMode.WriteOnly, picture.PixelFormat);
        try { Marshal.Copy(pixels, 0, bmp.Scan0, pixels.Length); }
        finally { picture.UnlockBits(bmp); }
        visible = measured;
        cycles = count;
        state = phase;
        status = phase switch { "LOCKED" => Color.Aquamarine, "RELEASED" => Color.LightSkyBlue, _ => Color.Gold };
        time = $"{elapsed / 1e7,5:F2} s   #{index}";
        actual = $"VISIBLE    {measured.Width,4} × {measured.Height,-4} px";
        requested = target is Edges t ? $"REQUEST    {t.Width,4:F0} × {t.Height,-4:F0} px" : "REQUEST    —";
        Refresh();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        int y = ClientSize.Height - 130;
        g.DrawString("HANDGI    /    RECORDED VIDEO    •    CAMERA OFF", title, Brushes.Aquamarine, 12, 9);
        g.DrawImage(picture, new Rectangle(0, 40, ClientSize.Width, y - 40));
        void Mark(PointF? p, Color color)
        {
            if (p is not PointF point) return;
            using var edge = new Pen(Color.FromArgb(150, 0, 0, 0), 6);
            using var line = new Pen(color, 3);
            var spot = new RectangleF(point.X - 9, point.Y - 9, 18, 18);
            g.DrawEllipse(edge, spot);
            g.DrawEllipse(line, spot);
        }
        Mark(leftContact, Color.Aquamarine);
        Mark(rightContact, Color.Gold);
        using var ink = new SolidBrush(status);
        g.DrawString(state, data, ink, 12, y + 10);
        g.DrawString(time, data, Brushes.LightSteelBlue, 148, y + 10);
        g.DrawString(requested, data, Brushes.LightSteelBlue, 12, y + 40);
        g.DrawString(actual, data, Brushes.White, 12, y + 67);
        g.DrawString($"FULL CYCLES    {cycles} / 4", data, Brushes.Aquamarine, 12, y + 96);
        float factor = Math.Min((ClientSize.Width - 290f) / screen.Width, 86f / screen.Height);
        float left = ClientSize.Width - 15 - factor * screen.Width;
        float top = y + 25;
        using var pen = new Pen(Color.Aquamarine, 2);
        g.DrawRectangle(Pens.SlateGray, left, top, screen.Width * factor, screen.Height * factor);
        g.DrawRectangle(pen, left + (visible.Left - screen.Left) * factor, top + (visible.Top - screen.Top) * factor,
            Math.Max(2, visible.Width * factor), Math.Max(2, visible.Height * factor));
        g.DrawRectangle(Pens.SlateGray, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { source.Dispose(); picture.Dispose(); title.Dispose(); data.Dispose(); }
        base.Dispose(disposing);
    }
}
