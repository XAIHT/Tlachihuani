// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (live feedback is repainted from the camera report; actions are logged by the coordinator)
using HandGI.App.Controls;
using HandGI.Core.Engine;
using HandGI.Core.Vision;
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
        string guidance = "Practice changes only the sample window above.\nFollow each hand condition and hold briefly.";
        if (GestureLibrary.ModifierFor(definition.Action) != GestureModifier.None)
            guidance = $"Practice simulates {GestureLibrary.Describe(definition.Action)}. No keys are sent.\n" +
                (definition.Sequence.States.Any(stage => stage.HasModifier)
                    ? "Release the locked hand to let go of the key."
                    : "Each complete gesture presses the shortcut once.");
        var hint = Studio.Label(guidance, Studio.Small, Studio.Muted);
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
        if (running)
        {
            ShowCompletions();
            RenderRecognition(result, frame, fresh, nextLeft, nextRight);
        }
        else
        {
            RenderProgress(result);
            expected.Text = NextStage(first, nextLeft, nextRight);
        }
    }

    /// <summary>
    /// Performs every gesture finished since the last drawing on the sample window. The newest result tells
    /// only about the newest camera frame, and often a frame or two follow the one that finished the gesture.
    /// </summary>
    internal void ShowCompletions()
    {
        while (app.TakePracticeCompletion() is { } done) ShowCompletion(done.Completion, done.Frame);
    }

    private void ShowCompletion(GestureCompletion completion, GestureFrame? frame)
    {
        if (completion.Token == shownCompletion) return;
        shownCompletion = completion.Token;
        successUntil = Environment.TickCount64 + 1800;
        demo.Complete(definition.Action, frame, completion);
        app.Log.Info($"Practice {completion.Name}: recognized; the sample window shows \"{demo.Title}\". Finish L={completion.LeftSign}, R={completion.RightSign}.");
    }

    internal void RenderRecognition(GestureRuntimeResult result, GestureFrame? frame, bool fresh, string? nextLeft, string? nextRight)
    {
        RenderProgress(result);
        bool waitingForNext = result.Status == GestureRuntimeStatus.Progress && result.MatchCount > 0;
        bool uncertain = fresh && frame?.HandPresenceUncertain == true;
        var stage = definition.Sequence.States.FirstOrDefault(s => s.Id == (result.ExpectedStateId ?? definition.Sequence.StartStateId));
        expected.Text = NextStage(stage, nextLeft, nextRight);
        float leftThreshold = stage?.LeftMotion.Confidence(definition.MinimumConfidence) ?? definition.MinimumConfidence;
        float rightThreshold = stage?.RightMotion.Confidence(definition.MinimumConfidence) ?? definition.MinimumConfidence;
        RenderHand(left, "LEFT HAND", fresh ? frame?.Left : null, nextLeft, waitingForNext, uncertain, leftThreshold);
        RenderHand(right, "RIGHT HAND", fresh ? frame?.Right : null, nextRight, waitingForNext, uncertain, rightThreshold);
        if (result.Completion is { } completion) ShowCompletion(completion, frame);
        if (result.Status is GestureRuntimeStatus.Holding or GestureRuntimeStatus.Progress or GestureRuntimeStatus.Cancelled)
        {
            successUntil = 0; // A new attempt or timeout must replace the previous success banner immediately.
            // It also brings the sample window back, so the next success has a window to act on. Present alone is
            // not an attempt (its timer has not started): any hand in view meets it, so it would take the result
            // away while the user is still looking at it.
            if (result.Status == GestureRuntimeStatus.Cancelled || result.RemainingMilliseconds is not null) demo.Restore();
        }
        bool success = Environment.TickCount64 < successUntil || result.Status == GestureRuntimeStatus.Correct;
        bool mismatch = !success && fresh && result.Status == GestureRuntimeStatus.Idle && frame is not null &&
            !GestureHandCondition.Matches(frame, nextLeft, nextRight, leftThreshold, rightThreshold);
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
            mismatch ? $"{HandInstruction("Left", nextLeft, frame!.Left, leftThreshold)} {HandInstruction("Right", nextRight, frame.Right, rightThreshold)}" :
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

    private static string NextStage(GestureState? stage, string? left, string? right)
    {
        string key = stage is not { HasModifier: true } ? ""
            : stage.LeftModifier != GestureModifier.None ? $" · Left holds {stage.LeftModifier}" : $" · Right holds {stage.RightModifier}";
        return $"NEXT STAGE{key}\nLeft: {ExpectedText(left)}\nRight: {ExpectedText(right)}";
    }

    private static string ExpectedText(string? condition) => condition switch
    {
        GestureHandCondition.Present => "Present · in view, any sign",
        GestureHandCondition.NotPresent => "Not present · out of view",
        GestureHandCondition.Indifferent => "Indifferent · ignored",
        GestureHandCondition.ClawOpen => "Claw open · thumb apart from the index tip",
        GestureHandCondition.ClawClosed => "Claw closed · thumb tip on the index tip",
        _ => condition ?? "Choose a condition"
    };

    private string HandInstruction(string side, string? condition, GestureHandSample hand, float threshold) => condition switch
    {
        GestureHandCondition.Present => $"{side} hand: keep it in view; any sign counts.",
        GestureHandCondition.NotPresent => $"{side} hand: keep it out of view.",
        GestureHandCondition.Indifferent => $"{side} hand: ignored, whether visible or absent.",
        null => $"Choose a condition for the {side.ToLowerInvariant()} hand.",
        GestureHandCondition.ClawOpen => $"{side} hand: open the claw — thumb apart from the index fingertip, other fingers up.",
        GestureHandCondition.ClawClosed => $"{side} hand: close the claw — touch your thumb tip to your index fingertip, other fingers up.",
        _ when GestureHandCondition.Corner(condition) != WindowCorner.None => $"{condition}: {char.ToLowerInvariant(GestureHandCondition.Hint(condition)[0])}{GestureHandCondition.Hint(condition)[1..]}",
        _ when GestureRuntime.ValidTrack(hand) && hand.Sign == condition && float.IsFinite(hand.Confidence) &&
            hand.Confidence >= 0 && hand.Confidence < threshold =>
            $"{side} hand: {condition} detected below the {(decimal)threshold:0.#####%} minimum.",
        _ when GestureHandCondition.IsMeasuredPose(condition) => $"{side} hand · {SignIcons.Describe(condition)}.",
        "Open hand" or GestureHandCondition.BackOfHand when GestureHandCondition.IsMeasuredPose(hand.Sign) =>
            $"{side} hand · {GestureHandCondition.Hint(condition)}",
        _ => $"{side} hand: show {condition}."
    };

    private void RenderHand(Label label, string name, GestureHandSample? hand, string? condition, bool waitingForNext, bool uncertain, float threshold)
    {
        if (uncertain && condition is GestureHandCondition.NotPresent or GestureHandCondition.Present)
        {
            label.Text = name + "\nHand side uncertain";
            label.ForeColor = waitingForNext ? Studio.Muted : Color.Khaki;
            return;
        }
        label.Text = HandText(name, hand, condition, threshold);
        label.ForeColor = HandColor(hand, condition, waitingForNext, threshold);
    }

    private string HandText(string name, GestureHandSample? hand, string? condition, float threshold)
    {
        if (hand is null) return name + "\nNo fresh frame";
        if (condition == GestureHandCondition.Indifferent) return name + (hand.Visible ? "\nIgnored · visible" : "\nIgnored · absent");
        if (condition == GestureHandCondition.NotPresent) return name + (hand.Visible ? "\nPresent\nKeep out of view" : "\nNot present ✓");
        // The card already names the hand. Leave room for the measured pose at minimum width.
        string? pose = hand.Sign switch
        {
            GestureHandCondition.LeftTiltedPalm or GestureHandCondition.RightTiltedPalm => "Tilted palm",
            GestureHandCondition.LeftTiltedBack or GestureHandCondition.RightTiltedBack => "Tilted back",
            GestureHandCondition.LeftSideHand or GestureHandCondition.RightSideHand => "Side hand",
            _ => hand.Sign
        };
        if (condition == GestureHandCondition.Present)
            return name + (GestureRuntime.ValidTrack(hand) ? "\nPresent ✓" + (pose is null ? "" : " · " + pose) : "\nNot in view\nShow this hand");
        if (!hand.Visible) return name + "\nNot seen";
        // The hand frames are measured from the index finger, the thumb and the side the hand shows.
        if (GestureHandCondition.Corner(condition) != WindowCorner.None)
            return name + (hand.Corner == WindowCorner.None ? "\nFrame unclear" : $"\nFrame · {GestureHandCondition.CornerName(hand.Corner)} corner");
        if (GestureHandCondition.IsClaw(condition))
        {
            // The claws are measured from the hand's landmarks (thumb-to-index gap), not by the sign model.
            string claw = hand.ClawClosed ? "Claw closed" : hand.ClawOpen ? "Claw open" : "Claw unclear";
            return $"{name}\n{claw}" + (float.IsFinite(hand.PinchRatio) ? $" · gap {hand.PinchRatio:0.00}" : "");
        }
        if (hand.Sign is null) return name + "\nSign unclear";
        if (GestureHandCondition.IsMeasuredPose(hand.Sign)) return $"{name}\n{pose}\nHand shape";
        string text = $"{name}\n{hand.Sign}";
        if (!float.IsFinite(hand.Confidence) || hand.Confidence is < 0 or > 1) return text;
        // Keep a borderline miss from rounding up to the displayed minimum.
        decimal minimum = (decimal)threshold;
        string source = hand.LandmarkCorroborated ? "\nShape + model" : "";
        if (hand.Sign == condition && hand.Confidence < threshold &&
            decimal.Round((decimal)hand.Confidence * 100, 1) >= minimum * 100)
            return $"{text} · <{minimum:0.#####%}{source}";
        return $"{text} · {hand.Confidence:P1}{source}";
    }

    private Color HandColor(GestureHandSample? hand, string? expectedCondition, bool waitingForNext, float threshold) =>
        hand is null || expectedCondition == GestureHandCondition.Indifferent ? Studio.Muted :
        GestureHandCondition.Matches(hand, expectedCondition, threshold) ? Color.LightGreen :
        waitingForNext ? Studio.Muted : Color.Khaki;
    protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
}

internal sealed class GestureActionPreview : Control
{
    private GestureDesktopAction action;
    private bool completed;
    private GestureFrame? origin;
    private GestureCompletion? heldCompletion;
    private float offsetX, offsetY;
    // A locked Move window or Resize window: the same grip tracking as the real grab, drawn with the same lock shape.
    private GrabTracker? grab;
    private GrabIndicator.Look look = GrabIndicator.Look.Hidden;
    private long lookSince;
    // The same camera-to-screen map as a real window, with the practice area as the screen (area units):
    // the sample window starts a fifth of the way in and is three fifths of the area.
    private const double SampleStart = .2, SampleSize = .6;
    private CameraView? camera;
    // Two locked hand frames: the sample window held by two opposite corners, moved and resized by the real grip.
    private CornerGrip? corners;
    private (WindowCorner Left, WindowCorner Right) heldCorners;
    private Edges? stretched;
    private CameraView? secondCamera;
    private Rectangle display;
    internal GestureActionPreview()
    {
        DoubleBuffered = true; BackColor = Studio.Pane; ForeColor = Studio.Text;
        AccessibleName = "Practice sample window";
    }
    internal void Reset()
    {
        action = GestureDesktopAction.None; completed = false; origin = null; heldCompletion = null; offsetX = offsetY = 0;
        camera = secondCamera = null;
        corners = null; stretched = null;
        grab = null; look = GrabIndicator.Look.Hidden; Invalidate();
    }
    /// <summary>The sample window shows a completed gesture (closed, maximized, minimized, moved…).</summary>
    internal bool ShowsResult => completed;
    /// <summary>What the sample window says: its own name, or what the completed gesture did to it.</summary>
    internal string Title => !completed ? "Sample window" : action switch
    {
        GestureDesktopAction.CloseWindow => "Sample window closed ✓",
        GestureDesktopAction.MinimizeWindow => "Minimized ✓",
        GestureDesktopAction.MaximizeWindow => "Maximized ✓",
        GestureDesktopAction.RestoreWindow => "Restored ✓",
        GestureDesktopAction.OpenStart => "Start menu opened ✓",
        GestureDesktopAction.PageUp => "Page Up pressed ✓",
        GestureDesktopAction.PageDown => "Page Down pressed ✓",
        GestureDesktopAction.AltTab or GestureDesktopAction.CtrlTab => heldCompletion switch
        {
            { ModifierOnly: true } => $"{GestureLibrary.ModifierFor(action)} held ✓",
            { HasModifier: true } => $"{GestureLibrary.Describe(action)} ✓ · {GestureLibrary.ModifierFor(action)} held",
            _ => $"{GestureLibrary.Describe(action)} pressed ✓"
        },
        GestureDesktopAction.MoveWindow when heldCompletion?.Holds != true =>
            origin is null ? "Moved ✓" : "Moving ✓ · keep the sign and move your hand",
        GestureDesktopAction.ResizeWindow when !Holding => "Resized ✓",
        GestureDesktopAction.MoveWindow or GestureDesktopAction.ResizeWindow => !Holding ? "Placed ✓" : look switch
        {
            GrabIndicator.Look.Slipping => "Letting go…",
            GrabIndicator.Look.Lost when camera is { Exited: not CameraEdge.None } || secondCamera is { Exited: not CameraEdge.None } =>
                "Your hand left the camera · bring it back",
            GrabIndicator.Look.Lost => "Waiting for " + (corners?.Waiting ?? "your hand"),
            _ when corners is not null => "Held by two corners · move, spread or close your hands",
            _ => "Held · move your hand, then let go",
        },
        _ => "Recognized ✓ · no action assigned",
    };
    /// <summary>The sample window is held by a locked sign (Practice of a grab).</summary>
    internal bool Holding => grab is not null || corners is not null;
    internal GrabIndicator.Look GripLook => look;
    /// <summary>What the camera map on the sample window shows now; null when there is no map.</summary>
    internal CameraView? Camera => camera;
    /// <summary>The sample window's top-left corner in the practice area (0 to 1 each way).</summary>
    internal (double X, double Y) SampleCorner => (Sample.Left, Sample.Top);
    /// <summary>The sample window's edges in the practice area (0 to 1 each way).</summary>
    internal Edges Sample => stretched ?? new(SampleStart + offsetX, SampleStart + offsetY, SampleStart + SampleSize + offsetX, SampleStart + SampleSize + offsetY);
    /// <summary>Shows the sample window again for the next attempt; repaints only when it changes.</summary>
    internal void Restore() { if (ShowsResult && !Holding) Reset(); }
    internal void Complete(GestureDesktopAction value, GestureFrame? frame, GestureCompletion? completion = null)
    {
        action = value; completed = true; origin = frame;
        heldCompletion = completion ?? (frame is null ? null : new GestureCompletion(Guid.NewGuid(), Guid.Empty, "Practice", value,
            Guid.Empty, frame.Left.Sign ?? GestureHandCondition.NotPresent, frame.Right.Sign ?? GestureHandCondition.NotPresent,
            frame.Left.TrackId, frame.Right.TrackId));
        offsetX = offsetY = 0;
        grab = null; corners = null; stretched = null;
        camera = secondCamera = null;
        look = GrabIndicator.Look.Hidden;
        if (value is GestureDesktopAction.MoveWindow or GestureDesktopAction.ResizeWindow && heldCompletion is { Holds: true } locked && frame is not null)
        {
            heldCorners = (GestureHandCondition.Corner(locked.LeftSign), GestureHandCondition.Corner(locked.RightSign));
            display = Screen.FromControl(this).Bounds;
            if (CornerGrip.Fits(locked))
            {
                var grip = new CornerGrip(locked, frame) { DisplayDpi = DeviceDpi };
                if (grip.Anchored)
                {
                    corners = grip;
                    PlaceSample(grip);
                    SetLook(GrabIndicator.Look.Gripping);
                }
                Invalidate();
                return;
            }
            heldCorners = (WindowCorner.UpperLeft, WindowCorner.None);
            var tracker = new GrabTracker(locked, frame) { DisplayDpi = DeviceDpi };
            if (tracker.Anchored)
            {
                grab = tracker;
                PlaceSample(tracker, frame.Timestamp100ns);
                SetLook(GrabIndicator.Look.Gripping);
            }
        }
        Invalidate();
    }

    private void SetLook(GrabIndicator.Look value)
    {
        look = value;
        lookSince = Environment.TickCount64;
    }

    // Follows the practice hand with the grab's own tracker and the same camera-to-screen map as a real
    // window, with the practice area as the screen: held, slipping, lost and released look
    // exactly as they will on a real window.
    private void FollowGrab(GrabTracker tracker, GestureFrame? frame)
    {
        var hold = frame is null ? GrabHold.Lost : tracker.Update(frame);
        if (frame is null || hold == GrabHold.Released)
        {
            grab = null;
            camera = null;
            SetLook(GrabIndicator.Look.Releasing);
            Invalidate();
            return;
        }
        PlaceSample(tracker, frame.Timestamp100ns);
        ShowHold(hold);
    }

    private void PlaceSample(GrabTracker tracker, long time)
    {
        var point = tracker.Mapped;
        if (tracker.State == GrabHold.Held)
        {
            var position = tracker.ScreenPoint(Edges.Of(display), time);
            double x = (position.X - display.Left) / Math.Max(1, display.Width - 1);
            double y = (position.Y - display.Top) / Math.Max(1, display.Height - 1);
            stretched = new Edges(x, y, x + SampleSize, y + SampleSize);
        }
        camera = CameraView.Of(point, tracker.LostEdge);
    }

    private void ShowHold(GrabHold hold)
    {
        var next = hold switch
        {
            GrabHold.Slipping => GrabIndicator.Look.Slipping,
            GrabHold.Lost => GrabIndicator.Look.Lost,
            _ => look == GrabIndicator.Look.Gripping && Environment.TickCount64 - lookSince < GrabIndicator.GripMilliseconds
                ? GrabIndicator.Look.Gripping : GrabIndicator.Look.Held,
        };
        if (next != look) SetLook(next);
        Invalidate();
    }

    // Both hands on two opposite corners: the real grip moves and resizes the sample window, with the practice
    // area as the screen.
    private void FollowCorners(CornerGrip grip, GestureFrame? frame)
    {
        var hold = frame is null ? GrabHold.Lost : grip.Update(frame);
        if (frame is null || hold == GrabHold.Released)
        {
            corners = null;
            camera = secondCamera = null;
            SetLook(GrabIndicator.Look.Releasing);
            Invalidate();
            return;
        }
        PlaceSample(grip);
        ShowHold(hold);
    }

    private void PlaceSample(CornerGrip grip)
    {
        if (grip.State == GrabHold.Held && heldCompletion is { } done)
        {
            var min = WindowGestureActions.ResizeMinimum(done.LeftMotion, done.RightMotion, display.Size, default);
            var bounds = grip.Follow(Edges.Of(display), Edges.Of(display), min, resizable: true);
            stretched = new Edges((bounds.Left - display.Left) / display.Width, (bounds.Top - display.Top) / display.Height,
                (bounds.Right - display.Left) / display.Width, (bounds.Bottom - display.Top) / display.Height);
        }
        camera = grip.Camera(rightHand: false);
        secondCamera = grip.Camera(rightHand: true);
    }

    internal void Follow(GestureFrame? frame)
    {
        if (corners is CornerGrip grip) { FollowCorners(grip, frame); return; }
        if (grab is GrabTracker tracker) { FollowGrab(tracker, frame); return; }
        if (look == GrabIndicator.Look.Releasing)
        {
            if (Environment.TickCount64 - lookSince >= GrabIndicator.ReleaseMilliseconds) look = GrabIndicator.Look.Hidden;
            Invalidate();
        }
        if (action != GestureDesktopAction.MoveWindow || origin is null || heldCompletion is null || heldCompletion.Holds) return;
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
        if (stretched is Edges edges && heldCorners.Right == WindowCorner.None)
        {
            var (x, y) = CameraReach.Move((edges.Left, edges.Top), Edges.Of(area));
            window.Location = new Point((int)Math.Round(x), (int)Math.Round(y));
        }
        else if (stretched is Edges resized)
            window = Rectangle.FromLTRB(area.X + (int)Math.Round(resized.Left * area.Width), area.Y + (int)Math.Round(resized.Top * area.Height),
                area.X + (int)Math.Round(resized.Right * area.Width), area.Y + (int)Math.Round(resized.Bottom * area.Height));
        if (action is GestureDesktopAction.CloseWindow or GestureDesktopAction.OpenStart) window = area;
        else if (action == GestureDesktopAction.MinimizeWindow) window = new Rectangle(area.Left, area.Bottom - 32, area.Width / 2, 32);
        using var fill = new SolidBrush(action == GestureDesktopAction.CloseWindow ? Studio.Pane : Studio.Raised);
        // The result wears the same green as the "your gesture is correct" banner, whatever the action.
        using var line = new Pen(completed ? Color.LightGreen : Studio.Accent, 2);
        var state = e.Graphics.Save();
        e.Graphics.SetClip(area, System.Drawing.Drawing2D.CombineMode.Intersect);
        e.Graphics.FillRectangle(fill, window); e.Graphics.DrawRectangle(line, window);
        TextRenderer.DrawText(e.Graphics, Title, Studio.Strong, window, Studio.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.PreserveGraphicsClipping);
        e.Graphics.Restore(state);
        if (look != GrabIndicator.Look.Hidden && action is GestureDesktopAction.MoveWindow or GestureDesktopAction.ResizeWindow)
        {
            // The lock shape on the sample window's held corner (the top-left one for the claw), exactly as on a real window.
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float scale = DeviceDpi / 96f;
            var style = GrabIndicator.Style(look, Environment.TickCount64 - lookSince);
            bool releasing = look == GrabIndicator.Look.Releasing;
            var first = heldCorners.Left == WindowCorner.None ? WindowCorner.UpperLeft : heldCorners.Left;
            var at = Edges.At(window, first);
            var facing = GrabIndicator.Facing(at, scale, heldCorners.Right == WindowCorner.None ? area : null, first);
            GrabIndicator.DrawGrip(e.Graphics, at, scale, 0, style, releasing ? null : camera, facing);
            if (heldCorners.Right != WindowCorner.None)
                GrabIndicator.DrawGrip(e.Graphics, Edges.At(window, heldCorners.Right), scale, 0, style, releasing ? null : secondCamera, heldCorners.Right);
        }
    }
}
