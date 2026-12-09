// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (live feedback is repainted from the camera report; actions are logged by the coordinator)
using HandGI.App.Controls;
using HandGI.Core.Engine;
using Tlachihuani.Tray;

namespace HandGI.App;

/// <summary>Camera is started only by its explicit button. Practice never dispatches desktop actions.</summary>
internal sealed class GesturePracticeForm : StudioForm
{
    private readonly IHandGIHost host;
    private readonly AppController app;
    private readonly GestureDefinition definition;
    private readonly PreviewView preview = new() { Dock = DockStyle.Fill, Placeholder = "Camera off. Click Start camera when ready." };
    private readonly Label banner = Studio.Label("CAMERA OFF", Studio.Heading, Studio.Muted);
    private readonly Label explanation = Studio.Label("Start the camera to try your own sequence.", Studio.Regular);
    private readonly Label left = Studio.Label("LEFT HAND\nNot seen", Studio.Strong, Studio.AccentHover);
    private readonly Label right = Studio.Label("RIGHT HAND\nNot seen", Studio.Strong, Color.LightSkyBlue);
    private readonly Label expected = Studio.Label("", Studio.Strong);
    private readonly Label progress = Studio.Label("", Studio.Small, Studio.Muted);
    private readonly StudioButton camera;
    private readonly GestureActionPreview demo = new() { Dock = DockStyle.Fill };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };
    private readonly FrameReport report = new();
    private long reportSequence, previewSequence;
    private long successUntil;
    private bool busy;
    private Guid? shownCompletion;
    private string error = "";

    internal GesturePracticeForm(IHandGIHost host, GestureDefinition definition)
        : base(null, "HandGI — practice", "HandGI / Practice", definition.Name,
            new Size(1160, 740), new Size(940, 620))
    {
        this.host = host; app = host.App; this.definition = definition.Clone();
        ShowInTaskbar = true; MinimizeBox = MaximizeBox = true;
        var body = Studio.Grid([-3, 16, -2], [86, 10, -1, 12, 84]);
        var feedback = Studio.Grid([-1], [42, -1]);
        banner.AccessibleName = "Gesture recognition result";
        explanation.AccessibleName = "Practice recognition explanation";
        progress.AccessibleName = "Gesture stage progress and remaining time";
        explanation.AutoEllipsis = false;
        feedback.Controls.Add(banner, 0, 0); feedback.Controls.Add(explanation, 0, 1);
        body.Controls.Add(Studio.Card(feedback, new Padding(14, 8, 14, 8)), 0, 0); body.SetColumnSpan(body.GetControlFromPosition(0, 0)!, 3);
        body.Controls.Add(preview, 0, 2);
        var guide = Studio.Grid([-1], [80, 12, 82, 38, 10, -1, 48]);
        var hands = Studio.Grid([-1, 10, -1], [-1]);
        left.AutoEllipsis = right.AutoEllipsis = false;
        hands.Controls.Add(Studio.Card(left, new Padding(10)), 0, 0);
        hands.Controls.Add(Studio.Card(right, new Padding(10)), 2, 0);
        guide.Controls.Add(hands, 0, 0);
        expected.AutoEllipsis = false;
        guide.Controls.Add(expected, 0, 2); guide.Controls.Add(progress, 0, 3);
        guide.Controls.Add(demo, 0, 5);
        var hint = Studio.Label("Practice changes only the sample window above.\nFollow each hand condition and hold briefly.", Studio.Small, Studio.Muted);
        hint.AutoEllipsis = false; guide.Controls.Add(hint, 0, 6);
        var guideScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
        guide.Dock = DockStyle.Top;
        guide.Height = 350;
        guideScroll.Controls.Add(guide);
        guideScroll.SizeChanged += (_, _) => guide.Height = Math.Max(LogicalToDeviceUnits(350), guideScroll.ClientSize.Height);
        body.Controls.Add(guideScroll, 2, 2);
        var afterPractice = Studio.Grid([-1], [24, -1]);
        afterPractice.Controls.Add(Studio.Label("After practice: control the active window", Studio.Strong), 0, 0);
        var activeHelp = Studio.Label("1. Click Done. In Dynamics, switch this gesture On.\n" +
            "2. Click Turn on hand control.\n" +
            "3. Focus the app you want to control, then perform the gesture.", Studio.Small, Studio.Muted);
        activeHelp.AccessibleName = "Use gestures on the active window";
        activeHelp.AutoEllipsis = false;
        afterPractice.Controls.Add(activeHelp, 0, 1);
        body.Controls.Add(afterPractice, 0, 4); body.SetColumnSpan(afterPractice, 3);
        BodyArea.Controls.Add(body);
        camera = Command("Start camera", () => _ = SwitchCameraAsync(), ButtonTone.Primary);
        var close = Command("Done", Close);
        Commands.Controls.Add(close);
        Commands.Controls.Add(Command("Try again", () => { app.ResetGesturePractice(); successUntil = 0; demo.Reset(); }));
        Commands.Controls.Add(camera);
        CancelButton = close;
        FooterNote.Text = "Practice only · No real window actions";
        Shown += (_, _) => { UpdateFeedback(); timer.Start(); };
        timer.Tick += (_, _) => Tick();
        FormClosed += (_, _) => timer.Stop();
    }

    private async Task SwitchCameraAsync()
    {
        if (busy) return;
        busy = true; error = ""; camera.Enabled = false;
        try
        {
            if (app.Engine?.IsRunning == true) await host.StopCameraAsync();
            else await host.StartCameraAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { error = ex.Message; }
        finally { if (!IsDisposed) { busy = false; UpdateFeedback(); } }
    }

    private void Tick()
    {
        app.PumpGestures();
        var engine = app.Engine;
        if (engine?.IsRunning == true)
        {
            engine.PreviewWanted = true;
            engine.TryCopyPreview(ref previewSequence, preview.UpdateFrame);
            if (engine.TryGetReport(report, ref reportSequence)) preview.UpdateReport(report);
        }
        else preview.ClearFrame();
        UpdateFeedback();
    }

    private void UpdateFeedback()
    {
        bool running = app.Engine?.State == EngineState.Running;
        camera.Text = running ? "Stop camera" : "Start camera";
        camera.Enabled = !busy && !host.Starting;
        if (!running)
        {
            banner.Text = host.Starting ? "STARTING CAMERA…" : "CAMERA OFF";
            banner.ForeColor = Studio.Muted;
            explanation.Text = error.Length > 0 ? error : host.ProblemText.Length > 0 ? host.ProblemText : "Start the camera when you are ready. Desktop actions stay paused.";
            left.Text = "LEFT HAND\nNot seen"; right.Text = "RIGHT HAND\nNot seen";
            left.ForeColor = right.ForeColor = Studio.Muted;
            demo.Follow(null);
        }
        var result = app.PracticeFeedback;
        var frame = app.LatestGestureFrame;
        var first = definition.Sequence.States.FirstOrDefault(state => state.Id == definition.Sequence.StartStateId);
        string? nextLeft = result.ExpectedLeft ?? first?.LeftSign, nextRight = result.ExpectedRight ?? first?.RightSign;
        bool fresh = frame is not null && HandGI.Core.Util.QpcClock.Now100ns() - frame.Timestamp100ns <= GestureRuntime.MaximumFrameGapMilliseconds * 10_000L;
        if (running) RenderRecognition(result, frame, fresh, nextLeft, nextRight);
        else
        {
            RenderProgress(result);
            expected.Text = $"NEXT STAGE\nLeft: {ExpectedText(nextLeft)}\nRight: {ExpectedText(nextRight)}";
        }
    }

    internal void RenderRecognition(GestureRuntimeResult result, GestureFrame? frame, bool fresh, string? nextLeft, string? nextRight)
    {
        RenderProgress(result);
        expected.Text = $"NEXT STAGE\nLeft: {ExpectedText(nextLeft)}\nRight: {ExpectedText(nextRight)}";
        bool waitingForNext = result.Status == GestureRuntimeStatus.Progress && result.MatchCount > 0;
        bool uncertain = fresh && frame?.HandPresenceUncertain == true;
        RenderHand(left, "LEFT HAND", fresh ? frame?.Left : null, nextLeft, waitingForNext, uncertain);
        RenderHand(right, "RIGHT HAND", fresh ? frame?.Right : null, nextRight, waitingForNext, uncertain);
        if (result.Completion is { } completion && completion.Token != shownCompletion)
        {
            shownCompletion = completion.Token;
            successUntil = Environment.TickCount64 + 1800;
            demo.Complete(definition.Action, frame, completion);
        }
        if (result.Status is GestureRuntimeStatus.Holding or GestureRuntimeStatus.Progress or GestureRuntimeStatus.Cancelled)
        {
            successUntil = 0; // A new attempt or timeout must replace the previous success banner immediately,
            demo.Restore();   // and bring the sample window back, so the next success has a window to act on.
        }
        bool success = Environment.TickCount64 < successUntil || result.Status == GestureRuntimeStatus.Correct;
        bool mismatch = !success && fresh && result.Status == GestureRuntimeStatus.Idle && frame is not null &&
            !GestureHandCondition.Matches(frame, nextLeft, nextRight, definition.MinimumConfidence);
        banner.Text = success ? "READY — YOUR GESTURE IS CORRECT!" : result.Status switch
        {
            GestureRuntimeStatus.Holding => "CORRECT STAGE — HOLD BRIEFLY",
            GestureRuntimeStatus.Progress => $"STAGE {result.MatchCount} LOCKED",
            GestureRuntimeStatus.Ambiguous => "MORE THAN ONE GESTURE MATCHED",
            GestureRuntimeStatus.Cancelled => "START AGAIN",
            GestureRuntimeStatus.WaitingForHands => "CHECK THE HAND CONDITIONS",
            GestureRuntimeStatus.Idle when mismatch => "CHECK THE HAND CONDITIONS",
            _ => "FOLLOW THE NEXT STAGE"
        };
        banner.ForeColor = success ? Color.LightGreen : result.Status is GestureRuntimeStatus.Holding or GestureRuntimeStatus.Progress ? Studio.AccentHover : Color.Khaki;
        explanation.Text = success ? "Gesture recognized. Practice only — no real window action." :
            result.TimerPaused && result.Status == GestureRuntimeStatus.Progress ? "Stage locked. Hold it as long as you like, then show the next stage." :
            waitingForNext ? "Completed stages stay locked. Show the next stage." :
            mismatch ? $"{HandInstruction("Left", nextLeft, frame!.Left)} {HandInstruction("Right", nextRight, frame.Right)}" :
            result.Message;
        demo.Follow(fresh ? frame : null);
    }

    private void RenderProgress(GestureRuntimeResult result)
    {
        string timing = result.RemainingMilliseconds is long remaining
            ? $"{Math.Max(0, remaining) / 1000d:0.0} s left"
            : $"{definition.Sequence.TimeWindowSeconds:0.#} s limit";
        if (result.TimerPaused) timing = "Timer paused · " + timing;
        progress.Text = $"{result.MatchCount} {(result.MatchCount == 1 ? "stage" : "stages")} locked · {definition.Sequence.States.Count} in this design · {timing}";
    }

    private static string ExpectedText(string? condition) => condition switch
    {
        GestureHandCondition.Present => "Present · in view, any sign",
        GestureHandCondition.NotPresent => "Not present · out of view",
        GestureHandCondition.Indifferent => "Indifferent · ignored",
        _ => condition ?? "Choose a condition"
    };

    private string HandInstruction(string side, string? condition, GestureHandSample hand) => condition switch
    {
        GestureHandCondition.Present => $"{side} hand: keep it in view; any sign counts.",
        GestureHandCondition.NotPresent => $"{side} hand: keep it out of view.",
        GestureHandCondition.Indifferent => $"{side} hand: ignored, whether visible or absent.",
        null => $"Choose a condition for the {side.ToLowerInvariant()} hand.",
        _ when GestureRuntime.ValidTrack(hand) && hand.Sign == condition && float.IsFinite(hand.Confidence) &&
            hand.Confidence >= 0 && hand.Confidence < definition.MinimumConfidence =>
            $"{side} hand: {condition} detected below the {(decimal)definition.MinimumConfidence:0.#####%} minimum.",
        _ => $"{side} hand: show {condition}."
    };

    private void RenderHand(Label label, string name, GestureHandSample? hand, string? condition, bool waitingForNext, bool uncertain)
    {
        if (uncertain && condition is GestureHandCondition.NotPresent or GestureHandCondition.Present)
        {
            label.Text = name + "\nHand side uncertain";
            label.ForeColor = waitingForNext ? Studio.Muted : Color.Khaki;
            return;
        }
        label.Text = HandText(name, hand, condition);
        label.ForeColor = HandColor(hand, condition, waitingForNext);
    }

    private string HandText(string name, GestureHandSample? hand, string? condition)
    {
        if (hand is null) return name + "\nNo fresh frame";
        if (condition == GestureHandCondition.Indifferent) return name + (hand.Visible ? "\nIgnored · visible" : "\nIgnored · absent");
        if (condition == GestureHandCondition.NotPresent) return name + (hand.Visible ? "\nPresent\nKeep out of view" : "\nNot present ✓");
        if (condition == GestureHandCondition.Present)
            return name + (GestureRuntime.ValidTrack(hand) ? "\nPresent ✓" + (hand.Sign is null ? "" : " · " + hand.Sign) : "\nNot in view\nShow this hand");
        if (!hand.Visible) return name + "\nNot seen";
        if (hand.Sign is null) return name + "\nSign unclear";
        string text = $"{name}\n{hand.Sign}";
        if (!float.IsFinite(hand.Confidence) || hand.Confidence is < 0 or > 1) return text;
        // Keep a borderline miss from rounding up to the displayed minimum.
        decimal minimum = (decimal)definition.MinimumConfidence;
        string source = hand.LandmarkCorroborated ? "\nShape + model" : "";
        if (hand.Sign == condition && hand.Confidence < definition.MinimumConfidence &&
            decimal.Round((decimal)hand.Confidence * 100, 1) >= minimum * 100)
            return $"{text} · <{minimum:0.#####%}{source}";
        return $"{text} · {hand.Confidence:P1}{source}";
    }

    private Color HandColor(GestureHandSample? hand, string? expectedCondition, bool waitingForNext) =>
        hand is null || expectedCondition == GestureHandCondition.Indifferent ? Studio.Muted :
        GestureHandCondition.Matches(hand, expectedCondition, definition.MinimumConfidence) ? Color.LightGreen :
        waitingForNext ? Studio.Muted : Color.Khaki;
    protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
}

internal sealed class GestureActionPreview : Control
{
    private GestureDesktopAction action;
    private GestureFrame? origin;
    private GestureCompletion? heldCompletion;
    private float offsetX, offsetY;
    internal GestureActionPreview()
    {
        DoubleBuffered = true; BackColor = Studio.Pane; ForeColor = Studio.Text;
        AccessibleName = "Practice sample window";
    }
    internal void Reset() { action = GestureDesktopAction.None; origin = null; heldCompletion = null; offsetX = offsetY = 0; Invalidate(); }
    /// <summary>The sample window shows a completed action (closed, maximized, minimized, moved…).</summary>
    internal bool ShowsResult => action != GestureDesktopAction.None;
    /// <summary>Shows the sample window again for the next attempt; repaints only when it changes.</summary>
    internal void Restore() { if (ShowsResult) Reset(); }
    internal void Complete(GestureDesktopAction value, GestureFrame? frame, GestureCompletion? completion = null)
    {
        action = value; origin = frame;
        heldCompletion = completion ?? (frame is null ? null : new GestureCompletion(Guid.NewGuid(), Guid.Empty, "Practice", value,
            Guid.Empty, frame.Left.Sign ?? GestureHandCondition.NotPresent, frame.Right.Sign ?? GestureHandCondition.NotPresent,
            frame.Left.TrackId, frame.Right.TrackId));
        offsetX = offsetY = 0; Invalidate();
    }
    internal void Follow(GestureFrame? frame)
    {
        if (action != GestureDesktopAction.MoveWindow || origin is null || heldCompletion is null) return;
        if (frame is null || frame.Mirror != origin.Mirror || !GestureMotion.MatchesCompletion(heldCompletion, frame) ||
            !GestureMotion.TryCenter(origin, heldCompletion.LeftSign, heldCompletion.RightSign, out var initial) ||
            !GestureMotion.TryCenter(frame, heldCompletion.LeftSign, heldCompletion.RightSign, out var current))
        { origin = null; return; }
        offsetX = current.X - initial.X;
        offsetY = current.Y - initial.Y;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var area = Rectangle.Inflate(ClientRectangle, -12, -12);
        if (area.Width < 50 || area.Height < 50) return;
        var window = action == GestureDesktopAction.MaximizeWindow ? area :
            new Rectangle(area.X + area.Width / 5, area.Y + area.Height / 5, area.Width * 3 / 5, area.Height * 3 / 5);
        window.Offset((int)(offsetX * area.Width), (int)(offsetY * area.Height));
        window.X = Math.Clamp(window.X, area.Left, Math.Max(area.Left, area.Right - window.Width));
        window.Y = Math.Clamp(window.Y, area.Top, Math.Max(area.Top, area.Bottom - window.Height));
        string title = "Sample window";
        if (action == GestureDesktopAction.CloseWindow) { title = "Sample window closed ✓"; window = area; }
        else if (action == GestureDesktopAction.MinimizeWindow) { title = "Minimized ✓"; window = new Rectangle(area.Left, area.Bottom - 32, area.Width / 2, 32); }
        else if (action == GestureDesktopAction.OpenStart) { title = "Start menu opened ✓"; window = area; }
        using var fill = new SolidBrush(action == GestureDesktopAction.CloseWindow ? Studio.Pane : Studio.Raised);
        using var line = new Pen(Studio.Accent, 2);
        e.Graphics.FillRectangle(fill, window); e.Graphics.DrawRectangle(line, window);
        TextRenderer.DrawText(e.Graphics, title, Studio.Strong, window, Studio.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
    }
}
