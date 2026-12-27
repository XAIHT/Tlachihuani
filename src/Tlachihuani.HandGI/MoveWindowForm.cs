// Tlachihuani — Angela López Mendoza · XAIHT
using Tlachihuani.Tray;

namespace HandGI.App;

internal sealed class MoveWindowForm : Form
{
    private readonly GestureStateMachineStore? store;
    private readonly GestureLibrary? library;
    private readonly GestureDefinition? definition;
    private readonly TextBox gestureName = new() { Dock = DockStyle.Fill, Font = Studio.Strong,
        BackColor = Studio.Pane, ForeColor = Studio.Text, BorderStyle = BorderStyle.FixedSingle,
        MaxLength = GestureLibrary.MaximumNameLength, AccessibleName = "Gesture name" };
    private readonly ComboBox gestureAction = SettingsForm.Choice("Gesture action");
    private GestureStateMachine document;
    private readonly GestureGraphCanvas canvas = new();
    private readonly List<GestureStateMachine> undo = [], redo = [];
    private readonly ListBox states = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None,
        BackColor = Studio.Pane, ForeColor = Studio.Text, Font = Studio.Regular, AccessibleName = "Stages in this gesture", DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 58 };
    private readonly ComboBox leftSign = SignChoice("Left hand sign", false), rightSign = SignChoice("Right hand sign", true);
    private readonly NumericUpDown leftHold = HoldChoice("Left hand hold time in milliseconds"),
        rightHold = HoldChoice("Right hand hold time in milliseconds");
    private readonly CheckBox leftLock = LockChoice(), rightLock = LockChoice();
    private readonly StudioButton leftMotion = new("Left motion…") { AccessibleName = "Left hand motion settings" },
        rightMotion = new("Right motion…") { AccessibleName = "Right hand motion settings" };
    private readonly ToolTip lockTips = new() { AutoPopDelay = 12000, InitialDelay = 400 };
    private readonly ComboBox newLeftSign = SignChoice("New stage left hand sign", false), newRightSign = SignChoice("New stage right hand sign", true);
    private readonly StudioButton addStage = new("Add stage", ButtonTone.Primary) { Width = 190 };
    private readonly NumericUpDown seconds = new() { Minimum = .1m, Maximum = 300, DecimalPlaces = 1, Increment = .1m,
        Width = 84, Font = Studio.Strong, BackColor = Studio.Pane, ForeColor = Studio.Text, AccessibleName = "Total gesture time limit in seconds" };
    private readonly NumericUpDown lockTime = new() { Minimum = 0, Maximum = GestureStateMachine.MaximumLockMilliseconds, DecimalPlaces = 0,
        Increment = 10, Width = 74, Font = Studio.Strong, BackColor = Studio.Pane, ForeColor = Studio.Text,
        AccessibleName = "Lock time in milliseconds",
        AccessibleDescription = "A sign that disappears for less than this stays locked. Each stage needs this much steady sign plus its own hold." };
    private readonly NumericUpDown confidence = new() { Minimum = 25, Maximum = 99, DecimalPlaces = 0, Increment = 1,
        Width = 58, Font = Studio.Strong, BackColor = Studio.Pane, ForeColor = Studio.Text, AccessibleName = "Minimum sign confidence percent",
        AccessibleDescription = "Required sign confidence, from 25% to 99%. Present, Not present and Indifferent do not require a sign confidence." };
    private readonly CheckBox finish = new() { Text = "Finish stage", AutoSize = true, Font = Studio.Regular,
        ForeColor = Studio.Text, AccessibleName = "Selected stage completes the gesture" };
    private readonly Label selection = Studio.Label("Select a stage to edit", Studio.Strong, Studio.Text);
    private readonly Label feedback = Studio.Label("", Studio.Small, Studio.Body);
    private readonly Label count = Studio.Label("STAGES · 0 / 100", Studio.Caption, Studio.Muted);
    private readonly Label zoomLabel = Studio.Label("100%", Studio.Small, Studio.Muted);
    private readonly StudioButton accept = new("Accept", ButtonTone.Primary);
    private readonly StudioButton connect = new("Connect");
    private readonly StudioButton delete = new("Delete stage") { AccessibleName = "Delete selection" };
    private readonly StudioButton start = new("Set as start");
    private readonly StudioButton undoButton = new("Undo"), redoButton = new("Redo");
    private bool updating;
    private string? loadProblem;
    internal GestureStateMachine Document => document;
    internal GestureGraphCanvas Canvas => canvas;

    internal MoveWindowForm(GestureStateMachineStore? storage = null) : this(storage, null, null) { }

    internal MoveWindowForm(GestureLibrary library, GestureDefinition definition) : this(null, library, definition) { }

    private MoveWindowForm(GestureStateMachineStore? storage, GestureLibrary? library, GestureDefinition? definition)
    {
        this.library = library;
        this.definition = definition?.Clone();
        if (definition is not null)
        {
            document = definition.Sequence.Clone(); loadProblem = document.MigrationNotice;
        }
        else
        {
            store = storage ?? new GestureStateMachineStore();
            try { document = store.Load(); loadProblem = document.MigrationNotice; }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
            { document = new(); loadProblem = error.Message; }
        }
        Text = definition is null ? "Move window" : "Gesture · " + definition.Name;
        Font = Studio.Regular;
        ForeColor = Studio.Text;
        BackColor = Studio.Surface;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(1240, 730);
        // Both hand fields have room for the sign picture, name, hold time and lock.
        MinimumSize = SizeFromClientSize(new Size(1120, 580));
        StartPosition = FormStartPosition.CenterParent;
        // A minimized modal editor needs its own taskbar entry so the user can
        // restore it while its owner is disabled by ShowDialog.
        ShowInTaskbar = true;
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = MaximizeBox = true;

        var cancel = new StudioButton("Cancel") { DialogResult = DialogResult.Cancel };
        AcceptButton = accept;
        CancelButton = cancel;
        var buttons = Studio.Actions(cancel, accept);
        buttons.FlowDirection = FlowDirection.RightToLeft;
        var footer = Studio.Grid([-1, 220], [-1]);
        footer.Padding = new Padding(20, 12, 12, 10); footer.BackColor = Studio.Chrome;
        var conditionHelp = Studio.Label("Present = hand in view, any sign. Not present = hand out of view. Indifferent = ignored, visible or absent.\n" +
            (library is null ? "Accept saves this diagram." : "Accept saves your gesture · New gestures stay off until you switch them on."), Studio.Small, Studio.Muted);
        conditionHelp.AutoEllipsis = false;
        conditionHelp.AccessibleName = "Hand condition help";
        footer.Controls.Add(conditionHelp, 0, 0);
        footer.Controls.Add(buttons, 1, 0);
        var layout = Studio.Grid([-1], [84, 48, -1, 58]);
        var header = Studio.Grid([-1], [22, -1]);
        header.Padding = new Padding(20, 10, 20, 10); header.BackColor = Studio.Chrome;
        header.Controls.Add(Studio.Label(library is null ? "MOVE WINDOW   /   GESTURE DESIGN" : "GESTURE   /   COORDINATE YOUR HANDS", Studio.Caption, Studio.AccentHover), 0, 0);
        if (definition is null) header.Controls.Add(Studio.Label("Coordinate your hands", Studio.Heading, Studio.Text), 0, 1);
        else
        {
            var metadata = Studio.Grid([106, -1, 12, 48, 190], [-1]);
            metadata.Controls.Add(Studio.Label("Gesture name", Studio.Small, Studio.Text), 0, 0);
            gestureName.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            gestureName.Text = definition.Name;
            metadata.Controls.Add(gestureName, 1, 0);
            metadata.Controls.Add(Studio.Label("Action", Studio.Small, Studio.Text), 3, 0);
            foreach (var action in GestureLibrary.Actions) gestureAction.Items.Add(GestureLibrary.Describe(action));
            gestureAction.SelectedItem = GestureLibrary.Describe(definition.Action);
            gestureAction.SelectedIndexChanged += (_, _) => RefreshEditor();
            metadata.Controls.Add(gestureAction, 4, 0);
            header.Controls.Add(metadata, 0, 1);
            gestureName.TextChanged += (_, _) => RefreshEditor();
        }
        layout.Controls.Add(header, 0, 0);
        var timing = Studio.Grid(library is null ? [178, 90, 58, 74, 82, 30, -1] : [178, 90, 58, 74, 82, 30, -1, 112, 62, 22], [-1]);
        timing.Padding = new Padding(20, 8, 20, 6);
        timing.Controls.Add(Studio.Label("Complete the gesture within", Studio.Small, Studio.Text), 0, 0);
        seconds.Value = (decimal)document.TimeWindowSeconds;
        timing.Controls.Add(seconds, 1, 0);
        timing.Controls.Add(Studio.Label("seconds", Studio.Small, Studio.Muted), 2, 0);
        timing.Controls.Add(Studio.Label("Lock time", Studio.Small, Studio.Text), 3, 0);
        lockTime.Value = Math.Clamp(document.LockMilliseconds, 0, GestureStateMachine.MaximumLockMilliseconds);
        timing.Controls.Add(lockTime, 4, 0);
        timing.Controls.Add(Studio.Label("ms", Studio.Small, Studio.Muted), 5, 0);
        if (definition is not null)
        {
            confidence.Value = (decimal)definition.MinimumConfidence * 100m;
            timing.Controls.Add(Studio.Label("Sign confidence", Studio.Small, Studio.Text), 7, 0);
            timing.Controls.Add(confidence, 8, 0);
            timing.Controls.Add(Studio.Label("%", Studio.Small, Studio.Muted), 9, 0);
        }
        layout.Controls.Add(timing, 0, 1);
        var body = Studio.Grid([210, 14, -1], [-1]);
        body.Padding = new Padding(20, 4, 20, 12);
        body.Controls.Add(BuildPalette(), 0, 0);
        body.Controls.Add(BuildWorkspace(), 2, 0);
        layout.Controls.Add(body, 0, 2);
        layout.Controls.Add(footer, 0, 3);
        Controls.Add(layout);
        // Hand frames, tilted signs and side hands each belong to just one hand.
        foreach (var (choice, right) in new[] { (leftSign, false), (rightSign, true), (newLeftSign, false), (newRightSign, true) })
            choice.Items.AddRange(GestureStateMachine.ConditionsFor(right).Cast<object>().ToArray());
        states.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= document.States.Count) return;
            var state = document.States[e.Index];
            using var background = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Studio.Hover : Studio.Pane);
            e.Graphics.FillRectangle(background, e.Bounds);
            int line = Math.Max(1, e.Bounds.Height / 3);
            var bounds = new Rectangle(e.Bounds.X + 5, e.Bounds.Y, e.Bounds.Width - 10, line);
            TextRenderer.DrawText(e.Graphics, StageTitle(e.Index, state), Studio.Caption, bounds, Studio.Text);
            bounds.Y += line;
            Hand("L · ", state.LeftSign, state.LeftLock, Studio.AccentHover);
            bounds.Y += line;
            Hand("R · ", state.RightSign, state.RightLock, GestureGraphCanvas.RightColor);
            e.DrawFocusRectangle();

            // A locked hand carries the padlock of its stage, which leaves room for the longest sign name.
            void Hand(string side, string? sign, bool locked, Color color)
            {
                const TextFormatFlags Centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                string text = side + (sign ?? "Choose condition");
                int size = locked ? states.LogicalToDeviceUnits(12) : 0;
                var room = bounds with { Width = bounds.Width - size };
                TextRenderer.DrawText(e.Graphics, text, Studio.Small, room, color, Centered);
                if (!locked) return;
                int width = Math.Min(room.Width, TextRenderer.MeasureText(e.Graphics, text, Studio.Small, room.Size, Centered).Width);
                SignIcons.DrawPadlock(e.Graphics, new RectangleF(room.X + (room.Width + width) / 2f, bounds.Y + (bounds.Height - size) / 2f, size, size), color, keyhole: Studio.Pane);
            }
        };
        addStage.Enabled = false;
        newLeftSign.SelectedIndexChanged += (_, _) => UpdateAddStage();
        newRightSign.SelectedIndexChanged += (_, _) => UpdateAddStage();
        addStage.Click += (_, _) => AddStage(newLeftSign.SelectedItem as string, newRightSign.SelectedItem as string);
        canvas.SignEditRequested += right => { var input = right ? rightSign : leftSign; input.Focus(); input.DroppedDown = true; };
        canvas.SelectionChanged += UpdateSelection;
        canvas.ViewChanged += () => zoomLabel.Text = $"{canvas.Zoom:P0}";
        canvas.BeforeEdit += Remember;
        canvas.Edited += () => RefreshEditor();
        canvas.ConnectionRequested += ConnectStates;
        canvas.DeleteRequested += DeleteSelection;
        canvas.CancelRequested += UpdateSelection;
        states.SelectedIndexChanged += (_, _) =>
        {
            if (!updating && states.SelectedItem is StateItem item) canvas.SelectState(item.Id, reveal: true);
        };
        leftSign.SelectedIndexChanged += (_, _) => SetHandSign(false);
        rightSign.SelectedIndexChanged += (_, _) => SetHandSign(true);
        leftHold.ValueChanged += (_, _) => SetHandHold(false);
        rightHold.ValueChanged += (_, _) => SetHandHold(true);
        leftLock.CheckedChanged += (_, _) => SetHandLock(false);
        rightLock.CheckedChanged += (_, _) => SetHandLock(true);
        leftMotion.Click += (_, _) => EditMotion(false);
        rightMotion.Click += (_, _) => EditMotion(true);
        finish.CheckedChanged += (_, _) =>
        {
            if (updating || canvas.SelectedState is not { } selected) return;
            Remember(); selected.IsFinish = finish.Checked; RefreshEditor();
        };
        seconds.ValueChanged += (_, _) =>
        {
            if (updating) return;
            Remember(); document.TimeWindowSeconds = (double)seconds.Value; RefreshEditor();
        };
        lockTime.ValueChanged += (_, _) =>
        {
            if (updating) return;
            Remember(); document.LockMilliseconds = (int)lockTime.Value; RefreshEditor();
        };
        start.Click += (_, _) =>
        {
            if (canvas.SelectedId is not Guid id) return;
            Remember(); document.StartStateId = id; RefreshEditor();
        };
        connect.Click += (_, _) => canvas.StartConnection();
        delete.Click += (_, _) => DeleteSelection();
        undoButton.Click += (_, _) => Undo();
        redoButton.Click += (_, _) => Redo();
        accept.Click += (_, _) => SaveAndClose();
        canvas.SetGraph(document);
        RefreshEditor();
    }

    // The sign catalog: every choice shows its picture (SignIcons), drawn for this hand, and the open list
    // adds one line that says what the picture means.
    internal const int SignListItemHeight = 46, SignFieldItemHeight = 26, LockColumn = 80;

    private static ComboBox SignChoice(string name, bool rightHand)
    {
        var choice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill,
            BackColor = Studio.Pane, ForeColor = Studio.Text, FlatStyle = FlatStyle.Flat, Font = Studio.Regular,
            DrawMode = DrawMode.OwnerDrawVariable, IntegralHeight = false,
            AccessibleName = name, Margin = new Padding(0, 0, 8, 0),
            AccessibleDescription = "Choose a sign, Present to require this hand in view with any sign, Not present to require this hand out of view, or Indifferent to ignore this hand whether visible or absent. Each choice shows a picture of the sign." };
        string? help = choice.AccessibleDescription;
        choice.SelectedIndexChanged += (_, _) => choice.AccessibleDescription = choice.SelectedItem is string sign
            ? $"{sign}. {SignIcons.Describe(sign)}. {help}" : help;
        choice.MeasureItem += (_, e) => e.ItemHeight = choice.LogicalToDeviceUnits(SignListItemHeight);
        choice.DrawItem += (_, e) => DrawSignItem(choice, e, rightHand);
        return choice;
    }

    private static void DrawSignItem(ComboBox choice, DrawItemEventArgs e, bool rightHand)
    {
        bool field = (e.State & DrawItemState.ComboBoxEdit) != 0;
        using (var fill = new SolidBrush((e.State & DrawItemState.Selected) != 0 ? Studio.Hover : Studio.Pane))
            e.Graphics.FillRectangle(fill, e.Bounds);
        string? item = e.Index >= 0 && e.Index < choice.Items.Count ? choice.Items[e.Index] as string : null;
        const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (item is null)
        {
            TextRenderer.DrawText(e.Graphics, "Choose a condition...", choice.Font, e.Bounds, Studio.Muted, Flags);
            e.DrawFocusRectangle();
            return;
        }
        int inset = choice.LogicalToDeviceUnits(field ? 2 : 5);
        int size = Math.Max(8, e.Bounds.Height - inset * 2);
        var picture = new Rectangle(e.Bounds.X + choice.LogicalToDeviceUnits(4), e.Bounds.Y + (e.Bounds.Height - size) / 2, size, size);
        SignIcons.Draw(e.Graphics, item, picture, leftHand: !rightHand, rightHand ? GestureGraphCanvas.RightColor : Studio.AccentHover);
        var text = Rectangle.FromLTRB(picture.Right + choice.LogicalToDeviceUnits(8), e.Bounds.Top, e.Bounds.Right - 2, e.Bounds.Bottom);
        // In a narrow field a long name is written smaller before it is cut short.
        if (field) TextRenderer.DrawText(e.Graphics, item, TextRenderer.MeasureText(e.Graphics, item, choice.Font, Size.Empty, Flags).Width <= text.Width ? choice.Font : Studio.Small,
            text, Studio.Text, Flags);
        else
        {
            int half = text.Height / 2;
            TextRenderer.DrawText(e.Graphics, item, Studio.Strong, text with { Height = half }, Studio.Text,
                TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(e.Graphics, SignIcons.Describe(item), Studio.Small, text with { Y = text.Y + half, Height = text.Height - half },
                Studio.Muted, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
        e.DrawFocusRectangle();
    }

    private static CheckBox LockChoice() => new()
    {
        Text = "Lock", AutoSize = false, Dock = DockStyle.Fill, Font = Studio.Regular, ForeColor = Studio.Text,
        Margin = new Padding(0), TextImageRelation = TextImageRelation.ImageBeforeText, TextAlign = ContentAlignment.MiddleLeft,
        ImageAlign = ContentAlignment.MiddleLeft,
    };

    private GestureModifier ActionModifier => GestureLibrary.ModifierFor(ChosenAction);

    // The two locks share a column, never a saved value. After an action change
    // keep an incompatible lock visible so the user can remove it or change back.
    private GestureModifier LockKey(GestureState? stage, bool right)
    {
        if (stage is null) return ActionModifier;
        if (right ? stage.RightLock : stage.LeftLock) return GestureModifier.None;
        var key = right ? stage.RightModifier : stage.LeftModifier;
        return key == GestureModifier.None ? ActionModifier : key;
    }

    private void UpdateLock(GestureState? stage, bool right)
    {
        var input = right ? rightLock : leftLock;
        string side = right ? "right" : "left";
        var sign = right ? stage?.RightSign : stage?.LeftSign;
        var key = LockKey(stage, right);
        if (key != GestureModifier.None)
        {
            input.Text = key.ToString();
            input.AccessibleName = $"Hold {key} with the {side} hand";
            string hold = sign == GestureHandCondition.Present
                ? $"Keep this hand in view to hold {key}. Move it out of view to release the key."
                : $"Keep this sign to hold {key}. Stop showing it to release the key.";
            input.AccessibleDescription = $"{hold} Choose one hand in a finish stage or leave both clear to press {key}+Tab once.";
            input.Checked = stage is not null && (right ? stage.RightModifier : stage.LeftModifier) != GestureModifier.None;
            input.Enabled = input.Checked || stage is { IsFinish: true, HasLock: false } && GestureHandCondition.NeedsHand(sign);
        }
        else
        {
            input.Text = "Lock";
            input.AccessibleName = $"Lock the {side} hand sign";
            input.AccessibleDescription = "On a finish stage, keep this sign to hold the window. Let go to place it. " +
                "Move window follows the locked hand. Resize window needs both hands locked on opposite corners.";
            input.Checked = stage is not null && (right ? stage.RightLock : stage.LeftLock);
            input.Enabled = input.Checked || stage is { IsFinish: true, HasModifier: false } && GestureHandCondition.IsSign(sign) &&
                ChosenAction is GestureDesktopAction.MoveWindow or GestureDesktopAction.ResizeWindow or GestureDesktopAction.None;
        }
        lockTips.SetToolTip(input, input.AccessibleDescription);
    }

    private void SetHandLock(bool right)
    {
        var input = right ? rightLock : leftLock;
        if (updating || !input.Enabled || canvas.SelectedState is not { } selected) return;
        Remember();
        var key = LockKey(selected, right);
        if (key != GestureModifier.None)
        {
            // Moving the key to the other hand is a single undoable edit.
            selected.LeftModifier = !right && input.Checked ? key : GestureModifier.None;
            selected.RightModifier = right && input.Checked ? key : GestureModifier.None;
        }
        else if (right) selected.RightLock = input.Checked;
        else selected.LeftLock = input.Checked;
        RefreshEditor();
    }

    private void EditMotion(bool right)
    {
        if (canvas.SelectedState is not { } stage) return;
        var sign = right ? stage.RightSign : stage.LeftSign;
        if (sign is null || !GestureHandCondition.IsSign(sign)) return;
        var original = right ? stage.RightMotion : stage.LeftMotion;
        bool corners = stage.LeftLock && stage.RightLock && GestureHandCondition.Opposite(
            GestureHandCondition.Corner(stage.LeftSign), GestureHandCondition.Corner(stage.RightSign));
        using var panel = new MotionSettingsForm(document.States.IndexOf(stage) + 1, right, sign,
            right ? stage.RightLock : stage.LeftLock, original, corners ? GestureDesktopAction.ResizeWindow : ChosenAction,
            right ? stage.RightHoldMilliseconds : stage.LeftHoldMilliseconds,
            document.LockMilliseconds, definition is null ? GestureRuntime.DefaultMinimumConfidence : (float)confidence.Value / 100,
            right ? stage.LeftMotion : stage.RightMotion);
        if (panel.ShowDialog(this) != DialogResult.OK || panel.Value == original) return;
        Remember();
        if (right) stage.RightMotion = panel.Value; else stage.LeftMotion = panel.Value;
        RefreshEditor();
    }

    private static NumericUpDown HoldChoice(string name) => new()
    {
        Minimum = 1, Maximum = 10000, Value = 200, Increment = 1, DecimalPlaces = 0,
        Dock = DockStyle.Fill, Font = Studio.Strong, BackColor = Studio.Pane, ForeColor = Studio.Text,
        Margin = Padding.Empty, AccessibleName = name,
        AccessibleDescription = "Minimum time this hand condition must hold in this stage, after the lock time. Holding longer is fine. Indifferent ignores the hold time."
    };

    private void SetHandSign(bool right)
    {
        var input = right ? rightSign : leftSign;
        if (updating || canvas.SelectedState is not { } selected || input.SelectedItem is not string value) return;
        if (value == (right ? selected.RightSign : selected.LeftSign)) return;
        Remember();
        if (right) { selected.RightSign = value; selected.RightMotion = GestureMotionSettings.Default; }
        else { selected.LeftSign = value; selected.LeftMotion = GestureMotionSettings.Default; }
        // Present may hold a key. Only a named sign can hold a window.
        if (!GestureHandCondition.IsSign(value)) { if (right) selected.RightLock = false; else selected.LeftLock = false; }
        if (!GestureHandCondition.NeedsHand(value))
        {
            if (right) selected.RightModifier = GestureModifier.None;
            else selected.LeftModifier = GestureModifier.None;
        }
        RefreshEditor();
    }

    private void SetHandHold(bool right)
    {
        var input = right ? rightHold : leftHold;
        if (updating || !input.Enabled || canvas.SelectedState is not { } selected) return;
        int value = decimal.ToInt32(input.Value);
        if (value == (right ? selected.RightHoldMilliseconds : selected.LeftHoldMilliseconds)) return;
        Remember();
        if (right) selected.RightHoldMilliseconds = value; else selected.LeftHoldMilliseconds = value;
        RefreshEditor();
    }

    private void UpdateAddStage() => addStage.Enabled = document.States.Count < GestureStateMachine.MaxStates &&
        newLeftSign.SelectedIndex >= 0 && newRightSign.SelectedIndex >= 0;

    private Control BuildPalette()
    {
        var palette = Studio.Grid([-1], [25, 20, 34, 20, 34, 42, 52, 28, -1]);
        palette.Controls.Add(Studio.Label("ADD A PAIRED STAGE", Studio.Caption, Studio.Text), 0, 0);
        palette.Controls.Add(Studio.Label("Left hand", Studio.Small, Studio.AccentHover), 0, 1);
        palette.Controls.Add(newLeftSign, 0, 2);
        palette.Controls.Add(Studio.Label("Right hand", Studio.Small, GestureGraphCanvas.RightColor), 0, 3);
        palette.Controls.Add(newRightSign, 0, 4);
        palette.Controls.Add(addStage, 0, 5);
        var hint = Studio.Label("Both choices form one stage.\nAdds after the selected stage.", Studio.Small, Studio.Muted);
        hint.AutoEllipsis = false;
        palette.Controls.Add(hint, 0, 6);
        palette.Controls.Add(count, 0, 7);
        palette.Controls.Add(states, 0, 8);
        return palette;
    }

    private Control BuildWorkspace()
    {
        var workspace = Studio.Grid([-1], [42, 42, -1, 8, 124, 44]);
        var toolbar = Studio.Grid([-1, 212], [-1]);
        toolbar.Controls.Add(Studio.Actions(undoButton, redoButton, delete), 0, 0);
        var minus = new StudioButton("−") { Width = 36, AccessibleName = "Zoom out" };
        var plus = new StudioButton("+") { Width = 36, AccessibleName = "Zoom in" };
        var fit = new StudioButton("Fit") { Width = 52, AccessibleName = "Fit all stages" };
        minus.Click += (_, _) => canvas.ZoomBy(1 / 1.2f);
        plus.Click += (_, _) => canvas.ZoomBy(1.2f);
        fit.Click += (_, _) => canvas.Fit();
        zoomLabel.Dock = DockStyle.None; zoomLabel.Size = new Size(50, 34); zoomLabel.TextAlign = ContentAlignment.MiddleCenter;
        toolbar.Controls.Add(Studio.Actions(minus, zoomLabel, plus, fit), 1, 0);
        workspace.Controls.Add(toolbar, 0, 0);
        var lanes = Studio.Grid([-1, -1], [-1]);
        lanes.BackColor = Studio.Chrome;
        var leftTitle = Studio.Label("LEFT HAND", Studio.Strong, Studio.AccentHover);
        var rightTitle = Studio.Label("RIGHT HAND", Studio.Strong, GestureGraphCanvas.RightColor);
        leftTitle.TextAlign = rightTitle.TextAlign = ContentAlignment.MiddleCenter;
        lanes.Controls.Add(leftTitle, 0, 0); lanes.Controls.Add(rightTitle, 1, 0);
        workspace.Controls.Add(lanes, 0, 1);
        workspace.Controls.Add(canvas, 0, 2);
        var inspector = Studio.Grid([-1], [24, 20, 34, 30]);
        inspector.Controls.Add(selection, 0, 0);
        // Each hand: its sign (with its picture), its hold time, and its Lock box.
        var labels = Studio.Grid([-1, 12, -1], [-1]);
        var leftLabels = Studio.Grid([-1, 8, 102, 8, LockColumn], [-1]);
        leftLabels.Controls.Add(Studio.Label("Left hand", Studio.Small, Studio.AccentHover), 0, 0);
        leftLabels.Controls.Add(Studio.Label("Left hold (ms)", Studio.Small, Studio.AccentHover), 2, 0);
        leftLabels.Controls.Add(Studio.Label("Left lock", Studio.Small, Studio.AccentHover), 4, 0);
        var rightLabels = Studio.Grid([-1, 8, 102, 8, LockColumn], [-1]);
        rightLabels.Controls.Add(Studio.Label("Right hand", Studio.Small, GestureGraphCanvas.RightColor), 0, 0);
        rightLabels.Controls.Add(Studio.Label("Right hold (ms)", Studio.Small, GestureGraphCanvas.RightColor), 2, 0);
        rightLabels.Controls.Add(Studio.Label("Right lock", Studio.Small, GestureGraphCanvas.RightColor), 4, 0);
        labels.Controls.Add(leftLabels, 0, 0); labels.Controls.Add(rightLabels, 2, 0);
        inspector.Controls.Add(labels, 0, 1);
        var inputs = Studio.Grid([-1, 12, -1], [-1]);
        var leftInputs = Studio.Grid([-1, 8, 102, 8, LockColumn], [-1]);
        leftInputs.Controls.Add(leftSign, 0, 0); leftInputs.Controls.Add(leftHold, 2, 0); leftInputs.Controls.Add(leftLock, 4, 0);
        var rightInputs = Studio.Grid([-1, 8, 102, 8, LockColumn], [-1]);
        rightInputs.Controls.Add(rightSign, 0, 0); rightInputs.Controls.Add(rightHold, 2, 0); rightInputs.Controls.Add(rightLock, 4, 0);
        inputs.Controls.Add(leftInputs, 0, 0); inputs.Controls.Add(rightInputs, 2, 0);
        inspector.Controls.Add(inputs, 0, 2);
        start.Height = connect.Height = 28;
        finish.Margin = new Padding(4, 4, 18, 0);
        var stageActions = Studio.Grid([-1, 154, 8, 154], [-1]);
        stageActions.Controls.Add(Studio.Actions(start, finish, connect), 0, 0);
        leftMotion.Dock = rightMotion.Dock = DockStyle.Fill;
        leftMotion.Margin = rightMotion.Margin = Padding.Empty;
        stageActions.Controls.Add(leftMotion, 1, 0);
        stageActions.Controls.Add(rightMotion, 3, 0);
        inspector.Controls.Add(stageActions, 0, 3);
        workspace.Controls.Add(Studio.Card(inspector, new Padding(10, 6, 10, 6)), 0, 4);
        feedback.AutoEllipsis = false;
        workspace.Controls.Add(feedback, 0, 5);
        return workspace;
    }

    internal void AddStage(string? left, string? right)
    {
        if (document.States.Count >= GestureStateMachine.MaxStates) { ShowProblem("This gesture already has 100 stages."); return; }
        var previous = canvas.SelectedState;
        float y = previous is null ? (document.States.Count == 0 ? 0 : document.States.Max(s => s.Y) + GestureGraphCanvas.StageSpacing)
            : previous.Y + GestureGraphCanvas.StageSpacing;
        while (document.States.Any(s => Math.Abs(s.Y - y) < 80)) y += GestureGraphCanvas.StageSpacing;
        if (!float.IsFinite(y) || Math.Abs(y) > GestureStateMachine.CoordinateLimit)
        { ShowProblem("No room below this stage. Move it upward before adding another stage."); return; }
        try
        {
            // An ignored hand can overlap another branch. Check the complete addition on a
            // copy, so rejection leaves both the graph and its Undo history untouched.
            var changed = document.Clone();
            var added = changed.AddState(left, right, 0, y);
            added.IsFinish = true;
            if (previous is not null)
            {
                bool wasLeaf = !changed.Transitions.Any(t => t.From == previous.Id);
                changed.Connect(previous.Id, added.Id);
                if (wasLeaf) changed.States.Single(state => state.Id == previous.Id).IsFinish = false;
            }
            Remember();
            document = changed;
            canvas.SetGraph(document, added.Id);
            canvas.SelectState(added.Id, reveal: true);
            RefreshEditor();
        }
        catch (Exception error) when (error is InvalidOperationException or ArgumentException)
        { ShowProblem(error.Message); }
    }

    private void ConnectStates(Guid from, Guid to)
    {
        try
        {
            // Try on a copy first: rejected connections must not consume an Undo step.
            var changed = document.Clone();
            if (!changed.Connect(from, to)) { RefreshEditor(); return; }
            Remember();
            bool wasLeaf = !document.Transitions.Any(t => t.From == from);
            document.Connect(from, to);
            if (wasLeaf) document.States.Single(s => s.Id == from).IsFinish = false;
            RefreshEditor();
        }
        catch (InvalidOperationException error) { ShowProblem(error.Message); }
    }

    internal void DeleteSelection()
    {
        if (canvas.SelectedId is Guid id)
        {
            Remember(); document.RemoveState(id); canvas.SetGraph(document); RefreshEditor();
        }
        else if (canvas.SelectedTransition is { } edge)
        {
            Remember(); document.Disconnect(edge.From, edge.To); canvas.SetGraph(document); RefreshEditor();
        }
    }

    private void Remember()
    {
        undo.Add(document.Clone()); if (undo.Count > 100) undo.RemoveAt(0);
        redo.Clear(); loadProblem = null;
    }

    internal void Undo()
    {
        if (undo.Count == 0) return;
        redo.Add(document.Clone()); document = undo[^1]; undo.RemoveAt(undo.Count - 1);
        canvas.SetGraph(document, canvas.SelectedId); RefreshEditor();
    }

    internal void Redo()
    {
        if (redo.Count == 0) return;
        undo.Add(document.Clone()); document = redo[^1]; redo.RemoveAt(redo.Count - 1);
        canvas.SetGraph(document, canvas.SelectedId); RefreshEditor();
    }

    private GestureDesktopAction ChosenAction => library is null ? GestureDesktopAction.MoveWindow : GestureLibrary.Actions[Math.Max(0, gestureAction.SelectedIndex)];

    private static string StageTitle(int index, GestureState stage)
    {
        string title = $"Stage {index + 1:00}";
        if (stage.LeftModifier != GestureModifier.None) return $"{title} · Left holds {stage.LeftModifier}";
        if (stage.RightModifier != GestureModifier.None) return $"{title} · Right holds {stage.RightModifier}";
        return title;
    }

    private string StageHint(GestureState stage)
    {
        if (!stage.IsFinish || ActionModifier == GestureModifier.None) return "Hold each hand condition continuously";
        if (stage.HasLock) return $"Clear the window lock to use {ActionModifier}+Tab.";
        if (!stage.HasModifier) return $"Tick one {ActionModifier} box to hold the key. Leave both clear for one {ActionModifier}+Tab.";
        bool left = stage.LeftModifier != GestureModifier.None;
        var key = left ? stage.LeftModifier : stage.RightModifier;
        if (key != ActionModifier) return $"Clear the {key} lock to use {ActionModifier}+Tab.";
        string hand = left ? "right" : "left";
        string instruction = (left ? stage.RightSign : stage.LeftSign) switch
        {
            GestureHandCondition.Indifferent or GestureHandCondition.NotPresent => $"Use another {key}+Tab gesture to advance.",
            GestureHandCondition.Present => $"Move your {hand} hand out of view and back to press Tab again.",
            _ => $"Release and repeat the {hand} hand sign to press Tab again."
        };
        return $"{(left ? "Left" : "Right")} holds {key}. {instruction}";
    }

    private void RefreshEditor()
    {
        updating = true;
        states.BeginUpdate(); states.Items.Clear();
        for (int i = 0; i < document.States.Count; i++)
        {
            var state = document.States[i];
            states.Items.Add(new StateItem(state.Id, $"{StageTitle(i, state)} · Left: {state.LeftSign ?? "Choose condition"} · Right: {state.RightSign ?? "Choose condition"}"));
        }
        states.EndUpdate();
        seconds.Value = (decimal)document.TimeWindowSeconds;
        lockTime.Value = Math.Clamp(document.LockMilliseconds, 0, GestureStateMachine.MaximumLockMilliseconds);
        updating = false;
        count.Text = $"STAGES · {document.States.Count} / 100";
        UpdateAddStage();
        undoButton.Enabled = undo.Count > 0; redoButton.Enabled = redo.Count > 0;
        var issue = document.Validate();
        issue ??= GestureLibrary.ActionProblem(document, ChosenAction);
        if (library is not null && (string.IsNullOrWhiteSpace(gestureName.Text) || gestureName.Text.Any(char.IsControl)))
            issue = "Give your gesture a name.";
        if (library is not null && library.ContainsName(gestureName.Text, definition!.Id))
            issue = "Another gesture already has that name. Choose a different name.";
        accept.Enabled = issue is null;
        feedback.ForeColor = issue is null ? Studio.AccentHover : Studio.Body;
        feedback.Text = loadProblem ?? issue ?? $"Ready to save · {document.States.Count} paired stages · {document.Transitions.Count} transitions · {document.TimeWindowSeconds:0.#} seconds on the timer · lock {document.LockMilliseconds} ms";
        canvas.Invalidate(); UpdateSelection();
    }

    private void UpdateSelection()
    {
        updating = true;
        var selected = canvas.SelectedState;
        leftSign.Enabled = rightSign.Enabled = start.Enabled = finish.Enabled = connect.Enabled = selected is not null;
        start.Visible = finish.Visible = connect.Visible = selected is not null;
        delete.Enabled = selected is not null || canvas.SelectedTransition is not null;
        leftSign.SelectedItem = selected?.LeftSign;
        rightSign.SelectedItem = selected?.RightSign;
        leftHold.Enabled = selected is not null && GestureHandCondition.IsCondition(selected.LeftSign) && selected.LeftSign != GestureHandCondition.Indifferent;
        rightHold.Enabled = selected is not null && GestureHandCondition.IsCondition(selected.RightSign) && selected.RightSign != GestureHandCondition.Indifferent;
        leftHold.Value = selected?.LeftHoldMilliseconds ?? 200;
        rightHold.Value = selected?.RightHoldMilliseconds ?? 200;
        UpdateLock(selected, false);
        UpdateLock(selected, true);
        UpdateMotionButton(leftMotion, "Left", selected?.LeftSign, selected?.LeftMotion);
        UpdateMotionButton(rightMotion, "Right", selected?.RightSign, selected?.RightMotion);
        RefreshLockPictures();
        delete.Text = canvas.SelectedTransition is null ? "Delete stage" : "Delete link";
        finish.Checked = selected?.IsFinish == true;
        start.Enabled = selected is not null && selected.Id != document.StartStateId;
        selection.Text = canvas.Connecting ? $"Connect stage {document.States.IndexOf(selected!) + 1} → select the next paired stage"
            : selected is null ? (canvas.SelectedTransition is null ? "Select a paired stage to edit" : "Shared transition selected · Delete link disconnects both hands")
            : $"Stage {document.States.IndexOf(selected) + 1} · {StageHint(selected)}" + (selected.Id == document.StartStateId ? " · Start" : "");
        connect.Text = canvas.Connecting ? "Cancel link" : "Connect";
        states.SelectedIndex = selected is null ? -1 : states.Items.Cast<StateItem>().ToList().FindIndex(item => item.Id == selected.Id);
        updating = false;
    }

    private void UpdateMotionButton(StudioButton button, string side, string? sign, GestureMotionSettings? motion)
    {
        button.Enabled = GestureHandCondition.IsSign(sign);
        bool tuned = button.Enabled && motion is not null && motion != GestureMotionSettings.Default;
        button.Text = tuned ? $"{side} settings · custom…" : $"{side} settings…";
        button.AccessibleDescription = button.Enabled
            ? $"Tune {sign} for the {side.ToLowerInvariant()} hand in this stage. " + (tuned ? "Custom settings." : "Default settings.")
            : "Choose a sign for this hand to edit its settings.";
        lockTips.SetToolTip(button, button.AccessibleDescription);
    }

    private void ShowProblem(string message)
    { feedback.ForeColor = Studio.Danger; feedback.Text = message; }

    private void SaveAndClose()
    {
        try
        {
            var issue = document.Validate();
            issue ??= GestureLibrary.ActionProblem(document, ChosenAction);
            if (issue is not null) { ShowProblem(issue); return; }
            if (library is not null && definition is not null)
            {
                var saved = definition.Clone();
                saved.Name = gestureName.Text.Trim(); saved.Sequence = document.Clone();
                saved.Action = ChosenAction;
                saved.MinimumConfidence = (float)(confidence.Value / 100m);
                if (saved.Action == GestureDesktopAction.None) saved.Enabled = false;
                library.Upsert(saved);
            }
            else store!.Save(document);
            DialogResult = DialogResult.OK; Close();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        { ShowProblem("Could not save. " + error.Message); }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && canvas.Connecting) { canvas.CancelConnection(); return true; }
        if (keyData == (Keys.Control | Keys.Z)) { Undo(); return true; }
        if (keyData == (Keys.Control | Keys.Y)) { Redo(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private sealed record StateItem(Guid Id, string Caption) { public override string ToString() => Caption; }

    protected override void OnLoad(EventArgs e)
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96, 96);
        ResumeLayout(true);
        PerformAutoScale();
        if (Owner is Form owner)
        {
            Icon = owner.Icon;
        }
        var area = Screen.FromControl(Owner ?? this).WorkingArea;
        MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        var bounds = Owner?.Bounds ?? area;
        Location = new Point(Math.Clamp(bounds.Left + (bounds.Width - Width) / 2, area.Left, area.Right - Width),
            Math.Clamp(bounds.Top + (bounds.Height - Height) / 2, area.Top, area.Bottom - Height));
        UiTrace.Attach(this);
        base.OnLoad(e);
        states.ItemHeight = LogicalToDeviceUnits(58);
        foreach (var choice in new[] { leftSign, rightSign, newLeftSign, newRightSign })
        {
            // The closed field shows a small picture; the open list shows each sign large, with its description.
            choice.ItemHeight = LogicalToDeviceUnits(SignFieldItemHeight);
            // On a small screen the list scrolls instead of reaching past it.
            choice.DropDownHeight = Math.Min(LogicalToDeviceUnits(SignListItemHeight) * Math.Max(1, choice.Items.Count) + LogicalToDeviceUnits(4),
                Math.Max(LogicalToDeviceUnits(SignListItemHeight) * 4, Screen.FromControl(this).WorkingArea.Height * 3 / 4));
            choice.DropDownWidth = LogicalToDeviceUnits(400);
        }
        RefreshLockPictures();
        canvas.ResetView();
    }

    private readonly Dictionary<(bool Right, bool Locked, bool Enabled, int Size), Bitmap> lockPictures = [];

    // The Lock box shows a padlock in the hand's colour: open while unticked, closed while ticked.
    private void RefreshLockPictures()
    {
        int size = LogicalToDeviceUnits(16);
        foreach (var (box, right) in new[] { (leftLock, false), (rightLock, true) })
        {
            var key = (right, box.Checked, box.Enabled, size);
            if (!lockPictures.TryGetValue(key, out var picture))
            {
                picture = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(picture))
                {
                    g.Clear(Color.Transparent);
                    var color = !box.Enabled ? Studio.Muted : right ? GestureGraphCanvas.RightColor : Studio.AccentHover;
                    SignIcons.DrawPadlock(g, new RectangleF(0, 0, size, size), color, open: !box.Checked, keyhole: Studio.Pane);
                }
                lockPictures[key] = picture;
            }
            if (!ReferenceEquals(box.Image, picture)) box.Image = picture;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            leftLock.Image = rightLock.Image = null;
            foreach (var picture in lockPictures.Values) picture.Dispose();
            lockPictures.Clear();
            lockTips.Dispose();
        }
        base.Dispose(disposing);
    }
}
