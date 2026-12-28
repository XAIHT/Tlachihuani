// Tlachihuani — Angela López Mendoza · XAIHT
// These native windows are exercised visibly. The fake host rejects every camera-start request.
using System.Drawing.Imaging;
using System.Security.Cryptography;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Util;
using Tlachihuani.Tray;
using Tlachihuani.Windows;

internal static class GesturePracticeUiChecks
{
    internal static int Run(string destination, string mode)
    {
        string output = Path.GetFullPath(destination);
        string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (output.Equals(profile, StringComparison.OrdinalIgnoreCase) || output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep verification files outside Windows user profiles.");
        if (mode is not ("96dpi" or "desktop")) throw new ArgumentException("Choose 96dpi or desktop.");
        Directory.CreateDirectory(output);
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", Path.Combine(output, "user-data"));
        Exception? failure = null;
        var thread = new Thread(() => { try { Exercise(output, mode); } catch (Exception error) { failure = error; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (failure is not null) { Console.Error.WriteLine(failure); return 1; }
        return File.ReadAllText(Path.Combine(output, "practice-result.txt")).StartsWith("PASS:", StringComparison.Ordinal) ? 0 : 1;
    }

    private static void Exercise(string output, string mode)
    {
        Application.SetHighDpiMode(mode == "96dpi" ? HighDpiMode.DpiUnaware : HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        LogPaths.UseUserLog("handgi-library-practice-checks");
        var app = new AppController(new HandGiLog(null));
        var host = new CameraOffHost(app);
        var sequence = new GestureStateMachine();
        var first = sequence.AddState("Open hand", "Closed fist", 0, 0);
        var last = sequence.AddState("Thumb up", "Closed fist", 0, 112);
        first.IsFinish = false; last.IsFinish = true; sequence.Connect(first.Id, last.Id);
        var item = new GestureDefinition { Name = "Move window", Action = GestureDesktopAction.MoveWindow, Sequence = sequence };
        app.GestureLibrary.Upsert(item);
        for (int index = 1; index <= 53; index++)
            app.GestureLibrary.Upsert(new GestureDefinition { Name = $"Library example {index:00}", Action = GestureDesktopAction.MaximizeWindow, Sequence = sequence.Clone() });
        int checks = 0;
        try
        {
            using var settings = new SettingsForm(host);
            using var begin = new System.Windows.Forms.Timer { Interval = 600 };
            begin.Tick += (_, _) =>
            {
                begin.Stop();
                try
                {
                    var view = All(settings).OfType<GestureLibraryView>().Single();
                    var grid = All(view).OfType<DataGridView>().Single();
                    Check(grid.Rows.Count == 50, "Library renders a bounded 50-row page");
                    All(view).OfType<Button>().Single(button => button.AccessibleName == "Next gestures page").PerformClick();
                    Check(grid.Rows.Count == 4, "Next page exposes the remaining saved gestures");
                    var search = All(view).OfType<TextBox>().Single();
                    search.Text = "Move window";
                    Check(grid.Rows.Count == 1 && grid.Rows[0].Cells[1].Value as string == "Move window", "Search locates a saved gesture across pages");
                    grid.Rows[0].Cells[2].Value = GestureLibrary.Describe(GestureDesktopAction.MaximizeWindow); Application.DoEvents();
                    Check(app.GestureLibrary.Get(item.Id)!.Action == GestureDesktopAction.MaximizeWindow, "Per-row action dropdown persists the selected action");
                    grid.Rows[0].Cells[0].Value = true; Application.DoEvents();
                    Check(app.GestureLibrary.Get(item.Id)!.Enabled, "Per-row On checkbox enables only the selected valid gesture");
                    grid.Rows[0].Cells[0].Value = false; Application.DoEvents();
                    grid.Rows[0].Cells[2].Value = GestureLibrary.Describe(GestureDesktopAction.MoveWindow); Application.DoEvents();
                    Check(!app.GestureLibrary.Get(item.Id)!.Enabled && app.Engine is null, "Per-row Off persists without accessing the camera");
                    Capture(settings, "library-normal.png");
                    Size usual = settings.Size;
                    settings.Size = settings.MinimumSize; Application.DoEvents();
                    Check(grid.Height >= grid.ColumnHeadersHeight + grid.Rows[0].Height, "Minimum settings size keeps at least one library row visible");
                    Check(All(view).OfType<Button>().Where(button => button.Visible).All(button => button.Parent!.ClientRectangle.Contains(button.Bounds)),
                        "Library commands fit their rows at minimum width");
                    Capture(settings, "library-minimum.png");
                    settings.Size = usual; Application.DoEvents();
                    GesturePracticeForm? seen = null; Exception? practiceError = null;
                    using var inspect = new System.Windows.Forms.Timer { Interval = 400 };
                    inspect.Tick += (_, _) =>
                    {
                        seen = Application.OpenForms.OfType<GesturePracticeForm>().SingleOrDefault();
                        if (seen is null) return;
                        inspect.Stop();
                        try
                        {
                            Check(seen.Modal && seen.Owner == settings, "Practice opens as the owned modal window");
                            Size usualPractice = seen.Size;
                            var banner = All(seen).OfType<Label>().Single(label => label.AccessibleName == "Gesture recognition result");
                            Check(banner.Text == "CAMERA OFF", "Recognition banner explicitly says the camera is off");
                            Check(All(seen).OfType<Label>().Any(label => label.Text.Contains("Left: Open hand") && label.Text.Contains("Right: Closed fist")),
                                "Expected pair shows the saved left and right starting signs");
                            Check(!All(seen).OfType<ComboBox>().Any(), "Practice has no pinned-window selector; window actions use the active app");
                            var activeHelp = All(seen).OfType<Label>().Single(label => label.AccessibleName == "Use gestures on the active window");
                            Check(activeHelp.Text.Contains("Click Done") && activeHelp.Text.Contains("switch this gesture On") &&
                                activeHelp.Text.Contains("Turn on hand control") && activeHelp.Text.Contains("Focus the app"),
                                "Practice explains how to enable the gesture and control the active app afterward");
                            Check(All(seen).OfType<Label>().Any(label => label.Text == "Practice only · No real window actions"),
                                "Practice prominently distinguishes recognition from real window actions");
                            Check(Button(seen, "Start camera").Enabled, "Starting the camera requires its explicit button");
                            Check(app.Engine is null && host.StartCalls == 0 && host.StopCalls == 0, "Opening and inspecting practice did not access the camera");
                            Button(seen, "Try again").PerformClick(); Application.DoEvents();
                            Check(app.Engine is null && host.StartCalls == 0 && banner.Text == "CAMERA OFF", "Try again resets practice without starting a camera");
                            Capture(seen, "practice-normal.png");
                            seen.WindowState = FormWindowState.Maximized; Application.DoEvents();
                            Check(seen.WindowState == FormWindowState.Maximized, "Practice can be maximized");
                            Check(All(seen).OfType<GestureActionPreview>().Single().Height >= seen.LogicalToDeviceUnits(50), "Maximized practice displays the sample window");
                            Capture(seen, "practice-maximized.png");
                            seen.WindowState = FormWindowState.Normal; seen.Size = seen.MinimumSize; Application.DoEvents();
                            Check(All(seen).OfType<GestureActionPreview>().Single().Height >= seen.LogicalToDeviceUnits(50), "Minimum practice size preserves the sample window viewport");
                            Capture(seen, "practice-minimum.png");
                            if (!WithinParents(activeHelp))
                            {
                                var scrolling = Parents(activeHelp).OfType<ScrollableControl>().FirstOrDefault(control => control.AutoScroll && control.VerticalScroll.Visible);
                                Check(scrolling is not null, "A visible scrollbar makes the active-window instructions reachable at minimum height");
                                scrolling!.ScrollControlIntoView(activeHelp); Application.DoEvents();
                            }
                            Check(WithinParents(activeHelp), "Active-window instructions can be fully seen at minimum height");
                            Check(TextRenderer.MeasureText(activeHelp.Text, activeHelp.Font,
                                new Size(activeHelp.ClientSize.Width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height <= activeHelp.ClientSize.Height,
                                "The complete active-window instructions fit without clipped text at minimum size");
                            Capture(seen, "practice-active-window-minimum.png");
                            // Real runtime results from explicit landmark-free fixtures exercise the
                            // production renderer. This is not evidence of recognition of a person's hands.
                            seen.Size = usualPractice; Application.DoEvents();
                            var replay = new GestureRuntime();
                            // These frames measure holds exactly, so the fixture uses no lock time.
                            var fixture = item.Clone(); fixture.Enabled = true; fixture.Sequence.LockMilliseconds = 0; replay.Configure([fixture]);
                            seen.Text = "HandGI — test fixture replay · camera off";
                            All(seen).OfType<Label>().Single(label => label.Text == "HANDGI / PRACTICE").Text = "HANDGI / TEST FIXTURE · CAMERA OFF";
                            var wrongFrame = Frame(1, 1000, "Thumb down", "Closed fist");
                            var wrong = replay.Process(wrongFrame);
                            seen.RenderRecognition(wrong, wrongFrame, true, first.LeftSign, first.RightSign);
                            Check(banner.ForeColor.ToArgb() == Color.Khaki.ToArgb() && banner.Text == "CHECK THE HAND CONDITIONS", "Wrong-pair fixture renders an amber corrective banner");
                            Check(All(seen).OfType<Label>().Single(label => label.AccessibleName == "Practice recognition explanation").Text.Contains("Left hand: show Open hand."),
                                "Wrong-sign feedback retains the specific expected-hand instruction");
                            Check(All(seen).OfType<Label>().Any(label => label.Text.StartsWith("LEFT HAND", StringComparison.Ordinal) && label.ForeColor.ToArgb() == Color.Khaki.ToArgb()),
                                "Wrong left-hand fixture renders an amber hand indicator");
                            var explanation = All(seen).OfType<Label>().Single(label => label.AccessibleName == "Practice recognition explanation");
                            int repeatedTextChanges = 0;
                            void CountTextChange(object? sender, EventArgs args) => repeatedTextChanges++;
                            banner.TextChanged += CountTextChange;
                            explanation.TextChanged += CountTextChange;
                            seen.RenderRecognition(wrong, wrongFrame, true, first.LeftSign, first.RightSign);
                            banner.TextChanged -= CountTextChange;
                            explanation.TextChanged -= CountTextChange;
                            Check(repeatedTextChanges == 0, "An unchanged mismatch emits no contradictory banner or explanation changes");
                            CaptureImmediate(seen, "fixture-wrong-pair-camera-off.png");
                            var borderline = wrongFrame with { Left = wrongFrame.Left with { Sign = first.LeftSign, Confidence = fixture.MinimumConfidence - .0001f, LandmarkCorroborated = true } };
                            var minimumText = $"{(decimal)fixture.MinimumConfidence:0.#####%}";
                            seen.RenderRecognition(wrong, borderline, true, first.LeftSign, first.RightSign);
                            Check(All(seen).OfType<Label>().Any(label => label.Text.StartsWith("LEFT HAND", StringComparison.Ordinal) &&
                                label.Text.Contains("<" + minimumText) && label.Text.Contains("Shape + model")) &&
                                explanation.Text.Contains("below the " + minimumText + " minimum"),
                                "A matching sign just below the cutoff is reported as below threshold even when its rounded score would appear sufficient");
                            replay.Process(Frame(2, 1100, "Open hand", "Closed fist"));
                            var lockedFrame = Frame(3, 1300, "Open hand", "Closed fist");
                            var locked = replay.Process(lockedFrame);
                            Check(locked.Status == GestureRuntimeStatus.Progress && locked.MatchCount == 1 && locked.RemainingMilliseconds is not null,
                                "The completed first stage is locked and exposes time remaining from the gesture's original start");
                            seen.RenderRecognition(locked, lockedFrame, true, last.LeftSign, last.RightSign);
                            Check(locked.TimerPaused && explanation.Text == "Stage locked. Hold it as long as you like, then show the next stage." &&
                                All(seen).OfType<Label>().Single(label => label.AccessibleName == "Gesture stage progress and remaining time").Text is var paused &&
                                paused.StartsWith("1 stage locked", StringComparison.Ordinal) && paused.Contains("Timer paused · ", StringComparison.Ordinal),
                                "A held completed stage pauses the timer and invites holding it as long as wanted");
                            var noiseFrame = Frame(4, 1450, "Thumb down", "Closed fist");
                            noiseFrame = noiseFrame with { Left = noiseFrame.Left with { Confidence = .10f } };
                            var noise = replay.Process(noiseFrame);
                            Check(noise.Status == GestureRuntimeStatus.Progress && noise.MatchCount == 1 &&
                                noise.RemainingMilliseconds == locked.RemainingMilliseconds - 150,
                                "Intermediate low-confidence signs preserve the locked stage while the timer runs again");
                            seen.RenderRecognition(noise, noiseFrame, true, last.LeftSign, last.RightSign);
                            Check(banner.Text == "STAGE 1 LOCKED" && banner.ForeColor.ToArgb() == Studio.AccentHover.ToArgb(),
                                "Intermediate noise displays a locked-stage banner instead of an error");
                            Check(All(seen).OfType<Label>().Single(label => label.AccessibleName == "Practice recognition explanation").Text ==
                                "Completed stages stay locked. Show the next stage.",
                                "Locked-stage guidance asks only for the next stage");
                            Check(All(seen).OfType<Label>().Any(label => label.Text.StartsWith("LEFT HAND", StringComparison.Ordinal) &&
                                label.ForeColor.ToArgb() == Studio.Muted.ToArgb()) &&
                                All(seen).OfType<Label>().Any(label => label.Text.StartsWith("RIGHT HAND", StringComparison.Ordinal) &&
                                label.ForeColor.ToArgb() == Color.LightGreen.ToArgb()),
                                "An intermediate unmatched hand is neutral while a matching next-stage hand stays green");
                            var progressLabel = All(seen).OfType<Label>().Single(label => label.AccessibleName == "Gesture stage progress and remaining time");
                            Check(progressLabel.Text.Contains($"{noise.RemainingMilliseconds!.Value / 1000d:0.0} s left") &&
                                progressLabel.Text.StartsWith("1 stage locked", StringComparison.Ordinal),
                                "The practice countdown renders actual remaining time without resetting to the full time limit");
                            CaptureImmediate(seen, "fixture-stage-locked-noise-camera-off.png");
                            replay.Process(Frame(5, 1500, "Thumb up", "Closed fist"));
                            var completedFrame = Frame(6, 1700, "Thumb up", "Closed fist");
                            var completed = replay.Process(completedFrame);
                            Check(completed.Status == GestureRuntimeStatus.Correct && completed.Completion is not null, "Held paired fixture sequence completes through the actual runtime");
                            seen.RenderRecognition(completed, completedFrame, true, last.LeftSign, last.RightSign);
                            Check(banner.Text == "READY — YOUR GESTURE IS CORRECT!" && banner.ForeColor.ToArgb() == Color.LightGreen.ToArgb(),
                                "Completed fixture renders the green READY banner");
                            Check(All(seen).OfType<Label>().Single(label => label.AccessibleName == "Practice recognition explanation").Text ==
                                "Gesture recognized. Practice only — no real window action.",
                                "Successful recognition explicitly says that Practice performed no real window action");
                            var sample = All(seen).OfType<GestureActionPreview>().Single();
                            string beforeMove = Fingerprint(sample);
                            var moved = Frame(7, 1750, "Thumb up", "Closed fist", .15f);
                            seen.RenderRecognition(replay.Process(moved), moved, true, last.LeftSign, last.RightSign);
                            Check(Fingerprint(sample) != beforeMove, "Held-finish fixture visibly moves the sample window");
                            Check(app.Engine is null && host.StartCalls == 0, "Fixture rendering never starts the camera or dispatches a desktop action");
                            CaptureImmediate(seen, "fixture-ready-camera-off.png");
                            Check(sample.ShowsResult, "A recognized gesture shows its result in the sample window");
                            // Angela, 8 Dec: the next success said "correct" with no window left to act on.
                            var nextAttempt = Frame(8, 1800, "Open hand", "Closed fist");
                            var started = replay.Process(nextAttempt);
                            seen.RenderRecognition(started, nextAttempt, true, first.LeftSign, first.RightSign);
                            Check(started.Status == GestureRuntimeStatus.Holding && !sample.ShowsResult,
                                "Starting the next attempt brings the sample window back without Try again");

                            // Every action leaves a result of its own, also the ones that do not change the window's size.
                            string idle = Fingerprint(sample);
                            var results = new HashSet<string>();
                            foreach (var action in Enum.GetValues<GestureDesktopAction>())
                            {
                                sample.Complete(action, completedFrame);
                                Check(sample.ShowsResult && results.Add(sample.Title) && Fingerprint(sample) != idle,
                                    $"{action}: the sample window shows its own result (\"{sample.Title}\")");
                                sample.Restore();
                                Check(!sample.ShowsResult && Fingerprint(sample) == idle, $"{action}: the sample window comes back unchanged");
                            }

                            // Angela, 15 Dec: "correct" on screen, but the sample window did nothing. The camera delivers more
                            // frames than the window draws, so a newer frame often follows the one that finished the gesture.
                            bool covered = false;
                            foreach (int parity in new[] { 0, 1 })
                            {
                                Button(seen, "Try again").PerformClick();
                                long origin = QpcClock.Now100ns();
                                int observed = 0;
                                GestureObservation Seen(int ms) => new(++observed, origin + ms * 10_000L,
                                    new(true, 1, ms < 800 ? first.LeftSign : last.LeftSign, .95f, .4f, .5f, false),
                                    new(true, 2, first.RightSign, .95f, .6f, .5f, false), true, false, false, 30, 0);
                                int until = 0;
                                if (parity == 1) { app.ConsumeGestureObservations([Seen(0)], false, false, origin); until = 50; }
                                for (; until < 1600; until += 100)
                                    app.ConsumeGestureObservations([Seen(until), Seen(until + 50)], false, false, origin + (until + 50) * 10_000L);
                                covered |= app.PracticeFeedback is { Status: GestureRuntimeStatus.Correct, Completion: null };
                                seen.ShowCompletions();
                                seen.RenderRecognition(app.PracticeFeedback, app.LatestGestureFrame, true, last.LeftSign, last.RightSign);
                                Check(banner.Text == "READY — YOUR GESTURE IS CORRECT!" && sample.ShowsResult,
                                    "A gesture that finished before the newest camera frame still acts on the sample window");
                            }
                            Check(covered, "The replay covers a finish that the newest camera frame no longer carries");

                            Button(seen, "Try again").PerformClick();
                            var timeoutDefinition = fixture.Clone(); timeoutDefinition.Sequence.TimeWindowSeconds = 1;
                            var timeoutReplay = new GestureRuntime(); timeoutReplay.Configure([timeoutDefinition]);
                            timeoutReplay.Process(Frame(1, 10000, "Open hand", "Closed fist"));
                            timeoutReplay.Process(Frame(2, 10200, "Open hand", "Closed fist"));
                            timeoutReplay.Process(Frame(3, 10500, "Thumb down", "Closed fist"));
                            timeoutReplay.Process(Frame(4, 10800, "Thumb down", "Closed fist"));
                            // Holding the first stage (10000-10200 ms) never uses the timer, so its 1 s runs out at 11200 ms.
                            timeoutReplay.Process(Frame(5, 11100, "Thumb down", "Closed fist"));
                            var timeoutFrame = Frame(6, 11200, "Thumb down", "Closed fist");
                            var expired = timeoutReplay.Process(timeoutFrame);
                            seen.RenderRecognition(expired, timeoutFrame, true, first.LeftSign, first.RightSign);
                            Check(expired.Status == GestureRuntimeStatus.Cancelled && banner.Text == "START AGAIN" &&
                                banner.ForeColor.ToArgb() == Color.Khaki.ToArgb(),
                                "Expiry still shows an explicit amber restart message instead of retaining a locked-stage banner");
                            CaptureImmediate(seen, "fixture-stage-timeout-camera-off.png");

                            // Presence conditions use the same colored production indicators,
                            // while the real camera remains off throughout this fixture replay.
                            Button(seen, "Try again").PerformClick();
                            var optional = GestureRuntimeChecks.Definition(("Not present", "Open hand"), ("Indifferent", "Thumb up"));
                            optional.Action = GestureDesktopAction.MoveWindow;
                            var optionalReplay = new GestureRuntime(); optionalReplay.Configure([optional]);
                            var visibleOther = new GestureFrame(20, 3000,
                                new GestureHandSample(true, 9, null, 0, .2f, .5f), new GestureHandSample(true, 2, "Open hand", .95f, .7f, .5f));
                            seen.RenderRecognition(optionalReplay.Process(visibleOther), visibleOther, true, "Not present", "Open hand");
                            Check(banner.Text == "CHECK THE HAND CONDITIONS" && banner.ForeColor.ToArgb() == Color.Khaki.ToArgb() &&
                                All(seen).OfType<Label>().Single(label => label.AccessibleName == "Practice recognition explanation").Text.Contains("Left hand: keep it out of view."),
                                "An absent-hand violation shows the same corrective banner with an absence-specific instruction");
                            Check(All(seen).OfType<Label>().Any(label => label.Text.StartsWith("LEFT HAND", StringComparison.Ordinal) && label.ForeColor.ToArgb() == Color.Khaki.ToArgb()),
                                "A visible unrecognized hand violates Not present and receives a corrective color");
                            CaptureImmediate(seen, "fixture-absence-violation-camera-off.png");
                            var uncertainSide = visibleOther with { Left = new GestureHandSample(false, 0, null, 0, 0, 0), HandPresenceUncertain = true };
                            seen.RenderRecognition(new GestureRuntimeResult(GestureRuntimeStatus.Idle, "Hand side uncertain."), uncertainSide, true, "Not present", "Open hand");
                            Check(All(seen).OfType<Label>().Any(label => label.Text.StartsWith("LEFT HAND", StringComparison.Ordinal) && label.ForeColor.ToArgb() == Color.Khaki.ToArgb()),
                                "Uncertain handedness cannot display a positive Not present indicator");
                            var absent = visibleOther with { Sequence = 21, TimestampMilliseconds = 3050, Left = new GestureHandSample(false, 0, null, 0, 0, 0) };
                            optionalReplay.Process(absent);
                            absent = absent with { Sequence = 22, TimestampMilliseconds = 3250 };
                            var absenceAccepted = optionalReplay.Process(absent);
                            seen.RenderRecognition(absenceAccepted, absent, true, "Not present", "Open hand");
                            Check(All(seen).OfType<Label>().Any(label => label.Text.StartsWith("LEFT HAND", StringComparison.Ordinal) && label.ForeColor.ToArgb() == Color.LightGreen.ToArgb()),
                                "A correctly absent hand receives a positive indicator");
                            var rightOnly = absent with { Sequence = 23, TimestampMilliseconds = 3300, Right = absent.Right with { Sign = "Thumb up" } };
                            optionalReplay.Process(rightOnly);
                            rightOnly = rightOnly with { Sequence = 24, TimestampMilliseconds = 3500 };
                            var optionalComplete = optionalReplay.Process(rightOnly);
                            Check(optionalComplete.Completion is not null, "Right-only optional-hand fixture completes through the actual runtime");
                            seen.RenderRecognition(optionalComplete, rightOnly, true, "Indifferent", "Thumb up");
                            Check(banner.Text == "READY — YOUR GESTURE IS CORRECT!", "Right-only completion renders the same clear success banner");
                            string optionalBefore = Fingerprint(sample);
                            var incidental = rightOnly with { Sequence = 25, TimestampMilliseconds = 3550,
                                Left = new GestureHandSample(true, 77, null, 0, .99f, .01f) };
                            seen.RenderRecognition(optionalReplay.Process(incidental), incidental, true, "Indifferent", "Thumb up");
                            Check(Fingerprint(sample) == optionalBefore, "An ignored hand cannot move the sample window");
                            var requiredMoved = incidental with { Sequence = 26, TimestampMilliseconds = 3600,
                                Right = incidental.Right with { CenterX = .5f } };
                            seen.RenderRecognition(optionalReplay.Process(requiredMoved), requiredMoved, true, "Indifferent", "Thumb up");
                            Check(Fingerprint(sample) != optionalBefore, "The single required hand moves the sample window");
                            Check(app.Engine is null && host.StartCalls == 0, "Optional-hand indicators and movement never start a camera");
                            CaptureImmediate(seen, "fixture-optional-hand-ready-camera-off.png");

                            // Present: a hand in view satisfies it with any sign or none; out of view it does not.
                            var present = GestureRuntimeChecks.Definition(("Indifferent", "Present"), ("Indifferent", "Open hand"));
                            var presentReplay = new GestureRuntime(); presentReplay.Configure([present]);
                            var noHand = new GestureHandSample(false, 0, null, 0, 0, 0);
                            var inView = new GestureFrame(40, 5000, noHand, new GestureHandSample(true, 2, null, 0, .7f, .5f));
                            seen.RenderRecognition(presentReplay.Process(inView), inView, true, "Indifferent", "Present");
                            Check(All(seen).OfType<Label>().Any(label => label.Text.StartsWith("RIGHT HAND", StringComparison.Ordinal) &&
                                label.Text.Contains("Present", StringComparison.Ordinal) && label.ForeColor.ToArgb() == Color.LightGreen.ToArgb()),
                                "A hand in view with no clear sign satisfies Present with a positive indicator");
                            var outOfView = inView with { Sequence = 41, TimestampMilliseconds = 5033, Right = noHand };
                            seen.RenderRecognition(presentReplay.Process(outOfView), outOfView, true, "Indifferent", "Present");
                            Check(banner.Text == "CHECK THE HAND CONDITIONS" && All(seen).OfType<Label>().Any(label =>
                                label.Text.StartsWith("RIGHT HAND", StringComparison.Ordinal) && label.Text.Contains("Not in view", StringComparison.Ordinal) &&
                                label.ForeColor.ToArgb() == Color.Khaki.ToArgb()),
                                "A hand out of view fails Present with the corrective banner and color");
                            // A gesture that starts with Present: after it finishes, the hand still in view is no new attempt.
                            Button(seen, "Try again").PerformClick();
                            presentReplay.Reset();
                            long at = 6000;
                            GestureRuntimeResult Show(string? sign, int until)
                            {
                                GestureRuntimeResult shown = presentReplay.LastResult;
                                for (long end = at + until; at < end; at += 33)
                                {
                                    var now = new GestureFrame(at, at, noHand, new GestureHandSample(true, 2, sign, sign is null ? 0 : .9f, .7f, .5f));
                                    shown = presentReplay.Process(now);
                                    seen.RenderRecognition(shown, now, true, "Indifferent", sign is null ? "Present" : "Open hand");
                                }
                                return shown;
                            }
                            Show(null, 300);
                            Check(Show("Open hand", 300).Status == GestureRuntimeStatus.Correct && sample.ShowsResult, "A gesture that starts with Present shows its result");
                            Check(Show(null, 700) is { Status: GestureRuntimeStatus.Holding or GestureRuntimeStatus.Progress } && sample.ShowsResult,
                                "A hand that only stays in view does not take the result away");
                            Check(Show("Open hand", 40).Status == GestureRuntimeStatus.Holding && !sample.ShowsResult,
                                "The first sign of the next attempt brings the sample window back");
                            Check(app.Engine is null && host.StartCalls == 0, "Present indicators never start a camera");
                            CaptureImmediate(seen, "fixture-present-camera-off.png");

                            Button(seen, "Try again").PerformClick();
                            var turns = GestureRuntimeChecks.Definition((HandFrame.LeftPalmUp, HandFrame.RightPalmDown),
                                (HandFrame.LeftPalmDown, HandFrame.RightPalmUp));
                            turns.Action = GestureDesktopAction.MoveWindow;
                            var palmReplay = new GestureRuntime();
                            palmReplay.Configure([turns]);
                            GestureRuntimeResult Palms(int ms, string left, string right, GestureState expected)
                            {
                                var pair = new GestureFrame(ms, ms, AppController.Sample(GestureRuntimeChecks.ObservedPalm(left)),
                                    AppController.Sample(GestureRuntimeChecks.ObservedPalm(right)));
                                var result = palmReplay.Process(pair);
                                seen.RenderRecognition(result, pair, true, expected.LeftSign, expected.RightSign);
                                return result;
                            }
                            bool GreenCard(string text) => All(seen).OfType<Label>().Any(label =>
                                label.Text == text + "\nHand shape" && label.ForeColor.ToArgb() == Color.LightGreen.ToArgb());
                            var start = turns.Sequence.States[0];
                            var finish = turns.Sequence.States[1];
                            Palms(8000, HandFrame.LeftPalmDown, HandFrame.RightPalmUp, start);
                            Check(banner.Text == "CHECK THE HAND CONDITIONS" && explanation.Text.Contains("ceiling") &&
                                explanation.Text.Contains("floor"), "Practice explains which palm faces the ceiling and which faces the floor");
                            Palms(8050, HandFrame.LeftPalmUp, HandFrame.RightPalmDown, start);
                            Check(GreenCard("LEFT HAND\nPalm up") && GreenCard("RIGHT HAND\nPalm down"),
                                "Practice identifies both starting palms by hand and shape");
                            Palms(8250, HandFrame.LeftPalmUp, HandFrame.RightPalmDown, start);
                            Palms(8300, HandFrame.LeftPalmDown, HandFrame.RightPalmUp, finish);
                            var flipped = Palms(8500, HandFrame.LeftPalmDown, HandFrame.RightPalmUp, finish);
                            Check(flipped.Completion is not null && sample.ShowsResult &&
                                GreenCard("LEFT HAND\nPalm down") && GreenCard("RIGHT HAND\nPalm up"),
                                "Practice recognizes both palm turns and completes the sample action");
                            CaptureImmediate(seen, "fixture-palm-turns-camera-off.png");
                            Button(seen, "Done").PerformClick();
                        }
                        catch (Exception error) { practiceError = error; Capture(seen, "practice-failure.png"); seen.Close(); }
                    };
                    inspect.Start(); Button(view, "Practice").PerformClick(); inspect.Stop();
                    if (practiceError is not null) throw practiceError;
                    Check(seen is not null, "Selected gesture opens its practice window");
                    Check(app.Engine is null && host.StartCalls == 0 && host.StopCalls == 0, "Done leaves the camera untouched");
                    Check(!app.GestureLibrary.Get(item.Id)!.Enabled, "Practice does not automatically enable a saved gesture");
                    app.GestureLibrary.Upsert(new GestureDefinition { Name = "Incomplete draft" });
                    search.Text = "Incomplete draft"; Application.DoEvents();
                    Button(view, "Practice").PerformClick(); Application.DoEvents();
                    Check(!Application.OpenForms.OfType<GesturePracticeForm>().Any() && All(view).OfType<Label>().Any(label => label.Text.Contains("Add a stage", StringComparison.Ordinal)),
                        "Practicing an incomplete saved draft shows validation in the library without an exception dialog");
                    File.WriteAllText(Path.Combine(output, "practice-result.txt"), $"PASS: {checks} native library/practice checks at {settings.DeviceDpi} DPI. Camera starts=0; engine absent.\n");
                    settings.Close();
                }
                catch (Exception error)
                {
                    File.WriteAllText(Path.Combine(output, "practice-result.txt"), "FAIL: " + error);
                    Capture(settings, "library-failure.png"); settings.Close();
                }
            };
            settings.Shown += (_, _) => begin.Start();
            Application.Run(settings);
        }
        finally { app.Shutdown(); }

        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            checks++; File.AppendAllText(Path.Combine(output, "practice-checks.txt"), "PASS: " + message + Environment.NewLine);
        }
        void Capture(Form form, string filename)
        {
            Application.DoEvents(); CaptureImmediate(form, filename);
        }
        void CaptureImmediate(Form form, string filename)
        {
            using var image = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size)); image.Save(Path.Combine(output, filename), ImageFormat.Png);
        }
    }

    private static GestureFrame Frame(long sequence, long time, string left, string right, float movement = 0) => new(sequence, time,
        new GestureHandSample(true, 1, left, .95f, .3f + movement, .5f),
        new GestureHandSample(true, 2, right, .95f, .7f + movement, .5f));
    private static string Fingerprint(Control control)
    {
        using var image = new Bitmap(control.Width, control.Height); control.DrawToBitmap(image, new Rectangle(Point.Empty, control.Size));
        using var bytes = new MemoryStream(); image.Save(bytes, ImageFormat.Png);
        return Convert.ToHexString(SHA256.HashData(bytes.ToArray()));
    }

    private static Button Button(Control parent, string text) => All(parent).OfType<Button>().Single(button => button.Text == text);
    private static IEnumerable<Control> All(Control parent)
    { foreach (Control child in parent.Controls) { yield return child; foreach (var descendant in All(child)) yield return descendant; } }
    private static IEnumerable<Control> Parents(Control control)
    { for (Control? parent = control.Parent; parent is not null; parent = parent.Parent) yield return parent; }
    private static bool WithinParents(Control control)
    {
        var bounds = control.RectangleToScreen(control.ClientRectangle);
        return control.Visible && Parents(control).All(parent => parent.RectangleToScreen(parent.ClientRectangle).Contains(bounds));
    }
    private sealed class CameraOffHost(AppController app) : IHandGIHost
    {
        internal int StartCalls { get; private set; }
        internal int StopCalls { get; private set; }
        public AppController App => app;
        public bool HandControlOn => false;
        public bool Starting => false;
        public string ProblemText => "";
        public void SetHandControl(bool on, string source) { }
        public Task StartCameraAsync() { StartCalls++; throw new InvalidOperationException("Camera start is forbidden in this check."); }
        public Task StopCameraAsync() { StopCalls++; return Task.CompletedTask; }
        public void ShowExpert() { }
    }
}
