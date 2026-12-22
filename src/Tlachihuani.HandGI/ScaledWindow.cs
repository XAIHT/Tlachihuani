// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (runs for every step of a held window)
using System.Runtime.InteropServices;

namespace HandGI.App;

/// <summary>
/// The window of an older program, one whose picture Windows enlarges or shrinks itself, on screens with
/// different scales. Such a program has units of its own, and Windows works out the scale from the window's
/// place in those units alone: the screen it picks for that place gives a first scale, and the screen it picks
/// for the window at that scale gives the scale the window is drawn at. A place asked for in real pixels is
/// first turned into those units with the scale of the screen under the window's outer corner. Near a border
/// that is often not the screen the window is drawn on, and the window landed hundreds of pixels away.
/// This finds the place in the program's units that is drawn where the hand holds the window.
/// </summary>
internal sealed class ScaledWindow
{
    /// <summary>One screen in real pixels, and how much Windows enlarges the program's picture there.</summary>
    internal readonly record struct Display(Rectangle Area, double Scale);

    /// <summary>
    /// The outer corner to ask Windows for, in the program's units; where the visible corner is then drawn, in
    /// real pixels; and the screen whose scale the window takes. Doubtful: the window lies entirely on that screen,
    /// yet Windows picks another one, because the two screens share the program's units there (<see cref="Misdrawn(nint, Place)"/>).
    /// </summary>
    internal readonly record struct Place(Point Outer, Point Corner, int Display, bool Doubtful);

    /// <summary>A window between two scales keeps the one it has until the other brings it this much nearer to the hand: it never flickers between two sizes.</summary>
    internal const double KeepPixels = 24;

    private readonly IReadOnlyList<Display> _displays;
    private readonly Func<Rectangle, bool, int> _pick;
    private readonly Size _outer;
    private readonly SizeF _visible;
    private readonly PointF _border;
    private readonly nint _context;
    // Set once this window was seen on the screen Windows picked and not on the one it was sent to.
    private bool _answerHolds;

    /// <param name="displays">Every screen.</param>
    /// <param name="pick">The screen Windows picks for a rectangle in the program's units (true) or in real pixels (false).</param>
    /// <param name="outer">The window's whole size, with its invisible resize borders, in the program's units.</param>
    /// <param name="visible">The size people see, in the program's units.</param>
    /// <param name="border">From the outer corner to the visible one, in the program's units.</param>
    /// <param name="context">The window's DPI awareness context; 0 in checks that never touch a window.</param>
    internal ScaledWindow(IReadOnlyList<Display> displays, Func<Rectangle, bool, int> pick, Size outer, SizeF visible, PointF border, nint context = 0)
        => (_displays, _pick, _outer, _visible, _border, _context) = (displays, pick, outer, visible, border, context);

    /// <summary>The visible window's size in real pixels while it has this screen's scale.</summary>
    internal Size VisibleSize(int display)
        => new(Whole(_visible.Width * _displays[display].Scale), Whole(_visible.Height * _displays[display].Scale));

    /// <summary>
    /// The place that draws the window's visible corner at <paramref name="corner"/> (real pixels), or as near to
    /// it as Windows can: while a border between two scales runs through the middle of the window there are
    /// corners no scale can draw, and the window waits beside them. Null when no screen can take the window. This
    /// thread must work in real pixels.
    /// </summary>
    internal Place? Find(Point corner, int current)
    {
        // A window held at a physical corner can have almost its entire frame
        // outside that monitor. Its invisible border may keep it on the other
        // scale. Prefer an attainable endpoint over the usual scale hysteresis.
        if (!_answerHolds)
            foreach (var display in _displays)
            {
                var area = display.Area;
                if ((corner.X == area.Left || corner.X == area.Right - 1) &&
                    (corner.Y == area.Top || corner.Y == area.Bottom - 1) &&
                    Endpoint(corner, area) is { } exact) return exact;
            }
        Place? best = null;
        double nearest = double.MaxValue;
        for (int turn = -1; turn < _displays.Count; turn++)
        {
            // The scale the window has comes first: while it fits, nothing else is looked at.
            int display = turn < 0 ? current : turn;
            if (display < 0 || display >= _displays.Count || (turn >= 0 && turn == current)) continue;
            double scale = _displays[display].Scale;
            var wanted = new Point(Whole(corner.X / scale - _border.X), Whole(corner.Y / scale - _border.Y));
            if (Nearest(display, wanted) is not { } outer) continue;
            double away = Distance(outer, wanted) * scale - (turn < 0 ? KeepPixels : 0);
            if (away >= nearest) continue;
            nearest = away;
            best = new(outer, new Point(Whole(Whole(outer.X * scale) + _border.X * scale), Whole(Whole(outer.Y * scale) + _border.Y * scale)),
                display, _displays[_pick(new Rectangle(outer, _outer), true)].Scale != scale);
            if (outer == wanted) break;
        }
        return best;
    }

    private Place? Endpoint(Point corner, Rectangle area)
    {
        Place? best = null;
        double error = double.MaxValue;
        for (int i = 0; i < _displays.Count; i++)
        {
            double scale = _displays[i].Scale;
            int dx = Whole(_border.X * scale), dy = Whole(_border.Y * scale);
            Point outer = new(Whole((corner.X - dx) / scale), Whole((corner.Y - dy) / scale));
            var own = new Rectangle(outer, _outer);
            Rectangle At(double s) => Rectangle.FromLTRB(Whole(own.Left * s), Whole(own.Top * s),
                Whole(own.Right * s), Whole(own.Bottom * s));
            double first = _displays[_pick(own, true)].Scale;
            var actual = At(scale);
            if (_displays[_pick(At(first), false)].Scale != scale || _displays[_pick(actual, false)].Scale != scale) continue;
            Point visible = new(actual.Left + dx, actual.Top + dy);
            double distance = Distance(visible, corner);
            if (!area.Contains(visible) || distance >= error) continue;
            best = new(outer, visible, i, true);
            error = distance;
        }
        return best;
    }

    /// <summary>
    /// When a farther screen has the higher scale, two screens share some of the program's units, and Windows
    /// picks only one of them for a window that fits in both. Nothing says whether it can still be drawn on the
    /// other, so a doubtful place is tried and then looked at. True when Windows drew it at the other scale: from
    /// then on this window keeps to the places Windows picks, and it must be placed again.
    /// </summary>
    internal bool Misdrawn(nint window, Place place)
    {
        if (!place.Doubtful || _answerHolds) return false;
        Native own;
        using (var program = new OwnUnits(_context))
            if (!program.Entered || !GetWindowRect(window, out own) || own.Left != place.Outer.X || own.Top != place.Outer.Y) return false; // not moved there yet
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        return GetWindowRect(window, out var real) && own.Right > own.Left &&
            Misdrawn((real.Right - real.Left) / (double)(own.Right - own.Left), place);
    }

    internal bool Misdrawn(double drawnScale, Place place) => _answerHolds = Math.Abs(drawnScale - _displays[place.Display].Scale) > .02;

    // The wanted outer corner, or the nearest one at which Windows draws the window at this screen's scale. All in
    // the program's units.
    private Point? Nearest(int display, Point wanted)
    {
        if (Fits(display, wanted)) return wanted;
        var (area, scale) = _displays[display];
        // The places two units inside the screen's edges: there the window has that screen's scale, so the border is
        // looked for on the way there.
        int left = (int)Math.Ceiling(area.Left / scale) + 2, top = (int)Math.Ceiling(area.Top / scale) + 2;
        int right = Math.Max(left, (int)(area.Right / scale) - _outer.Width - 2), bottom = Math.Max(top, (int)(area.Bottom / scale) - _outer.Height - 2);
        var inside = new Point(Math.Clamp(wanted.X, left, right), Math.Clamp(wanted.Y, top, bottom));
        return Toward(display, wanted, [new(inside.X, wanted.Y), new(wanted.X, inside.Y), inside]) ??
            // Where two screens share units the near side may belong to the other screen: try the far sides.
            Toward(display, wanted, [new(left, inside.Y), new(right, inside.Y), new(inside.X, top), new(inside.X, bottom),
                new(left, top), new(right, top), new(left, bottom), new(right, bottom)]);
    }

    // The nearest place that fits on the way from the wanted one to each goal that does.
    private Point? Toward(int display, Point wanted, ReadOnlySpan<Point> goals)
    {
        Point? best = null;
        foreach (var goal in goals)
        {
            if (!Fits(display, goal)) continue;
            double outside = 0, within = 1;
            Point found = goal;
            for (int i = 0; i < 13; i++)
            {
                double middle = (outside + within) / 2;
                var tried = new Point(Whole(wanted.X + (goal.X - wanted.X) * middle), Whole(wanted.Y + (goal.Y - wanted.Y) * middle));
                if (Fits(display, tried)) (within, found) = (middle, tried); else outside = middle;
            }
            if (best is not { } known || Distance(found, wanted) < Distance(known, wanted)) best = found;
        }
        return best;
    }

    // Windows draws the window at this screen's scale when its outer corner is put here: it picks a screen of that
    // scale for the place in the program's units and for the place in real pixels. One unit to either side must give
    // the same answer: on the very edge Windows' own rounding decides.
    private bool Fits(int display, Point outer)
    {
        var (area, scale) = _displays[display];
        for (int slack = -1; slack <= 1; slack++)
        {
            var own = new Rectangle(new Point(outer.X + slack, outer.Y + slack), _outer);
            var real = Rectangle.FromLTRB(Whole(own.Left * scale), Whole(own.Top * scale), Whole(own.Right * scale), Whole(own.Bottom * scale));
            if (_displays[_pick(real, false)].Scale != scale) return false;
            if (_displays[_pick(own, true)].Scale != scale && (_answerHolds || !area.Contains(real))) return false;
        }
        return true;
    }

    // Windows rounds a half away from zero when it changes units.
    private static int Whole(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
    private static double Distance(Point a, Point b) => double.Hypot(a.X - b.X, a.Y - b.Y);

    /// <summary>
    /// Reads the window and the screens. Null when real pixels are always right: the program follows each screen's
    /// scale itself, or every screen has the same scale. <paramref name="current"/> is the screen whose scale the
    /// window has now.
    /// </summary>
    internal static ScaledWindow? Read(nint window, out int current)
    {
        current = -1;
        nint context = GetWindowDpiAwarenessContext(window);
        // 0: the program knows nothing of scales. 1: it knows only the main screen's scale.
        if (context == 0 || GetAwarenessFromDpiAwarenessContext(context) is not (0 or 1)) return null;
        double units = GetDpiForWindow(window);
        if (units <= 0) return null;
        using var physical = WindowGestureActions.PhysicalPixels.Enter();
        var monitors = new List<nint>();
        var displays = new List<Display>();
        bool listed = EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new MonitorInformation { Size = Marshal.SizeOf<MonitorInformation>() };
            if (!GetMonitorInfoW(monitor, ref info) || GetDpiForMonitor(monitor, 0, out uint dpi, out _) != 0 || dpi == 0) return false;
            monitors.Add(monitor);
            displays.Add(new(Rectangle.FromLTRB(info.Monitor.Left, info.Monitor.Top, info.Monitor.Right, info.Monitor.Bottom), dpi / units));
            return true;
        }, 0);
        if (!listed || displays.Select(d => d.Scale).Distinct().Count() < 2) return null;

        Native own;
        using (var program = new OwnUnits(context))
            if (!program.Entered || !GetWindowRect(window, out own) || own.Right <= own.Left || own.Bottom <= own.Top) return null;
        if (!GetWindowRect(window, out var real) || !WindowGestureActions.TryVisibleFrame(window, out var visible, out int left, out int top)) return null;
        double now = (real.Right - real.Left) / (double)(own.Right - own.Left);
        for (int i = 0; i < displays.Count; i++)
            if (current < 0 || Math.Abs(displays[i].Scale - now) < Math.Abs(displays[current].Scale - now)) current = i;
        now = displays[current].Scale;

        int Pick(Rectangle area, bool ownUnits)
        {
            var native = new Native { Left = area.Left, Top = area.Top, Right = area.Right, Bottom = area.Bottom };
            nint monitor;
            if (ownUnits) using (new OwnUnits(context)) monitor = MonitorFromRect(ref native, 2);
            else monitor = MonitorFromRect(ref native, 2);
            return Math.Max(0, monitors.IndexOf(monitor));
        }
        return new ScaledWindow(displays, Pick, new Size(own.Right - own.Left, own.Bottom - own.Top),
            new SizeF((float)(visible.Width / now), (float)(visible.Height / now)), new PointF((float)(left / now), (float)(top / now)), context);
    }

    /// <summary>Asks Windows to put the window there.</summary>
    internal bool Move(nint window, Place place, uint flags)
    {
        using var program = new OwnUnits(_context);
        return program.Entered && SetWindowPos(window, 0, place.Outer.X, place.Outer.Y, 0, 0, flags);
    }

    // Resize always stays on the captured screen. Its invisible left border may fall on
    // the neighbouring screen. Letting Windows infer the conversion at that point can
    // apply the neighbour's DPI to the entire requested width and height.
    internal static bool PlaceOnScreen(nint window, Rectangle outer, int monitorDpi, uint flags)
    {
        nint context = GetWindowDpiAwarenessContext(window);
        if (context == 0 || GetAwarenessFromDpiAwarenessContext(context) is not (0 or 1))
            return SetWindowPos(window, 0, outer.X, outer.Y, outer.Width, outer.Height, flags);
        uint dpi = GetDpiForWindow(window);
        if (dpi == 0 || monitorDpi <= 0) return false;
        int Unit(int pixel) => Whole((double)pixel * dpi / monitorDpi);
        using var program = new OwnUnits(context);
        return program.Entered && SetWindowPos(window, 0, Unit(outer.X), Unit(outer.Y),
            Math.Max(1, Unit(outer.Width)), Math.Max(1, Unit(outer.Height)), flags);
    }

    /// <summary>This thread and Windows speak in the older program's units until this is disposed.</summary>
    private readonly struct OwnUnits : IDisposable
    {
        private readonly nint _previous;
        internal OwnUnits(nint context) => _previous = SetThreadDpiAwarenessContext(context);
        internal bool Entered => _previous != 0;
        public void Dispose() { if (_previous != 0) SetThreadDpiAwarenessContext(_previous); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Native { internal int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MonitorInformation { internal int Size; internal Native Monitor, Work; internal uint Flags; }
    [return: MarshalAs(UnmanagedType.Bool)] private delegate bool MonitorFound(nint monitor, nint device, nint area, nint data);
    [DllImport("user32.dll")] private static extern nint SetThreadDpiAwarenessContext(nint context);
    [DllImport("user32.dll")] private static extern nint GetWindowDpiAwarenessContext(nint window);
    [DllImport("user32.dll")] private static extern int GetAwarenessFromDpiAwarenessContext(nint context);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern nint MonitorFromRect(ref Native area, uint flags);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EnumDisplayMonitors(nint device, nint clip, MonitorFound found, nint data);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInformation information);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint monitor, int type, out uint dpiX, out uint dpiY);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetWindowRect(nint window, out Native rectangle);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
