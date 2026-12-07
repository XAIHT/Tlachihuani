// Tlachihuani — Angela López Mendoza · XAIHT
using HandGI.App;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class GestureBannerLayoutChecks
{
    private const TextFormatFlags RowFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
        TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

    internal static async Task Run(GestureOsd hud, Form target, GestureLiveFeedback sample, string output)
    {
        foreach (int dpi in new[] { 96, 120, 144, 192, 240 })
        {
            // Include a narrow portrait work area to the left of and above the primary display.
            foreach (var work in new[] { new Rectangle(0, 0, 1920, 1032), new Rectangle(-492, -360, 480, 800) })
            {
                int headerHeight = (23 * dpi + 95) / 96;
                int bodyHeight = (21 * dpi + 95) / 96;
                var layout = GestureOsd.CalculateLayout(work, dpi, headerHeight, bodyHeight);
                var client = new Rectangle(Point.Empty, layout.Bounds.Size);
                var rows = new[] { layout.Header, layout.Hands, layout.Detail };
                Require(work.Contains(layout.Bounds) && layout.Bounds.Left > work.Left && layout.Bounds.Bottom < work.Bottom,
                    $"Banner escapes its work area or covers a screen edge at {dpi} DPI: {layout.Bounds} vs {work}.");
                Require(rows.All(r => client.Contains(r) && r.Width > 0 && r.Left > layout.StripeWidth) &&
                        layout.Header.Height >= headerHeight && layout.Hands.Height >= bodyHeight && layout.Detail.Height >= bodyHeight &&
                        layout.Header.Bottom <= layout.Hands.Top && layout.Hands.Bottom <= layout.Detail.Top,
                    $"Text slots crop or overlap at {dpi} DPI in {work}.");
            }
        }
        Console.WriteLine("PASS banner fits measured bold/regular line heights and narrow, offset work areas at 96/120/144/192/240 DPI");

        const string marker = "Ágjpq";
        string longLine = marker + "  " + new string('x', 260);
        var feedback = sample with { CameraRunning = true, FramesFresh = true, Armed = true, Practice = false,
            StateText = marker, Fps = 30, EnabledGestures = 1, HandsText = longLine, ProgressText = longLine };
        var screens = Screen.AllScreens;
        var visit = screens.Length > 1 ? screens.Append(screens[0]) : screens.AsEnumerable();
        int pass = 0;
        foreach (Screen screen in visit)
        {
            var work = screen.WorkingArea;
            target.Bounds = new Rectangle(work.Left + work.Width / 4, work.Top + work.Height / 4, work.Width / 2, work.Height / 2);
            DesktopChecks.TakeForeground(target);
            hud.ShowLiveFeedback(feedback);
            // Let the normal HUD timer handle the move, just as it does with another app in front.
            await Task.Delay(220);
            hud.ShowLiveFeedback(feedback);
            hud.Refresh();
            int dpi = checked((int)GetDpiForWindow(target.Handle));
            Require(GetForegroundWindow() == target.Handle && work.Contains(hud.Bounds) &&
                    hud.DeviceDpi == dpi && GetDpiForWindow(hud.Handle) == dpi,
                $"After moving to {screen.DeviceName} the banner has bounds {hud.Bounds} and DPI {hud.DeviceDpi}; target DPI is {dpi}.");

            using var actual = new Bitmap(hud.ClientSize.Width, hud.ClientSize.Height);
            // Render this monitor-resident HWND. Another installed topmost banner may cover
            // the same desktop pixels while the camera-off check is running.
            actual.SetResolution(dpi, dpi);
            hud.DrawToBitmap(actual, hud.ClientRectangle);
            actual.Save(Path.Combine(output, $"banner-screen-{++pass}-{dpi}dpi.png"), ImageFormat.Png);
            using var regular = new Font("Segoe UI", 11f * dpi / 72f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var bold = new Font("Segoe UI", 11f * dpi / 72f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var graphics = hud.CreateGraphics();
            int LineHeight(Font font) => TextRenderer.MeasureText(graphics, marker, font, Size.Empty, RowFlags).Height;
            var expected = GestureOsd.CalculateLayout(work, dpi, LineHeight(bold), LineHeight(regular));
            Require(hud.Bounds == expected.Bounds, $"Banner did not settle at the destination size and position on {screen.DeviceName}.");
            // A taller independent GDI rendering includes accents and descenders. Comparing ink
            // catches vertically clipped words even if the overlay's outer bounds look correct.
            CheckInk(actual, expected.Header, hud.AccessibleName!, bold);
            CheckInk(actual, expected.Hands, longLine, regular);
            CheckInk(actual, expected.Detail, longLine, regular);
            Console.WriteLine($"PASS real foreground {screen.DeviceName}, {dpi} DPI: all three text rows render at full height; {hud.Bounds}");
        }
    }

    private static void CheckInk(Bitmap actual, Rectangle row, string text, Font font)
    {
        using var reference = new Bitmap(row.Width, row.Height * 2);
        reference.SetResolution(actual.HorizontalResolution, actual.VerticalResolution);
        using (var graphics = Graphics.FromImage(reference))
            TextRenderer.DrawText(graphics, text, font, new Rectangle(Point.Empty, reference.Size), Color.White, RowFlags);
        int expected = InkHeight(reference, new Rectangle(Point.Empty, reference.Size));
        int seen = InkHeight(actual, row);
        Require(expected > 0 && Math.Abs(seen - expected) <= 1,
            $"Banner row at {row} painted {seen} pixels of glyph height; a full GDI render paints {expected}.");
    }

    private static int InkHeight(Bitmap image, Rectangle area)
    {
        int top = area.Bottom, bottom = area.Top - 1;
        for (int y = area.Top; y < area.Bottom; y++)
            for (int x = area.Left; x < area.Right; x++)
            {
                var pixel = image.GetPixel(x, y);
                if (Math.Max(pixel.R, Math.Max(pixel.G, pixel.B)) < 100) continue;
                top = Math.Min(top, y);
                bottom = y;
                break;
            }
        return Math.Max(0, bottom - top + 1);
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
}
