// Tlachihuani — Angela López Mendoza · XAIHT
// Camera-off checks for the claw signs, the per-sign Lock and the window grab. Never opens a camera.
//   --claw-grab-regressions OUTPUT [FRAMES.jsonl]
// OUTPUT receives the sign-picture gallery and the lock-shape strip for review. FRAMES.jsonl is an
// optional landmark replay (frames.jsonl of --gesture-video-replay) of photographs whose first three
// shown hands are closed claws and the rest open claws; only its landmarks are read.
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.Json;
using HandGI.App;
using HandGI.Core.Vision;

internal static class ClawGrabChecks
{
    private const int Width = 1280, Height = 720;

    internal static int Run(string output, string? photoFrames = null)
    {
        try
        {
            Directory.CreateDirectory(output);
            VerifyEvidence();
            Console.WriteLine("PASS claw evidence: closed and open claws, a fist, cropped and malformed hands, and the hysteresis bands");
            VerifyConditions();
            Console.WriteLine("PASS claw signs match only their joint evidence, keep through the looser band, and Claw open overlaps Open hand");
            VerifyPhotographs(photoFrames);
            VerifyLockRules();
            Console.WriteLine("PASS Lock rules: finish stages only, hand signs only, Move window only, saved and reloaded with the gesture");
            VerifyRuntimeLock();
            Console.WriteLine("PASS a Claw open → Claw closed gesture completes with the right hand's Lock and stays latched while held");
            VerifyTracker();
            Console.WriteLine("PASS grab tracking: follows the palm, freezes at once while letting go, releases, waits for a lost hand and reacquires at the current position");
            VerifyFilter();
            Console.WriteLine("PASS One Euro filter: steady at rest, catches up in motion");
            VerifyFrameRoom();
            Console.WriteLine("PASS camera room from joints: each side is exactly how far the hand can slide before the claw (or the whole hand) leaves the picture; mirrored, shared, and carried with the hand frame");
            VerifyCameraReach();
            Console.WriteLine("PASS camera-to-screen lock: every pixel across the available travel, negative monitor origins, clamp and fallback");
            VerifyEdgeTracking();
            Console.WriteLine("PASS grab tracking at the camera's edges: limits measured on every frame (mirrored, two hands shared), a hand that leaves through an edge is named and waited for 1.2 s, one lost mid-picture lets go after 0.4 s, tracking resumes at the current position");
            VerifyPracticeReach();
            Console.WriteLine("PASS Practice maps immediately at lock, holds at edges and shows tracking loss");
            VerifyScaledWindow();
            RenderGallery(output);
            Console.WriteLine($"PASS sign pictures, lock shapes and camera maps rendered for review: {output}");
            Console.WriteLine("Claw, Lock and grab checks passed. Camera OFF.");
            return 0;
        }
        catch (Exception error) { Console.WriteLine($"FAIL claw/lock/grab: {error}"); return 1; }
    }

    // ---- Claw evidence from joints ------------------------------------------------------------

    private enum Pose { ClosedClaw, OpenClaw, Fist, Gap }

    // A right hand facing the camera, in pixels of a 1280×720 frame. Middle, ring and little fingers
    // are up unless the pose is a fist; the thumb and index tips are placed to give the wanted gap.
    private static HandObservation Hand(Pose pose, float gap = 0)
    {
        var points = new (float X, float Y, float Z)[21];
        points[0] = (640, 600, 0);
        points[1] = (600, 570, -5); points[2] = (575, 530, -8); points[3] = (560, 490, -10);
        points[5] = (600, 450, -6); points[6] = (590, 400, -9); points[7] = (585, 365, -11);
        points[9] = (640, 440, -6); points[13] = (680, 450, -6); points[17] = (715, 470, -6);
        bool fist = pose == Pose.Fist;
        for (int finger = 0; finger < 3; finger++)
        {
            int mcp = 9 + finger * 4;
            var (x, y, _) = points[mcp];
            points[mcp + 1] = fist ? (x, y - 45, -12) : (x, y - 60, -10);
            points[mcp + 2] = fist ? (x, y - 10, -25) : (x, y - 100, -14);
            points[mcp + 3] = fist ? (x, y + 25, -20) : (x, y - 135, -16);
        }
        // Hand length: max(|0-9| = 160, 1.5 × |5-17| ≈ 175) ≈ 175 px.
        float length = 1.5f * MathF.Sqrt(115 * 115 + 20 * 20);
        var thumb = (X: 560f, Y: 360f, Z: -12f);
        float distance = pose switch
        {
            Pose.ClosedClaw => .06f * length,
            Pose.OpenClaw => .85f * length,
            Pose.Fist => .05f * length,
            _ => gap * length,
        };
        points[4] = thumb;
        points[8] = (thumb.X + distance * .6f, thumb.Y - distance * .8f, thumb.Z);
        var observation = new HandObservation { HasHand = true, TrackId = 1 };
        for (int i = 0; i < 21; i++)
        {
            observation.Landmarks[i * 3] = points[i].X;
            observation.Landmarks[i * 3 + 1] = points[i].Y;
            observation.Landmarks[i * 3 + 2] = points[i].Z;
        }
        return observation;
    }

    private static void VerifyEvidence()
    {
        var closed = ClawEvidence.Measure(Hand(Pose.ClosedClaw), Width, Height);
        Require(closed.Measured && closed.Closed && !closed.Open && closed.RaisedFingers == 3, $"A closed claw was not recognized: {closed}.");
        var open = ClawEvidence.Measure(Hand(Pose.OpenClaw), Width, Height);
        Require(open.Open && !open.Closed && open.OpenHeld && !open.ClosedHeld, $"An open claw was not recognized: {open}.");
        var fist = ClawEvidence.Measure(Hand(Pose.Fist), Width, Height);
        Require(!fist.Closed && !fist.Open && fist.RaisedFingers == 0, $"A fist (fingers folded) was read as a claw: {fist}.");

        // Between the two start thresholds neither claw starts, and each held claw is kept by its looser threshold.
        foreach (var (gap, closedHeld, openHeld) in new[] { (.25f, true, false), (.30f, true, true), (.325f, false, true) })
        {
            var reading = ClawEvidence.Measure(Hand(Pose.Gap, gap), Width, Height);
            Require(!reading.Closed && !reading.Open, $"A gap of {gap} started a claw: {reading}.");
            Require(reading.ClosedHeld == closedHeld && reading.OpenHeld == openHeld, $"Hysteresis band wrong at gap {gap}: {reading}.");
        }
        Require(ClawEvidence.ClosedEnter < ClawEvidence.OpenKeep && ClawEvidence.OpenKeep < ClawEvidence.ClosedKeep &&
            ClawEvidence.ClosedKeep < ClawEvidence.OpenEnter, "The claw thresholds no longer form two overlapping hysteresis bands.");

        // A raised hand near the top of the picture: fingertips just past the edge still count as up.
        var high = Hand(Pose.ClosedClaw);
        for (int i = 0; i < 21; i++) high.Landmarks[i * 3 + 1] -= 320;
        Require(high.Landmarks[12 * 3 + 1] < 0 && high.Landmarks[10 * 3 + 1] > 0, "The high-hand fixture is not cropped as intended.");
        var raised = ClawEvidence.Measure(high, Width, Height);
        Require(raised.Closed && raised.RaisedFingers == 3, $"Fingertips just above the picture were not counted as up: {raised}.");

        var cropped = Hand(Pose.ClosedClaw);
        cropped.Landmarks[8 * 3] = Width + 40;
        Require(!ClawEvidence.Measure(cropped, Width, Height).Measured, "A fingertip outside the frame was measured.");
        var broken = Hand(Pose.ClosedClaw);
        broken.Landmarks[4 * 3 + 1] = float.NaN;
        Require(!ClawEvidence.Measure(broken, Width, Height).Measured, "A NaN landmark was measured.");
        Require(!ClawEvidence.Measure(Hand(Pose.ClosedClaw), 0, Height).Measured, "A zero-sized frame was measured.");
    }

    // ---- Claw signs in hand conditions --------------------------------------------------------

    private static GestureHandSample Sample(bool closed = false, bool open = false, bool closedHeld = false, bool openHeld = false,
        string? sign = null, float confidence = 0, float x = .5f, float y = .5f, long track = 2, bool openShape = false, bool fistShape = false,
        float gap = float.NaN) =>
        new(true, track, sign, confidence, x, y)
        {
            ClawClosed = closed, ClawOpen = open, ClawClosedHeld = closedHeld || closed, ClawOpenHeld = openHeld || open,
            OpenShape = openShape, FistShape = fistShape, PinchRatio = gap,
        };

    private static void VerifyConditions()
    {
        const string Closed = GestureHandCondition.ClawClosed, Open = GestureHandCondition.ClawOpen;
        Require(GestureStateMachine.Signs.Contains(Closed) && GestureStateMachine.Signs.Contains(Open), "The claw signs are missing from the catalog.");
        Require(GestureHandCondition.IsJointSign(Closed) && GestureHandCondition.IsJointSign(Open) && !GestureHandCondition.IsJointSign("Open hand"),
            "Joint signs are not identified.");
        Require(GestureHandCondition.Matches(Sample(closed: true), Closed) && !GestureHandCondition.Matches(Sample(closed: true), Open),
            "A closed claw did not match only Claw closed.");
        Require(GestureHandCondition.Matches(Sample(open: true), Open) && !GestureHandCondition.Matches(Sample(open: true), Closed),
            "An open claw did not match only Claw open.");
        // Joint signs ignore the classifier's confidence, but never match an absent or untracked hand.
        Require(GestureHandCondition.Matches(Sample(closed: true, confidence: 0), Closed, .99f), "Claw closed depended on the sign model's confidence.");
        Require(!GestureHandCondition.Matches(Sample(closed: true) with { Visible = false }, Closed), "An unseen hand matched Claw closed.");
        Require(!GestureHandCondition.Matches(Sample(closed: true, track: 0), Closed), "An untracked hand matched Claw closed.");
        // Hysteresis: the looser band keeps a held claw but never starts one.
        var loose = Sample(closedHeld: true);
        Require(!GestureHandCondition.Matches(loose, Closed) && GestureHandCondition.Sustains(loose, Closed, .55f),
            "The closed-claw keep band started a claw or did not keep one.");
        Require(!GestureHandCondition.Sustains(Sample(closedHeld: true, fistShape: true), Closed, .55f), "A fist kept a closed claw.");
        // A thumb resting on the index tip is a grip, not an open hand; an open claw can also be an open hand.
        Require(!GestureHandCondition.Matches(Sample(closed: true, sign: "Open hand", confidence: .95f), "Open hand"),
            "A closed claw was accepted as Open hand.");
        Require(GestureHandCondition.Overlaps(Open, "Open hand") && GestureHandCondition.Overlaps("Open hand", Open) &&
            !GestureHandCondition.Overlaps(Closed, Open) && !GestureHandCondition.Overlaps(Closed, "Open hand"),
            "Claw overlaps are wrong.");
        Require(GestureHandCondition.Hint(Closed).Contains("thumb", StringComparison.OrdinalIgnoreCase), "Claw closed has no hint.");
    }

    // ---- Angela's photographs (landmarks only) ------------------------------------------------

    private static void VerifyPhotographs(string? frames)
    {
        if (string.IsNullOrWhiteSpace(frames))
        {
            Console.WriteLine("SKIP photograph landmarks: no frames.jsonl given");
            return;
        }
        // Each photograph was shown for several frames after blank frames, so a run of frames that see a hand
        // is one photograph. Every frame of it is judged, not just one.
        var photos = new List<List<ClawEvidence.Reading>>();
        bool seenBefore = false;
        foreach (var line in File.ReadLines(frames))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var document = JsonDocument.Parse(line);
            ClawEvidence.Reading? reading = null;
            foreach (var side in new[] { "Right", "Left" })
            {
                var hand = document.RootElement.GetProperty(side);
                if (reading is not null || !hand.GetProperty("Seen").GetBoolean()) continue;
                var values = hand.GetProperty("LandmarksXYZ");
                if (values.GetArrayLength() != 63) continue;
                var observation = new HandObservation { HasHand = true, TrackId = 1 };
                int index = 0;
                foreach (var value in values.EnumerateArray()) observation.Landmarks[index++] = value.GetSingle();
                reading = ClawEvidence.Measure(observation, Width, Height);
            }
            if (reading is { } seen)
            {
                if (!seenBefore) photos.Add([]);
                photos[^1].Add(seen);
            }
            seenBefore = reading is not null;
        }
        Require(photos.Count == 10, $"Expected 10 photographs in the landmark replay, found {photos.Count}.");
        var summary = new List<string>();
        for (int i = 0; i < photos.Count; i++)
        {
            bool closed = i < 3;
            int right = photos[i].Count(reading => closed ? reading.Closed : reading.Open);
            var gaps = photos[i].Select(reading => reading.Gap).Order().ToArray();
            Require(right == photos[i].Count,
                $"Photograph {i + 1} should read as {(closed ? "Claw closed" : "Claw open")} in every frame: {right}/{photos[i].Count}, " +
                $"gaps {string.Join(", ", gaps.Select(gap => gap.ToString("0.000")))}, fingers up {string.Join(", ", photos[i].Select(r => r.RaisedFingers))}.");
            summary.Add($"{i + 1}:{gaps[gaps.Length / 2]:0.00}");
        }
        Console.WriteLine($"PASS Angela's photographs, every frame: 3 closed claws and 7 open claws (median gap per photograph {string.Join(" ", summary)})");
    }

    // ---- Lock rules and persistence -------------------------------------------------------------

    private static GestureStateMachine GrabSequence(bool lockRight = true)
    {
        var sequence = new GestureStateMachine { LockMilliseconds = 0 };
        var open = sequence.AddState(GestureHandCondition.Indifferent, GestureHandCondition.ClawOpen, 80, 0);
        var closed = sequence.AddState(GestureHandCondition.Indifferent, GestureHandCondition.ClawClosed, 80, 120);
        sequence.Connect(open.Id, closed.Id);
        open.IsFinish = false;
        closed.IsFinish = true;
        closed.RightLock = lockRight;
        return sequence;
    }

    private static void VerifyLockRules()
    {
        var sequence = GrabSequence();
        Require(sequence.Validate() is null, $"A valid grab gesture was rejected: {sequence.Validate()}.");
        Require(GestureLibrary.ActionProblem(sequence, GestureDesktopAction.MoveWindow) is null, "Move window refused a locked finish.");
        Require(GestureLibrary.ActionProblem(sequence, GestureDesktopAction.CloseWindow)?.Contains("Lock", StringComparison.Ordinal) == true,
            "A locked gesture was accepted for Close window.");
        Require(GestureLibrary.ActionProblem(sequence, GestureDesktopAction.None) is null, "A locked gesture without an action was refused.");

        var early = GrabSequence();
        early.States[0].RightLock = true;
        Require(early.Validate()?.Contains("finish stage", StringComparison.Ordinal) == true, "Lock on a non-finish stage was accepted.");
        var condition = GrabSequence();
        condition.States[1].LeftLock = true; // the left hand is Indifferent
        Require(condition.ValidateStructure()?.Contains("hand sign", StringComparison.Ordinal) == true, "Lock on Indifferent was accepted.");

        // Lock travels with copies and with the saved file; files from before Lock load with it off.
        var copy = sequence.Clone();
        Require(copy.States[1].RightLock && !copy.States[1].LeftLock, "Clone lost the Lock.");
        var json = JsonSerializer.Serialize(sequence);
        var loaded = JsonSerializer.Deserialize<GestureStateMachine>(json)!;
        Require(loaded.States[1].RightLock && !loaded.States[1].LeftLock && loaded.Validate() is null, "The saved file lost the Lock.");
        var legacy = JsonSerializer.Deserialize<GestureStateMachine>(json.Replace("\"RightLock\":true", "\"RightLockOld\":true", StringComparison.Ordinal))!;
        Require(!legacy.States.Any(state => state.LeftLock || state.RightLock), "A file without Lock loaded with a Lock.");
    }

    // ---- The runtime carries the Lock into the completion -------------------------------------

    private static GestureFrame Claw(long sequence, long time, bool closed, float x = .5f, float y = .5f, bool held = false) =>
        new(sequence, time, new GestureHandSample(false, 0, null, 0, 0, 0),
            Sample(closed: closed && !held, open: !closed, closedHeld: closed, x: x, y: y, gap: closed ? .1f : .6f));

    private static void VerifyRuntimeLock()
    {
        var definition = new GestureDefinition
        {
            Id = Guid.NewGuid(), Name = "Grab", Enabled = true, Action = GestureDesktopAction.MoveWindow, Sequence = GrabSequence()
        };
        var runtime = new GestureRuntime();
        runtime.Configure([definition]);
        long time = 1000, sequence = 0;
        GestureRuntimeResult result = runtime.Process(Claw(++sequence, time, closed: false));
        for (int i = 0; i < 12 && result.Completion is null; i++) result = runtime.Process(Claw(++sequence, time += 40, closed: false));
        for (int i = 0; i < 20 && result.Completion is null; i++) result = runtime.Process(Claw(++sequence, time += 40, closed: true));
        var completion = result.Completion ?? throw new InvalidOperationException($"The grab gesture did not complete: {result.Status} {result.Message}");
        Require(completion.RightLock && !completion.LeftLock && completion.Holds, "The completion lost the right hand's Lock.");
        Require(completion.RightSign == GestureHandCondition.ClawClosed, "The completion did not end on Claw closed.");
        // While the claw stays closed the runtime stays latched: no new attempt, no cancellation.
        for (int i = 0; i < 40; i++)
        {
            var held = runtime.Process(Claw(++sequence, time += 33, closed: true, x: .5f + i * .005f));
            Require(held.Completion is null && held.Status is not (GestureRuntimeStatus.Cancelled or GestureRuntimeStatus.Ambiguous),
                $"A held claw restarted or cancelled the gesture: {held.Status} {held.Message}");
        }
    }

    // ---- Grab tracking ---------------------------------------------------------------------------

    private static GestureCompletion GrabCompletion() => new(Guid.NewGuid(), Guid.NewGuid(), "Grab", GestureDesktopAction.MoveWindow,
        Guid.NewGuid(), GestureHandCondition.Indifferent, GestureHandCondition.ClawClosed, 0, 2, RightLock: true);

    private static void VerifyTracker()
    {
        long time = 5000, sequence = 0;
        var tracker = new GrabTracker(GrabCompletion(), Claw(++sequence, time, closed: true));
        Require(tracker.Anchored && tracker.State == GrabHold.Held, "The grab did not anchor on the closed claw.");
        Require(tracker.LockSign == GestureHandCondition.ClawClosed, "The grab is not held by Claw closed.");

        // Move the hand 0.2 of the camera frame at a steady pace: the grab follows, a little behind at first.
        // Camera x grows toward the user's left; the mirrored preview (and the screen) moves the other way.
        float x = .5f;
        for (int i = 0; i < 20; i++) tracker.Update(Claw(++sequence, time += 33, closed: true, x: x += .01f));
        for (int i = 0; i < 15; i++) tracker.Update(Claw(++sequence, time += 33, closed: true, x: x));
        Require(tracker.State == GrabHold.Held && Math.Abs(tracker.Mapped.X - .3) < .01 && Math.Abs(tracker.Mapped.Y - .5) < .002,
            $"The grab did not follow the palm: position {tracker.Mapped.X:0.000}, {tracker.Mapped.Y:0.000}.");
        var unmirrored = new GrabTracker(GrabCompletion(), Claw(++sequence, time += 33, closed: true) with { Mirror = false });
        for (int i = 0; i < 25; i++) unmirrored.Update(Claw(++sequence, time += 33, closed: true, x: .5f + Math.Min(i + 1, 10) * .01f) with { Mirror = false });
        Require(Math.Abs(unmirrored.Mapped.X - .6) < .01, $"An unmirrored camera moved the grab the wrong way: {unmirrored.Mapped.X:0.000}.");

        // Hysteresis band: the grip loosens but stays held, and keeps following.
        tracker.Update(Claw(++sequence, time += 33, closed: true, x: x += .01f, held: true));
        Require(tracker.State == GrabHold.Held, "The looser keep band dropped the grab.");

        // Letting go: the first opening frame freezes the grab; the window must not drift while the fingers open.
        double frozen = tracker.Mapped.X;
        Require(tracker.Update(Claw(++sequence, time += 33, closed: false, x: x + .05f)) == GrabHold.Slipping, "Opening the claw did not freeze the grab.");
        Require(tracker.Mapped.X == frozen, "The grab moved while the claw opened.");
        // Released after two opening frames spanning the release time (three frames at 30 per second).
        Require(tracker.Update(Claw(++sequence, time += 33, closed: false, x: x + .10f)) == GrabHold.Slipping, "One camera frame released the grab.");
        Require(tracker.Update(Claw(++sequence, time += 33, closed: false, x: x + .15f)) == GrabHold.Released, "The opened claw did not release the grab.");
        Require(tracker.Mapped.X == frozen && tracker.ReleaseReason == "the claw opened", $"Release moved the grab or gave a wrong reason: {tracker.ReleaseReason}.");

        // A single noisy frame does not release: closing again re-anchors at the current position.
        var steady = new GrabTracker(GrabCompletion(), Claw(++sequence, time += 33, closed: true));
        steady.Update(Claw(++sequence, time += 33, closed: false, x: .7f));
        Require(steady.Update(Claw(++sequence, time += 33, closed: true, x: .7f)) == GrabHold.Held, "One noisy frame released the grab.");
        for (int i = 0; i < 10; i++) steady.Update(Claw(++sequence, time += 33, closed: true, x: .7f));
        Require(Math.Abs(steady.Mapped.X - .3) < .002, $"The grab failed to resume at its current position: {steady.Mapped.X:0.000}.");

        // A hand that leaves the camera: the grab waits, then lets go after the lost time.
        var lost = new GrabTracker(GrabCompletion(), Claw(++sequence, time += 33, closed: true));
        var gone = new GestureFrame(++sequence, time += 33, new GestureHandSample(false, 0, null, 0, 0, 0), new GestureHandSample(false, 0, null, 0, 0, 0));
        Require(lost.Update(gone) == GrabHold.Lost, "A missing hand did not pause the grab.");
        Require(lost.Update(Claw(++sequence, time += 100, closed: true, x: .6f)) == GrabHold.Held, "The returning hand did not resume the grab.");
        Require(Math.Abs(lost.Mapped.X - .4) < .002, "The grab did not recover at the current hand position.");
        lost.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = time += 33 });
        Require(lost.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = time += GrabTracker.LostMilliseconds + 10 }) == GrabHold.Released &&
            lost.ReleaseReason == "the hand left the camera", "A hand gone for too long did not end the grab.");

        // Another hand appearing in view never steals the grab.
        var stolen = new GrabTracker(GrabCompletion(), Claw(++sequence, time += 33, closed: true));
        var other = Claw(++sequence, time += 33, closed: true, x: .9f) with { Right = Sample(closed: true, x: .9f, track: 7) };
        Require(stolen.Update(other) == GrabHold.Lost && Math.Abs(stolen.Mapped.X - .5) < .002, "A different tracked hand moved the grab.");

        // A picture too unclear to start a sign pauses the grab; it never counts as an opening claw.
        var blurGrab = new GrabTracker(GrabCompletion(), Claw(++sequence, time += 33, closed: true));
        blurGrab.Update(Claw(++sequence, time += 33, closed: true));
        for (int i = 0; i < 6; i++)
        {
            var blurFrame = Claw(++sequence, time += 33, closed: false, x: .8f);
            Require(blurGrab.Update(blurFrame with { Right = blurFrame.Right with { Unclear = true } }) == GrabHold.Lost &&
                Math.Abs(blurGrab.Mapped.X - .5) < .002, "An unclear picture released or moved the grab.");
        }
        Require(blurGrab.Update(Claw(++sequence, time += 33, closed: true, x: .6f)) == GrabHold.Held, "The grab did not resume after unclear pictures.");
        blurGrab.Update(Claw(++sequence, time += 33, closed: false, x: .6f));
        blurGrab.Update(Claw(++sequence, time += 33, closed: false, x: .6f));
        Require(blurGrab.Update(Claw(++sequence, time += 33, closed: false, x: .6f)) == GrabHold.Released, "A clear opening no longer released the grab.");

        // A hand that returns under a new identity continues the grab only when it is clear and near where it was lost.
        var renewGrab = new GrabTracker(GrabCompletion(), Claw(++sequence, time += 33, closed: true));
        renewGrab.Update(Claw(++sequence, time += 33, closed: true));
        renewGrab.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = time += 33 });
        var backFrame = Claw(++sequence, time += 33, closed: true, x: .56f, held: true);
        Require(renewGrab.Update(backFrame with { Right = backFrame.Right with { TrackId = 9 } }) == GrabHold.Held, "A hand back under a new identity did not continue the grab.");
        renewGrab.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = time += 33 });
        var farFrame = Claw(++sequence, time += 33, closed: true, x: .95f, held: true);
        Require(renewGrab.Update(farFrame with { Right = farFrame.Right with { TrackId = 11 } }) == GrabHold.Lost, "A far hand with a new identity took the grab.");
        var vagueFrame = Claw(++sequence, time += 33, closed: true, x: .56f, held: true);
        Require(renewGrab.Update(vagueFrame with { Right = vagueFrame.Right with { TrackId = 11, Unclear = true } }) == GrabHold.Lost, "An unclear hand with a new identity took the grab.");

        // A mirrored camera change ends it at once.
        var mirror = new GrabTracker(GrabCompletion(), Claw(++sequence, time += 33, closed: true));
        Require(mirror.Update(Claw(++sequence, time += 33, closed: true) with { Mirror = false }) == GrabHold.Released, "A camera mirror change kept the grab.");
    }

    private static void VerifyFilter()
    {
        var filter = new OneEuroFilter(GrabTracker.MinimumCutoffHz, GrabTracker.SpeedCoefficient, GrabTracker.DerivativeCutoffHz);
        var random = new Random(11);
        double spread = 0;
        (double X, double Y) last = (0, 0);
        double raw = 0;
        for (int i = 0; i < 90; i++)
        {
            // Jitter of ±0.002 of the frame (about 2.5 px on a 1280 px camera) while the hand is still.
            double jitterX = (random.NextDouble() - .5) * .004;
            last = filter.Filter(i / 30.0, .5 + jitterX, .5 + (random.NextDouble() - .5) * .004);
            if (i > 30) { spread = Math.Max(spread, Math.Abs(last.X - .5)); raw = Math.Max(raw, Math.Abs(jitterX)); }
        }
        Require(spread < raw * .6, $"The filter passed too much jitter at rest: {spread:0.0000} of {raw:0.0000}.");
        double target = .5;
        for (int i = 90; i < 120; i++) last = filter.Filter(i / 30.0, target += .02, .5);
        Require(Math.Abs(last.X - target) < .03, $"The filter lagged too far behind a fast move: {target - last.X:0.000}.");
    }

    // ---- The camera's room, from the joints ----------------------------------------------------------

    private static HandObservation Shifted(HandObservation hand, float dx, float dy)
    {
        var moved = new HandObservation { HasHand = true, TrackId = hand.TrackId };
        for (int i = 0; i < 21; i++)
        {
            moved.Landmarks[i * 3] = hand.Landmarks[i * 3] + dx;
            moved.Landmarks[i * 3 + 1] = hand.Landmarks[i * 3 + 1] + dy;
            moved.Landmarks[i * 3 + 2] = hand.Landmarks[i * 3 + 2];
        }
        return moved;
    }

    private static bool AllInside(HandObservation hand)
    {
        for (int i = 0; i < 21; i++)
        {
            float x = hand.Landmarks[i * 3], y = hand.Landmarks[i * 3 + 1];
            if (!(x >= 0 && x < Width && y >= 0 && y < Height)) return false;
        }
        return true;
    }

    private static bool About(double value, double expected, double tolerance = 1e-6) => Math.Abs(value - expected) <= tolerance;

    private static void VerifyFrameRoom()
    {
        var hand = Hand(Pose.ClosedClaw);
        var claw = FrameRoom.ForClaw(hand.Landmarks, Width, Height) ?? throw new InvalidOperationException("A closed claw had no room.");
        var whole = FrameRoom.ForHand(hand.Landmarks, Width, Height) ?? throw new InvalidOperationException("A whole hand had no room.");
        // Each side is exactly how far the hand slides before the claw stops being measured, or a joint leaves.
        foreach (var (side, dx, dy) in new[] { ("left", -1f, 0f), ("up", 0f, -1f), ("right", 1f, 0f), ("down", 0f, 1f) })
        {
            float Pixels(FrameRoom room) => side switch
            {
                "left" => room.Left * Width, "up" => room.Up * Height, "right" => room.Right * Width, _ => room.Down * Height,
            };
            float c = Pixels(claw), w = Pixels(whole);
            Require(c > 2 && ClawEvidence.Measure(Shifted(hand, dx * (c - 1), dy * (c - 1)), Width, Height).Measured,
                $"The claw stopped being measured before its {side} room ({c:0.0} px) was used up.");
            Require(!ClawEvidence.Measure(Shifted(hand, dx * (c + 1), dy * (c + 1)), Width, Height).Measured,
                $"The claw was still measured past its {side} room ({c:0.0} px).");
            Require(AllInside(Shifted(hand, dx * (w - 1), dy * (w - 1))) && !AllInside(Shifted(hand, dx * (w + 1), dy * (w + 1))),
                $"The whole hand's {side} room ({w:0.0} px) is not where its first joint leaves the picture.");
            Require(w <= c + 1e-3f, $"The whole hand has more {side} room than the claw it holds: {w:0.0} against {c:0.0} px.");
        }
        // The wrist may lie a knuckle width outside the picture, so a claw has more room below than its wrist alone.
        Require(claw.Down * Height > (Height - hand.Landmarks[1]) + 100, $"The claw's room below ignores the wrist's allowance: {claw.Down * Height:0.0} px.");

        var room = new FrameRoom(.1f, .2f, .3f, .4f);
        Require(room.Mirrored == new FrameRoom(.3f, .2f, .1f, .4f) && room.Mirrored.Mirrored == room, "Mirroring did not swap the left and right room.");
        Require(FrameRoom.Shared(room, new FrameRoom(.2f, .1f, .5f, .3f)) == new FrameRoom(.1f, .1f, .3f, .3f),
            "Two hands holding together were not given the smaller room on each side.");
        var broken = Shifted(hand, 0, 0);
        broken.Landmarks[8 * 3] = float.NaN;
        Require(FrameRoom.ForClaw(broken.Landmarks, Width, Height) is null && FrameRoom.ForHand(broken.Landmarks, Width, Height) is null &&
            FrameRoom.ForClaw(hand.Landmarks, 0, Height) is null, "An unknown joint or an empty picture was given a room.");
        // A joint already outside the picture leaves no room on that side, never a negative one.
        Require(FrameRoom.ForHand(Shifted(hand, -600, 0).Landmarks, Width, Height) is { Left: 0 }, "A joint outside the picture was given room.");

        // The hand frame carries both rooms to the gesture runtime, and forgets them when cleared.
        var frame = new HandGI.Core.Engine.HandFrame();
        frame.Set(hand, Width, Height);
        var copy = new HandGI.Core.Engine.HandFrame();
        frame.CopyTo(copy);
        var observed = HandGI.Core.Engine.GestureObservedHand.From(frame);
        Require(frame.ClawRoom == claw && frame.HandRoom == whole && copy.ClawRoom == claw && copy.HandRoom == whole &&
            observed.ClawRoom == claw && observed.HandRoom == whole, "The hand frame did not carry the camera room to the gesture runtime.");
        frame.Clear();
        Require(frame.ClawRoom is null && frame.HandRoom is null, "Clearing a hand frame kept its camera room.");
    }

    // ---- Camera edges = screen edges -------------------------------------------------------------------

    private static void VerifyCameraReach()
    {
        var limits = new CameraLimits(.05, .10, .95, .90);
        var screen = new Edges(100, 50, 2020, 1130);
        var center = CameraReach.Normalize((.5, .5), limits);
        var (x, y) = CameraReach.Move(center, screen);
        Require(About(x, 1059.5) && About(y, 589.5), $"Camera center did not place the upper-left at screen center: {x}, {y}.");
        var at = CameraReach.Normalize((.285, .69), limits);
        Require(About(at.X, .25) && About(at.Y, .75), $"The usable camera range did not map linearly: {at}.");
        Require(CameraReach.Normalize((-.5, 1.4), limits) == (0, 1) &&
            CameraReach.Normalize((1.4, -.5), null) == (1, 0), "An out-of-picture point escaped the screen.");
        // A malformed or too narrow measurement affects only its own axis.
        var narrow = CameraReach.Normalize((.2, .69), limits with { Left = .45, Right = .55 });
        Require(About(narrow.X, .2) && About(narrow.Y, .75) &&
            CameraReach.Normalize((.2, .7), new CameraLimits(double.NaN, 0, 1, double.PositiveInfinity)) == (.2, .7),
            "Bad camera room changed a valid axis or produced an invalid coordinate.");

        // Every integer destination is reachable. Include desktops left of and above the primary screen.
        foreach (var area in new[] { screen, new Edges(-2560, -640, 0, 960), new Edges(0, 0, 3840, 2160) })
        {
            int dx = Math.Max(0, (int)area.Width - 1), dy = Math.Max(0, (int)area.Height - 1);
            for (int i = 0; i <= Math.Max(dx, dy); i++)
            {
                int ix = Math.Min(i, dx), iy = Math.Min(i, dy);
                var hand = (.07 + .86 * ix / Math.Max(dx, 1), .12 + .76 * iy / Math.Max(dy, 1));
                var point = CameraReach.Move(CameraReach.Normalize(hand, limits), area);
                Require(Math.Round(point.X) == area.Left + ix && Math.Round(point.Y) == area.Top + iy,
                    $"Lost a pixel at {ix},{iy} on {area}: {point}.");
            }
        }

        var view = CameraView.Of(center, CameraEdge.None);
        var outside = CameraView.Of((0, 1), CameraEdge.Bottom);
        Require(outside.Pushing == (CameraEdge.Left | CameraEdge.Bottom) && outside.Exited == CameraEdge.Bottom,
            "The camera map lost its edge information.");
        Require(view.Looks(view with { X = view.X + .001f }) && !view.Looks(view with { X = view.X + .1f }) &&
            !view.Looks(view with { Pushing = CameraEdge.Top }) && !view.Looks(view with { Exited = CameraEdge.Right }),
            "The indicator does not detect visible changes.");
    }


    // ---- Grab tracking at the camera's edges -------------------------------------------------------------

    private static readonly GestureHandSample NoHand = new(false, 0, null, 0, 0, 0);

    // A claw frame whose hand carries its measured room; x and y are camera coordinates, as in Claw.
    private static GestureFrame RoomClaw(long sequence, long time, float x, float y, FrameRoom? room, bool closed = true)
    {
        var frame = Claw(sequence, time, closed, x, y);
        return frame with { Right = frame.Right with { ClawRoom = room } };
    }

    private static void VerifyEdgeTracking()
    {
        long time = 90_000, sequence = 9_000;
        var room = new FrameRoom(.25f, .2f, .2f, .3f);
        // Mirrored like the preview: the palm at camera x .7 is at .3, and its left room is the camera's right room.
        var tracker = new GrabTracker(GrabCompletion(), RoomClaw(++sequence, time, .7f, .5f, room));
        Require(tracker.Limits is CameraLimits limits && About(limits.Left, .1) && About(limits.Top, .3) && About(limits.Right, .55) &&
            About(limits.Bottom, .8), $"The camera limits were not measured around the mirrored palm: {tracker.Limits}.");
        tracker.Update(RoomClaw(++sequence, time += 33, .6f, .5f, room));
        Require(tracker.Limits is CameraLimits moved && About(moved.Left, .2) && About(moved.Right, .65),
            $"The camera limits were not measured again on the next frame: {tracker.Limits}.");
        var unmirrored = new GrabTracker(GrabCompletion(), RoomClaw(++sequence, time += 33, .7f, .5f, room) with { Mirror = false });
        Require(unmirrored.Limits is CameraLimits raw && About(raw.Left, .45) && About(raw.Right, .9),
            $"An unmirrored camera's limits are wrong: {unmirrored.Limits}.");
        // Both hands holding the grab: neither may leave the picture, so the room is what both have.
        var both = new GestureCompletion(Guid.NewGuid(), Guid.NewGuid(), "Two-hand grab", GestureDesktopAction.MoveWindow, Guid.NewGuid(),
            GestureHandCondition.ClawClosed, GestureHandCondition.ClawClosed, 1, 2, LeftLock: true, RightLock: true);
        var pair = new GrabTracker(both, new GestureFrame(++sequence, time += 33,
            Sample(closed: true, x: .3f, track: 1, gap: .1f) with { ClawRoom = new FrameRoom(.25f, .2f, .6f, .3f) },
            Sample(closed: true, x: .7f, track: 2, gap: .1f) with { ClawRoom = new FrameRoom(.6f, .25f, .2f, .3f) }));
        Require(pair.Limits is CameraLimits shared && About(shared.Left, .3) && About(shared.Top, .3) && About(shared.Right, .75) &&
            About(shared.Bottom, .8), $"Two hands did not share their room: {pair.Limits}.");

        // Held close to the camera's left edge (as the user sees it). The fingertips leave the picture first:
        // the claw cannot be measured although the hand is still tracked, and it left through the left edge.
        var edge = new FrameRoom(.10f, .2f, .03f, .3f);
        var atEdge = new GrabTracker(GrabCompletion(), RoomClaw(++sequence, time += 33, .85f, .5f, edge));
        Require(atEdge.Update(RoomClaw(++sequence, time += 33, .85f, .5f, edge)) == GrabHold.Held, "The grab at the camera's edge was not held.");
        var cropped = RoomClaw(++sequence, time += 33, .86f, .5f, null) with { Right = Sample(x: .86f, gap: float.NaN) };
        Require(atEdge.Update(cropped) == GrabHold.Lost && atEdge.LostEdge == CameraEdge.Left,
            $"A claw cropped at the left edge was not reported as leaving on the left: {atEdge.State} {atEdge.LostEdge}.");
        long lostAt = time;
        var gone = new GestureFrame(++sequence, time += 33, NoHand, NoHand);
        Require(atEdge.Update(gone) == GrabHold.Lost &&
            atEdge.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = time = lostAt + GrabTracker.LostMilliseconds + 50 }) == GrabHold.Lost &&
            atEdge.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = time = lostAt + GrabTracker.OutOfViewMilliseconds - 20 }) == GrabHold.Lost,
            "A hand that left through an edge was let go before the longer wait was over.");
        // Back in view: held from a new starting point, so nothing jumps, and the edge is forgotten.
        Require(atEdge.Update(RoomClaw(++sequence, time += 33, .6f, .5f, room)) == GrabHold.Held &&
            atEdge.LostEdge == CameraEdge.None, "The hand coming back did not resume the grab from a new starting point.");
        // Leaving through the edge again and staying away ends the grab after the longer wait.
        atEdge.Update(RoomClaw(++sequence, time += 33, .85f, .5f, edge));
        Require(atEdge.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = lostAt = time += 33 }) == GrabHold.Lost &&
            atEdge.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = time = lostAt + GrabTracker.OutOfViewMilliseconds }) == GrabHold.Released &&
            atEdge.ReleaseReason == "the hand left the camera", $"A hand gone through an edge for too long did not end the grab: {atEdge.State}.");

        // A hand lost in the middle of the picture was not near an edge: it is let go after the ordinary time.
        var middle = new GrabTracker(GrabCompletion(), RoomClaw(++sequence, time += 33, .5f, .5f, room));
        Require(middle.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = lostAt = time += 33 }) == GrabHold.Lost &&
            middle.LostEdge == CameraEdge.None &&
            middle.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = time = lostAt + GrabTracker.LostMilliseconds }) == GrabHold.Released,
            "A hand lost in the middle of the picture was waited for as long as one that left through an edge.");
        // Without a joint measurement, a palm centre at the picture's border tells the same.
        var border = new GrabTracker(GrabCompletion(), Claw(++sequence, time += 33, closed: true, x: .97f));
        border.Update(gone with { Sequence = ++sequence, TimestampMilliseconds = time += 33 });
        Require(border.Limits is null && border.LostEdge == CameraEdge.Left, $"A palm at the picture's border did not name its edge: {border.LostEdge}.");
    }

    // Practice holds its sample window with the same map, the practice area playing the screen.
    private static void VerifyPracticeReach()
    {
        using var preview = new GestureActionPreview();
        long time = 120_000, sequence = 12_000;
        // A hand whose joints reach .06 to each side, .20 above and .05 below its palm centre (camera coordinates).
        static FrameRoom Room(float x, float y) =>
            new(MathF.Max(0, x - .06f), MathF.Max(0, y - .20f), MathF.Max(0, 1 - x - .06f), MathF.Max(0, 1 - y - .05f));
        // Camera x .82 is .18 from the left of the mirrored preview: the claw closes near the camera's left edge.
        preview.Complete(GestureDesktopAction.MoveWindow, RoomClaw(++sequence, time, .82f, .5f, Room(.82f, .5f)), GrabCompletion());
        Require(preview.Holding, "Practice did not hold the sample window.");
        var first = preview.SampleCorner;
        Require(About(first.X, (.18 - .08) / .84) && About(first.Y, (.5 - .22) / .71) &&
            preview.Camera is { Pushing: CameraEdge.None }, $"Wrong first lock position in Practice: {first}, {preview.Camera}.");
        for (int i = 0; i < 3; i++) preview.Follow(RoomClaw(++sequence, time += 33, .82f, .5f, Room(.82f, .5f)));
        Require(preview.SampleCorner == first, "Stationary lock drifted.");
        for (int i = 1; i <= 60; i++)
            preview.Follow(RoomClaw(++sequence, time += 33, .94f, .5f, Room(.94f, .5f)));
        Require(About(preview.SampleCorner.X, 0) && preview.Camera is { Pushing: CameraEdge.Left },
            $"Practice did not stop at the left edge: corner {preview.SampleCorner}, camera map {preview.Camera}.");
        // The hand leaves through the left edge: the camera map names it.
        preview.Follow(new GestureFrame(++sequence, time += 33, NoHand, NoHand));
        Require(preview.GripLook == GrabIndicator.Look.Lost && preview.Camera is { Exited: CameraEdge.Left },
            $"Practice did not show the hand leaving on the left: {preview.GripLook}, {preview.Camera}.");
    }

    // ---- Older programs on screens with different scales -----------------------------------------------

    // Screens as an older program and Windows see them: in real pixels, in the program's units, and the scale.
    private sealed record Seen(Rectangle Real, Rectangle Own, double Scale)
    {
        internal static Seen At(Rectangle real, int dpi, int units)
        {
            double own = units / (double)dpi;
            return new(real, Rectangle.FromLTRB(Away(real.Left * own), Away(real.Top * own), Away(real.Right * own), Away(real.Bottom * own)), dpi / (double)units);
        }
    }

    private static int Away(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    // What Windows does with an older program's window, measured on two real screens on 15 December 2026 (370 of
    // 372 places; the other two were exact ties): everything follows from the window in the program's own units. The
    // screen Windows picks for it there gives a first scale; the screen it picks for the window at that scale gives the drawn one.
    private static (Point Outer, double Scale) DrawnByWindows(Seen[] screens, Point own, Size size)
    {
        double first = screens[Picked(screens.Select(s => s.Own), own.X, own.Y, size.Width, size.Height)].Scale;
        double scale = screens[Picked(screens.Select(s => s.Real), own.X * first, own.Y * first, size.Width * first, size.Height * first)].Scale;
        return (new Point(Away(own.X * scale), Away(own.Y * scale)), scale);
    }

    // The screen with the largest shared area, or the nearest one when none shares any; the first of equals.
    private static int Picked(IEnumerable<Rectangle> screens, double x, double y, double width, double height)
    {
        int best = 0, index = 0;
        double bestShared = -1, bestGap = double.MaxValue;
        foreach (var s in screens)
        {
            double shared = Math.Max(0, Math.Min(x + width, s.Right) - Math.Max(x, s.Left)) * Math.Max(0, Math.Min(y + height, s.Bottom) - Math.Max(y, s.Top));
            double gap = double.Hypot(Math.Max(0, Math.Max(s.Left - x - width, x - s.Right)), Math.Max(0, Math.Max(s.Top - y - height, y - s.Bottom)));
            if (shared > bestShared || (shared == bestShared && gap < bestGap)) (best, bestShared, bestGap) = (index, shared, gap);
            index++;
        }
        return best;
    }

    private static void VerifyScaledWindow()
    {
        // The copy of Windows first: asked in real pixels, as HandGI did before, it must put the window exactly where
        // Windows put it on the real screens (150 % main screen, 100 % screen to its right). So these checks can fail.
        Seen[] measured = [Seen.At(new(0, 0, 2560, 1600), 144, 96), Seen.At(new(2560, 0, 1920, 1080), 96, 96)];
        foreach (var (wanted, seen) in new[] { (new Point(2560, 0), new Point(1709, 0)), (new(2360, 40), new(1576, 27)),
            (new(2160, 40), new(2164, 41)), (new(2568, 0), new(2568, 0)) })
        {
            double under = wanted.X - 7 < 2560 ? 1.5 : 1;
            var (outer, scale) = DrawnByWindows(measured, new Point(Away((wanted.X - 7) / under), Away(wanted.Y / under)), new Size(520, 330));
            var corner = new Point(outer.X + Away(7 * scale), outer.Y);
            Require(corner == seen, $"The copy of Windows' rule draws {wanted} at {corner}, but Windows drew it at {seen}.");
        }

        var apart = new Carried();
        var shared = new Carried();
        int[] scales = [96, 120, 144, 168, 192, 240, 288];
        var main = new Rectangle(0, 0, 2560, 1600);
        Rectangle[] sides = [new(2560, 0, 1920, 1080), new(2560, 300, 1920, 1080), new(-1920, 200, 1920, 1080), new(400, -1080, 1920, 1080), new(200, 1600, 1920, 1080)];
        foreach (int units in new[] { 96, 144 })
            foreach (int mainDpi in scales)
                foreach (int sideDpi in scales)
                    foreach (var side in sides)
                        foreach (var size in new[] { new Size(520, 330), new Size(900, 620) })
                        {
                            if (mainDpi == sideDpi) continue;
                            Seen[] screens = [Seen.At(main, mainDpi, units), Seen.At(side, sideDpi, units)];
                            // The hand carries the window from screen to screen, to the far one's corner, and back.
                            // Two screens share units when the farther one has the higher scale.
                            bool share = screens[0].Own.IntersectsWith(screens[1].Own);
                            Carry(screens, size, main, side, share ? shared : apart, asAnswered: true);
                            if (share) Carry(screens, size, main, side, shared, asAnswered: false);
                        }
        // Three screens, three scales.
        foreach (int units in new[] { 96, 144 })
        {
            var left = new Rectangle(-1920, 100, 1920, 1080);
            var right = new Rectangle(2560, 0, 3840, 2160);
            Carry([Seen.At(main, 144, units), Seen.At(left, 96, units), Seen.At(right, 192, units)], new Size(700, 480), left, right, shared, asAnswered: true);
            Carry([Seen.At(main, 192, units), Seen.At(left, 144, units), Seen.At(right, 96, units)], new Size(700, 480), left, right, apart, asAnswered: true);
        }
        Require(apart.Retried == 0, $"A window was drawn in the wrong place {apart.Retried} times on screens that share no units.");
        Console.WriteLine($"PASS older programs, screens that share no units ({apart.Layouts} layouts, 100 to 300 %): in all {apart.Places} places the window is drawn where the lock shape is, " +
            $"at once; beside a border between two scales it waits at most {apart.Longest:0} px from the hand");
        Console.WriteLine($"PASS older programs, screens that share units ({shared.Layouts} layouts; not measured on real screens): whichever way Windows decides, the window ends where the lock shape is in all " +
            $"{shared.Places} places; {shared.Retried} windows were first drawn elsewhere and put right");
    }

    private sealed class Carried { internal int Layouts, Places, Retried; internal double Longest; }

    // asAnswered: Windows draws the window on the screen it picks for the place. Otherwise on the screen it was sent to,
    // the other way Windows might decide where two screens share units.
    private static void Carry(Seen[] screens, Size size, Rectangle from, Rectangle to, Carried total, bool asAnswered)
    {
        const double border = 7.33;
        total.Layouts++;
        var window = new ScaledWindow([.. screens.Select(s => new ScaledWindow.Display(s.Real, s.Scale))],
            (area, own) => Picked(screens.Select(s => own ? s.Own : s.Real), area.X, area.Y, area.Width, area.Height),
            size, new SizeF(size.Width - 14, size.Height - 7), new PointF((float)border, 0));
        static Point Middle(Rectangle r) => new(r.Left + r.Width / 2, r.Top + r.Height / 2);
        Point a = Middle(from), b = Middle(to);
        var path = new List<Point>();
        void Line(Point start, Point end) { for (int i = 0; i <= 60; i++) path.Add(new(start.X + (end.X - start.X) * i / 60, start.Y + (end.Y - start.Y) * i / 60)); }
        Line(a, b);
        Line(b, to.Location);
        Line(to.Location, b);
        Line(b, a);
        Line(a, from.Location);
        bool share = screens.Any(s => screens.Any(t => s != t && s.Own.IntersectsWith(t.Own)));
        double low = screens.Min(s => s.Scale), high = screens.Max(s => s.Scale);
        // Where two screens share units a window cannot stand across their border at all.
        double limit = Math.Max(size.Width, size.Height) * (share ? high : high - low) / 2 + ScaledWindow.KeepPixels + 12;
        // Where two screens share units, Windows may have no place near the hand for a window that does not fit on both.
        bool near = !share || (!asAnswered && screens.All(s => size.Width * s.Scale + 12 < s.Real.Width && size.Height * s.Scale + 12 < s.Real.Height));
        int current = 0, retried = 0;
        foreach (var wanted in path)
        {
            string where = $"{string.Join(" ", screens.Select(s => $"{s.Real} x{s.Scale:0.##}"))}, window {size}, hand {wanted}";
            var place = window.Find(wanted, current) ?? throw new InvalidOperationException($"No place was found: {where}.");
            var (outer, scale) = Draw(place);
            if (scale != screens[place.Display].Scale && place.Doubtful)
            {
                // HandGI sees the window elsewhere on the next display tick and places it again.
                Require(window.Misdrawn(scale, place), $"A window drawn elsewhere went unnoticed: {where}.");
                retried++;
                place = window.Find(wanted, current) ?? throw new InvalidOperationException($"No second place was found: {where}.");
                (outer, scale) = Draw(place);
            }
            var drawn = new Point(Away(outer.X + border * scale), outer.Y);
            Require(scale == screens[place.Display].Scale && Math.Abs(drawn.X - place.Corner.X) <= 1 && Math.Abs(drawn.Y - place.Corner.Y) <= 1,
                $"Windows would draw the window at {drawn} (x{scale:0.##}), not under the lock shape at {place.Corner} (x{screens[place.Display].Scale:0.##}): {where}.");
            double away = double.Hypot(place.Corner.X - wanted.X, place.Corner.Y - wanted.Y);
            if (near)
            {
                Require(away <= limit, $"The window waits {away:0} px from the hand, more than {limit:0}: {where}.");
                total.Longest = Math.Max(total.Longest, away);
            }
            total.Places++;
            current = place.Display;
        }
        Require(retried <= 1, $"One window was drawn elsewhere {retried} times: {string.Join(" ", screens.Select(s => $"{s.Real} x{s.Scale:0.##}"))}, window {size}.");
        total.Retried += retried;

        (Point Outer, double Scale) Draw(ScaledWindow.Place place)
        {
            if (asAnswered || !place.Doubtful) return DrawnByWindows(screens, place.Outer, size);
            double scale = screens[place.Display].Scale;
            return (new Point(Away(place.Outer.X * scale), Away(place.Outer.Y * scale)), scale);
        }
    }

    // ---- Pictures for review ----------------------------------------------------------------------

    private static void RenderGallery(string output)
    {
        string[] conditions = [.. GestureStateMachine.HandConditions];
        Color left = Color.FromArgb(121, 216, 199), right = Color.FromArgb(145, 181, 248);
        int[] sizes = [22, 40, 96];
        int cell = 112, labelHeight = 34, columns = conditions.Length;
        using (var gallery = new Bitmap(columns * cell + 24, 24 + (cell + labelHeight) * 2 + 140, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(gallery))
        {
            g.Clear(Color.FromArgb(26, 34, 46));
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using var font = new Font("Segoe UI", 8.5f);
            using var ink = new SolidBrush(Color.FromArgb(237, 242, 247));
            using var center = new StringFormat { Alignment = StringAlignment.Center };
            for (int row = 0; row < 2; row++)
            {
                bool rightHand = row == 1;
                for (int i = 0; i < columns; i++)
                {
                    var box = new RectangleF(12 + i * cell + 8, 12 + row * (cell + labelHeight), cell - 16, cell - 16);
                    SignIcons.Draw(g, conditions[i], box, leftHand: !rightHand, rightHand ? right : left);
                    g.DrawString((rightHand ? "R · " : "L · ") + conditions[i], font, ink,
                        new RectangleF(12 + i * cell, box.Bottom + 4, cell, labelHeight), center);
                }
            }
            // The small sizes the lists use, with a highlighted row behind them.
            int y = 24 + (cell + labelHeight) * 2;
            using var hover = new SolidBrush(Color.FromArgb(58, 75, 91));
            g.FillRectangle(hover, 12, y, columns * cell, 110);
            for (int row = 0; row < 2; row++)
            {
                int size = sizes[row], px = 20;
                foreach (var condition in conditions)
                {
                    SignIcons.Draw(g, condition, new RectangleF(px, y + 8 + row * 34, size, size), false, left);
                    px += size + 14;
                }
            }
            gallery.Save(Path.Combine(output, "sign-icons.png"), ImageFormat.Png);
        }

        // The lock shape in every look, on a sample window corner, at 100 % and 150 % scaling.
        var looks = new (GrabIndicator.Look Look, double Age, string Name, CameraView? Camera)[]
        {
            (GrabIndicator.Look.Gripping, 60.0, "Gripping", null), (GrabIndicator.Look.Gripping, 420.0, "Gripped", null),
            (GrabIndicator.Look.Held, 0.0, "Held", null), (GrabIndicator.Look.Slipping, 0.0, "Letting go", null),
            (GrabIndicator.Look.Lost, 0.0, "Hand lost", null), (GrabIndicator.Look.Releasing, 120.0, "Released", null),
        };
        // The camera map inside the corner: the hand between the places where the camera stops seeing its grip.
        // Shapes only: the camera's picture is never drawn.
        CameraView Map(float x, float y, CameraEdge pushing = CameraEdge.None, CameraEdge exited = CameraEdge.None) =>
            new(x, y, .08f, .09f, .92f, .91f, pushing, exited);
        var maps = new (GrabIndicator.Look Look, double Age, string Name, CameraView? Camera)[]
        {
            (GrabIndicator.Look.Held, 0.0, "Hand inside", Map(.45f, .55f)),
            (GrabIndicator.Look.Held, 0.0, "Near the edge", Map(.05f, .5f)),
            (GrabIndicator.Look.Held, 0.0, "Left edge", Map(.03f, .5f, CameraEdge.Left)),
            (GrabIndicator.Look.Held, 0.0, "Top left", Map(.02f, .03f, CameraEdge.Left | CameraEdge.Top)),
            (GrabIndicator.Look.Lost, 0.0, "Left at the top", Map(.5f, 0, exited: CameraEdge.Top)),
            (GrabIndicator.Look.Lost, 0.0, "Left top-left", Map(0, 0, exited: CameraEdge.Top | CameraEdge.Left)),
        };
        foreach (float scale in new[] { 1f, 1.5f })
        {
            RenderStrip(Path.Combine(output, $"lock-shapes-{scale * 100:0}.png"), looks, scale);
            RenderStrip(Path.Combine(output, $"camera-map-{scale * 100:0}.png"), maps, scale);
        }
    }

    // One cell per look: a sample window clipped to its own cell, the look's name on the dark strip below.
    private static void RenderStrip(string path, (GrabIndicator.Look Look, double Age, string Name, CameraView? Camera)[] cells, float scale)
    {
        int tile = (int)(220 * scale), label = (int)(30 * scale), gap = (int)(8 * scale);
        using var strip = new Bitmap(tile * cells.Length, tile + label, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(strip);
        g.Clear(Color.FromArgb(14, 18, 24));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var font = new Font("Segoe UI", 9 * scale);
        using var ink = new SolidBrush(Color.FromArgb(206, 215, 226));
        using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int i = 0; i < cells.Length; i++)
        {
            var pane = new RectangleF(i * tile, 0, tile - gap, tile);
            var corner = new PointF(pane.X + 70 * scale, 70 * scale);
            var saved = g.Save();
            g.SetClip(pane);
            using (var window = new GraphicsPath())
            {
                float radius = 8 * scale;
                window.AddRoundedRectangle(new RectangleF(corner.X, corner.Y, tile, tile), new SizeF(radius * 2, radius * 2));
                using var fill = new SolidBrush(Color.FromArgb(243, 243, 243));
                g.FillPath(fill, window);
                var inside = g.Save();
                g.SetClip(window, CombineMode.Intersect);
                using var bar = new SolidBrush(Color.FromArgb(225, 230, 236));
                g.FillRectangle(bar, corner.X, corner.Y, tile, 30 * scale);
                g.Restore(inside);
            }
            var (look, age, name, camera) = cells[i];
            GrabIndicator.DrawGrip(g, corner, scale, 8, GrabIndicator.Style(look, age), camera);
            g.Restore(saved);
            g.DrawString(name, font, ink, new RectangleF(pane.X, tile, pane.Width, label), centred);
        }
        strip.Save(path, ImageFormat.Png);
    }

    // ---- A watchable grab on a real window ---------------------------------------------------------

    internal static int RunDemo(string output)
    {
        Directory.CreateDirectory(output);
        foreach (var name in new[] { "holding.txt", "continue.txt", "result.txt" })
            File.Delete(Path.Combine(output, name));
        int result = 1;
        var thread = new Thread(() =>
        {
            using var window = new Form
            {
                Text = "HandGI grab demo — owned window (camera OFF)",
                StartPosition = FormStartPosition.Manual,
                Size = new Size(640, 400),
                BackColor = Color.FromArgb(28, 35, 46)
            };
            var work = Screen.PrimaryScreen!.WorkingArea;
            window.Location = new Point(work.Left + work.Width / 5, work.Top + work.Height / 5);
            window.Controls.Add(new Label
            {
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White,
                Font = new Font("Segoe UI", 12f),
                Text = "Camera OFF\n\nA scripted right-hand claw holds this window\nat its top-left corner and moves it."
            });
            window.Shown += async (_, _) =>
            {
                var actions = WindowGestureActions.CreateForOwnedTestWindow(window.Handle);
                try
                {
                    DesktopChecks.TakeForeground(window);
                    await Task.Delay(300);
                    long time = 10_000, sequence = 1;
                    // Frames carry the room the hand's joints leave, so the lock shape shows its camera map.
                    // RoomFrame takes the palm as seen in the mirrored preview: camera x .34 is preview x .66.
                    var start = WindowGestureActionChecks.RoomFrame(sequence, time, .5f, .5f);
                    var grab = actions.Execute(WindowGestureActionChecks.GrabCompletion(), start, true);
                    if (!grab.Success || !actions.IsGrabbing) throw new InvalidOperationException("The grab did not start: " + grab.Message);
                    await Task.Delay(500);
                    // A slow arc at camera pace: right and down, then a little up.
                    for (int i = 1; i <= 60; i++)
                    {
                        double t = i / 60.0;
                        float x = (float)(.5 - .16 * t), y = (float)(.5 + .12 * Math.Sin(t * Math.PI * .9));
                        actions.UpdateMove(WindowGestureActionChecks.RoomFrame(++sequence, time += 33, 1 - x, y), true);
                        await Task.Delay(33);
                    }
                    for (int i = 0; i < 10; i++)
                    {
                        actions.UpdateMove(WindowGestureActionChecks.RoomFrame(++sequence, time += 33, .66f, .53f), true);
                        await Task.Delay(33);
                    }
                    if (!actions.IsGrabbing) throw new InvalidOperationException("The grab ended early: " + actions.LastResult.Message);
                    var corner = actions.GrabCorner;
                    WindowGestureActions.TryVisibleFrame(window.Handle, out var visible, out _, out _);
                    File.WriteAllText(Path.Combine(output, "holding.txt"),
                        $"Holding. Lock shape corner {corner}; window visible top-left {visible.Location}; size {visible.Size}.");
                    Console.WriteLine($"HOLDING: lock shape at {corner}, window visible top-left {visible.Location}. Waiting for continue.txt.");
                    // Keep feeding the held claw so the grab stays alive while it is photographed.
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    while (!File.Exists(Path.Combine(output, "continue.txt")) && watch.Elapsed.TotalSeconds < 60)
                    {
                        actions.UpdateMove(WindowGestureActionChecks.RoomFrame(++sequence, time += 33, .66f, .53f), true);
                        await Task.Delay(33);
                    }
                    // The smoothing filter settles the last few pixels while the window is held still, so
                    // "where it was last held" is read here, just before the claw opens.
                    WindowGestureActions.TryVisibleFrame(window.Handle, out var held, out _, out _);
                    // Let go: the claw opens over three camera frames while the hand drifts, as real hands do.
                    for (int i = 0; i < 3; i++)
                    {
                        actions.UpdateMove(WindowGestureActionChecks.RoomFrame(++sequence, time += 33, .66f + i * .01f, .53f, closed: false), true);
                        await Task.Delay(33);
                    }
                    WindowGestureActions.TryVisibleFrame(window.Handle, out var placed, out _, out _);
                    bool ok = !actions.IsGrabbing && placed.Location == held.Location;
                    await Task.Delay(700);
                    string line = (ok ? "PASS" : "FAIL") + $": grabbed, moved and placed. Released: {actions.LastResult.Message} " +
                        $"Photographed at {visible.Location}, held at {held.Location}, placed at {placed.Location}.";
                    File.WriteAllText(Path.Combine(output, "result.txt"), line);
                    Console.WriteLine(line);
                    result = ok ? 0 : 1;
                }
                catch (Exception error)
                {
                    File.WriteAllText(Path.Combine(output, "result.txt"), "FAIL: " + error.Message);
                    Console.WriteLine("FAIL grab demo: " + error);
                }
                finally
                {
                    actions.CloseIndicator();
                    window.Close();
                }
            };
            Application.Run(window);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return result;
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
