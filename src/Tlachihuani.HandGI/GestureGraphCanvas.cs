// Tlachihuani — Angela López Mendoza · XAIHT
using System.Drawing.Drawing2D;
using Tlachihuani.Tray;

namespace HandGI.App;

// Editor only: this control never consumes camera frames or performs an action.
internal sealed class GestureGraphCanvas : Control
{
    internal const float NodeWidth = 166, NodeHeight = 48, StageSpacing = 112;
    private GestureStateMachine graph = new();
    private float zoom = 1;
    private float offsetY = 42;
    private Point lastMouse;
    private bool dragging, panning, moved;
    private Guid? connectionSource;
    internal bool SelectedRightHand { get; private set; }
    internal Guid? SelectedId { get; private set; }
    internal GestureTransition? SelectedTransition { get; private set; }
    internal bool Connecting => connectionSource.HasValue;
    internal float Zoom => zoom;
    internal GestureState? SelectedState => graph.States.FirstOrDefault(s => s.Id == SelectedId);
    internal event Action? SelectionChanged;
    internal event Action? BeforeEdit;
    internal event Action? Edited;
    internal event Action? ViewChanged;
    internal event Action<Guid, Guid>? ConnectionRequested;
    internal event Action? DeleteRequested;
    internal event Action? CancelRequested;
    internal event Action<bool>? SignEditRequested;
    internal static Color RightColor => SystemInformation.HighContrast ? SystemColors.Highlight : Color.FromArgb(145, 181, 248);
    private float ScaleFactor => DeviceDpi / 96f * zoom;

    internal GestureGraphCanvas()
    {
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        BackColor = Studio.Pane;
        TabStop = true;
        AccessibleName = "Synchronized left and right hand diagram";
        AccessibleDescription = "Both hand conditions on one row form a stage. Present requires the hand in view with any sign. Not present requires the hand out of view. Indifferent ignores it whether visible or absent. Follow the arrows between stages. Drag a stage to move both nodes together. Use the stage list and two hand selectors to edit.";
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }

    internal void SetGraph(GestureStateMachine value, Guid? selection = null)
    {
        graph = value;
        SelectedId = graph.States.Any(s => s.Id == selection) ? selection : null;
        SelectedTransition = null;
        connectionSource = null;
        Invalidate();
        SelectionChanged?.Invoke();
    }

    internal void SelectState(Guid id, bool reveal = false)
    {
        if (!graph.States.Any(s => s.Id == id)) return;
        if (connectionSource is Guid from)
        {
            connectionSource = null;
            Cursor = Cursors.Default;
            ConnectionRequested?.Invoke(from, id);
        }
        SelectedId = id;
        SelectedTransition = null;
        if (reveal)
        {
            var state = SelectedState!;
            var box = ScreenBounds(state);
            if (!ClientRectangle.Contains(Rectangle.Ceiling(box)))
                offsetY = ClientSize.Height / 2f - (state.Y + NodeHeight / 2) * ScaleFactor;
        }
        Invalidate();
        SelectionChanged?.Invoke();
    }

    internal void StartConnection()
    {
        connectionSource = connectionSource.HasValue ? null : SelectedId;
        Cursor = connectionSource.HasValue ? Cursors.Cross : Cursors.Default;
        Invalidate();
        SelectionChanged?.Invoke();
    }

    internal void CancelConnection()
    {
        connectionSource = null;
        Cursor = Cursors.Default;
        Invalidate();
        SelectionChanged?.Invoke();
    }

    internal RectangleF ScreenBounds(GestureState state, bool rightHand = false)
    {
        float width = Math.Min(NodeWidth * ScaleFactor, Width / 2f - 56 * DeviceDpi / 96f);
        return new RectangleF(Width * (rightHand ? .75f : .25f) - width / 2,
            offsetY + state.Y * ScaleFactor, Math.Max(8, width), NodeHeight * ScaleFactor);
    }
    private GestureState? HitState(Point point) => graph.States.LastOrDefault(s =>
        ScreenBounds(s).Contains(point) || ScreenBounds(s, true).Contains(point));

    internal void ZoomBy(float factor) => ZoomAt(zoom * factor, Height / 2f);
    private void ZoomAt(float value, float anchorY)
    {
        float position = (anchorY - offsetY) / ScaleFactor;
        zoom = Math.Clamp(value, .005f, 1.6f);
        offsetY = anchorY - position * ScaleFactor;
        Invalidate(); ViewChanged?.Invoke();
    }

    internal void ResetView()
    {
        zoom = 1;
        var first = graph.States.FirstOrDefault(s => s.Id == graph.StartStateId) ?? graph.States.FirstOrDefault();
        offsetY = 40 * DeviceDpi / 96f - (first?.Y ?? 0) * ScaleFactor;
        Invalidate(); ViewChanged?.Invoke();
    }

    internal void Fit()
    {
        if (graph.States.Count == 0) { ResetView(); return; }
        float top = graph.States.Min(s => s.Y) - 32;
        float height = graph.States.Max(s => s.Y) + NodeHeight + 24 - top;
        // Keep an actual screen-pixel margin even when a large graph is zoomed
        // down to an overview; scaled logical padding alone rounds below a pixel.
        float available = Math.Max(1, Height - 24 * DeviceDpi / 96f);
        zoom = Math.Clamp(available / height / (DeviceDpi / 96f), .001f, 1f);
        offsetY = (Height - height * ScaleFactor) / 2 - top * ScaleFactor;
        Invalidate(); ViewChanged?.Invoke();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        float unit = DeviceDpi / 96f;
        using var gridPen = new Pen(Studio.Hairline, 1);
        float spacing = Math.Max(12, 24 * ScaleFactor);
        for (float x = 12; x < Width; x += spacing)
            for (float y = offsetY % spacing; y < Height; y += spacing) g.DrawLine(gridPen, x, y, x + 1, y);
        using var divider = new Pen(Studio.Line, unit) { DashStyle = DashStyle.Dash };
        g.DrawLine(divider, Width / 2f, 0, Width / 2f, Height);
        if (graph.States.Count == 0)
        {
            DrawEmptyLane(g, false, "Choose the left-hand condition");
            DrawEmptyLane(g, true, "Choose the right-hand condition");
        }
        foreach (var edge in graph.Transitions)
        {
            var from = graph.States.FirstOrDefault(s => s.Id == edge.From);
            var to = graph.States.FirstOrDefault(s => s.Id == edge.To);
            if (from is null || to is null) continue;
            foreach (bool right in new[] { false, true })
            {
                using var path = EdgePath(from, to, right);
                bool selected = SelectedTransition == edge;
                using var pen = new Pen(selected ? Studio.Focus : right ? RightColor : Studio.Accent, (selected ? 3 : 2) * unit) { LineJoin = LineJoin.Round };
                using var cap = new AdjustableArrowCap(3, 4, true); pen.CustomEndCap = cap;
                g.DrawPath(pen, path);
            }
        }
        for (int index = 0; index < graph.States.Count; index++)
        {
            var state = graph.States[index];
            var left = ScreenBounds(state); var right = ScreenBounds(state, true);
            if (left.Bottom < -28 || left.Top > Height + 28) continue;
            bool selected = state.Id == SelectedId;
            if (selected)
            {
                using var band = new SolidBrush(Color.FromArgb(80, Studio.Hover));
                g.FillRectangle(band, 6 * unit, left.Top - 27 * ScaleFactor, Width - 12 * unit, left.Height + 38 * ScaleFactor);
            }
            using var sync = new Pen(selected ? Studio.Focus : Studio.Line, unit) { DashStyle = DashStyle.Dash };
            float centerY = left.Top + left.Height / 2;
            g.DrawLine(sync, left.Right, centerY, right.Left, centerY);
            string role = state.Id == graph.StartStateId ? (state.IsFinish ? " · START / FINISH" : " · START") : state.IsFinish ? " · FINISH" : "";
            using var captionFont = new Font(Studio.Caption.FontFamily, Studio.Caption.Size * zoom, FontStyle.Bold);
            using var captionInk = new SolidBrush(selected ? Studio.Focus : Studio.Muted);
            using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            // Stage numbers, roles and synchronization stay outside the sign-name nodes.
            g.DrawString($"STAGE {index + 1:00}{role}", captionFont, captionInk,
                new RectangleF(0, left.Top - 27 * ScaleFactor, Width, 21 * ScaleFactor), center);
            DrawNode(g, left, state.LeftSign, selected, false, state.LeftLock, state.LeftModifier);
            DrawNode(g, right, state.RightSign, selected, true, state.RightLock, state.RightModifier);
        }
        if (connectionSource is Guid sourceId && graph.States.FirstOrDefault(s => s.Id == sourceId) is { } source)
        {
            var box = ScreenBounds(source, SelectedRightHand);
            using var pen = new Pen(Studio.Focus, 2 * unit) { DashStyle = DashStyle.Dash };
            g.DrawLine(pen, new PointF(box.Left + box.Width / 2, box.Bottom), lastMouse);
        }
        ControlPaint.DrawBorder(g, ClientRectangle, Focused ? Studio.Line : Studio.Hairline, ButtonBorderStyle.Solid);
    }

    private void DrawEmptyLane(Graphics g, bool rightHand, string text)
    {
        var area = new Rectangle((int)(Width * (rightHand ? .5f : 0)) + 18,
            Math.Max(10, Height / 2 - (int)(36 * DeviceDpi / 96f)), Width / 2 - 36, (int)(72 * DeviceDpi / 96f));
        TextRenderer.DrawText(g, text + "\nThen select Add stage.", Studio.Regular, area, Studio.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }

    private void DrawNode(Graphics g, RectangleF box, string? sign, bool selected, bool rightHand, bool locked, GestureModifier modifier)
    {
        bool absent = sign == GestureHandCondition.NotPresent;
        bool indifferent = sign == GestureHandCondition.Indifferent;
        Color color = absent || indifferent ? Studio.Muted : rightHand ? RightColor : Studio.Accent;
        using var shape = new GraphicsPath();
        shape.AddRoundedRectangle(box, new SizeF(8 * ScaleFactor, 8 * ScaleFactor));
        using var fill = new SolidBrush(selected ? Studio.Hover : absent || indifferent ? Studio.Pane : Studio.Raised);
        using var border = new Pen(selected ? Studio.Focus : absent || indifferent ? Studio.Muted : Studio.Line, (selected ? 2 : 1) * DeviceDpi / 96f)
        { DashStyle = indifferent ? DashStyle.Dash : absent ? DashStyle.Dot : DashStyle.Solid };
        g.FillPath(fill, shape); g.DrawPath(border, shape);
        // The sign's picture on the left of the stage, so a stage reads at a glance.
        var text = box;
        float picture = box.Height - 8 * ScaleFactor;
        if (sign is not null && picture >= 14)
        {
            var art = new RectangleF(box.Left + 5 * ScaleFactor, box.Top + (box.Height - picture) / 2, picture, picture);
            SignIcons.Draw(g, sign, art, leftHand: !rightHand, rightHand ? RightColor : Studio.AccentHover);
            text = RectangleF.FromLTRB(art.Right + 2 * ScaleFactor, box.Top, box.Right - 4 * ScaleFactor, box.Bottom);
        }
        using var font = new Font(Studio.Strong.FontFamily, Studio.Strong.Size * zoom, FontStyle.Bold);
        using var ink = new SolidBrush(sign is null || absent || indifferent ? Studio.Muted : Studio.Text);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisWord };
        g.DrawString(sign ?? "Choose condition", font, ink, text, center);
        using var port = new SolidBrush(color);
        float radius = Math.Min(3.5f * DeviceDpi / 96f, 4 * ScaleFactor);
        g.FillEllipse(port, box.Left + box.Width / 2 - radius, box.Top - radius, radius * 2, radius * 2);
        g.FillEllipse(port, box.Left + box.Width / 2 - radius, box.Bottom - radius, radius * 2, radius * 2);
        if (modifier != GestureModifier.None && ScaleFactor >= .35f)
        {
            // A key above the hand stays clear of both the sign and the connection port.
            var key = new RectangleF(box.Left + 4 * ScaleFactor, box.Top - 22 * ScaleFactor, 40 * ScaleFactor, 19 * ScaleFactor);
            using var keyFace = new GraphicsPath();
            keyFace.AddRoundedRectangle(key, new SizeF(4 * ScaleFactor, 4 * ScaleFactor));
            g.FillPath(port, keyFace);
            using var keyInk = new SolidBrush(Studio.Pane);
            using var keyFont = new Font(Studio.Caption.FontFamily, Studio.Caption.Size * zoom, FontStyle.Bold);
            g.DrawString(modifier.ToString(), keyFont, keyInk, key, center);
        }
        if (!locked) return;
        // Lock: a padlock badge on the stage's corner, in the hand's colour.
        float badge = 9.5f * ScaleFactor;
        if (badge < 3) return;
        var at = new PointF(box.Right - badge * .35f, box.Top + badge * .35f);
        using (var halo = new SolidBrush(Color.FromArgb(80, color)))
            g.FillEllipse(halo, at.X - badge * 1.3f, at.Y - badge * 1.3f, badge * 2.6f, badge * 2.6f);
        using (var disc = new SolidBrush(color)) g.FillEllipse(disc, at.X - badge, at.Y - badge, badge * 2, badge * 2);
        using (var rim = new Pen(Studio.Pane, 1.5f * DeviceDpi / 96f)) g.DrawEllipse(rim, at.X - badge, at.Y - badge, badge * 2, badge * 2);
        SignIcons.DrawPadlock(g, new RectangleF(at.X - badge * .62f, at.Y - badge * .68f, badge * 1.24f, badge * 1.24f), Studio.Pane, keyhole: color);
    }

    private GraphicsPath EdgePath(GestureState from, GestureState to, bool rightHand)
    {
        var a = ScreenBounds(from, rightHand); var b = ScreenBounds(to, rightHand);
        var path = new GraphicsPath();
        var source = new PointF(a.Left + a.Width / 2, a.Bottom);
        var target = new PointF(b.Left + b.Width / 2, b.Top);
        bool intervening = graph.States.Any(s => s.Id != from.Id && s.Id != to.Id && s.Y > from.Y && s.Y < to.Y);
        if (b.Top > a.Bottom && !intervening) path.AddLine(source, target);
        else
        {
            float outside = rightHand ? Math.Max(a.Right, b.Right) + 18 * DeviceDpi / 96f : Math.Min(a.Left, b.Left) - 18 * DeviceDpi / 96f;
            path.AddLines([source, new PointF(source.X, source.Y + 10 * ScaleFactor),
                new PointF(outside, source.Y + 10 * ScaleFactor), new PointF(outside, target.Y - 10 * ScaleFactor),
                new PointF(target.X, target.Y - 10 * ScaleFactor), target]);
        }
        return path;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus(); lastMouse = e.Location; moved = false;
        if (e.Button == MouseButtons.Middle) { panning = true; Capture = true; return; }
        if (e.Button != MouseButtons.Left) return;
        var state = HitState(e.Location);
        if (state is not null)
        {
            bool wasConnecting = Connecting;
            SelectedRightHand = ScreenBounds(state, true).Contains(e.Location);
            SelectState(state.Id);
            if (wasConnecting) { Cursor = Cursors.Default; return; }
            var box = ScreenBounds(state, SelectedRightHand);
            if (Math.Abs(e.Y - box.Bottom) < 7 * DeviceDpi / 96f) { StartConnection(); return; }
            dragging = true; Capture = true;
        }
        else
        {
            SelectedTransition = null;
            foreach (var edge in graph.Transitions.AsEnumerable().Reverse())
            {
                var from = graph.States.FirstOrDefault(s => s.Id == edge.From);
                var to = graph.States.FirstOrDefault(s => s.Id == edge.To);
                if (from is null || to is null) continue;
                using var path = EdgePath(from, to, false);
                using var rightPath = EdgePath(from, to, true);
                using var hitPen = new Pen(Color.White, 12 * DeviceDpi / 96f);
                if (path.IsOutlineVisible(e.Location, hitPen) || rightPath.IsOutlineVisible(e.Location, hitPen)) { SelectedTransition = edge; break; }
            }
            if (Connecting) CancelConnection();
            SelectedId = null;
            if (SelectedTransition is null) { panning = true; Capture = true; Cursor = Cursors.Hand; }
            SelectionChanged?.Invoke(); Invalidate();
        }
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (HitState(e.Location) is not { } state || Connecting) return;
        SelectedRightHand = ScreenBounds(state, true).Contains(e.Location);
        SelectState(state.Id); SignEditRequested?.Invoke(SelectedRightHand);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (dragging && SelectedState is { } state)
        {
            if (!moved && Math.Abs(e.Y - lastMouse.Y) < 3) return;
            if (!moved) { BeforeEdit?.Invoke(); moved = true; }
            state.Y = Math.Clamp(state.Y + (e.Y - lastMouse.Y) / ScaleFactor, -GestureStateMachine.CoordinateLimit, GestureStateMachine.CoordinateLimit);
            Invalidate();
        }
        if (panning)
        {
            offsetY += e.Y - lastMouse.Y;
            Invalidate();
        }
        lastMouse = e.Location;
        if (Connecting) Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        bool changed = dragging && moved;
        dragging = panning = moved = false;
        Capture = false;
        Cursor = Connecting ? Cursors.Cross : Cursors.Default;
        if (changed) Edited?.Invoke();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if ((ModifierKeys & Keys.Control) != 0) ZoomAt(zoom * (e.Delta > 0 ? 1.15f : 1 / 1.15f), e.Y);
        else { offsetY += e.Delta / 120f * 60 * DeviceDpi / 96f; Invalidate(); }
    }

    protected override bool IsInputKey(Keys keyData) => (keyData & Keys.KeyCode) is Keys.Up or Keys.Down || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Delete) { DeleteRequested?.Invoke(); e.Handled = true; }
        if (e.KeyCode == Keys.Escape && Connecting) { CancelConnection(); CancelRequested?.Invoke(); e.Handled = true; }
        if (SelectedState is { } state && e.KeyCode is Keys.Up or Keys.Down)
        {
            BeforeEdit?.Invoke();
            int delta = e.Shift ? 20 : 5;
            state.Y = Math.Clamp(state.Y + (e.KeyCode == Keys.Up ? -delta : e.KeyCode == Keys.Down ? delta : 0), -GestureStateMachine.CoordinateLimit, GestureStateMachine.CoordinateLimit);
            Invalidate(); Edited?.Invoke(); e.Handled = true;
        }
    }
}
