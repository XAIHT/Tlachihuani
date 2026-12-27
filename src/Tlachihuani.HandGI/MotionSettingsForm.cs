// Tlachihuani — Angela López Mendoza · XAIHT
using Tlachihuani.Tray;

namespace HandGI.App;

/// <summary>One sign in one hand of one stage. The parent receives a new snapshot only on Accept.</summary>
internal sealed class MotionSettingsForm : StudioForm
{
    private static GestureMotionSettings Defaults => GestureMotionSettings.Default;
    internal GestureMotionSettings Value { get; private set; }
    private readonly ListBox groups = new()
    {
        Dock = DockStyle.Fill, Margin = Padding.Empty, BorderStyle = BorderStyle.None, IntegralHeight = false,
        DrawMode = DrawMode.OwnerDrawFixed, Font = Studio.Strong, BackColor = Studio.Pane, ForeColor = Studio.Text,
        AccessibleName = "Motion settings groups"
    };
    private readonly Label title = Studio.Label("", Studio.Strong, Studio.Text);
    private readonly Label status = Studio.Label("", Studio.Small, Studio.Body);
    private readonly Panel fields = new()
    {
        Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty, BackColor = Studio.Pane,
        AccessibleName = "Sign parameters"
    };
    private readonly ToolTip tips = new() { AutoPopDelay = 18000, InitialDelay = 350 };
    private readonly List<(GestureMotionField Field, Panel Row, NumericUpDown Input)> controls = [];
    private readonly StudioButton resetGroup, resetAll, accept;
    private readonly bool locked, right;
    private readonly string actionName;
    private readonly MotionResponsePlot plot = new() { Dock = DockStyle.Fill, AccessibleName = "Simulated sign response" };
    private readonly Label readout = Studio.Label("", Studio.Small, Studio.Body);
    private readonly Label legend = Studio.Label("", Studio.Small, Studio.Body);
    private readonly TableLayoutPanel body = Studio.Grid([159, 12, -1, 12, 350], [-1]);
    private readonly TableLayoutPanel page = Studio.Grid([-1], [40, 44, -1]);
    private readonly TableLayoutPanel instruments = Studio.Grid([-1], [38, -1, 82]);
    private readonly StudioButton toggle;
    private bool showingPlot;
    private readonly Color accent;
    private bool resetting;

    internal MotionSettingsForm(int stage, bool right, string sign, bool locked, GestureMotionSettings initial,
        GestureDesktopAction action, int hold, int lockTime, float confidence, GestureMotionSettings? partner = null)
        : base(null, "HandGI · Sign controls", $"Sign controls   /   Stage {stage:00}   /   {(right ? "Right" : "Left")} hand",
            sign, new Size(1180, 740), new Size(734, 500), locked ? "Lock on" : "Recognition")
    {
        this.locked = locked;
        this.right = right;
        actionName = GestureLibrary.Describe(action);
        plot.Sign = sign;
        plot.Partner = partner ?? GestureMotionSettings.Default;
        plot.InheritedConfidence = confidence;
        plot.InheritedLockMilliseconds = lockTime;
        plot.HoldMilliseconds = hold;
        Value = initial;
        accent = right ? GestureGraphCanvas.RightColor : Studio.AccentHover;
        toggle = Command("Plot", () => { showingPlot = !showingPlot; Arrange(); });
        toggle.AccessibleName = "Switch between parameters and simulated response";
        HeaderCommands.Controls.Add(toggle);
        var navigation = Studio.Grid([-1], [38, -1, 58]);
        navigation.Controls.Add(Studio.Label("PARAMETERS", Studio.Caption, accent), 0, 0);
        navigation.Controls.Add(groups, 0, 1);
        navigation.Controls.Add(legend, 0, 2);
        body.Controls.Add(Studio.Card(navigation, new Padding(8, 0, 8, 8)), 0, 0);

        var strip = Studio.Grid([-1, 124], [-1]);
        title.ForeColor = accent;
        strip.Controls.Add(title, 0, 0);
        resetGroup = Command("Reset group", () => Restore(groupOnly: true));
        resetGroup.Dock = DockStyle.Fill;
        resetGroup.Margin = new Padding(0, 2, 0, 4);
        strip.Controls.Add(resetGroup, 1, 0);
        page.Controls.Add(strip, 0, 0);
        status.AutoEllipsis = false;
        page.Controls.Add(status, 0, 1);
        page.Controls.Add(fields, 0, 2);
        body.Controls.Add(page, 2, 0);
        instruments.Controls.Add(Studio.Label("RESPONSE   /   SIMULATION", Studio.Caption, accent), 0, 0);
        instruments.Controls.Add(plot, 0, 1);
        instruments.Controls.Add(Studio.Card(readout, new Padding(10, 3, 10, 3)), 0, 2);
        body.Controls.Add(instruments, 4, 0);
        BodyArea.Controls.Add(body);
        body.SizeChanged += (_, _) => Arrange();
        var cancel = Command("Cancel", () => { DialogResult = DialogResult.Cancel; Close(); });
        resetAll = Command("Reset all", () => Restore(groupOnly: false));
        tips.SetToolTip(resetAll, "Restore every group for this hand and stage. Your other signs stay unchanged.");
        accept = Command("Accept", () =>
        {
            if (ValidateChildren() && Value.Validate() is null) { DialogResult = DialogResult.OK; Close(); }
        }, ButtonTone.Primary);
        Commands.Controls.AddRange([accept, cancel, resetAll]);
        AcceptButton = accept;
        CancelButton = cancel;

        groups.DrawItem += DrawGroup;
        // Only offer controls used by the selected action and sign.
        fields.SuspendLayout();
        foreach (var field in GestureMotionSettings.Fields)
        {
            if (!locked && field.Group is not ("Recognition" or "Signal")) continue;
            if (action == GestureDesktopAction.ResizeWindow)
            {
                if (field.Label is "Release samples" or "Release time" or "Lost in view" or "Out of view") continue;
            }
            else if (field.Group == "Resize" || field.Label is "Two-hand release samples" or "Two-hand release time" or
                "Overlapping hands" or "Resize tracking gap" or "Redraw wait") continue;
            if ((GestureHandCondition.IsJointSign(sign) || GestureHandCondition.IsMeasuredPose(sign)) &&
                field.Label is "Classifier confidence" or "Keep confidence") continue;
            if (!groups.Items.Contains(field.Group)) groups.Items.Add(field.Group);
            AddField(field);
        }
        fields.ResumeLayout();
        groups.SelectedIndexChanged += (_, _) => SelectGroup();
        groups.SelectedIndex = 0;
    }

    // On a compact monitor retain the full width of the numeric inputs and show the plot on demand.
    private void Arrange()
    {
        if (body.Width <= 0 || toggle is null) return;
        bool wide = body.Width >= LogicalToDeviceUnits(1010);
        bool graph = wide || showingPlot;
        body.SuspendLayout();
        toggle.Visible = !wide;
        toggle.Text = showingPlot ? "Controls" : "Plot";
        body.ColumnStyles[3].Width = wide ? LogicalToDeviceUnits(12) : 0;
        body.ColumnStyles[4].Width = graph ? wide ? Math.Min(LogicalToDeviceUnits(440), body.Width * .32f)
            : Math.Max(0, body.Width - body.ColumnStyles[0].Width - body.ColumnStyles[1].Width) : 0;
        page.Visible = wide || !showingPlot;
        instruments.Visible = graph;
        body.ResumeLayout(true);
    }

    private void AddField(GestureMotionField field)
    {
        var grid = Studio.Grid([-1, 106, 66], [30, 36, 30]);
        var row = Studio.Card(grid, new Padding(11, 5, 9, 5));
        row.Dock = DockStyle.Top;
        row.Height = 106;
        row.TabIndex = controls.Count;
        var label = Studio.Label(field.Label, Studio.Strong, Studio.Text);
        grid.Controls.Add(label, 0, 0);
        var step = (decimal)field.Step;
        var input = new ParameterInput(field)
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = Padding.Empty, Font = Studio.Metric,
            BackColor = Studio.Surface, ForeColor = accent, TextAlign = HorizontalAlignment.Right,
            Minimum = (decimal)field.Minimum, Maximum = (decimal)field.Maximum, Increment = step,
            DecimalPlaces = Math.Max(step.Scale, ((decimal)field.Read(Defaults)).Scale),
            Value = (decimal)field.Read(Value), AccessibleName = field.Label,
            AccessibleDescription = $"{field.Group}. {field.Hint} Range {field.Minimum} to {field.Maximum} {field.Unit}. Default {field.Read(Defaults)}."
        };
        tips.SetToolTip(label, input.AccessibleDescription);
        tips.SetToolTip(input, input.AccessibleDescription);
        grid.Controls.Add(input, 1, 0);
        var unit = Studio.Label(field.Unit, Studio.Caption, Studio.Body);
        unit.Padding = new Padding(6, 0, 0, 0);
        grid.Controls.Add(unit, 2, 0);
        var hint = Studio.Label(field.Hint, Studio.Small, Studio.Body);
        tips.SetToolTip(hint, field.Hint);
        hint.AutoEllipsis = false;
        grid.Controls.Add(hint, 0, 1);
        grid.SetColumnSpan(hint, 3);
        var scale = new ScaleBar(field, accent) { Value = input.Value };
        grid.Controls.Add(scale, 0, 2);
        grid.SetColumnSpan(scale, 3);
        input.Enter += (_, _) => fields.ScrollControlIntoView(row);
        scale.Choose = value =>
        {
            input.Focus();
            input.Value = Math.Clamp(value, input.Minimum, input.Maximum);
        };
        input.ValueChanged += (_, _) =>
        {
            scale.Value = input.Value;
            scale.Invalidate();
            if (resetting) return;
            Value = field.Write(Value, (double)input.Value);
            RefreshStatus();
        };
        controls.Add((field, row, input));
        fields.Controls.Add(row);
        row.BringToFront(); // DockStyle.Top lays out in reverse z-order. Keep tab and visual order aligned.
    }

    private void SelectGroup()
    {
        string group = (string)groups.SelectedItem!;
        title.Text = group;
        fields.SuspendLayout();
        fields.AutoScrollPosition = Point.Empty;
        foreach (var item in controls) item.Row.Visible = item.Field.Group == group;
        fields.ResumeLayout(true);
        fields.AutoScrollPosition = Point.Empty;
        RefreshStatus();
    }

    private void Restore(bool groupOnly)
    {
        resetting = true;
        try
        {
            if (!groupOnly) Value = Defaults;
            foreach (var item in controls)
            {
                if (groupOnly && item.Field.Group != (string)groups.SelectedItem!) continue;
                var number = item.Field.Read(Defaults);
                Value = item.Field.Write(Value, number);
                item.Input.Value = (decimal)number;
            }
        }
        finally { resetting = false; }
        RefreshStatus();
    }

    private bool Changed(GestureMotionField field) => field.Read(Value) != field.Read(Defaults);

    private void RefreshStatus()
    {
        string group = (string)groups.SelectedItem!;
        int changed = GestureMotionSettings.Fields.Count(Changed);
        resetGroup.Enabled = controls.Any(c => c.Field.Group == group && Changed(c.Field));
        resetAll.Enabled = changed != 0;
        FooterNote.ForeColor = changed == 0 ? Studio.Muted : accent;
        FooterNote.Text = changed == 0 ? "Default settings" : $"{changed} custom {(changed == 1 ? "value" : "values")}";
        string? issue = Value.Validate();
        accept.Enabled = issue is null;
        status.ForeColor = issue is not null ? Studio.Danger : Studio.Body;
        status.Text = issue ?? (group switch
        {
            "Recognition" => "Set the evidence needed to recognize this sign in this stage.",
            "Signal" => "Control how this sign handles weak or missing observations.",
            "Tracking" => "Set when to wait for this hand and when to let the window go.",
            "Scaling" => "Map the camera’s horizontal and vertical travel to the screen.",
            "Output" => "Set the final position and motion on the display.",
            "Response" => "Reduce jitter at rest and control sensitivity to quick movements.",
            "Window" => "Tune how fast the app follows the tracking target.",
            "Metric" => (locked ? "" : "Enable Lock. ") +
                "For mm, measure the active screen width and height or enter physical PPI.",
            "Resize" when locked => "Resize uses two locked hand frames at opposite corners.",
            _ => "These settings apply to this hand in this stage."
        });
        legend.Text = $"{actionName}\n{controls.Count} parameters";
        int count = controls.Count(c => c.Field.Group == group && Changed(c.Field));
        string lockValue = Value.LockMilliseconds < 0 ? $"{plot.InheritedLockMilliseconds} ms inherited" : $"{Value.LockMilliseconds} ms";
        readout.Text = $"Lock   {lockValue}     Hold   {plot.HoldMilliseconds} ms\n" +
            $"{group}   /   {count} adjusted\nDrag a scale to tune. Double-click to reset.";
        plot.UpdatePreview(Value, group, right);
        groups.Invalidate();
    }

    private void DrawGroup(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        string group = (string)groups.Items[e.Index];
        bool selected = e.State.HasFlag(DrawItemState.Selected);
        using var background = new SolidBrush(selected ? Studio.Raised : Studio.Pane);
        using var marker = new SolidBrush(accent);
        e.Graphics.FillRectangle(background, e.Bounds);
        if (selected) e.Graphics.FillRectangle(marker, e.Bounds.Left, e.Bounds.Top, LogicalToDeviceUnits(3), e.Bounds.Height);
        var text = Rectangle.Inflate(e.Bounds, -LogicalToDeviceUnits(10), 0);
        TextRenderer.DrawText(e.Graphics, group, Studio.Strong, text, selected ? accent : Studio.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (controls.Any(c => c.Field.Group == group && Changed(c.Field)))
        {
            int size = LogicalToDeviceUnits(6);
            e.Graphics.FillEllipse(marker, text.Right - size, text.Top + (text.Height - size) / 2, size, size);
        }
        e.DrawFocusRectangle();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        groups.ItemHeight = LogicalToDeviceUnits(36);
        Arrange();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) tips.Dispose();
        base.Dispose(disposing);
    }

    // In these fields zero has a separate meaning. Skip the invalid interval on arrow presses.
    private sealed class ParameterInput(GestureMotionField field) : NumericUpDown
    {
        private readonly decimal first = field switch
        {
            { Group: "Recognition", Unit: "%" } => 25,
            { Unit: "dpi" } => 48,
            { Unit: "W/H" } => .1m,
            _ => 0
        };

        public override void UpButton()
        {
            if (first > 0 && Value < first) Value = first;
            else base.UpButton();
        }

        public override void DownButton()
        {
            if (first > 0 && Value <= first) Value = 0;
            else base.DownButton();
        }
    }

    // A readout of the selected value against the allowed range, with a fixed mark at the default.
    private sealed class ScaleBar : Control
    {
        private readonly GestureMotionField field;
        private readonly Color accent;
        internal Action<decimal>? Choose;
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal decimal Value { get; set; }

        internal ScaleBar(GestureMotionField field, Color accent)
        {
            this.field = field;
            this.accent = accent;
            DoubleBuffered = ResizeRedraw = true;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            TabStop = false;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.Graphic;
            AccessibleName = $"{field.Label} range from {field.Minimum} to {field.Maximum}, default {field.Read(Defaults)}";
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (e.Clicks == 2) Choose?.Invoke((decimal)field.Read(Defaults));
            else SelectValue(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture && e.Button == MouseButtons.Left) SelectValue(e.X);
        }

        private void SelectValue(int x)
        {
            double value = field.Minimum + Math.Clamp((double)x / Math.Max(1, Width - 1), 0, 1) * (field.Maximum - field.Minimum);
            value = Math.Round(value / field.Step) * field.Step;
            Choose?.Invoke((decimal)value);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int width = Math.Max(1, ClientSize.Width - 1);
            int X(double value) => (int)Math.Round(width * Math.Clamp((value - field.Minimum) / (field.Maximum - field.Minimum), 0, 1));
            int y = LogicalToDeviceUnits(6), tick = LogicalToDeviceUnits(4);
            using var track = new Pen(Studio.Line, LogicalToDeviceUnits(3));
            using var bar = new Pen(accent, track.Width);
            using var mark = new Pen(Studio.Muted);
            var g = e.Graphics;
            g.DrawLine(track, 0, y, width, y);
            g.DrawLine(bar, 0, y, X((double)Value), y);
            for (int i = 1; i < 10; i++) g.DrawLine(mark, width * i / 10, y - tick, width * i / 10, y + tick);
            using var reference = new Pen(Studio.Text, LogicalToDeviceUnits(2));
            int normal = X(field.Read(Defaults));
            g.DrawLine(reference, normal, 0, normal, y * 2);
            var text = Rectangle.FromLTRB(0, y * 2, width, Height);
            void Caption(string value, TextFormatFlags align) => TextRenderer.DrawText(g, value, Studio.Small, text, Studio.Muted,
                align | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            Caption(field.Minimum.ToString(), TextFormatFlags.Left);
            Caption($"Default {field.Read(Defaults)}", TextFormatFlags.HorizontalCenter);
            Caption(field.Maximum.ToString(), TextFormatFlags.Right);
        }
    }
}
