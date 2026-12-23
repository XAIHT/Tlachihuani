// Tlachihuani — Angela López Mendoza · XAIHT
// The four hand frames and the window held by two opposite corners. Never opens a camera: synthetic joints, recorded
// landmarks (--gesture-video-replay) and this check's own windows.
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Vision;

internal static class HandFrameSignChecks
{
    private const int Width = 1280, Height = 720;
    private const string FrontLeft = GestureHandCondition.FrontLeftFrame, BackLeft = GestureHandCondition.BackLeftFrame,
        FrontRight = GestureHandCondition.FrontRightFrame, BackRight = GestureHandCondition.BackRightFrame;

    internal static int Run(string output, params string[] recordings)
    {
        try
        {
            Directory.CreateDirectory(output);
            foreach (string earlier in Directory.GetFiles(output, "*.library.json*")) File.Delete(earlier);
            Evidence();
            Console.WriteLine("PASS hand frames from joints: each hand's palm and back give their own corner; index up, the other hand, a fist, an open hand and cut or malformed hands give none");
            ClassifierConflict();
            Console.WriteLine("PASS a framing hand is never a thumb sign or a fist, in Dynamics or in Statics; real thumb signs keep working");
            Rules(output);
            Console.WriteLine("PASS rules: each frame belongs to one hand, two locked frames hold opposite corners, and they save and reload");
            ResizeAction(output);
            Console.WriteLine("PASS Resize window: its own action beside Move window, only for two locked opposite frames; a two-hand gesture saved as Move window becomes Resize window");
            Preset(output);
            Console.WriteLine("PASS the two-hand preset imports Off, and holds both opposite pairs once; two upper or two lower corners never");
            AbsoluteCorners();
            Grip();
            Console.WriteLine("PASS two-corner grip: immediate absolute lock on either diagonal, both hands carry without resizing, apart stretch, together shrink to the smallest size, one hand takes only its corner");
            LettingGo();
            Console.WriteLine("PASS letting go: frozen at the first open frame, a hidden or crossed hand freezes movement until both contacts return");
            Practice(output);
            Console.WriteLine("PASS Practice moves and resizes the sample window with the same grip");
            foreach (string recording in recordings) Replay(recording, output);
            Gallery(output);
            Console.WriteLine($"PASS pictures of the four signs and the four lock shapes rendered for review: {output}");
            if (OwnedWindows() != 0) return 1;
            Console.WriteLine("Hand frame checks passed. Camera OFF.");
            return 0;
        }
        catch (Exception error) { Console.WriteLine($"FAIL hand frames: {error}"); return 1; }
    }

    /// <summary>The real windows again, as a program that follows each screen's scale itself (this process is otherwise an older one).</summary>
    internal static int RunWindows(string output)
    {
        Directory.CreateDirectory(output);
        Require(Application.SetHighDpiMode(HighDpiMode.PerMonitorV2), "This process could not follow the screens' scales.");
        Application.EnableVisualStyles();
        Console.WriteLine("Windows of a program that follows each screen's scale:");
        Exception? failure = null;
        var thread = new Thread(() => { try { Editor(output); } catch (Exception error) { failure = error; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (failure is not null) { Console.WriteLine($"FAIL gesture editor: {failure}"); return 1; }
        Console.WriteLine("PASS the gesture editor shows the two-hand preset, ready to save, with each hand's own frames");
        return OwnedWindows();
    }

    private static void Editor(string output)
    {
        foreach (string earlier in Directory.GetFiles(output, "editor.library.json*")) File.Delete(earlier);
        var library = new GestureLibrary(Path.Combine(output, "editor.library.json"));
        var id = library.Import(GestureLibraryView.BothHandsPresetPath);
        using var editor = new MoveWindowForm(library, library.Get(id)!);
        editor.Show();
        DesktopChecks.Pump(500);
        var rows = editor.Document.States.Select(state => state.Y).Order().ToArray();
        Require(rows.Zip(rows.Skip(1)).All(pair => pair.Second - pair.First >= 80), "The preset's stages are drawn on top of each other.");
        editor.Canvas.Fit();
        editor.Canvas.SelectState(editor.Document.States[1].Id);
        DesktopChecks.Pump(200);
        ComboBox Sign(string name) => DesktopChecks.All(editor).OfType<ComboBox>().Single(box => box.AccessibleName == name);
        Require(Sign("Left hand sign").SelectedItem as string == FrontLeft && Sign("Right hand sign").SelectedItem as string == BackRight &&
            DesktopChecks.All(editor).OfType<Button>().Single(button => button.Text == "Accept").Enabled, "The two-hand preset is not ready to save in the editor.");
        Capture(editor, Path.Combine(output, "editor.png"));
        var accept = DesktopChecks.All(editor).OfType<Button>().Single(button => button.Text == "Accept");
        Require(Sign("Gesture action").SelectedItem as string == "Resize window", "The editor does not show the action Resize window.");
        Sign("Gesture action").SelectedItem = "Move window";
        DesktopChecks.Pump(200);
        Require(!accept.Enabled && DesktopChecks.All(editor).OfType<Label>().Any(label => label.Text.Contains("Choose the action Resize window", StringComparison.Ordinal)),
            "The editor accepted two locked frames with Move window.");
        Sign("Gesture action").DroppedDown = true;
        DesktopChecks.Pump(500);
        DesktopChecks.Photo("resize-window-action");
        Sign("Gesture action").DroppedDown = false;
        Sign("Gesture action").SelectedItem = "Resize window";
        DesktopChecks.Pump(200);
        Require(accept.Enabled, "The editor refused two locked frames with Resize window.");
        editor.Size = editor.MinimumSize;
        editor.Canvas.Fit();
        DesktopChecks.Pump(200);
        Capture(editor, Path.Combine(output, "editor-minimum.png"));
        Sign("Right hand sign").DroppedDown = true;
        DesktopChecks.Pump(500);
        DesktopChecks.Photo("frame-sign-list");
        Sign("Right hand sign").DroppedDown = false;
        editor.Close();
    }

    private static void Capture(Control control, string file)
    {
        using var bitmap = new Bitmap(control.Width, control.Height);
        control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, control.Size));
        bitmap.Save(file, ImageFormat.Png);
    }

    // ---- Synthetic hands --------------------------------------------------------------------------

    // A right hand framing with its palm to the camera, as the mirrored preview shows it, in hundredths of its width:
    // the middle of the poses measured on 16 December. Mirrored it is the left hand; upside down, the back of the hand.
    private static readonly (float X, float Y)[] Framing =
    [
        (100, 34), (90, 48), (76, 61), (65, 74), (59, 88), (47, 42), (26, 44), (12, 43), (0, 43), (49, 29), (31, 22),
        (45, 25), (57, 28), (55, 17), (41, 10), (53, 15), (63, 20), (64, 8), (52, 0), (57, 4), (62, 9)
    ];
    // The same hand open: its other fingers stretched beside the index finger.
    private static readonly (float X, float Y)[] Opened =
    [
        (100, 60), (88, 74), (74, 84), (62, 91), (50, 97), (55, 66), (34, 67), (18, 68), (4, 69), (54, 50), (30, 49),
        (13, 48), (0, 47), (56, 36), (34, 32), (18, 29), (5, 27), (61, 23), (45, 16), (33, 12), (22, 8)
    ];

    /// <param name="x">Where the middle of the hand is in the mirrored view, 0 to 1 each way.</param>
    private static HandObservation Hand(bool right, bool palm, float x, float y, float turn = 0, float size = 190, (float X, float Y)[]? joints = null)
    {
        var observation = new HandObservation { HasHand = true, TrackId = right ? 2 : 1, Presence = .99f, Handedness = right ? 1 : 0 };
        double angle = turn * Math.PI / 180, cos = Math.Cos(angle), sin = Math.Sin(angle);
        joints ??= Framing;
        for (int i = 0; i < 21; i++)
        {
            double px = (joints[i].X - 50) * (right ? 1 : -1), py = (joints[i].Y - 44) * (palm ? 1 : -1);
            double viewX = x * Width + (px * cos - py * sin) * size / 100, viewY = y * Height + (px * sin + py * cos) * size / 100;
            observation.Landmarks[i * 3] = (float)(Width - viewX);
            observation.Landmarks[i * 3 + 1] = (float)viewY;
        }
        return observation;
    }

    private static GestureHandSample Sample(HandObservation? observation, bool right)
    {
        var frame = new HandFrame();
        if (observation is not null) frame.Set(observation, Width, Height, right ? 1 : 0);
        return AppController.Sample(GestureObservedHand.From(frame));
    }

    private static GestureHandSample Framed(bool right, bool palm, float x, float y) => Sample(Hand(right, palm, x, y), right);
    private static GestureHandSample Open(bool right, float x, float y) => Sample(Hand(right, true, x, y, joints: Opened), right);
    private static GestureHandSample Gone => new(false, 0, null, 0, 0, 0);

    private static CornerEvidence.Reading Measure(HandObservation hand, bool right) => CornerEvidence.Measure(hand, Width, Height, right ? 1 : 0);

    private static void Evidence()
    {
        foreach (var (right, palm, corner) in new[]
        {
            (false, true, WindowCorner.UpperLeft), (false, false, WindowCorner.LowerLeft),
            (true, true, WindowCorner.UpperRight), (true, false, WindowCorner.LowerRight)
        })
        {
            foreach (float turn in new float[] { 0, -20, 20 })
            foreach (float size in new float[] { 110, 190, 300 })
            {
                var reading = Measure(Hand(right, palm, .5f, .5f, turn, size), right);
                Require(reading == new CornerEvidence.Reading(corner, corner, true, false), $"{corner} turned {turn}° at {size} px was read as {reading}.");
            }
            string condition = GestureStateMachine.Signs.Single(sign => GestureHandCondition.Corner(sign) == corner);
            var sample = Framed(right, palm, .5f, .5f);
            Require(GestureStateMachine.Signs.Where(sign => GestureHandCondition.Matches(sample, sign)).SequenceEqual([condition]),
                $"{condition} also matched: {string.Join(", ", GestureStateMachine.Signs.Where(sign => GestureHandCondition.Matches(sample, sign)))}.");
            Require(GestureHandCondition.Suits(condition, right) && !GestureHandCondition.Suits(condition, !right), $"{condition} belongs to the wrong hand.");

            // The index finger pointing up, 45° away, or the other way is no frame; a held one survives a larger tilt.
            float inward = right ? -1 : 1;
            foreach (float turn in new float[] { 90, 60, -60, 180 })
                Require(Measure(Hand(right, palm, .5f, .5f, turn), right) is { Shown: WindowCorner.None, Held: WindowCorner.None, Framing: true },
                    $"A {corner} hand turned {turn}° still framed.");
            Require(Measure(Hand(right, palm, .5f, .5f, 45 * inward), right) is { Shown: WindowCorner.None, Framing: true } tilted && tilted.Held == corner,
                $"A {corner} frame tilted 45° must be kept, but not started.");
            Require(Measure(Hand(right, palm, .5f, .5f), !right) is { Shown: WindowCorner.None, Held: WindowCorner.None, Framing: true },
                "One hand's joints made the other hand's frame.");
            Require(CornerEvidence.Measure(Hand(right, palm, .5f, .5f), Width, Height, -1) is { Shown: WindowCorner.None, Held: WindowCorner.None },
                "A hand of unknown side framed a corner.");

            // Folding the thumb in, or the index finger, ends it.
            var folded = ((float X, float Y)[])Framing.Clone();
            (folded[6], folded[7], folded[8]) = ((24, 46), (40, 50), (56, 52));
            Require(Measure(Hand(right, palm, .5f, .5f, joints: folded), right) is { Shown: WindowCorner.None, Held: WindowCorner.None, Framing: false }, "A folded index finger still framed.");
            var closed = ((float X, float Y)[])Framing.Clone();
            (closed[3], closed[4]) = ((52, 52), (34, 46));
            Require(Measure(Hand(right, palm, .5f, .5f, joints: closed), right) is { Shown: WindowCorner.None, Held: WindowCorner.None }, "A thumb along the index finger still framed.");
            Require(Measure(Hand(right, palm, .5f, .5f, joints: Opened), right) is { Shown: WindowCorner.None, Held: WindowCorner.None, Framing: false }, "An open hand framed a corner.");

            // Out of the picture: the index tip, then the thumb, decide nothing; the folded fingers may be cut off.
            float edge = right ? .02f : .98f;
            Require(Measure(Hand(right, palm, edge, .5f), right).Unsure, "An index finger out of the picture decided something.");
            float outside = palm ? .985f : .015f, folding = palm ? .085f : .915f;
            Require(Measure(Hand(right, palm, .5f, outside), right).Unsure, "A thumb out of the picture decided something.");
            Require(Measure(Hand(right, palm, .5f, folding), right).Shown == corner, "Folded fingers past the edge of the picture ended the frame.");
            // With the wrist at the edge, the joints of the folded fingers are guesses: an open hand there decides nothing yet.
            Require(Measure(Hand(right, palm, right ? .915f : .085f, .5f, joints: Opened), right) is { Held: WindowCorner.None, Unsure: true } &&
                Measure(Hand(right, palm, right ? .915f : .085f, .5f), right).Shown == corner, "A hand at the side of the picture was judged by its guessed fingers.");
        }
        var malformed = Hand(true, true, .5f, .5f);
        malformed.Landmarks[24] = float.NaN;
        Require(Measure(malformed, true) is { Shown: WindowCorner.None, Held: WindowCorner.None, Unsure: true }, "Malformed joints framed a corner.");
        Require(CornerEvidence.Measure(Hand(true, true, .5f, .5f), 0, 0, 1).Unsure, "An empty picture framed a corner.");
        var faint = Hand(true, true, .5f, .5f);
        faint.Presence = .5f;
        Require(Sample(faint, true) is { Corner: WindowCorner.None, CornerHeld: WindowCorner.UpperRight }, "A faint hand must keep a frame, but not start one.");

        // The room left in the picture is how far the hand can slide before its frame cannot be read.
        var room = Framed(true, true, .5f, .5f).CornerRoom ?? throw new InvalidOperationException("The frame's room was not measured.");
        Require(Measure(Hand(true, true, .5f, .5f + room.Down - .004f), true).Shown == WindowCorner.UpperRight && Measure(Hand(true, true, .5f, .5f + room.Down + .004f), true).Unsure &&
            Measure(Hand(true, true, .5f - room.Right + .004f, .5f), true).Shown == WindowCorner.UpperRight && Measure(Hand(true, true, .5f - room.Right - .004f, .5f), true).Unsure,
            $"The camera room of a hand frame is wrong: left {room.Left:0.000}, up {room.Up:0.000}, right {room.Right:0.000}, down {room.Down:0.000}.");
    }

    private static void ClassifierConflict()
    {
        foreach (var (label, sign) in new[] { (1, "Thumb down"), (2, "Thumb up"), (3, "Closed fist") })
        {
            var hand = Hand(true, label == 1, .5f, .5f);
            hand.Ready[label] = .72f;
            hand.Ready[0] = .28f;
            var sample = Sample(hand, true);
            Require(sample is { Sign: null, Framing: true } && sample.Corner != WindowCorner.None && !GestureHandCondition.Matches(sample, sign, .25f),
                $"A framing hand was also {sign}.");
            var shape = HandFrame.Shape(hand, Width, Height, 1);
            var ready = ReadyGestures.All.Single(r => r.Name == sign);
            Require(GestureFusion.ReadyScore(ready, hand.Ready, shape) == 0, $"A framing hand scored as the static sign {sign}.");
            foreach (var corner in ReadyGestures.All.Where(r => r.Corner != WindowCorner.None))
                Require(GestureFusion.ReadyScore(corner, hand.Ready, shape) == (corner.Corner == sample.Corner ? 1 : 0), $"{corner.Name} has the wrong static score.");

            // The same classifier scores on a hand that is not framing keep their sign.
            var thumb = ((float X, float Y)[])Framing.Clone();
            (thumb[6], thumb[7], thumb[8]) = ((30, 39), (44, 40), (57, 40));
            var real = Hand(true, label == 1, .5f, .5f, joints: thumb);
            real.Ready[label] = .72f;
            real.Ready[0] = .28f;
            Require(Sample(real, true) is { Framing: false } kept && kept.Sign == sign && GestureFusion.ReadyScore(ready, real.Ready, HandFrame.Shape(real, Width, Height, 1)) > .7f,
                $"A real {sign} lost its sign.");
        }
        Require(ReadyGestures.All.Count(r => r.Source == ReadySignSource.HandFrame && !r.DefaultEnabled && r.DefaultAction == GestureAction.None) == 4,
            "The four frames must be in Statics, off and without an action.");
    }

    // ---- The gesture editor's rules ---------------------------------------------------------------

    private static GestureDefinition TwoHands(string left, string right, bool lockLeft = true, bool lockRight = true)
    {
        var graph = new GestureStateMachine();
        var start = graph.AddState(GestureHandCondition.Present, GestureHandCondition.Present, 0, 0);
        var finish = graph.AddState(left, right, 0, 120);
        graph.StartStateId = start.Id;
        (start.IsFinish, finish.IsFinish) = (false, true);
        (finish.LeftLock, finish.RightLock) = (lockLeft, lockRight);
        graph.Connect(start.Id, finish.Id);
        return new GestureDefinition { Name = "Two hands", Action = lockLeft && lockRight ? GestureDesktopAction.ResizeWindow : GestureDesktopAction.MoveWindow, Enabled = true, Sequence = graph };
    }

    private static void Rules(string output)
    {
        Require(GestureStateMachine.ConditionsFor(false).Contains(FrontLeft) && GestureStateMachine.ConditionsFor(false).Contains(BackLeft) &&
            !GestureStateMachine.ConditionsFor(false).Contains(FrontRight) && !GestureStateMachine.ConditionsFor(false).Contains(BackRight) &&
            GestureStateMachine.ConditionsFor(true).Contains(FrontRight) && GestureStateMachine.ConditionsFor(true).Contains(BackRight) &&
            !GestureStateMachine.ConditionsFor(true).Contains(FrontLeft) && !GestureStateMachine.ConditionsFor(true).Contains(BackLeft),
            "Each hand's list must offer its own two frames and not the other hand's.");
        Throws(() => new GestureStateMachine().AddState(FrontRight, GestureHandCondition.Indifferent, 0, 0), "left", "The left hand accepted a right-hand frame.");
        Throws(() => new GestureStateMachine().AddState(GestureHandCondition.Indifferent, BackLeft, 0, 0), "right", "The right hand accepted a left-hand frame.");
        var wrong = TwoHands(FrontLeft, BackRight);
        wrong.Sequence.States[1].LeftSign = BackRight;
        Require(wrong.Sequence.Validate()?.Contains("right-hand sign", StringComparison.Ordinal) == true, "A saved gesture with a frame on the wrong hand was accepted.");

        foreach (var (left, right, good) in new[]
        {
            (FrontLeft, BackRight, true), (BackLeft, FrontRight, true), (FrontLeft, FrontRight, false), (BackLeft, BackRight, false),
            (FrontLeft, GestureHandCondition.ClawClosed, false), (GestureHandCondition.ClawClosed, BackRight, false),
            (GestureHandCondition.ClawClosed, GestureHandCondition.ClawClosed, true)
        })
        {
            string? problem = TwoHands(left, right).Sequence.Validate();
            Require(problem is null == good, $"Locking {left} with {right}: {problem ?? "accepted"}.");
            Require(TwoHands(left, right, lockRight: false).Sequence.Validate() is null && TwoHands(left, right, lockLeft: false).Sequence.Validate() is null,
                $"Locking one hand of {left} with {right} must be allowed.");
        }
        var library = new GestureLibrary(Path.Combine(output, "frames.library.json"));
        var definition = TwoHands(BackLeft, FrontRight);
        string file = Path.Combine(output, "frames.handgi.json");
        var id = library.Import(GestureLibraryView.BothHandsPresetPath);
        library.Export(id, file);
        var again = library.Get(library.Import(file))!;
        Require(again.Sequence.States.Count(state => state is { LeftLock: true, RightLock: true }) == 2 && again.Sequence.Validate() is null && definition.Sequence.Validate() is null,
            "The frames and their locks did not survive saving.");
    }

    private static void ResizeAction(string output)
    {
        Require((int)GestureDesktopAction.PageDown == 8 && (int)GestureDesktopAction.ResizeWindow == 9, "A saved gesture's action number changed its meaning.");
        Require(GestureLibrary.Actions.Order().SequenceEqual(Enum.GetValues<GestureDesktopAction>().Order()) && GestureLibrary.Actions[1] == GestureDesktopAction.MoveWindow &&
            GestureLibrary.Actions[2] == GestureDesktopAction.ResizeWindow && GestureLibrary.Describe(GestureDesktopAction.ResizeWindow) == "Resize window",
            "The lists must show every action once, with Resize window right after Move window.");
        static string? Problem(GestureDefinition item, GestureDesktopAction action) => GestureLibrary.ActionProblem(item.Sequence, action);
        var pair = TwoHands(FrontLeft, BackRight);
        Require(Problem(pair, GestureDesktopAction.ResizeWindow) is null && Problem(pair, GestureDesktopAction.MoveWindow)?.Contains("Resize window", StringComparison.Ordinal) == true &&
            Problem(pair, GestureDesktopAction.CloseWindow) is not null, "Two locked frames must use Resize window.");
        foreach (var other in new[] { TwoHands(FrontLeft, BackRight, lockRight: false), TwoHands(FrontLeft, BackRight, false, false),
            TwoHands(GestureHandCondition.Indifferent, GestureHandCondition.ClawClosed, lockLeft: false), TwoHands(GestureHandCondition.ClawClosed, GestureHandCondition.ClawClosed) })
            Require(Problem(other, GestureDesktopAction.ResizeWindow) is not null && Problem(other, GestureDesktopAction.MoveWindow) is null, "Only two locked opposite frames resize; the others move the window.");

        // As the two-hand hold was first saved: switched on, with Move window. It must load, stay on and become Resize window.
        foreach (string earlier in Directory.GetFiles(output, "resize.library.json*")) File.Delete(earlier);
        string path = Path.Combine(output, "resize.library.json"), slot = path + ".slot-a";
        new GestureLibrary(path).Upsert(pair);
        var saved = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(slot))!;
        string payload = saved["Payload"]!.GetValue<string>().Replace("\"Action\":9", "\"Action\":1", StringComparison.Ordinal);
        saved["Payload"] = payload;
        saved["Sha256"] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload)));
        File.WriteAllText(slot, saved.ToJsonString());
        var loaded = new GestureLibrary(path);
        Require(payload.Contains("\"Action\":1", StringComparison.Ordinal) && loaded.LastLoadProblem is null && loaded.Items is [{ Enabled: true, Action: GestureDesktopAction.ResizeWindow }],
            $"A two-hand gesture saved as Move window did not become Resize window: {loaded.LastLoadProblem ?? "loaded"}, {loaded.Items.Count} gestures.");
        string file = Path.Combine(output, "resize.handgi.json");
        File.WriteAllText(file, File.ReadAllText(GestureLibraryView.BothHandsPresetPath).Replace("\"Action\": 9", "\"Action\": 1", StringComparison.Ordinal));
        Require(loaded.Get(loaded.Import(file))!.Action == GestureDesktopAction.ResizeWindow, "An earlier two-hand gesture file did not import as Resize window.");
        var one = TwoHands(GestureHandCondition.Indifferent, GestureHandCondition.ClawClosed, lockLeft: false);
        GestureLibrary.Upgrade(one);
        Require(one.Action == GestureDesktopAction.MoveWindow, "The claw's Move window changed its action.");
    }

    private static void Preset(string output)
    {
        var library = new GestureLibrary(Path.Combine(output, "both-hands.library.json"));
        var id = library.Import(GestureLibraryView.BothHandsPresetPath);
        var preset = library.Get(id)!;
        Require(preset is { Name: "Move and resize with both hands", Enabled: false, Action: GestureDesktopAction.ResizeWindow } && preset.Sequence.States.Count == 3,
            "The shipped two-hand preset has unexpected settings.");
        library.SetEnabled(id, true);
        foreach (var (leftPalm, rightPalm, good) in new[] { (true, false, true), (false, true, true), (true, true, false), (false, false, false) })
        {
            var matcher = new GestureRuntime();
            matcher.Configure([library.Get(id)!]);
            var done = new List<GestureCompletion>();
            for (int i = 0; i < 90; i++)
            {
                bool framing = i >= 40;
                var result = matcher.Process(new GestureFrame(i + 1, i * 33, framing ? Framed(false, leftPalm, .3f, .4f) : Open(false, .3f, .4f),
                    framing ? Framed(true, rightPalm, .7f, .6f) : Open(true, .7f, .6f)));
                if (result.Completion is { } completion) done.Add(completion);
            }
            Require(done.Count == (good ? 1 : 0) && done.All(CornerGrip.Fits), $"Frames with left palm {leftPalm} and right palm {rightPalm} completed {done.Count} times.");
        }
    }

    // ---- The grip ---------------------------------------------------------------------------------

    private static GestureCompletion Completion(string left, string right, bool lockLeft = true, bool lockRight = true) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Owned two-hand hold", lockLeft && lockRight ? GestureDesktopAction.ResizeWindow : GestureDesktopAction.MoveWindow, Guid.NewGuid(), left, right, 1, 2, LeftLock: lockLeft, RightLock: lockRight);

    private static void AbsoluteCorners()
    {
        foreach (bool leftUpper in new[] { true, false })
        {
            var pair = new Pair(leftUpper, !leftUpper, (.3f, .4f), (.7f, .6f));
            // Explicit contacts, distinct from the palm centres. Raw camera X is mirrored on the screen.
            CornerGrip At(float left, float top, float right, float bottom) => new(pair.Completion, pair.Frame(
                pair.LeftHand with { CornerPoint = (1 - left, leftUpper ? top : bottom), CornerRoom = null },
                pair.RightHand with { CornerPoint = (1 - right, leftUpper ? bottom : top), CornerRoom = null }));
            var area = new Edges(-1920, -240, 0, 840);
            var lockFrame = At(.125f, .25f, .75f, .875f);
            var expected = new Edges(-1680, 30, -480, 705);
            Require(lockFrame.Follow(Start, area, Smallest, true) == expected &&
                lockFrame.Follow(area, area, Smallest, true) == expected, "The mapped corners depend on the previous window.");
            lockFrame.Update(pair.Frame());
            Require(lockFrame.Follow(Start, area, Smallest, true, atLock: true) == expected, "Restoration discarded the locked points.");
            Require(At(0, 0, 1, 1).Follow(Start, area, Smallest, true) == area, "The hands could not cover the entire display.");
            foreach (int x in new[] { 0, 1 })
            foreach (int y in new[] { 0, 1 })
            {
                var grip = At(x, y, x, y);
                var small = grip.Follow(Start, area, Smallest, true);
                var fixedSize = grip.Follow(Start, area, Smallest, false);
                Require(small.Width == 240 && small.Height == 160 && fixedSize.Width == Start.Width && fixedSize.Height == Start.Height,
                    "The minimum or fixed size changed at a screen corner.");
                foreach (var bounds in new[] { small, fixedSize })
                    Require(bounds == bounds.Inside(area) && (x == 0 ? bounds.Left == area.Left : bounds.Right == area.Right) &&
                        (y == 0 ? bounds.Top == area.Top : bounds.Bottom == area.Bottom), $"Clipped corner at {x}, {y}: {bounds}.");
            }
        }
    }

    // Both hands of one hold, moved step by step like camera frames; a hand that has not moved stays where it is.
    private sealed class Pair(bool leftPalm, bool rightPalm, (float X, float Y) left, (float X, float Y) right, bool mirror = true)
    {
        internal (float X, float Y) Left = left, Right = right;
        internal long Sequence = 100, Time = 50_000;
        internal GestureCompletion Completion { get; } = HandFrameSignChecks.Completion(leftPalm ? FrontLeft : BackLeft, rightPalm ? FrontRight : BackRight);
        internal GestureHandSample LeftHand => Framed(false, leftPalm, Left.X, Left.Y);
        internal GestureHandSample RightHand => Framed(true, rightPalm, Right.X, Right.Y);
        internal GestureFrame Frame(GestureHandSample? first = null, GestureHandSample? second = null) =>
            new(++Sequence, Time += 33, first ?? LeftHand, second ?? RightHand, mirror);

        internal IEnumerable<GestureFrame> To((float X, float Y) left, (float X, float Y) right, int steps = 12, int settle = 25)
        {
            var (fromLeft, fromRight) = (Left, Right);
            for (int i = 1; i <= steps + settle; i++)
            {
                float t = Math.Min(1, i / (float)steps);
                Left = (fromLeft.X + (left.X - fromLeft.X) * t, fromLeft.Y + (left.Y - fromLeft.Y) * t);
                Right = (fromRight.X + (right.X - fromRight.X) * t, fromRight.Y + (right.Y - fromRight.Y) * t);
                yield return Frame();
            }
        }
    }

    private static readonly Edges Screen1080 = new(0, 0, 1920, 1040), Start = new(600, 300, 1200, 700);
    private static readonly (double, double) Smallest = (240, 160);
    private static bool Close(double a, double b, double within = 3) => Math.Abs(a - b) <= within;

    private static void Grip()
    {
        foreach (bool mirror in new[] { true, false })
        foreach (var (leftPalm, rightPalm) in new[] { (true, false), (false, true) })
        {
            string name = leftPalm ? "upper left and lower right" : "lower left and upper right";
            // The hand of the upper corner is higher: the left one for the first pair, the right one for the second.
            var pair = new Pair(leftPalm, rightPalm, (.35f, leftPalm ? .4f : .6f), (.65f, leftPalm ? .6f : .4f), mirror);
            var grip = new CornerGrip(pair.Completion, pair.Frame());
            Require(grip.Anchored, $"The {name} hold did not start.");
            Edges Go((float X, float Y) left, (float X, float Y) right, Edges now)
            {
                foreach (var frame in pair.To(left, right))
                {
                    Require(grip.Update(frame) == GrabHold.Held, $"The {name} hold was lost while moving ({grip.State}).");
                    now = grip.Follow(now, Screen1080, Smallest, resizable: true);
                }
                return now;
            }
            var locked = grip.Follow(Start, Screen1080, Smallest, true);
            Require(locked != Start && locked == grip.Follow(Screen1080, Screen1080, Smallest, true), $"The {name} hold did not map immediately.");
            Require(grip.Update(pair.Frame()) == GrabHold.Held && grip.Follow(locked, Screen1080, Smallest, true) == locked,
                $"A stationary {name} hold drifted.");

            // Together: the window goes with the hands and keeps its size.
            float leftY = pair.Left.Y, rightY = pair.Right.Y;
            var carried = Go((.43f, leftY + .05f), (.73f, rightY + .05f), locked);
            Require(carried.Left > locked.Left + 120 && carried.Top > locked.Top + 40 &&
                Close(carried.Width, locked.Width) && Close(carried.Height, locked.Height),
                $"Carrying by the {name} corners: {carried} from {locked}.");
            // Apart, sideways only: both side edges go outward, the top and the bottom stay.
            var wider = Go((.38f, leftY + .05f), (.78f, rightY + .05f), carried);
            Require(wider.Left < carried.Left - 60 && wider.Right > carried.Right + 60 && Close(wider.Top, carried.Top) && Close(wider.Bottom, carried.Bottom),
                $"Spreading by the {name} corners: {wider} from {carried}.");
            // The upper hand up and the lower hand down: taller.
            float up = leftPalm ? -.05f : .05f;
            var taller = Go((.38f, leftY + .05f + up), (.78f, rightY + .05f - up), wider);
            Require(taller.Top < wider.Top - 30 && taller.Bottom > wider.Bottom + 30 && Close(taller.Left, wider.Left) && Close(taller.Right, wider.Right),
                $"Stretching up and down by the {name} corners: {taller} from {wider}.");
            // Only the right hand moves: only the right corner follows.
            var one = Go(pair.Left, (.72f, pair.Right.Y), taller);
            Require(one.Right < taller.Right - 60 && Close(one.Left, taller.Left) && Close(one.Top, taller.Top) && Close(one.Bottom, taller.Bottom),
                $"The right hand alone moved the {name} hold to {one} from {taller}.");
            // Together until they nearly touch: the smallest size, never less, and back without a jump.
            var small = Go((.5f, leftY), (.58f, rightY), one);
            Require(small.Width >= 240 - 1e-6 && small.Height >= 160 - 1e-6 && small.Width < 400, $"Closing the hands left the window at {small}.");
            var rigid = new CornerGrip(pair.Completion, pair.Frame());
            var fixedSize = Start;
            foreach (var frame in pair.To((.3f, leftY), (.7f, rightY))) { rigid.Update(frame); fixedSize = rigid.Follow(fixedSize, Screen1080, Smallest, resizable: false); }
            Require(Close(fixedSize.Width, 600, 1e-6) && Close(fixedSize.Height, 400, 1e-6), $"A window of fixed size was resized: {fixedSize}.");
        }
        Throws(() => _ = new CornerGrip(Completion(FrontLeft, FrontRight), new Pair(true, true, (.3f, .4f), (.7f, .4f)).Frame()), "opposite", "Two upper corners were held.");
        Require(!new CornerGrip(Completion(FrontLeft, BackRight), new GestureFrame(1, 1, Gone, Framed(true, false, .7f, .6f))).Anchored, "A hold without the left hand has a starting point.");
    }

    private static void LettingGo()
    {
        var pair = new Pair(true, false, (.32f, .4f), (.68f, .62f));
        CornerGrip Begin()
        {
            var fresh = new CornerGrip(pair.Completion, pair.Frame());
            for (int i = 0; i < 5; i++) { fresh.Update(pair.Frame()); fresh.Follow(Start, Screen1080, Smallest, true); }
            return fresh;
        }
        // Opening a hand: frozen at once, let go only when it shows for long enough.
        foreach (bool right in new[] { false, true })
        {
            var grip = Begin();
            long opened = pair.Time + 33;
            GestureFrame Opening() => right ? pair.Frame(second: Open(true, pair.Right.X, pair.Right.Y)) : pair.Frame(first: Open(false, pair.Left.X, pair.Left.Y));
            Require(grip.Update(Opening()) == GrabHold.Slipping && grip.Waiting == (right ? "your right hand" : "your left hand") && grip.Follow(Start, Screen1080, Smallest, true) == Start, "An open hand did not freeze the window.");
            int frames = 1;
            while (grip.State != GrabHold.Released && frames++ < 20) grip.Update(Opening());
            Require(grip.State == GrabHold.Released && frames >= GrabTracker.PairedReleaseFrames && pair.Time - opened >= GrabTracker.PairedReleaseMilliseconds &&
                pair.Time - opened < 300 && grip.ReleaseReason?.Contains("released", StringComparison.Ordinal) == true, $"Letting go took {frames} frames: {grip.ReleaseReason}.");
        }
        // A hand out of view for half a second: the window waits, and starts again from where the hands are then.
        var waiting = Begin();
        var frozen = waiting.Follow(Start, Screen1080, Smallest, true);
        for (int i = 0; i < 15; i++) Require(waiting.Update(pair.Frame(first: Gone)) == GrabHold.Lost &&
            waiting.Follow(frozen, Screen1080, Smallest, true) == frozen, "A hidden hand changed the window.");
        pair.Left = (.22f, .3f);
        Require(waiting.Update(pair.Frame()) == GrabHold.Held && waiting.Follow(frozen, Screen1080, Smallest, true).Left < frozen.Left - 100, "The returned hand did not reacquire its absolute position.");
        for (int i = 0; i < 60 && waiting.State != GrabHold.Released; i++) waiting.Update(pair.Frame(second: Gone));
        Require(waiting.State == GrabHold.Released && waiting.ReleaseReason == "your right hand left the camera", $"A hand that never came back: {waiting.ReleaseReason}.");

        // Crossed hands: while one covers the other, a sign that cannot be read is not a release; an open hand still is.
        pair.Left = (.45f, .48f); pair.Right = (.55f, .52f);
        var crossed = Begin();
        Require(CornerGrip.Cover(pair.LeftHand.HandRoom, pair.RightHand.HandRoom), "Overlapping hands were not noticed.");
        var blurred = pair.RightHand with { Corner = WindowCorner.None, CornerHeld = WindowCorner.None, Framing = false };
        for (int i = 0; i < 12; i++) Require(crossed.Update(pair.Frame(second: blurred)) == GrabHold.Lost, "A covered hand let the window go.");
        Require(crossed.Update(pair.Frame()) == GrabHold.Held, "The covered hand did not take its corner again.");
        for (int i = 0; i < 12 && crossed.State != GrabHold.Released; i++) crossed.Update(pair.Frame(second: blurred with { OpenShape = true }));
        Require(crossed.State == GrabHold.Released, "An open hand in front of the other one did not let the window go.");
        pair.Left = (.2f, .4f); pair.Right = (.8f, .62f);
        Require(!CornerGrip.Cover(pair.LeftHand.HandRoom, pair.RightHand.HandRoom), "Hands far apart were taken for crossed ones.");
        // Turning a held hand to its other face takes it off the corner.
        var turned = Begin();
        for (int i = 0; i < 12 && turned.State != GrabHold.Released; i++) turned.Update(pair.Frame(second: Framed(true, true, pair.Right.X, pair.Right.Y)));
        Require(turned.State == GrabHold.Released, "The right hand turned round and kept the lower right corner.");
    }

    private static void Practice(string output)
    {
        using var preview = new GestureActionPreview { Size = new Size(560, 360) };
        var pair = new Pair(true, false, (.35f, .42f), (.65f, .6f));
        var original = preview.Sample;
        preview.Complete(GestureDesktopAction.ResizeWindow, pair.Frame(), pair.Completion);
        Require(preview.Holding, "Practice did not hold the sample window by two corners.");
        var before = preview.Sample;
        Require(before != original && before.Left > .25 && before.Right < .75, $"Practice missed immediate placement: {before}.");
        foreach (var frame in pair.To((.3f, .42f), (.7f, .6f))) preview.Follow(frame);
        Require(preview.Holding && preview.Sample.Width > before.Width + .05 && Close(preview.Sample.Height, before.Height, .02) && preview.Title.Contains("two corners", StringComparison.Ordinal),
            $"Spreading the hands in Practice: {preview.Sample} from {before}, \"{preview.Title}\".");
        Capture(preview, Path.Combine(output, "practice-held.png"));
        var held = preview.Sample;
        for (int i = 0; i < 12; i++) preview.Follow(pair.Frame(second: Open(true, .78f, .6f)));
        Require(!preview.Holding && preview.Sample == held && preview.Title == "Resized ✓", "Practice did not place the sample window where it was last held.");
        preview.Restore();
        Require(preview.Title == "Sample window" && preview.Sample == original, "Practice did not bring its sample window back.");
    }

    // ---- Angela's recordings ----------------------------------------------------------------------

    internal static int ReplayOnly(string output, string[] paths)
    {
        int failures = 0;
        foreach (var path in paths)
        {
            try { Replay(path, output); }
            catch (Exception error) { Console.Error.WriteLine($"FAIL {Path.GetFileName(Path.GetDirectoryName(path))}: {error.Message}"); failures++; }
        }
        return failures == 0 ? 0 : 1;
    }

    private static void Replay(string path, string output)
    {
        var directory = Path.Combine(output, "hand-frame-replay");
        Directory.CreateDirectory(directory);
        string store = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".json");
        var library = new GestureLibrary(store);
        var id = library.Import(GestureLibraryView.BothHandsPresetPath);
        library.SetEnabled(id, true);
        var matcher = new GestureRuntime();
        matcher.Configure([library.Get(id)!]);
        CornerGrip? grip = null;
        var window = Start;
        int frames = 0, both = 0, held = 0, waiting = 0, grabs = 0, thumbs = 0;
        int lastHeld = 0;
        long lastTime = 0;
        double jump = 0, narrowest = double.MaxValue, widest = 0;
        var shown = new SortedDictionary<string, int>();
        var ends = new List<string>();
        foreach (string line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            var left = Recorded(root.GetProperty("Left"), false);
            var right = Recorded(root.GetProperty("Right"), true);
            long time = root.GetProperty("Elapsed100ns").GetInt64();
            var frame = new GestureFrame(++frames, time / 10_000, left, right, PreciseTimestamp100ns: time);
            foreach (var hand in new[] { left, right })
            {
                if (hand.Corner != WindowCorner.None) shown[hand.Corner.ToString()] = shown.GetValueOrDefault(hand.Corner.ToString()) + 1;
                if (hand.Corner != WindowCorner.None && hand.Sign is "Thumb up" or "Thumb down" or "Closed fist") thumbs++;
            }
            if (left.Corner != WindowCorner.None && right.Corner != WindowCorner.None) both++;
            var completion = matcher.Process(frame).Completion;
            if (grip is null)
            {
                if (completion is null || !CornerGrip.Fits(completion)) continue;
                grip = new CornerGrip(completion, frame);
                window = grip.Follow(Start, Screen1080, Smallest, true);
                lastHeld = frames;
                lastTime = time;
                grabs++;
                continue;
            }
            var hold = grip.Update(frame);
            if (hold == GrabHold.Released) { ends.Add($"frame {frames}: {grip.ReleaseReason}"); grip = null; continue; }
            if (hold != GrabHold.Held) { waiting++; continue; }
            held++;
            var next = grip.Follow(window, Screen1080, Smallest, true).Inside(Screen1080);
            double step = Math.Max(Math.Max(Math.Abs(next.Left - window.Left), Math.Abs(next.Right - window.Right)),
                Math.Max(Math.Abs(next.Top - window.Top), Math.Abs(next.Bottom - window.Bottom)));
            if (step > 180)
                Console.WriteLine($"MOTION {lastHeld}->{frames} in {(time - lastTime) / 10000d:0.0} ms, step {step:0}px, " +
                    $"edges {window.Left:0},{window.Top:0},{window.Right:0},{window.Bottom:0} to {next.Left:0},{next.Top:0},{next.Right:0},{next.Bottom:0}, " +
                    $"contacts {left.CornerPoint} {right.CornerPoint}");
            lastHeld = frames;
            lastTime = time;
            jump = Math.Max(jump, step);
            (narrowest, widest) = (Math.Min(narrowest, next.Width), Math.Max(widest, next.Width));
            window = next;
        }
        Console.WriteLine($"REPLAY {Path.GetFileName(Path.GetDirectoryName(path))}: {frames} frames; shown {string.Join(", ", shown.Select(pair => $"{pair.Key} {pair.Value}"))}; both hands framing {both}; " +
            $"holds {grabs}, held {held} frames, waiting {waiting}; largest step {jump:0} of 1920 px; width {(held == 0 ? "-" : $"{narrowest:0} to {widest:0}")}" +
            (ends.Count == 0 ? "" : "; ended " + string.Join(", ", ends)));
        Require(thumbs == 0, $"{thumbs} framing hands were also thumb signs.");
        Require(jump < 400, $"The window jumped {jump:0} px between accepted positions.");
    }

    private static GestureHandSample Recorded(JsonElement hand, bool right)
    {
        var joints = hand.GetProperty("LandmarksXYZ");
        if (!hand.GetProperty("Seen").GetBoolean() || joints.GetArrayLength() != 63) return Gone;
        var observation = new HandObservation { HasHand = true, TrackId = Math.Max(1, hand.GetProperty("TrackId").GetInt64()), Presence = hand.GetProperty("Presence").GetSingle(), Handedness = right ? 1 : 0 };
        int index = 0;
        foreach (var value in joints.EnumerateArray()) observation.Landmarks[index++] = value.GetSingle();
        index = 0;
        foreach (var value in hand.GetProperty("Scores").EnumerateArray()) observation.Ready[index++] = value.GetSingle();
        return Sample(observation, right);
    }

    // ---- Pictures for review ----------------------------------------------------------------------

    private static void Gallery(string output)
    {
        using var picture = new Bitmap(1180, 720, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(picture);
        g.Clear(Color.FromArgb(26, 34, 46));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using var font = new Font("Segoe UI", 10f);
        using var ink = new SolidBrush(Color.FromArgb(237, 242, 247));
        Color left = Color.FromArgb(121, 216, 199), right = Color.FromArgb(145, 181, 248);
        int x = 20;
        foreach (string sign in new[] { FrontLeft, BackLeft, FrontRight, BackRight })
        {
            bool leftHand = GestureHandCondition.Suits(sign, rightHand: false);
            var accent = leftHand ? left : right;
            SignIcons.Draw(g, sign, new RectangleF(x, 16, 200, 200), leftHand, accent);
            SignIcons.Draw(g, sign, new RectangleF(x + 206, 16, 40, 40), leftHand, accent);
            SignIcons.Draw(g, sign, new RectangleF(x + 206, 66, 22, 22), leftHand, accent);
            g.DrawString(sign, font, ink, x, 222);
            g.DrawString(SignIcons.Describe(sign), new Font("Segoe UI", 7.5f), ink, new RectangleF(x, 244, 270, 40));
            x += 290;
        }
        var window = new Rectangle(160, 360, 860, 300);
        using (var fill = new SolidBrush(Color.FromArgb(44, 58, 78))) g.FillRectangle(fill, window);
        int look = 0;
        foreach (var corner in new[] { WindowCorner.UpperLeft, WindowCorner.LowerLeft, WindowCorner.UpperRight, WindowCorner.LowerRight })
        {
            var view = new CameraView(.35f, .5f, .03f, .05f, .97f, .95f, CameraEdge.None, look == 3 ? CameraEdge.Right : CameraEdge.None);
            GrabIndicator.DrawGrip(g, Edges.At(window, corner), 1.5f, 8, GrabIndicator.Style(look++ switch { 1 => GrabIndicator.Look.Slipping, 3 => GrabIndicator.Look.Lost, _ => GrabIndicator.Look.Held }, 1000), view, corner);
        }
        picture.Save(Path.Combine(output, "hand-frames.png"), ImageFormat.Png);
    }

    // ---- Real windows of this check ---------------------------------------------------------------

    private static int OwnedWindows()
    {
        int result = 1;
        var thread = new Thread(() =>
        {
            using var window = OwnedForm("HandGI two-hand hold — owned test window", new Size(560, 360));
            window.MinimumSize = new Size(280, 180);
            using var dialog = OwnedForm("HandGI two-hand hold — owned dialog", new Size(420, 260));
            dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
            dialog.MaximizeBox = dialog.MinimizeBox = false;
            window.Shown += async (_, _) =>
            {
                try
                {
                    dialog.Show(window);
                    var actions = WindowGestureActions.CreateForOwnedTestWindows(window.Handle, dialog.Handle);
                    // Every screen of this desk: each has its own size and scale.
                    var screens = Screen.AllScreens;
                    for (int i = 0; i < screens.Length; i++)
                    {
                        var (area, suffix) = (screens[i].WorkingArea, i == 0 ? "" : $"-screen-{i + 1}");
                        window.WindowState = FormWindowState.Normal;
                        window.Location = new Point(area.Left + (area.Width - 560) / 2, area.Top + (area.Height - 360) / 2);
                        string where = $"on the {area.Width} × {area.Height} screen";
                        await Undisturbed(actions, () => HoldAndResize(actions, window, (true, false), "two-hand-hold-1" + suffix));
                        Console.WriteLine($"PASS native two-hand hold {where}: Front Left and Back Right hold the upper left and lower right corners; the window moves, stretches, stops at its smallest size and stays where it was let go");
                        await Undisturbed(actions, () => HoldAndResize(actions, window, (false, true), "two-hand-hold-2" + suffix));
                        Console.WriteLine($"PASS native two-hand hold {where}: Back Left and Front Right hold the lower left and upper right corners");
                    }
                    window.Location = new Point(screens[0].WorkingArea.Left + 200, screens[0].WorkingArea.Top + 200);
                    await Undisturbed(actions, () => Dialog(actions, window, dialog));
                    Console.WriteLine("PASS a fixed dialog moves on lock with the claw and both hands, preserving size and leaving its owner alone");
                    await Undisturbed(actions, () => Maximized(actions, window));
                    Console.WriteLine("PASS a maximized window restores to the two lock points, shrinks, and reaches all four physical edges");
                    await Undisturbed(actions, () => OneHand(actions, window));
                    Console.WriteLine("PASS a single locked frame places the top-left, as every Move sign does");
                    actions.CloseIndicator();
                    Require(actions.Indicator is null && actions.SecondIndicator is null, "A lock shape survived closing.");
                    result = 0;
                }
                catch (Exception error) { Console.WriteLine($"FAIL native two-hand hold: {error}"); }
                finally { dialog.Close(); window.Close(); }
            };
            Application.Run(window);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }

    // Someone may be using this computer: a click on another app ends the hold, as it must. Then the part runs again.
    private static async Task Undisturbed(WindowGestureActions actions, Func<Task> part)
    {
        for (int attempt = 1; ; attempt++)
        {
            try { await part(); return; }
            catch (Exception error) when (attempt < 6 && (error is InvalidOperationException) &&
                (actions.LastResult.Message.Contains("active app changed", StringComparison.Ordinal) || Form.ActiveForm is null))
            {
                Console.WriteLine($"AGAIN another app was used during this part (attempt {attempt}): {error.Message}");
                actions.Cancel();
                await Task.Delay(2500);
            }
        }
    }

    private static Form OwnedForm(string title, Size size)
    {
        var form = new Form { Text = title, StartPosition = FormStartPosition.CenterScreen, Size = size, BackColor = Color.FromArgb(28, 35, 46) };
        form.Controls.Add(new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, Text = "Camera OFF\n\nTwo hands hold this test window." });
        return form;
    }

    private static Rectangle Visible(Form window) =>
        WindowGestureActions.TryVisibleFrame(window.Handle, out var visible, out _, out _) ? visible : throw new InvalidOperationException("The window's visible frame could not be read.");

    private static async Task Follow(WindowGestureActions actions, IEnumerable<GestureFrame> frames)
    {
        foreach (var frame in frames)
        {
            actions.UpdateMove(frame, true);
            await Task.Delay(33);
        }
        await Task.Delay(250); // the window finishes following the last camera frame at display rate
        Require(actions.IsGrabbing, $"The hold ended while both hands kept it: {actions.LastResult.Message}");
    }

    private static async Task HoldAndResize(WindowGestureActions actions, Form window, (bool Left, bool Right) palms, string photo)
    {
        window.WindowState = FormWindowState.Normal;
        window.Size = new Size(560, 360);
        DesktopChecks.TakeForeground(window);
        await Task.Delay(150);
        float leftY = palms.Left ? .42f : .6f, rightY = palms.Left ? .6f : .42f;
        var pair = new Pair(palms.Left, palms.Right, (.36f, leftY), (.64f, rightY));
        var original = Visible(window);
        var frameAtLock = pair.Frame();
        // This ordinary target declares a minimum including its invisible non-client borders.
        // Compute the expected visible minimum from the form, independently of the placement code.
        var physical = WindowGestureActions.PhysicalBounds(window.Handle);
        var logical = Screen.FromHandle(window.Handle).Bounds;
        double scale = Math.Round(physical.Width * 96d / logical.Width) / 96d;
        var minimum = (Math.Ceiling(window.MinimumSize.Width * scale) - Math.Round(window.Width * scale) + original.Width,
            Math.Ceiling(window.MinimumSize.Height * scale) - Math.Round(window.Height * scale) + original.Height);
        var target = new CornerGrip(pair.Completion, frameAtLock).Follow(Edges.Of(original),
            Edges.Of(physical), minimum, true);
        var result = actions.Execute(pair.Completion, frameAtLock, true);
        Require(result.Success && actions is { IsHoldingCorners: true, IsGrabbing: true, IsMoving: true } && result.Message.Contains("corners", StringComparison.Ordinal),
            $"Two locked frames did not hold the window: {result.Message}");
        var (first, second) = (GestureHandCondition.Corner(pair.Completion.LeftSign), GestureHandCondition.Corner(pair.Completion.RightSign));
        void OnCorners(string when)
        {
            var now = Visible(window);
            Require(actions.Indicator is { Visible: true } one && one.HeldCorner == first && one.Corner == Edges.At(now, first) &&
                actions.SecondIndicator is { Visible: true } two && two.HeldCorner == second && two.Corner == Edges.At(now, second),
                $"The lock shapes are not on the held corners {when}: {actions.Indicator?.Corner} and {actions.SecondIndicator?.Corner}, window {now}.");
        }
        Require(actions.CornersWanted is Edges request && Close(request.Left, target.Left, 1) && Close(request.Top, target.Top, 1) &&
            Close(request.Right, target.Right, 1) && Close(request.Bottom, target.Bottom, 1), $"Missing lock-frame placement: {actions.CornersWanted}, expected {target}.");
        await Task.Delay(160); // Allow Windows to draw the request without giving HandGI a second camera frame.
        var before = Visible(window);
        Require(before != original && Close(before.Left, target.Left) && Close(before.Right, target.Right) &&
            Close(before.Top, target.Top) && Close(before.Bottom, target.Bottom), $"First frame drew {before}, expected {target}, original {original}.");
        OnCorners("at the start");
        await Follow(actions, Enumerable.Range(0, 6).Select(_ => pair.Frame()));
        Require(Visible(window) == before, $"The window moved when it was held: {Visible(window)} from {before}.");

        await Follow(actions, pair.To((.40f, leftY + .03f), (.68f, rightY + .03f)));
        var carried = Visible(window);
        Require(Close(carried.Width, before.Width, 2) && Close(carried.Height, before.Height, 2) && carried.Left > before.Left + 60 && carried.Top > before.Top + 20, $"Both hands together did not carry the window: {carried} from {before}.");
        OnCorners("after moving");

        await Follow(actions, pair.To((.34f, leftY + (palms.Left ? -.03f : .09f)), (.74f, rightY + (palms.Left ? .09f : -.03f))));
        var stretched = Visible(window);
        Require(stretched.Width > carried.Width + 150 && stretched.Height > carried.Height + 60 && stretched.Left < carried.Left - 40 && stretched.Right > carried.Right + 40,
            $"The hands apart did not stretch the window: {stretched} from {carried}.");
        // Older apps round the position and size independently in logical pixels.
        double rounding = Application.HighDpiMode == HighDpiMode.PerMonitorV2 ? .5 : 2;
        Require(actions.CornersWanted is Edges wanted && Close(wanted.Left, stretched.Left, rounding) && Close(wanted.Top, stretched.Top, rounding) &&
            Close(wanted.Right, stretched.Right, rounding) && Close(wanted.Bottom, stretched.Bottom, rounding),
            $"The window is not where the hands want it: {stretched}, wanted {actions.CornersWanted}.");
        OnCorners("after resizing");
        DesktopChecks.Photo(photo);

        await Follow(actions, pair.To((.49f, palms.Left ? .46f : .50f), (.53f, palms.Left ? .46f : .50f)));
        var small = Visible(window);
        // Compare with the test application's own minimum. Form.Size includes non-client borders.
        Require(Close(window.Width, window.MinimumSize.Width, 2) && Close(window.Height, window.MinimumSize.Height, 2),
            $"Closing the hands did not stop at the native minimum: {window.Size}, expected {window.MinimumSize}, visible {small}.");

        await Follow(actions, pair.To((.38f, leftY), (.64f, rightY)));
        var last = Visible(window);
        Require(last.Width > small.Width + 60, $"The window did not grow again: {last} from {small}.");
        for (int i = 0; i < 10; i++)
        {
            actions.UpdateMove(pair.Frame(second: Open(true, .64f + i * .02f, rightY)), true);
            await Task.Delay(33);
        }
        await Task.Delay(60);
        Require(!actions.IsGrabbing && !actions.IsHoldingCorners && actions.LastResult.Message.StartsWith("Window placed", StringComparison.Ordinal), $"Opening a hand did not let the window go: {actions.LastResult.Message}");
        Require(Visible(window) == last, $"The window moved while it was let go: {Visible(window)} from {last}.");
        await Task.Delay((int)GrabIndicator.ReleaseMilliseconds + 250);
        Require(actions.Indicator is { Visible: false } && actions.SecondIndicator is { Visible: false }, "A lock shape stayed on the screen.");
    }

    private static async Task Dialog(WindowGestureActions actions, Form window, Form dialog)
    {
        DesktopChecks.TakeForeground(dialog);
        await Task.Delay(150);
        var (original, owner) = (Visible(dialog), Visible(window));
        Require(actions.Execute(WindowGestureActionChecks.GrabCompletion(), WindowGestureActionChecks.ClawFrame(1, 10_000, .2f, .2f), true).Success,
            $"The claw did not take hold of a dialog: {actions.LastResult.Message}");
        await Task.Delay(160);
        var moved = Visible(dialog);
        Require(moved != original && moved.Size == original.Size && Visible(window) == owner, $"Claw failed to move only the dialog: {moved} from {original}.");
        actions.Cancel();
        var pair = new Pair(true, false, (.36f, .42f), (.64f, .6f));
        Require(actions.Execute(pair.Completion, pair.Frame(), true) is { Success: true } result && result.Message.Contains("fixed", StringComparison.Ordinal), $"The dialog was not held: {actions.LastResult.Message}");
        await Task.Delay(160);
        var before = Visible(dialog);
        Require(before != moved && before.Size == original.Size && Visible(window) == owner, $"Two-hand lock failed to place only the dialog: {before} from {moved}.");
        await Follow(actions, pair.To((.28f, .40f), (.60f, .58f)));
        var after = Visible(dialog);
        Require(after.Size == before.Size && after.Left < before.Left - 60 && Visible(window) == owner, $"The dialog did not move whole: {after} from {before}.");
        actions.Cancel();
        Require(!actions.IsMoving, "Stopping did not let the dialog go.");
    }

    private static async Task Maximized(WindowGestureActions actions, Form window)
    {
        DesktopChecks.TakeForeground(window);
        window.WindowState = FormWindowState.Maximized;
        await Task.Delay(400);
        var area = WindowGestureActions.PhysicalBounds(window.Handle);
        var pair = new Pair(true, false, (.25f, .3f), (.75f, .7f));
        var frameAtLock = pair.Frame();
        var expected = new CornerGrip(pair.Completion, frameAtLock).Follow(default, Edges.Of(area), default, true);
        Require(actions.Execute(pair.Completion, frameAtLock, true).Success, $"The maximized window was not held: {actions.LastResult.Message}");
        // No second observation. The indicator timer settles the restored frame using both original lock points.
        for (int i = 0; i < 50 && actions.CornersWanted is null; i++) await Task.Delay(16);
        Require(actions.CornersWanted is not null, $"Restore required another camera frame: {actions.LastResult.Message}");
        await Task.Delay(120);
        var off = Visible(window);
        Require(window.WindowState == FormWindowState.Normal && Close(off.Left, expected.Left) && Close(off.Top, expected.Top) &&
            Close(off.Right, expected.Right) && Close(off.Bottom, expected.Bottom), $"The maximized window restored to {off}, expected {expected}.");
        await Follow(actions, pair.To((.4f, .42f), (.6f, .58f)));
        var smaller = Visible(window);
        Require(smaller.Width < off.Width - 300 && smaller.Height < off.Height - 120 && smaller.Left > off.Left + 100, $"Closing the hands left it at {smaller} from {off}.");
        await Follow(actions, pair.To((.025f, .02f), (.975f, .98f)));
        CheckFullDisplay("while held");
        actions.Cancel();

        // Restore from maximized and request every physical pixel immediately, with no follow-up camera data.
        foreach (bool upperLeft in new[] { true, false })
        {
            window.WindowState = FormWindowState.Maximized;
            await Task.Delay(300);
            var edge = new Pair(upperLeft, !upperLeft, (.025f, upperLeft ? .02f : .98f), (.975f, upperLeft ? .98f : .02f));
            var single = edge.Frame();
            Require(single.Left.Corner != WindowCorner.None && single.Right.Corner != WindowCorner.None, "The corner fixture did not produce both signs.");
            Require(actions.Execute(edge.Completion, single, true).Success, "Full-display lock failed.");
            for (int i = 0; i < 50 && actions.CornersWanted is null; i++) await Task.Delay(16);
            await Task.Delay(150);
            Require(window.WindowState == FormWindowState.Normal && actions.CornersWanted == Edges.Of(area),
                $"First lock did not request every pixel: {actions.CornersWanted} on {area}.");
            CheckFullDisplay(upperLeft ? "at upper-left lock" : "at lower-left lock");
            actions.Cancel();
        }
        window.WindowState = FormWindowState.Normal;

        void CheckFullDisplay(string when)
        {
            var full = Visible(window);
            int tolerance = Application.HighDpiMode == HighDpiMode.PerMonitorV2 ? 0 : 2;
            Require(Close(full.Left, area.Left, tolerance) && Close(full.Top, area.Top, tolerance) &&
                Close(full.Right, area.Right, tolerance) && Close(full.Bottom, area.Bottom, tolerance),
                $"Both hands should span every visible edge {when}: {full}, monitor {area}.");
            Console.WriteLine($"PASS full display {when}: {full}, monitor {area}.");
        }
    }

    private static async Task OneHand(WindowGestureActions actions, Form window)
    {
        window.Size = new Size(560, 360);
        window.Location = new Point(200, 120);
        DesktopChecks.TakeForeground(window);
        await Task.Delay(150);
        var pair = new Pair(true, false, (.3f, .4f), (.6f, .5f));
        var original = Visible(window);
        var result = actions.Execute(Completion(GestureHandCondition.Indifferent, BackRight, lockLeft: false), pair.Frame(first: Gone), true);
        // A DPI-virtualized window may round its position by one pixel. Let
        // VerifyPosition read the settled DWM corner after its 200 ms delay.
        await Task.Delay(260);
        var before = Visible(window);
        Require(before != original && before.Size == original.Size, $"Single-frame lock failed to place the window: {before} from {original}.");
        Require(result.Success && actions is { IsGrabbing: true, IsHoldingCorners: false } && actions.Indicator is { HeldCorner: WindowCorner.UpperLeft } shape && shape.Corner == Edges.At(before, WindowCorner.UpperLeft),
            $"One locked frame did not hold its corner: {result.Message}, {actions.Indicator?.Corner}, {before}.");
        for (int i = 1; i <= 20; i++)
        {
            pair.Right = (.6f + Math.Min(i, 10) * .008f, .5f + Math.Min(i, 10) * .006f);
            actions.UpdateMove(pair.Frame(first: Gone), true);
            await Task.Delay(33);
        }
        await Task.Delay(260);
        var after = Visible(window);
        Require(after.Size == before.Size && after.Left > before.Left + 40 && after.Top > before.Top + 20 && actions.Indicator!.Corner == Edges.At(after, WindowCorner.UpperLeft),
            $"One hand did not move the window by its corner: {after} from {before}, lock shape {actions.Indicator!.Corner}.");
        actions.Cancel();
    }

    private static void Throws(Action action, string part, string message)
    {
        try { action(); }
        catch (ArgumentException error) when (error.Message.Contains(part, StringComparison.OrdinalIgnoreCase)) { return; }
        throw new InvalidOperationException(message);
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
