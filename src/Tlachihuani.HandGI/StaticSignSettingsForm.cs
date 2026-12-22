// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (UiTrace records edits and SettingsForm logs the saved sign; the graph is a dry run)
using System.Drawing.Drawing2D;
using HandGI.Core.Audio;
using HandGI.Core.Gestures;
using Tlachihuani.Tray;

namespace HandGI.App;

// Only Accept hands the draft back to SettingsForm. Null keeps following the profile,
// including future edits of the defaults in Expert view.
internal sealed class StaticSignSettingsForm : StudioForm
{
    private readonly DecisionSettings defaults;
    private DecisionSettings draft;
    private readonly GestureClass sign;
    private readonly StudioButton recognition = new("Recognition", ButtonTone.Tab);
    private readonly StudioButton? action;
    private readonly StudioButton accept;
    private readonly Panel fields = new() { Dock = DockStyle.Fill, Margin = Padding.Empty, AccessibleName = "Static sign parameters" };
    // Both groups have at most five fields. Fixed row slots keep their visual and
    // keyboard order independent of the order Windows creates hidden controls.
    private readonly TableLayoutPanel recognitionFields = Studio.Grid([-1], [-1, -1, -1, -1, -1]);
    private readonly TableLayoutPanel actionFields = Studio.Grid([-1], [-1, -1, -1, -1, -1]);
    private readonly List<(NumericUpDown Input, bool Action, Action Reset)> rows = new();
    private readonly Label validation = Studio.Label("", Studio.Small);
    private readonly Label entry = Studio.Label("", Studio.Metric, Studio.AccentHover);
    private readonly Label release = Studio.Label("", Studio.Metric, Studio.Text);
    private readonly Label result = Studio.Label("", Studio.Small);
    private readonly SignalPlot plot = new();
    private bool useProfile, resetting, actionPage;

    internal DecisionSettings? Value => useProfile ? null : draft;

    internal StaticSignSettingsForm(GestureClass sign, DecisionSettings profile)
        : base(null, $"HandGI · {sign.Name} settings",
            $"HandGI   /   Statics   /   {(sign.IsReadyMade ? "Built-in sign" : "Taught sign")}",
            sign.Name, new Size(930, 650), new Size(780, 544))
    {
        this.sign = sign;
        defaults = profile.Clone();
        draft = (sign.Decision ?? profile).Clone();
        useProfile = sign.Decision is null;
        bool pageKey = sign.Action is GestureAction.PageUp or GestureAction.PageDown;
        recognition.Click += (_, _) => SelectPage(false);

        var body = Studio.Grid([-1, 14, 300], [-1, 8, 32]);
        var editor = Studio.Grid([-1], [38, 6, -1]);
        var tabs = Studio.Grid([-1, 100], [-1]);
        var categories = Studio.Actions(recognition);
        if (pageKey || sign.Action is GestureAction.VolumeUp or GestureAction.VolumeDown or GestureAction.VolumeLever)
        {
            action = new StudioButton(pageKey ? "Page keys" : "Volume", ButtonTone.Tab);
            action.Click += (_, _) => SelectPage(true);
            categories.Controls.Add(action);
        }
        tabs.Controls.Add(categories, 0, 0);
        tabs.Controls.Add(Command("Reset group", () => ResetFields(false)), 1, 0);
        editor.Controls.Add(tabs, 0, 0);
        fields.Controls.Add(recognitionFields);
        fields.Controls.Add(actionFields);
        editor.Controls.Add(fields, 0, 2);
        body.Controls.Add(editor, 0, 0);
        body.Controls.Add(PreviewCard(), 2, 0);
        body.Controls.Add(validation, 0, 2);
        body.SetColumnSpan(validation, 3);
        BodyArea.Controls.Add(body);

        Number("New sample weight", "Higher values react faster and smooth less.", "%", 5, 100, 1,
            d => (decimal)d.Smoothing * 100, (d, v) => d.Smoothing = (float)(v / 100));
        Number("Start confidence", "The score must reach this level to start.", "%", 0.1m, 100, 1,
            d => (decimal)d.EnterThreshold * 100, (d, v) => d.EnterThreshold = (float)(v / 100));
        Number("Release confidence", "A lower score ends the active sign.", "%", 0, 99.9m, 1,
            d => (decimal)d.ExitThreshold * 100, (d, v) => d.ExitThreshold = (float)(v / 100));
        Number("Confirmation", "Consecutive frames at or above the start level.", "frames", 1, 300, 0,
            d => d.EnterFrames, (d, v) => d.EnterFrames = (int)v);
        Number("Cooldown", "Wait after a sign ends before this one can start.", "ms", 0, 60000, 0,
            d => d.CooldownMs, (d, v) => d.CooldownMs = (int)v);

        bool steps = sign.Action is GestureAction.VolumeUp or GestureAction.VolumeDown;
        if (steps)
        {
            Number("Volume step", "Volume change when the sign starts.", "pts", 0, 100, 1,
                d => (decimal)d.Step * 100, (d, v) => d.Step = (float)(v / 100), true);
            Number("Held step", "Volume change per repeat after the delay.", "pts", 0, 100, 1,
                d => (decimal)d.AcceleratedStep * 100, (d, v) => d.AcceleratedStep = (float)(v / 100), true);
        }
        if (pageKey || steps)
        {
            Number("Repeat interval", "Time between repeats while you hold the sign.", "ms", 1, 60000, 0,
                d => d.RepeatMs, (d, v) => d.RepeatMs = (int)v, true);
            Number(pageKey ? "First repeat delay" : "Held step delay",
                pageKey ? "Wait at least one repeat interval before repeating." : "When repeats switch to the held step.",
                "ms", 0, 60000, 0, d => d.AccelerateAfterMs, (d, v) => d.AccelerateAfterMs = (int)v, true);
        }
        if (sign.Action == GestureAction.VolumeLever)
            Number("Lever gain", "1× covers the volume range over one frame height.", "×", 0, 100, 2,
                d => (decimal)Math.Min(100f, d.LeverGain), (d, v) => d.LeverGain = (float)v, true);
        if (steps || sign.Action == GestureAction.VolumeLever)
            Number("Volume ceiling", "Highest volume this sign can set.", "%", 0, 100, 1,
                d => (decimal)d.MaxVolume * 100, (d, v) => d.MaxVolume = (float)(v / 100), true);

        accept = Command("Accept", () =>
        {
            if (ValidateChildren() && draft.IsValid()) DialogResult = DialogResult.OK;
        }, ButtonTone.Primary);
        var cancel = Command("Cancel", () => DialogResult = DialogResult.Cancel);
        cancel.CausesValidation = false;
        Commands.Controls.AddRange([accept, cancel, Command("Use profile", () => ResetFields(true))]);
        AcceptButton = accept;
        CancelButton = cancel;
        SelectPage(false);
        RefreshPreview();
    }

    private void Number(string title, string hint, string unit, decimal minimum, decimal maximum, int precision,
        Func<DecisionSettings, decimal> read, Action<DecisionSettings, decimal> write, bool forAction = false)
    {
        var input = new NumericUpDown
        {
            Minimum = minimum, Maximum = Math.Max(maximum, Math.Max(read(draft), read(defaults))),
            DecimalPlaces = precision, Increment = precision switch { 2 => 0.01m, 1 => 0.1m, _ => 1 },
            Font = Studio.Metric, BackColor = Studio.Raised, ForeColor = Studio.Text,
            TextAlign = HorizontalAlignment.Right, Anchor = AnchorStyles.Left | AnchorStyles.Right,
            AccessibleName = $"{title} ({unit})", AccessibleDescription = hint, Margin = Padding.Empty,
        };
        input.Value = Math.Clamp(read(draft), minimum, input.Maximum);
        input.ValueChanged += (_, _) =>
        {
            if (resetting) return;
            write(draft, input.Value);
            useProfile = false;
            RefreshPreview();
        };
        var group = forAction ? actionFields : recognitionFields;
        var layout = Studio.Grid([-1, 8, 98, 6, 48], [-3, -2]);
        layout.Controls.Add(Studio.Label(title, Studio.Strong, Studio.Text), 0, 0);
        layout.Controls.Add(input, 2, 0);
        layout.Controls.Add(Studio.Label(unit, Studio.Caption, Studio.AccentHover), 4, 0);
        // Let the hint use the whole line. At minimum size it would otherwise wrap
        // under the number or force a horizontal scroll when changing groups.
        var help = Studio.Label(hint, Studio.Small, Studio.Muted);
        layout.Controls.Add(help, 0, 1);
        layout.SetColumnSpan(help, layout.ColumnCount);
        var card = Studio.Card(layout, new Padding(12, 3, 6, 4));
        card.Margin = new Padding(0, 0, 0, 5);
        card.TabIndex = group.Controls.Count;
        group.Controls.Add(card, 0, card.TabIndex);
        rows.Add((input, forAction, () =>
        {
            decimal value = read(defaults);
            write(draft, value);
            input.Value = Math.Clamp(value, minimum, input.Maximum);
        }));
    }

    private void SelectPage(bool forAction)
    {
        actionPage = forAction;
        recognition.SelectTab(!forAction);
        action?.SelectTab(forAction);
        fields.SuspendLayout();
        recognitionFields.Visible = !forAction;
        actionFields.Visible = forAction;
        fields.ResumeLayout(true);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (action is not null && (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab)))
        {
            SelectPage(!actionPage);
            rows.First(item => item.Action == actionPage).Input.Focus();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void ResetFields(bool all)
    {
        resetting = true;
        try
        {
            foreach (var item in rows)
                if (all || item.Action == actionPage) item.Reset();
            if (all)
            {
                draft = defaults.Clone();
                useProfile = true;
            }
        }
        finally { resetting = false; }
        RefreshPreview();
    }

    private Control PreviewCard()
    {
        var card = Studio.Grid([-1], [22, 26, -1, 26, 56, 56]);
        card.Controls.Add(Studio.Label("SIGNAL PREVIEW   /   30 FPS", Studio.Caption, Studio.AccentHover), 0, 0);
        card.Controls.Add(Studio.Label(SettingsForm.Describe(sign.Action), Studio.Strong, Studio.Text), 0, 1);
        card.Controls.Add(plot, 0, 2);
        card.Controls.Add(Studio.Label("Solid   Filtered score     ·     Dashed   Input", Studio.Small, Studio.Muted), 0, 3);
        var timings = Studio.Grid([-1, -1], [20, -1]);
        timings.Controls.Add(Studio.Label("START FRAME", Studio.Caption, Studio.Muted), 0, 0);
        timings.Controls.Add(Studio.Label("END FRAME", Studio.Caption, Studio.Muted), 1, 0);
        timings.Controls.Add(entry, 0, 1);
        timings.Controls.Add(release, 1, 1);
        card.Controls.Add(timings, 0, 4);
        card.Controls.Add(result, 0, 5);
        return Studio.Card(card, new Padding(12));
    }

    private void RefreshPreview()
    {
        bool valid = draft.IsValid();
        accept.Enabled = valid;
        FooterNote.Text = useProfile ? "Using profile settings" : "Custom settings";
        FooterNote.ForeColor = useProfile ? Studio.Muted : Studio.AccentHover;
        validation.ForeColor = valid ? Studio.Body : Studio.Danger;
        validation.Text = !valid ? "Release confidence must be lower than start confidence. Check the Recognition settings."
            : draft.ExitThreshold == 0 ? "With zero release confidence, a falling score alone cannot end this sign."
            : sign.Locked ? "Dynamics has locked this sign. These settings apply when it is available in Statics."
            : !sign.Enabled ? "This sign is off. Accept saves your settings and leaves it off."
            : useProfile ? "Changes to the profile defaults will also apply to this sign."
            : "These settings apply only to this sign. Use profile restores all its defaults.";

        if (!valid)
        {
            entry.Text = release.Text = "—";
            result.Text = "Fix the recognition settings to see the simulation.";
            plot.UpdatePoints([], 0, 0);
            return;
        }

        // Feed a synthetic pulse to the real recognizer. Its only enabled class is a
        // stand-in for this sign, so even an untrained sign can be previewed safely.
        var preview = GestureProfile.CreateDefault();
        var sample = preview.Classes[0];
        preview.Classes = [sample];
        sample.Enabled = true;
        sample.Decision = draft;
        sample.Action = sign.Action;
        var decider = new GestureDecider(preview, new SilentVolume(), () => false);
        var events = new List<GestureEvent>();
        var scores = new float[60];
        int first = 0, last = 0;
        for (int i = 0; i < scores.Length; i++)
        {
            float confidence = i < scores.Length / 2 ? 1 : 0;
            var snapshot = decider.Update(true, [confidence], 1f - i / 60f, 1000d * i / 30, 0, events);
            scores[i] = snapshot.Smoothed[0];
            if (first == 0 && snapshot.ActiveClass == 0) first = i + 1;
            if (first != 0 && last == 0 && snapshot.ActiveClass < 0) last = i + 1;
        }
        plot.UpdatePoints(scores, first, last);
        entry.Text = first == 0 ? "—" : $"{first:00}";
        release.Text = last == 0 ? "—" : $"{last:00}";
        string summary = first == 0 ? "No start in this sample." : last == 0 ? "Still active at frame 60."
            : $"Action count   {events.Count(e => e.Kind == GestureEventKind.Action)}";
        result.Text = "Simulation only. One second at 100% confidence, then one at 0%.\n" + summary;
    }

    private sealed class SilentVolume : IVolumeSink
    {
        public float Level => 0.5f;
        public bool Muted => false;
        public void SetLevel(float level) { }
        public void ToggleMute() { }
        public event Action<float, bool>? Changed { add { } remove { } }
    }

    private sealed class SignalPlot : Control
    {
        private float[] scores = [];
        private int first, last;

        internal SignalPlot()
        {
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 8, 0, 4);
            BackColor = SystemInformation.HighContrast ? Studio.Pane : Color.FromArgb(14, 26, 39);
            AccessibleName = "Simulated confidence over two seconds";
            AccessibleRole = AccessibleRole.Graphic;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        internal void UpdatePoints(float[] values, int start, int end)
        {
            scores = values;
            first = start;
            last = end;
            AccessibleDescription = values.Length == 0 ? "Invalid settings" : start == 0 ? "No start"
                : $"Start on frame {start}. " + (end == 0 ? "Still active." : $"End on frame {end}.");
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int pad = LogicalToDeviceUnits(8);
            var area = Rectangle.FromLTRB(LogicalToDeviceUnits(44), pad, Width - pad, Height - LogicalToDeviceUnits(24));
            if (area.Width < 8 || area.Height < 8) return;
            var g = e.Graphics;
            using var grid = new Pen(Studio.Hairline);
            const TextFormatFlags flags = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            for (int i = 0; i <= 4; i++)
            {
                int y = area.Top + i * area.Height / 4;
                int x = area.Left + i * area.Width / 4;
                g.DrawLine(grid, area.Left, y, area.Right, y);
                g.DrawLine(grid, x, area.Top, x, area.Bottom);
                if (i % 2 == 0)
                    TextRenderer.DrawText(g, $"{100 - i * 25}%", Studio.Caption,
                        new Rectangle(0, y - pad, area.Left - pad, 2 * pad), Studio.Muted, flags);
            }
            for (int i = 0; i < 3; i++)
            {
                int width = LogicalToDeviceUnits(32);
                int x = area.Left + i * (area.Width - width) / 2;
                TextRenderer.DrawText(g, $"{i} s", Studio.Caption, new Rectangle(x, area.Bottom, width, Height - area.Bottom),
                    Studio.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            if (scores.Length == 0) return;
            float Frame(int index) => area.Left + area.Width * index / (float)scores.Length;
            if (first > 0)
            {
                float start = Frame(first - 1), finish = last == 0 ? area.Right : Frame(last - 1);
                using var active = new SolidBrush(Color.FromArgb(42, Studio.Accent));
                g.FillRectangle(active, start, area.Top, finish - start, area.Height);
            }
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float stroke = DeviceDpi / 96f;
            using var input = new Pen(SystemInformation.HighContrast ? Studio.Text : Color.FromArgb(244, 189, 101),
                1.5f * stroke) { DashStyle = DashStyle.Dash };
            float middle = Frame(scores.Length / 2);
            g.DrawLines(input, new PointF[] { new(area.Left, area.Top), new(middle, area.Top),
                new(middle, area.Bottom), new(area.Right, area.Bottom) });
            using var score = new Pen(Studio.AccentHover, 2 * stroke);
            PointF previous = new(area.Left, area.Bottom);
            for (int i = 0; i < scores.Length; i++)
            {
                PointF point = new(Frame(i), area.Bottom - area.Height * scores[i]);
                g.DrawLine(score, previous, point);
                previous = point;
            }
            g.DrawLine(score, previous, new PointF(area.Right, previous.Y));
        }
    }
}
