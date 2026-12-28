// Tlachihuani — Angela López Mendoza · XAIHT
using HandGI.App;
using HandGI.Core.Gestures;
using HandGI.Core.Util;
using static DesktopChecks;

// The Try it page's Last signs list. HandSignWatch first, frame by frame: every sign and hand condition for
// each hand, never Indifferent, one line per settled change, and no line for flickers, for the frames between
// two signs or for a hand that wavers. Then the window itself, camera off: frames made here go to the gesture
// coordinator the way the camera's frames do, the window reads them on its own timer and draws them with the
// signs' pictures, and Shoter photographs the page.
internal static class HandSignListChecks
{
    private const long FrameMilliseconds = 33;
    // Test-only: an open hand with the thumb apart from the index, which is also an open claw.
    private const string OpenClaw = "Open hand, thumb apart";

    internal static void Run(AppController app)
    {
        EveryConditionForEachHand();
        OneLinePerSettledChange();
        FlickersAndWavering();
        UncertainHandsAndNewSessions();
        TryPage(app);
    }

    // A hand as the gesture coordinator samples it. Null and Not present are out of view; Present is a hand in
    // view with no sign.
    private static GestureHandSample Hand(string? shows, long track) => shows switch
    {
        null or GestureHandCondition.NotPresent => new(false, 0, null, 0, 0, 0),
        GestureHandCondition.Present => new(true, track, null, 0, .5f, .5f),
        GestureHandCondition.ClawOpen => new(true, track, null, 0, .5f, .5f) { ClawOpen = true, ClawOpenHeld = true, PinchRatio = .5f },
        GestureHandCondition.FrontLeftFrame or GestureHandCondition.BackLeftFrame or GestureHandCondition.FrontRightFrame or GestureHandCondition.BackRightFrame =>
            new(true, track, null, 0, .5f, .5f) { Corner = GestureHandCondition.Corner(shows), CornerHeld = GestureHandCondition.Corner(shows), Framing = true },
        GestureHandCondition.ClawClosed => new(true, track, null, 0, .5f, .5f) { ClawClosed = true, ClawClosedHeld = true, PinchRatio = .1f },
        GestureHandCondition.LeftSideHand or GestureHandCondition.RightSideHand =>
            new(true, track, shows, 1f, .5f, .5f) { Upright = true },
        _ when GestureHandCondition.IsPalmDirection(shows) =>
            AppController.Sample(GestureRuntimeChecks.ObservedPalm(shows)) with { TrackId = track },
        OpenClaw => new(true, track, "Open hand", .9f, .5f, .5f)
        {
            OpenShape = true, NamedSign = "Open hand", NamedScore = .9f, ClawOpen = true, ClawOpenHeld = true, PinchRatio = .6f,
        },
        _ => new(true, track, shows, .9f, .5f, .5f)
        {
            NamedSign = shows, NamedScore = .9f, OpenShape = shows == "Open hand",
            FistShape = shows is "Closed fist" or "Thumb up" or "Thumb down",
        },
    };

    // Frames at the camera's pace for both hands, and the lines the watch writes.
    private sealed class Script(long start = 1_000_000)
    {
        private readonly HandSignWatch watch = new();
        private long sequence, now = start;
        internal readonly List<(long At, HandSignWatch.Change Change)> Lines = [];
        internal long Now => now;

        internal Script Show(int milliseconds, string? left, string? right, bool uncertain = false)
        {
            for (long end = now + milliseconds; now < end; now += FrameMilliseconds)
                Read(new GestureFrame(++sequence, now, Hand(left, 11), Hand(right, 22), HandPresenceUncertain: uncertain));
            return this;
        }

        // One hand changes its reading every frame; the other stays out of view.
        internal Script Waver(int milliseconds, string first, string second, bool leftHand)
        {
            bool turn = false;
            for (long end = now + milliseconds; now < end; now += FrameMilliseconds, turn = !turn)
            {
                string shows = turn ? second : first;
                Read(new GestureFrame(++sequence, now, Hand(leftHand ? shows : null, 11), Hand(leftHand ? null : shows, 22)));
            }
            return this;
        }

        internal Script Off()
        {
            watch.Observe(null);
            return this;
        }

        internal Script Restart(long at)
        {
            now = at;
            return this;
        }

        private void Read(GestureFrame frame)
        {
            foreach (var change in watch.Observe(frame)) Lines.Add((frame.TimestampMilliseconds, change));
        }

        internal string Text => Lines.Count == 0 ? "(no lines)"
            : string.Join(" | ", Lines.Select(line => $"{line.Change.Hand}: {line.Change.Shows}"));
    }

    private static Script Show(Script script, int milliseconds, string shows, bool leftHand) =>
        script.Show(milliseconds, leftHand ? shows : null, leftHand ? null : shows);

    // Every condition a stage can ask of a hand, except Indifferent, is listed once for either hand, under that
    // hand's name. An open hand with the thumb apart shows two signs, listed together on one line.
    private static void EveryConditionForEachHand()
    {
        var listed = new HashSet<string>();
        foreach (string condition in GestureStateMachine.HandConditions)
        {
            if (condition == GestureHandCondition.Indifferent) continue;
            foreach (bool leftHand in new[] { true, false })
            {
                // Frames, tilts, side hands and palm directions belong to their named hand.
                if (!GestureHandCondition.Suits(condition, !leftHand)) continue;
                string hand = leftHand ? "Left hand" : "Right hand";
                var script = new Script();
                // A hand counts as out of view until it is first seen, so Not present is listed when a seen hand leaves.
                bool absent = condition == GestureHandCondition.NotPresent;
                if (absent) Show(script, 1000, GestureHandCondition.Present, leftHand);
                Show(script, 1000, condition, leftHand);
                var last = script.Lines.Count > 0 ? script.Lines[^1].Change : null;
                Check(script.Lines.Count == (absent ? 2 : 1) && script.Lines.All(line => line.Change.Hand == hand) &&
                    last is not null && last.Conditions.SequenceEqual(new[] { condition }),
                    $"{hand} showing {condition} is listed once ({script.Text})");
                foreach (var line in script.Lines) listed.UnionWith(line.Change.Conditions);
            }
        }
        var expected = GestureStateMachine.HandConditions.Where(condition => condition != GestureHandCondition.Indifferent);
        Check(listed.SetEquals(expected), "Every sign, Present and Not present can be listed, and Indifferent never is: " + string.Join(", ", listed));
        var both = new Script().Show(1000, OpenClaw, null);
        Check(both.Text == "Left hand: Open hand  +  Claw open",
            $"An open hand with the thumb apart is listed as Open hand + Claw open, on one line ({both.Text})");
    }

    // No flood: one line per settled change, written when the change has settled and not before.
    private static void OneLinePerSettledChange()
    {
        var resting = new Script().Show(10_000, null, GestureHandCondition.Present);
        Check(resting.Text == "Right hand: Present", $"A hand in view with no sign for 10 s is listed once, as Present ({resting.Text})");
        var held = new Script().Show(10_000, "Thumb up", null);
        Check(held.Text == "Left hand: Thumb up", $"A sign held for 10 s is listed once ({held.Text})");
        var moving = new Script().Show(600, null, "Open hand").Show(250, null, GestureHandCondition.Present).Show(600, null, "Closed fist")
            .Show(250, null, GestureHandCondition.Present).Show(600, null, "Thumb up");
        Check(moving.Text == "Right hand: Open hand | Right hand: Closed fist | Right hand: Thumb up",
            $"Moving from sign to sign lists each sign, not the frames between them ({moving.Text})");
        var leaving = new Script().Show(1000, null, GestureHandCondition.Present).Show(200, null, null)
            .Show(1000, null, GestureHandCondition.Present).Show(1000, null, null);
        Check(leaving.Text == "Right hand: Present | Right hand: Not present",
            $"A hand that blinks out of tracking for 200 ms is not listed as gone; a hand that leaves is ({leaving.Text})");
        var two = new Script().Show(1000, "Peace and love", GestureHandCondition.ClawClosed);
        Check(two.Lines.Count == 2 && two.Text.Contains("Left hand: Peace and love") && two.Text.Contains("Right hand: Claw closed"),
            $"Both hands are listed, each with its own sign ({two.Text})");
        foreach (var (shows, settle) in new[] { ("Thumb down", HandSignWatch.SignMilliseconds), (GestureHandCondition.Present, HandSignWatch.PresentMilliseconds) })
        {
            long at = new Script(0).Show(2000, null, shows).Lines.Single().At;
            Check(at >= settle && at < settle + 2 * FrameMilliseconds, $"{shows} is listed after {settle} ms of showing, not before ({at} ms)");
        }
        var gone = new Script(0).Show(2000, null, GestureHandCondition.Present);
        long leftAt = gone.Now;
        long goneAfter = gone.Show(2000, null, null).Lines[^1].At - leftAt;
        Check(goneAfter >= HandSignWatch.AbsentMilliseconds && goneAfter < HandSignWatch.AbsentMilliseconds + 2 * FrameMilliseconds,
            $"A hand is listed as Not present after {HandSignWatch.AbsentMilliseconds} ms out of view ({goneAfter} ms)");
    }

    // Flickers, brief signs and a wavering hand add no lines.
    private static void FlickersAndWavering()
    {
        var dropping = new Script();
        for (int i = 0; i < 5; i++) dropping.Show(300, null, "Thumb up").Show(100, null, GestureHandCondition.Present);
        Check(dropping.Text == "Right hand: Thumb up",
            $"A held sign that the classifier loses for 100 ms every 400 ms is listed once ({dropping.Text})");
        var brief = new Script().Show(1000, null, GestureHandCondition.Present).Show(200, null, "Closed fist")
            .Show(1000, null, GestureHandCondition.Present);
        Check(brief.Text == "Right hand: Present", $"A sign shown for only 200 ms is not listed ({brief.Text})");
        var wavering = new Script().Show(1000, "Thumb up", null).Waver(5000, "Thumb up", "Closed fist", leftHand: true);
        Check(wavering.Text == "Left hand: Thumb up", $"A hand wavering between two signs frame by frame for 5 s adds no lines ({wavering.Text})");
        var settling = new Script().Show(1000, "Thumb up", null).Waver(3000, "Thumb up", "Closed fist", leftHand: true)
            .Show(1000, "Closed fist", null);
        Check(settling.Text == "Left hand: Thumb up | Left hand: Closed fist",
            $"When the wavering hand settles on one sign, that sign is listed ({settling.Text})");
        var claw = new Script().Show(1000, null, OpenClaw).Waver(3000, OpenClaw, "Open hand", leftHand: false);
        Check(claw.Text == "Right hand: Open hand  +  Claw open",
            $"An open claw whose thumb gap flickers adds no lines ({claw.Text})");
    }

    // A hand the tracker could not assign is not gone; a frame is read once; a new camera session starts afresh.
    private static void UncertainHandsAndNewSessions()
    {
        var uncertain = new Script().Show(1000, null, GestureHandCondition.Present).Show(2000, null, null, uncertain: true);
        Check(uncertain.Text == "Right hand: Present",
            $"A hand whose side the tracker could not assign is not listed as gone ({uncertain.Text})");
        var watch = new HandSignWatch();
        var frame = new GestureFrame(1, 5_000, Hand("Thumb up", 11), Hand(null, 0));
        int lines = 0;
        for (int i = 0; i < 100; i++) lines += watch.Observe(frame).Count;
        Check(lines == 0, "The same camera frame, read 100 times, does not settle a sign");
        var session = new Script(9_000_000).Show(1000, null, "Open hand").Off().Restart(1_000).Show(1000, null, "Open hand");
        Check(session.Text == "Right hand: Open hand | Right hand: Open hand",
            $"After the camera is turned off and on, what each hand shows is listed again ({session.Text})");
        var jump = new Script(9_000_000).Show(200, null, "Closed fist").Restart(1_000).Show(1000, null, "Closed fist");
        Check(jump.Text == "Right hand: Closed fist",
            $"A camera clock that starts again lower forgets what was forming and still lists the sign ({jump.Text})");
    }

    // The window, camera off. Each frame goes to the gesture coordinator as a camera frame does; the window's own
    // timer reads it, lists what each hand shows and draws the lines with the signs' pictures. Shoter photographs it.
    private static void TryPage(AppController app)
    {
        using var settings = new SettingsForm(new CameraOffHost(app));
        settings.Show();
        TakeForeground(settings);
        settings.ShowPage("try");
        Pump(300);
        var list = All(settings).OfType<ListBox>().Single(box => box.AccessibleName == "Last signs HandGI saw");
        Check(list.DrawMode == DrawMode.OwnerDrawFixed && list.ItemHeight == list.LogicalToDeviceUnits(28),
            $"The Last signs list draws its lines, {list.ItemHeight} px high at {list.DeviceDpi} DPI");
        string?[][] steps =
        [
            [GestureHandCondition.Present, GestureHandCondition.Present],
            ["Peace and love", OpenClaw],
            ["Thumb down", GestureHandCondition.ClawClosed],
            ["Closed fist", "Thumb up"],
            [GestureHandCondition.LeftSideHand, GestureHandCondition.RightSideHand],
            [null, GestureHandCondition.ClawOpen],
        ];
        long sequence = 0, now = QpcClock.Now100ns() / 10_000;
        void ShowPair(string? left, string? right)
        {
            for (long end = now + 1000; now < end; now += FrameMilliseconds)
            {
                app.ProcessGestureFrame(new GestureFrame(++sequence, now, Hand(left, 11), Hand(right, 22)), now, armed: false);
                Pump(34);
            }
        }
        foreach (var step in steps) ShowPair(step[0], step[1]);
        var lines = list.Items.Cast<SettingsForm.SeenLine>().ToList();
        string seen = string.Join(" | ", lines.Select(line => line.ToString()[12..]));
        string[] expected =
        [
            "Left hand  ·  Present", "Right hand  ·  Present", "Left hand  ·  Peace and love", "Right hand  ·  Open hand  +  Claw open",
            "Left hand  ·  Thumb down", "Right hand  ·  Claw closed", "Left hand  ·  Closed fist", "Right hand  ·  Thumb up",
            "Left hand  ·  Left-side Hand", "Right hand  ·  Right-side Hand",
            "Left hand  ·  Not present", "Right hand  ·  Claw open",
        ];
        Check(lines.Count == expected.Length && lines.Select(line => line.ToString()[12..]).ToHashSet().SetEquals(expected),
            $"The window lists every sign, Present and Not present for both hands, once each ({seen})");
        Check(lines.All(line => line.Hand.Length > 0 && line.Pictures.SequenceEqual(line.Text.Split("  +  ")) &&
            line.LeftHand == (line.Hand == "Left hand")), "Each line names its hand and draws the picture of every sign it shows");
        Check(lines.All(line => !line.Text.Contains(GestureHandCondition.Indifferent, StringComparison.Ordinal)), "No line says Indifferent");

        int thumb = -1;
        var classes = app.Profile.Classes;
        for (int i = 0; i < classes.Count; i++)
            if (classes[i].IsReadyMade && classes[i].Name == "Thumb up") thumb = i;
        Check(thumb >= 0, "The profile has the built-in Thumb up");
        int before = list.Items.Count;
        settings.OnGesture(new GestureEvent(GestureEventKind.Started, thumb, "Thumb up", GestureAction.VolumeUp, "Turns the volume up",
            0, true, 0, DateTime.Now));
        Check(list.Items.Count == before, "The volume sign adds no second 'seen' line: the hand's line already lists Thumb up");
        settings.OnGesture(new GestureEvent(GestureEventKind.Action, thumb, "Thumb up", GestureAction.VolumeUp, "Turns the volume up",
            0, true, 0, DateTime.Now));
        var action = (SettingsForm.SeenLine)list.Items[0];
        Check(list.Items.Count == before + 1 && action.Text == "Thumb up  ·  would do: Turns the volume up (hand control paused)" &&
            action.Pictures.SequenceEqual(new[] { "Thumb up" }), $"What a volume sign would do is listed, with its picture ({action})");

        int taught = app.Profile.MineIndices.First();
        settings.OnGesture(new GestureEvent(GestureEventKind.Started, taught, classes[taught].Name, classes[taught].Action, "",
            0, true, 0, DateTime.Now));
        var learned = (SettingsForm.SeenLine)list.Items[0];
        Check(learned.Pictures.SequenceEqual(new[] { SignIcons.Taught }) && learned.ToString().Contains(classes[taught].Name),
            "A taught sign uses the same star drawing as Statics and keeps its readable name");

        // Four palm turns fill the newest rows and push the oldest observations out of the 14-line list.
        ShowPair(GestureHandCondition.LeftPalmUp, GestureHandCondition.RightPalmDown);
        ShowPair(GestureHandCondition.LeftPalmDown, GestureHandCondition.RightPalmUp);
        var palms = list.Items.Cast<SettingsForm.SeenLine>().Take(4).ToArray();
        Check(list.Items.Count == 14 && palms.Select(line => line.ToString()[12..]).ToHashSet().SetEquals([
            "Left hand  ·  Left-Palm-Up Hand", "Right hand  ·  Right-Palm-Down Hand",
            "Left hand  ·  Left-Palm-Down Hand", "Right hand  ·  Right-Palm-Up Hand"
        ]) && palms.All(line => line.Pictures.SequenceEqual([line.Text]) && line.LeftHand == (line.Hand == "Left hand")),
            "The four palm directions each appear once with the correct hand and picture");

        TakeForeground(settings);
        Pump(300);
        Check(GetForegroundWindow() == settings.Handle && settings.Visible, "The Try it page is in front for its photo");
        Photo("handgi-try-last-signs");
        settings.Close();
        Pump(100);
    }

    private static void Check(bool passed, string label)
    {
        if (!passed) throw new InvalidOperationException("FAIL " + label);
        Console.WriteLine("PASS " + label);
    }

    private sealed class CameraOffHost(AppController app) : IHandGIHost
    {
        public AppController App => app;
        public bool HandControlOn => false;
        public bool Starting => false;
        public string ProblemText => "";
        public void SetHandControl(bool on, string source) { }
        public Task StartCameraAsync() => Task.CompletedTask;
        public Task StopCameraAsync() => Task.CompletedTask;
        public void ShowExpert() { }
    }
}
