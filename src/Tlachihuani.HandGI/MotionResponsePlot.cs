// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (drawing and deterministic examples; no camera or desktop action)
using System.ComponentModel;
using System.Drawing.Drawing2D;
using HandGI.Core.Vision;
using Tlachihuani.Tray;

namespace HandGI.App;

/// <summary>Replays simulated observations through the same controls as a live grip, entirely in memory.</summary>
internal sealed class MotionResponsePlot : Control
{
    private const int Rate = 30;
    private const string Ignored = GestureHandCondition.Indifferent;
    private static readonly GestureHandSample Absent = new(false, 0, null, 0, 0, 0);
    private sealed record Plot(string Title, string Note, string Legend, string Reference, string Detail,
        double[] Curve, double[] Guide, double Maximum = 100, int? Marker = null, bool CameraAxis = false);
    private GestureMotionSettings settings = GestureMotionSettings.Default;
    private string group = "Recognition";
    private bool right;
    private Plot? plot;
    private int probe = -1;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal string Sign { get; set; } = "Open hand";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal GestureMotionSettings Partner { get; set; } = GestureMotionSettings.Default;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal double InheritedConfidence { get; set; } = GestureRuntime.DefaultMinimumConfidence;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int InheritedLockMilliseconds { get; set; } = GestureStateMachine.DefaultLockMilliseconds;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal int HoldMilliseconds { get; set; } = GestureRuntime.DwellMilliseconds;

    internal MotionResponsePlot()
    {
        DoubleBuffered = ResizeRedraw = true;
        TabStop = false;
        Margin = Padding.Empty;
        AccessibleRole = AccessibleRole.Graphic;
        AccessibleName = "Simulated sign response";
        BackColor = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(14, 26, 39);
    }

    internal void UpdatePreview(GestureMotionSettings settings, string group, bool right)
    {
        this.settings = settings;
        this.group = group;
        this.right = right;
        if (IsHandleCreated) Recalculate();
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Recalculate(); }
    protected override void OnDpiChangedAfterParent(EventArgs e) { base.OnDpiChangedAfterParent(e); Recalculate(); }

    private void Recalculate()
    {
        probe = -1;
        var bounds = WindowGestureActions.PhysicalBounds(Handle);
        var screen = new Edges(0, 0, bounds.Width, bounds.Height);
        string? issue = settings.Validate();
        plot = issue is not null ? null : group switch
        {
            "Recognition" or "Signal" => Recognition(),
            "Tracking" => Tracking(),
            "Scaling" => Scaling(),
            "Window" => Window(),
            "Resize" => ResizePair(screen),
            _ => Travel(screen)
        };
        AccessibleDescription = plot is null ? issue : $"{plot.Title}. {plot.Note}. {plot.Legend} and {plot.Reference}. {plot.Detail}.";
        Invalidate();
    }

    private static long Time(int index) => (long)Math.Round(index * 1e7 / Rate);
    private static GestureFrame Frame(int i, GestureHandSample left, GestureHandSample right)
        => new(i + 1, Time(i) / 10000, left, right, PreciseTimestamp100ns: Time(i));

    private Plot Recognition()
    {
        // A classifier example starts weak. Claws, frames, tilted and side hands use binary joint evidence.
        string sign = GestureHandCondition.IsSign(Sign) && GestureHandCondition.Suits(Sign, right) ? Sign : "Open hand";
        bool measuredPose = GestureHandCondition.IsMeasuredPose(sign);
        bool joint = GestureHandCondition.IsJointSign(sign) || measuredPose;
        var gesture = new GestureDefinition { Action = GestureDesktopAction.MoveWindow, Enabled = true,
            MinimumConfidence = (float)InheritedConfidence };
        gesture.Sequence.LockMilliseconds = InheritedLockMilliseconds;
        var stage = gesture.Sequence.AddState(right ? Ignored : sign, right ? sign : Ignored, 0, 0);
        if (right) stage.RightMotion = settings; else stage.LeftMotion = settings;
        stage.LeftHoldMilliseconds = stage.RightHoldMilliseconds = HoldMilliseconds;
        var runtime = new GestureRuntime();
        runtime.Configure([gesture]);
        var threshold = settings.Confidence(gesture.MinimumConfidence);
        var wait = settings.LockTime(InheritedLockMilliseconds * 10000L) / 10000;
        int count = (int)Math.Ceiling((wait + HoldMilliseconds + 1800) * Rate / 1000d) + 1;
        var scores = new double[count];
        var gate = new double[count];
        int? complete = null;
        for (int i = 0; i < count; i++)
        {
            double score = i is 14 or 15 ? .24 : Math.Min(1, .25 + .065 * i);
            bool visible = i >= 6 && i is not (14 or 15);
            var corner = visible ? GestureHandCondition.Corner(sign) : WindowCorner.None;
            // The engine reports measured poses in Sign. Claws and frames use their own fields.
            string? shown = !joint || measuredPose && visible ? sign : null;
            float confidence = measuredPose ? (visible ? 1 : 0) : (float)score;
            var hand = new GestureHandSample(true, 1, shown, confidence, .5f, .5f)
            {
                NamedSign = joint ? null : sign, NamedScore = (float)score,
                Corner = corner, CornerHeld = corner,
                ClawOpen = visible && sign == GestureHandCondition.ClawOpen,
                ClawClosed = visible && sign == GestureHandCondition.ClawClosed
            };
            var result = runtime.Process(right ? Frame(i, Absent, hand) : Frame(i, hand, Absent));
            if (result.Completion is not null) complete ??= i;
            scores[i] = joint ? (visible ? 1 : 0) : score;
            gate[i] = joint ? (complete.HasValue ? 1 : 0) : threshold;
        }
        return new(joint ? "Joint evidence" : "Sign confidence · %", $"{Rate} Hz  ·  {wait} ms lock  ·  {HoldMilliseconds} ms hold",
            "Input", joint ? "Matched" : $"Gate {threshold:P0}", complete is int at ? $"First match at {Time(at) / 10000d:0} ms" : "No match in the simulated interval",
            scores, gate, joint ? 1 : 100, Marker: complete);
    }

    private Plot Tracking()
    {
        var pose = new GestureHandSample(true, 1, "Closed fist", 1, .5f, .5f);
        var released = pose with { Sign = "Open hand", OpenShape = true };
        var done = new GestureCompletion(Guid.NewGuid(), Guid.Empty, "Release", GestureDesktopAction.MoveWindow,
            Guid.Empty, "Closed fist", Ignored, 1, 0, LeftLock: true) { LeftMotion = settings };
        int Release(bool paired)
        {
            var tracker = new GrabTracker(done, Frame(0, pose, Absent), paired);
            for (int i = 1; i <= Rate * 4; i++)
                if (tracker.Update(Frame(i, released, Absent)) == GrabHold.Released) return i;
            return Rate * 4;
        }
        int single = Release(false), pair = Release(true);
        var indices = Enumerable.Range(0, Math.Max(single, pair) + Rate / 3);
        return new("Grip retention", $"Sign opens at {1000d / Rate:0} ms  ·  {Rate} Hz",
            "Single", "Paired", $"Release at {Time(single) / 10000d:0} ms and {Time(pair) / 10000d:0} ms",
            indices.Select(i => i < single ? 1d : 0d).ToArray(), indices.Select(i => i < pair ? 1d : 0d).ToArray(), 1);
    }

    private Plot Scaling()
    {
        var x = new double[101]; var y = new double[101];
        for (int i = 0; i <= 100; i++)
            (x[i], y[i]) = CameraReach.Normalize((i / 100d, i / 100d), new CameraLimits(.06, .12, .94, .88), settings);
        return new("Display travel · %", "Camera sweep from edge to edge", "Horizontal", "Vertical",
            $"Midpoint maps to X {x[50]:P0}  ·  Y {y[50]:P0}", x, y, CameraAxis: true);
    }

    private Plot Window()
    {
        var slow = new double[Rate + 1]; var fast = new double[Rate + 1];
        for (int i = 1; i <= Rate; i++)
        {
            slow[i] = slow[i - 1] + (1 - slow[i - 1]) * WindowGestureActions.DisplayWeight(1d / Rate, 0, settings);
            fast[i] = fast[i - 1] + (1 - fast[i - 1]) * WindowGestureActions.DisplayWeight(1d / Rate, 1, settings);
        }
        return new("Window response · %", "Position step after lock  ·  30 Hz", "Steady", "Fast",
            $"Redraw {settings.ResizeWaitMilliseconds} ms  ·  Hold limit {settings.MaximumGrabSeconds} s", slow, fast);
    }

    private Plot Travel(Edges screen)
    {
        var filter = new OneEuroFilter(settings);
        var physics = new GripPhysics();
        bool metric = group == "Metric" && (settings.ScreenWidthMm > 0 || settings.PhysicalPpi > 0);
        double span = screen.Width - 1;
        double maximum = !metric ? 100 : span * (settings.ScreenWidthMm > 0
            ? settings.ScreenWidthMm / screen.Width : 25.4 / settings.PhysicalPpi);
        var requested = new double[Rate * 2 + 1];
        var actual = new double[requested.Length];
        for (int i = 0; i < requested.Length; i++)
        {
            double t = i / (double)Rate;
            double x = t < .7 ? .04 + .95 * t / .7 : t < 1 ? .99 : Math.Max(.12, .99 - (t - 1) * 1.45);
            requested[i] = x;
            var point = filter.Filter(t, x, x);
            actual[i] = physics.Map(point, screen, settings, DeviceDpi, Time(i)).X / span;
        }
        string note = metric ? $"{maximum:0.#} mm travel  ·  {Rate} Hz" : $"{screen.Width} × {screen.Height} px  ·  {DeviceDpi} dpi";
        return new(metric ? "Horizontal travel · mm" : "Horizontal travel · %", note, "Output", "Target",
            group == "Metric" && !metric ? "Calibrate the display to show mm." : "Diagonal sweep and reversal", actual, requested, maximum);
    }

    private Plot ResizePair(Edges screen)
    {
        bool reverse = GestureHandCondition.Corner(Sign) is WindowCorner.LowerLeft or WindowCorner.UpperRight;
        var done = new GestureCompletion(Guid.NewGuid(), Guid.Empty, "Resize", GestureDesktopAction.ResizeWindow, Guid.Empty,
            reverse ? GestureHandCondition.BackLeftFrame : GestureHandCondition.FrontLeftFrame,
            reverse ? GestureHandCondition.FrontRightFrame : GestureHandCondition.BackRightFrame,
            1, 2, LeftLock: true, RightLock: true)
        {
            RightMotion = right ? settings : Partner, LeftMotion = right ? Partner : settings
        };
        var min = WindowGestureActions.ResizeMinimum(done.LeftMotion, done.RightMotion,
            new Size((int)screen.Width, (int)screen.Height), default);
        var widths = new double[Rate * 2 + 1]; var heights = new double[widths.Length];
        CornerGrip? grip = null;
        var area = screen;
        for (int i = 0; i < widths.Length; i++)
        {
            // Finger length in the camera varies slightly as the two simulated hands move apart.
            float t = (float)(.5 - .5 * Math.Cos(i * Math.PI / Rate));
            float x = .45f - .39f * t, y = .42f - .36f * t, finger = .14f - .035f * t;
            GestureHandSample Hand(bool second)
            {
                var corner = GestureHandCondition.Corner(second ? done.RightSign : done.LeftSign);
                bool lower = second != reverse;
                float u = second ? x : 1 - x, v = lower ? 1 - y : y;
                float outer = y - .04f, inner = 1 - y - finger * 1.25f;
                var room = new FrameRoom(1 - x - finger, lower ? inner : outer, x - .04f, lower ? outer : inner);
                return new(true, second ? 2 : 1, null, 0, u, v)
                {
                    Corner = corner, CornerHeld = corner, CornerPoint = (u, v),
                    CornerRoom = second ? room.Mirrored : room
                };
            }
            var frame = Frame(i, Hand(false), Hand(true));
            if (grip is null) grip = new CornerGrip(done, frame) { DisplayDpi = DeviceDpi };
            else grip.Update(frame);
            area = grip.Follow(area, screen, min, resizable: true);
            widths[i] = area.Width / screen.Width;
            heights[i] = area.Height / screen.Height;
        }
        return new("Window size · %", "Spread, then close both hands  ·  30 Hz", "Width", "Height",
            $"Min {widths.Min() * screen.Width:0} × {heights.Min() * screen.Height:0}   ·   Max {widths.Max() * screen.Width:0} × {heights.Max() * screen.Height:0} px", widths, heights);
    }

    private Rectangle PlotArea => Rectangle.FromLTRB(LogicalToDeviceUnits(46), LogicalToDeviceUnits(56),
        Width - LogicalToDeviceUnits(18), Height - LogicalToDeviceUnits(71));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var area = PlotArea;
        int index = plot is { } data && area.Contains(e.Location)
            ? (int)Math.Round((e.X - area.Left) * (data.Curve.Length - 1d) / Math.Max(1, area.Width - 1))
            : -1;
        if (probe == index) return;
        probe = index;
        Cursor = index < 0 ? Cursors.Default : Cursors.Cross;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        probe = -1;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        int D(int n) => LogicalToDeviceUnits(n);
        if (Width < D(180) || Height < D(128)) return;
        var g = e.Graphics;
        Color active = right ? GestureGraphCanvas.RightColor : Studio.AccentHover;
        Color reference = SystemInformation.HighContrast ? Studio.Text : Color.FromArgb(244, 189, 101);
        int pad = D(10), line = D(19);
        void TextAt(string text, Rectangle box, Color color, TextFormatFlags alignment = TextFormatFlags.Left, Font? font = null)
            => TextRenderer.DrawText(g, text, font ?? Studio.Small, box, color,
                alignment | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

        var stamp = new Rectangle(Width - pad - D(92), D(7), D(92), line);
        TextAt(right ? "RIGHT HAND" : "LEFT HAND", stamp, active, TextFormatFlags.Right, Studio.Caption);
        if (plot is not { } data)
        {
            TextAt("Check settings to resume", ClientRectangle, Studio.Danger, TextFormatFlags.HorizontalCenter);
            return;
        }
        TextAt(data.Title, new Rectangle(pad, stamp.Y, stamp.Left - pad, line), Studio.Text, font: Studio.Caption);
        TextAt(data.Note, new Rectangle(pad, stamp.Bottom, Width - 2 * pad, line), Studio.Muted);
        var area = PlotArea;
        if (area.Height < line) return;
        using var grid = new Pen(Studio.Raised);
        using var axis = new Pen(Studio.Line);
        for (int i = 0; i <= 8; i++)
        {
            int x = area.X + i * area.Width / 8;
            g.DrawLine(i % 4 == 0 ? axis : grid, x, area.Top, x, area.Bottom);
        }
        for (int i = 0; i <= 4; i++)
        {
            int y = area.Bottom - i * area.Height / 4;
            g.DrawLine(i % 2 == 0 ? axis : grid, area.Left, y, area.Right, y);
            if (i % 2 == 0 && !(data.Maximum == 1 && i == 2))
            {
                double value = data.Maximum * i / 4;
                string tick = value >= 10000 ? $"{value / 1000:0.#}k" : value.ToString("0.#");
                TextAt(tick, new Rectangle(0, y - line / 2, area.Left - D(6), line), Studio.Muted, TextFormatFlags.Right);
            }
        }
        for (int i = 0; i <= 2; i++)
        {
            double end = (data.Curve.Length - 1) / (double)Rate;
            string value = data.CameraAxis ? $"{i * 50}%" : $"{end * i / 2:0.##} s";
            var bounds = new Rectangle(area.Left - D(4), area.Bottom + D(3), area.Width + D(10), line);
            TextAt(value, bounds, Studio.Muted, i == 0 ? TextFormatFlags.Left : i == 1 ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Right);
        }
        PointF[] Points(double[] values) => values.Select((v, i) => new PointF(area.Left + area.Width * i / (float)(values.Length - 1),
            area.Bottom - area.Height * (float)Math.Clamp(v, 0, 1))).ToArray();
        var curve = Points(data.Curve);
        using var fill = new LinearGradientBrush(area, Color.FromArgb(48, active), Color.FromArgb(3, active), 90);
        using var solid = new Pen(active, D(2)) { LineJoin = LineJoin.Round };
        using var dashed = new Pen(reference, 1.5f * DeviceDpi / 96) { DashStyle = DashStyle.Dash, LineJoin = LineJoin.Round };
        g.SmoothingMode = SmoothingMode.AntiAlias;
        PointF[] shadow = [.. curve, new PointF(area.Right, area.Bottom), new PointF(area.Left, area.Bottom)];
        g.FillPolygon(fill, shadow);
        g.DrawLines(solid, curve);
        g.DrawLines(dashed, Points(data.Guide));
        if (data.Marker is int index)
        {
            var point = curve[index];
            using var pin = new SolidBrush(active);
            g.DrawLine(axis, point.X, area.Top, point.X, area.Bottom);
            g.FillEllipse(pin, point.X - D(4), point.Y - D(4), D(8), D(8));
        }
        void Legend(int x, string name, Pen pen)
        {
            int baseline = Height - D(35);
            g.DrawLine(pen, x, baseline, x + D(18), baseline);
            TextAt(name, new Rectangle(x + D(25), baseline - line / 2, Width / 2 - D(38), line), pen.Color, font: Studio.Caption);
        }
        Legend(pad, data.Legend, solid);
        Legend(Width / 2, data.Reference, dashed);
        string detail = data.Detail;
        if (probe >= 0)
        {
            var point = curve[probe];
            using var ruler = new Pen(Studio.Text) { DashStyle = DashStyle.Dot };
            using var pin = new SolidBrush(active);
            g.DrawLine(ruler, point.X, area.Top, point.X, area.Bottom);
            g.FillEllipse(pin, point.X - D(4), point.Y - D(4), D(8), D(8));
            string at = data.CameraAxis ? $"{probe}%" : $"{probe / (double)Rate:0.00} s";
            string unit = data.Title.EndsWith("mm", StringComparison.Ordinal) ? " mm" : data.Maximum == 100 ? "%" : "";
            detail = $"{at}    {data.Curve[probe] * data.Maximum:0.#}{unit}    /    {data.Guide[probe] * data.Maximum:0.#}{unit}";
        }
        TextAt(detail, new Rectangle(pad, Height - line - D(4), Width - 2 * pad, line), Studio.Body);
    }
}
