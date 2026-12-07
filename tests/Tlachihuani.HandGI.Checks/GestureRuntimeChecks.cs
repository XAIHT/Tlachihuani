// Tlachihuani — Angela López Mendoza · XAIHT
// Pure observed-frame replay. No camera, audio endpoint or Windows action is opened.
using HandGI.App;

internal static class GestureRuntimeChecks
{
    internal static int Run()
    {
        var tests = new (string Name, Action Run)[]
        {
            ("both signs must be simultaneous and held for 200 ms", PairedDwell),
            ("left and right labels cannot be exchanged", HandSides),
            ("one hand may hold while the other changes", OrderedSequence),
            ("wrong order never reaches a finish", WrongOrder),
            ("transient and uncertain signs reset dwell", Confidence),
            ("each gesture uses its saved confidence threshold", PerGestureConfidence),
            ("confirmed stages survive tracking loss while each new hold binds identity", Tracking),
            ("unknown and intermediate signs preserve stages and reset only pending dwell", LockedNoise),
            ("20 FPS Close survives a classification dropout in each hold and fires once", CloseWithDropouts),
            ("sampled installed Close attempt, modelled from the December 6 log", LoggedClose),
            ("unclassified time cannot satisfy a hold or accumulate across repeated dropouts", DropoutBudget),
            ("one missed reading at 15 and 20 FPS retains only supported hold time", CadenceDropout),
            ("a cadence change during a short dropout preserves only observed palm time", ChangingCadence),
            ("a real opposing sign or a different hand cannot bridge a classification gap", DropoutBoundaries),
            ("borderline scores can sustain only an acquired same-track sign for a bounded interval", BorderlineLimits),
            ("interrupted first holds keep their original countdown and exact deadline", FixedCountdown),
            ("held opening wait is opt-in, pays initial dwell and never repeats a held finish", OpeningWait),
            ("uncertainty, hand loss, identity change and stale frames end opening waits", OpeningWaitInterruptions),
            ("opening wait clocks remain independent across shared candidates and graph cycles", OpeningWaitBranches),
            ("passive stages and immediate finishes never enter an opening wait", OpeningWaitIneligible),
            ("both hands absent then long right palm and fist obey the saved opening policy", OpeningWaitAfterPreparation),
            ("25-percent release latches and prefixes use configured confidence", LowConfidenceRelease),
            ("only a stable shared-prefix branch eliminates its alternatives", SharedPrefixPruning),
            ("late high-confidence catch-up does not eliminate the leading sequence", LateConfidenceCatchup),
            ("unrelated roots cannot start inside an attempt", NoFreshRoot),
            ("a fleeting root sign cannot eliminate a different root before confirmation", FleetingRoot),
            ("pruned branches remain gone until timeout starts a new attempt", PrunedUntilTimeout),
            ("independent per-hand stage holds govern confirmation and deadlines", ConfiguredHold),
            ("precise monotonic timestamps preserve hold and timeout boundaries", PreciseBoundaries),
            ("stale frames and camera stalls cannot finish", Freshness),
            ("total deadline includes initial dwell", Deadline),
            ("completed gesture requires release before repeating", Rearm),
            ("20-FPS repeated Close counts the configured opening hold immediately", RepeatedCloseAt20Fps),
            ("held finishes and brief reopening noise cannot repeat Close", RearmNoise),
            ("rearming preserves longer holds across neutral release", RearmLongHold),
            ("rearming supports shared roots and distinct single-stage gestures", RearmSharedRoots),
            ("passive preparation still requires ordinary neutral release", RearmPassivePreparation),
            ("identical enabled sequences are ambiguous", Ambiguous),
            ("a short sequence cannot trigger inside a longer one", Prefix),
            ("branches select the observed pair", Branches),
            ("graph loops work within the total time limit", Cycles),
            ("disabled gestures are ignored and configuration is copied", DisabledAndSnapshot),
            ("invalid configuration cannot replace a working library", AtomicConfigure),
            ("1,000 definitions and a 100-stage sequence stay bounded", Capacity)
        };
        int failures = 0;
        foreach (var test in tests)
        {
            try { test.Run(); Console.WriteLine($"PASS {test.Name}"); }
            catch (Exception error) { failures++; Console.WriteLine($"FAIL {test.Name}: {error}"); }
        }
        Console.WriteLine($"Gesture runtime regressions: {tests.Length - failures}/{tests.Length} passed. Camera OFF; Windows actions not loaded.");
        return failures == 0 ? 0 : 1;
    }

    private static void PairedDwell()
    {
        var run = new Replay(Definition(("Open hand", "Closed fist")));
        Require(run.Push("Open hand", null).Completion is null, "One hand triggered a paired gesture.");
        Require(run.Push("Open hand", "Closed fist").Completion is null, "First frame completed.");
        Require(run.Push("Open hand", "Closed fist", 199).Completion is null, "Dwell was shortened.");
        var result = run.Push("Open hand", "Closed fist", 1);
        Require(result.Completion is not null && result.StartedGestureIds?.Count == 1, "The stable pair did not finish with a start event.");
    }
    private static void HandSides()
    {
        var run = new Replay(Definition(("Thumb up", "Thumb down")));
        Require(run.Hold("Thumb down", "Thumb up").Completion is null, "Swapped hands matched.");
        Require(run.Hold("Thumb up", "Thumb down").Completion is not null, "Anatomical sides did not match.");
    }
    private static void OrderedSequence()
    {
        var run = new Replay(Definition(("Open hand", "Closed fist"), ("Open hand", "Thumb up")));
        Require(run.Hold("Open hand", "Closed fist").MatchCount == 1, "Start not accepted.");
        Require(run.Push("Open hand", "Closed fist", 200).MatchCount == 1, "Holding start repeated a stage.");
        var result = run.Hold("Open hand", "Thumb up");
        Require(result.Completion is not null && result.MatchCount == 2, "One-hand transition failed.");
    }
    private static void WrongOrder()
    {
        var run = new Replay(Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"), ("Thumb down", "Closed fist")));
        Require(run.Hold("Thumb down", "Closed fist").Completion is null, "Finish alone executed.");
        run.Hold("Open hand", "Closed fist");
        Require(run.Hold("Thumb down", "Closed fist").Completion is null, "A middle stage was skipped.");
        run.Hold("Thumb up", "Closed fist");
        Require(run.Hold("Thumb down", "Closed fist").Completion is not null, "Ordered path failed.");
    }
    private static void Confidence()
    {
        foreach (float confidence in new[] { .54f, float.NaN, float.PositiveInfinity, -1f, 1.1f })
        {
            var run = new Replay(Definition(("Open hand", "Closed fist")));
            run.Push("Open hand", "Closed fist");
            run.Push("Open hand", "Closed fist", 100, confidence: confidence);
            Require(run.Push("Open hand", "Closed fist", 100).Completion is null, "Uncertain dwell was counted.");
            Require(run.Push("Open hand", "Closed fist", 200).Completion is not null, "Dwell did not recover.");
        }
    }
    private static void PerGestureConfidence()
    {
        var strict = Definition(("Open hand", "Closed fist"));
        strict.MinimumConfidence = .90f;
        var run = new Replay(strict);
        run.Push("Open hand", "Closed fist", confidence: .89f);
        Require(run.Push("Open hand", "Closed fist", 200, confidence: .89f).Completion is null, "A saved stricter threshold was ignored.");
        run.Push("Open hand", "Closed fist", confidence: .91f);
        Require(run.Push("Open hand", "Closed fist", 200, confidence: .91f).Completion?.MinimumConfidence == .90f,
            "Completion did not preserve its configured confidence threshold.");
        var ordinary = new Replay(Definition(("Open hand", "Closed fist")));
        ordinary.Push("Open hand", "Closed fist", confidence: .56f);
        Require(ordinary.Push("Open hand", "Closed fist", 200, confidence: .56f).Completion is not null,
            "A stable pair over the default threshold was rejected.");
    }
    private static void Tracking()
    {
        foreach (bool identityChange in new[] { false, true })
        {
            var run = new Replay(Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist")));
            run.Hold("Open hand", "Closed fist");
            var result = identityChange ? run.Push("Thumb up", "Closed fist", leftId: 9) : run.Push("Thumb up", "Closed fist", visible: false);
            Require(result.MatchCount == 1 && result.Status != GestureRuntimeStatus.Cancelled, "Tracking noise erased a confirmed stage.");
            long nextId = identityChange ? 10 : 9;
            run.Push("Thumb up", "Closed fist", leftId: nextId);
            Require(run.Push("Thumb up", "Closed fist", 199, leftId: nextId).Completion is null, "Reacquisition inherited another identity's dwell.");
            Require(run.Push("Thumb up", "Closed fist", 1, leftId: nextId).Completion is not null, "A fresh stable next-stage track could not finish.");
        }
        var duplicate = new Replay(Definition(("Open hand", "Closed fist")));
        duplicate.Push("Open hand", "Closed fist", leftId: 2);
        Require(duplicate.Push("Open hand", "Closed fist", 250, leftId: 2).Completion is null, "One track impersonated both hands.");
    }

    private static void LockedNoise()
    {
        var definition = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        definition.Sequence.TimeWindowSeconds = 2;
        var run = new Replay(definition);
        var first = run.Hold(null, "Open hand");
        Require(first.MatchCount == 1 && first.CurrentStateId == definition.Sequence.States[0].Id, "First stage not locked.");
        foreach (string? sign in new[] { "Peace and love", null, "Thumb up", "Thumb down" })
        {
            var noise = run.Push(null, sign, 100, visible: false, leftId: 99);
            Require(noise.MatchCount == 1 && noise.CurrentStateId == first.CurrentStateId && noise.Completion is null,
                "Intermediate sign or ignored-left change erased the locked stage.");
        }
        run.Push(null, "Closed fist");
        run.Push(null, null, 100);
        run.Push(null, "Closed fist", 100);
        Require(run.Push(null, "Closed fist", 199).Completion is null, "Two interrupted partial holds accumulated into a confirmed stage.");
        Require(run.Push(null, "Closed fist", 1).Completion?.GestureId == definition.Id, "Stable final hold failed after noise.");
    }

    private static void CloseWithDropouts()
    {
        var close = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        close.Action = GestureDesktopAction.CloseWindow;
        close.MinimumConfidence = .51f;
        close.Sequence.TimeWindowSeconds = 1;
        var run = new Replay(close);
        GestureRuntimeResult Observe(string? sign, float score = .51f) =>
            run.Push(null, sign, 50, rightConfidence: score);

        // Each hold has 100 ms of good observations on either side of a missed classification.
        // Use the exact saved score threshold on qualifying samples and realistic frame jitter.
        foreach (var sign in new[] { "Open hand", "Closed fist" })
        {
            Observe(sign); Observe(sign); Observe(sign);
            var dip = sign == "Open hand" ? Observe(null, .92f) : Observe(sign, .47f);
            Require(dip.Completion is null, "A missing classification finished a gesture.");
            run.Push(null, sign, 55, rightConfidence: .51f);
            var shortHold = Observe(sign);
            Require(shortHold.MatchCount == (sign == "Open hand" ? 0 : 1) && shortHold.Completion is null,
                "The gap between supporting frames counted toward the hold.");
            var locked = Observe(sign);
            Require(locked.MatchCount == (sign == "Open hand" ? 1 : 2), "A single dropout erased supported time.");
            if (sign == "Closed fist") Require(locked.Completion?.Action == GestureDesktopAction.CloseWindow,
                "The actual one-second Close definition did not complete.");
        }
        for (int i = 0; i < 6; i++) Require(Observe("Closed fist").Completion is null, "A held finish repeated Close.");
    }

    internal static int RunLoggedClose()
    {
        try { LoggedClose(); Console.WriteLine("PASS sampled Open hand to Closed fist. Camera off; no key sent."); return 0; }
        catch (Exception error) { Console.WriteLine($"FAIL sampled Open hand to Closed fist: {error.Message}"); return 1; }
    }

    private static void LoggedClose()
    {
        // Gesture/settings UI trace, 2026-12-06 23:11:45–46 local: this was sampled text,
        // not a saved camera stream. The 51% display that interrupted Holding is modelled
        // at .509 (below the saved .51 threshold); missing intermediate frames are not invented.
        var close = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        close.Action = GestureDesktopAction.CloseWindow;
        close.Sequence.TimeWindowSeconds = 1;
        close.MinimumConfidence = .51f;
        var runtime = new GestureRuntime();
        runtime.Configure([close]);
        (int Milliseconds, string? Sign, float Score)[] samples =
        [
            (664, "Open hand", .61f), (704, "Open hand", .53f), (841, "Open hand", .509f),
            (891, "Open hand", .53f), (944, "Open hand", .57f), (984, null, 0),
            (1036, "Closed fist", .82f), (1077, "Closed fist", .88f), (1128, "Closed fist", .91f),
            (1181, "Closed fist", .88f), (1224, "Closed fist", .89f), (1268, "Closed fist", .90f),
            (1453, "Closed fist", .89f), (1505, "Closed fist", .87f), (1544, "Closed fist", .85f),
            (1648, "Closed fist", .69f)
        ];
        int count = 0, furthest = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            var (ms, sign, score) = samples[i];
            var frame = Frame(i + 1, ms, null, sign);
            var result = runtime.Process(frame with { Right = frame.Right with { Confidence = score } });
            furthest = Math.Max(furthest, result.MatchCount);
            if (result.Completion is not { } completion) continue;
            Require(completion.GestureId == close.Id && completion.Action == GestureDesktopAction.CloseWindow &&
                ms >= 1236 && ms < 1664, "Unexpected action or premature/out-of-window completion.");
            count++;
        }
        Require(count == 1, $"Expected one Close, observed {count}. Furthest stage {furthest}/2.");
    }

    private static void BorderlineLimits()
    {
        var definition = Definition(("Indifferent", "Open hand")); definition.MinimumConfidence = .51f;
        var run = new Replay(definition);
        for (int i = 0; i < 8; i++)
            Require(run.Push(null, "Open hand", 50, rightConfidence: .509f).RemainingMilliseconds is null,
                "A borderline sample acquired the initial pose or started the deadline.");
        run.Push(null, "Open hand", rightConfidence: .51f);
        run.Push(null, "Open hand", 150, rightConfidence: .51f);
        for (int i = 0; i < 5; i++)
            Require(run.Push(null, "Open hand", 50, rightConfidence: .509f).Completion is null,
                "A borderline sample finished a stage while below its configured confidence.");
        Require(run.Push(null, "Open hand", rightConfidence: .51f).Completion is null,
            "A long below-threshold interval preserved a nearly completed hold.");
        Require(run.Push(null, "Open hand", 200, rightConfidence: .51f).Completion is not null,
            "The exact configured threshold could not acquire and complete a fresh hold.");
    }

    private static void DropoutBudget()
    {
        var definition = Definition(("Indifferent", "Closed fist"));
        var run = new Replay(definition);
        for (int i = 0; i < 10; i++)
        {
            Require(run.Push(null, "Closed fist", 25).Completion is null, "Intermittent fist evidence accumulated indefinitely.");
            Require(run.Push(null, "Closed fist", 25).Completion is null, "Repeated dropouts exceeded their total time budget.");
            Require(run.Push(null, null, 25).Completion is null, "An unknown frame completed a hold.");
        }
        var longGap = new Replay(definition);
        longGap.Push(null, "Closed fist"); longGap.Push(null, "Closed fist", 83); longGap.Push(null, "Closed fist", 83);
        longGap.Push(null, null, 83); longGap.Push(null, "Closed fist", 83);
        Require(longGap.Push(null, "Closed fist", 199).Completion is null, "Old evidence survived a 166 ms classification gap at slow cadence.");
        Require(longGap.Push(null, "Closed fist", 1).Completion is not null, "A fresh stable hold could not recover.");

        var timed = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        timed.Sequence.TimeWindowSeconds = .5;
        var deadline = new Replay(timed);
        deadline.Hold(null, "Open hand");
        deadline.Push(null, "Closed fist", 1);
        deadline.Push(null, "Closed fist", 100);
        deadline.Push(null, null, 50); deadline.Push(null, "Closed fist", 50);
        var expired = deadline.Push(null, "Closed fist", 99);
        Require(expired.Status == GestureRuntimeStatus.Cancelled && expired.Completion is null,
            "A paused per-sign hold extended the gesture deadline.");
    }

    private static void CadenceDropout()
    {
        foreach (int period in new[] { 50, 67 })
        {
            var run = new Replay(Definition(("Indifferent", "Open hand")));
            run.Push(null, "Open hand");
            run.Push(null, "Open hand", period);
            run.Push(null, "Open hand", period);
            run.Push(null, null, period);
            Require(run.Push(null, "Open hand", period).Completion is null,
                $"Unclassified time counted toward the hold at a {period} ms frame period.");
            int supported = 2 * period;
            while (supported + period < 200)
            {
                Require(run.Push(null, "Open hand", period).Completion is null, "A hold locked before 200 ms of support.");
                supported += period;
            }
            Require(run.Push(null, "Open hand", period).Completion is not null,
                $"A single unclear reading erased same-track evidence at a {period} ms frame period.");
        }
    }

    private static void ChangingCadence()
    {
        var run = new Replay(Definition(("Indifferent", "Open hand")));
        run.Push(null, "Open hand");
        for (int i = 0; i < 8; i++) run.Push(null, "Open hand", 16); // 128 ms of supported palm
        run.Push(null, null, 33); run.Push(null, null, 33);
        Require(run.Push(null, "Open hand", 33).Completion is null, "A 99 ms gap counted as palm time.");
        run.Push(null, "Open hand", 33);
        Require(run.Push(null, "Open hand", 33).Completion is null, "194 ms of supported palm locked early.");
        Require(run.Push(null, "Open hand", 33).Completion is not null,
            "The pending hold was erased when cadence changed from about 60 FPS to 30 FPS.");
    }

    private static void DropoutBoundaries()
    {
        var close = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        var peace = Definition(("Indifferent", "Open hand"), ("Indifferent", "Peace and love"));
        var branch = new Replay(close, peace);
        branch.Hold(null, "Open hand");
        branch.Push(null, "Closed fist"); branch.Push(null, "Closed fist", 150);
        branch.Push(null, null, 20); branch.Push(null, "Peace and love", 20);
        branch.Push(null, "Closed fist", 20);
        Require(branch.Push(null, "Closed fist", 199).Completion is null, "A confident competing sign preserved the old fist hold.");
        Require(branch.Hold(null, "Peace and love").Completion?.GestureId == peace.Id,
            "An incipient fist selected Close before the competing gesture stabilized.");

        var onlyLeft = Definition(("Open hand", "Indifferent"));
        foreach (bool changedTrack in new[] { true, false })
        {
            var hand = new Replay(onlyLeft);
            hand.Push("Open hand", null); hand.Push("Open hand", null, 150);
            hand.Push(null, null, 25, visible: changedTrack, leftId: changedTrack ? 9 : 1);
            hand.Push("Open hand", null, 25);
            Require(hand.Push("Open hand", null, 199).Completion is null, "A missing or substituted track preserved dwell.");
        }
    }

    private static void FixedCountdown()
    {
        var definition = Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
        definition.Sequence.TimeWindowSeconds = 1;
        var run = new Replay(definition);
        Require(run.Push("Open hand", "Closed fist").RemainingMilliseconds == 1000, "Timer did not start on first qualifying frame.");
        for (int i = 0; i < 9; i++)
        {
            var noise = run.Push(null, null, 100, visible: i % 2 == 0);
            Require(noise.MatchCount == 0 && noise.CurrentStateId is null && noise.Status == GestureRuntimeStatus.Idle &&
                noise.RemainingMilliseconds == 900 - 100 * i, "Interrupted first hold reset/extended its timer or looked confirmed.");
        }
        var before = run.Runtime.Expire(1000);
        Require(before.RemainingMilliseconds == 1 && before.Status != GestureRuntimeStatus.Cancelled, "The deadline expired early.");
        var expired = run.Runtime.Expire(1001);
        Require(expired.Status == GestureRuntimeStatus.Cancelled && expired.RemainingMilliseconds == 0,
            "Timer expiry waited for a new frame or exceeded the exact deadline.");
        Require(run.Push("Thumb up", "Closed fist", 101).Completion is null, "Expired progress accepted a finish.");
        run.Hold("Open hand", "Closed fist");
        Require(run.Hold("Thumb up", "Closed fist").Completion is not null, "A fresh attempt did not restart after timeout.");
    }

    private static void OpeningWait()
    {
        foreach (bool wait in new[] { false, true })
        {
            var gesture = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
            gesture.Sequence.TimeWindowSeconds = .7;
            gesture.Sequence.WaitWhileOpeningPoseHeld = wait;
            var run = new Replay(gesture);
            var locked = run.Hold(null, "Open hand");
            Require(locked.MatchCount == 1 && locked.RemainingMilliseconds == 500 && locked.OpeningPoseHeld == wait,
                "The opening hold was excluded or the mode was ignored.");
            for (int i = 0; i < 4; i++)
            {
                var held = run.Push("Thumb down", "Open hand", 100, visible: i % 2 == 1, leftId: i + 8);
                Require(held.RemainingMilliseconds == (wait ? 500 : 400 - i * 100),
                    "The countdown did not reflect the selected mode or the ignored hand affected it.");
            }
            var departed = run.Push(null, "Closed fist", 100);
            Require(!departed.OpeningPoseHeld && departed.RemainingMilliseconds == (wait ? 400 : 0),
                "Departure extended the deadline, or the original fixed deadline changed.");
            var result = run.Push(null, "Closed fist", 200);
            Require((result.Completion is not null) == wait, "Only the opted-in sequence should finish this slow opening.");
            Require(run.Push(null, "Closed fist", 300).Completion is null, "Holding the end pose repeated Close.");
        }
    }

    private static void OpeningWaitInterruptions()
    {
        var gesture = Definition(("Open hand", "Indifferent"), ("Closed fist", "Indifferent"));
        gesture.Sequence.WaitWhileOpeningPoseHeld = true;
        gesture.Sequence.TimeWindowSeconds = .8;
        foreach (var sample in new (string? Sign, float Confidence, bool Visible, long Id)[]
            { (null, 0, true, 1), ("Open hand", .54f, true, 1), ("Open hand", .95f, false, 1),
              ("Open hand", .95f, true, 4), ("Peace and love", .95f, true, 1) })
        {
            var run = new Replay(gesture);
            run.Hold("Open hand", null); run.Push("Open hand", null, 200);
            var changed = run.Push(sample.Sign, null, 100, sample.Confidence, sample.Visible, sample.Id);
            Require(!changed.OpeningPoseHeld && changed.MatchCount == 1 && changed.RemainingMilliseconds == 500,
                "An uncertain, changed or substituted opening sign bought extra time.");
            var back = run.Push("Open hand", null, 200);
            Require(!back.OpeningPoseHeld && back.RemainingMilliseconds == 300, "Re-entering the opening pose paused the clock again.");
            Require(run.Push("Open hand", null, 300).Status == GestureRuntimeStatus.Cancelled, "The hard transition deadline was extended.");
        }
        var stopped = new Replay(gesture);
        stopped.Hold("Open hand", null);
        Require(stopped.Runtime.Expire(stopped.Time + 100).RemainingMilliseconds == 600, "A UI-only poll consumed a confirmed waiting pose.");
        Require(stopped.Runtime.Expire(stopped.Time + GestureRuntime.MaximumFrameGapMilliseconds + 1).Status == GestureRuntimeStatus.Cancelled,
            "A stalled camera froze a gesture indefinitely.");
    }

    private static void OpeningWaitBranches()
    {
        var fixedClose = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        var waitingPeace = Definition(("Indifferent", "Open hand"), ("Indifferent", "Peace and love"));
        fixedClose.Sequence.TimeWindowSeconds = waitingPeace.Sequence.TimeWindowSeconds = .8;
        waitingPeace.Sequence.WaitWhileOpeningPoseHeld = true;
        var shared = new Replay(fixedClose, waitingPeace);
        shared.Hold(null, "Open hand");
        for (int i = 0; i < 7; i++) shared.Push(null, "Open hand", 100);
        Require(shared.Hold(null, "Closed fist").Completion is null, "An expired fixed branch borrowed another candidate's opening wait.");
        Require(shared.Hold(null, "Peace and love").Completion?.GestureId == waitingPeace.Id, "The surviving branch did not finish.");

        var cycle = Definition(("Indifferent", "Open hand"), ("Indifferent", "Peace and love"), ("Indifferent", "Closed fist"));
        cycle.Sequence.WaitWhileOpeningPoseHeld = true;
        cycle.Sequence.Connect(cycle.Sequence.States[1].Id, cycle.Sequence.States[0].Id);
        var loop = new Replay(cycle);
        Require(loop.Hold(null, "Open hand").OpeningPoseHeld, "The initial start was not armed.");
        loop.Hold(null, "Peace and love");
        Require(!loop.Hold(null, "Open hand").OpeningPoseHeld, "Looping to the start bought a second opening wait.");
    }

    private static void OpeningWaitIneligible()
    {
        var single = Definition(("Open hand", "Indifferent")); single.Sequence.WaitWhileOpeningPoseHeld = true;
        Require(new Replay(single).Hold("Open hand", null) is { Completion: not null, OpeningPoseHeld: false },
            "A one-stage gesture waited instead of finishing.");
        var passive = Definition(("Not present", "Indifferent"), ("Open hand", "Indifferent"));
        passive.Sequence.WaitWhileOpeningPoseHeld = true;
        var run = new Replay(passive);
        run.Push(null, null, visible: false);
        Require(run.Push(null, null, 200, visible: false) is { MatchCount: 1, RemainingMilliseconds: null, OpeningPoseHeld: false },
            "A passive start incorrectly became a timed opening wait.");
        Require(run.Hold("Open hand", null) is { MatchCount: 2, Completion: not null, OpeningPoseHeld: false },
            "The first actual sign waited instead of completing its finish.");
    }

    private static void OpeningWaitAfterPreparation()
    {
        foreach (bool wait in new[] { false, true })
        {
            var graph = Definition(("Not present", "Not present"), ("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
            graph.Action = GestureDesktopAction.CloseWindow;
            graph.Sequence.TimeWindowSeconds = 1.5;
            graph.Sequence.WaitWhileOpeningPoseHeld = wait;
            var run = new Replay(graph);
            run.Push(null, null, visible: false, rightVisible: false);
            for (int i = 0; i < 10; i++)
                Require(run.Push(null, null, 200, visible: false, rightVisible: false) is
                    { MatchCount: 1, OpeningPoseHeld: false, RemainingMilliseconds: null, Completion: null },
                    "Hands-absent preparation consumed time or armed a pose.");
            var opening = run.Hold(null, "Open hand");
            Require(opening.MatchCount == 2 && opening.OpeningPoseHeld == wait && opening.RemainingMilliseconds == 1300,
                "The first actual sign after preparation did not honor its hold or timing policy.");
            bool expired = false;
            for (int i = 0; i < 30; i++)
            {
                var held = run.Push(null, "Open hand", 100);
                expired |= held.Status == GestureRuntimeStatus.Cancelled && held.RemainingMilliseconds == 0;
                if (wait) Require(held.OpeningPoseHeld && held.RemainingMilliseconds == 1300,
                    "A continuously tracked opening hand after preparation used the transition budget.");
            }
            var result = run.Hold(null, "Closed fist");
            Require(expired == !wait && (result.Completion?.Action == GestureDesktopAction.CloseWindow) == wait,
                "Only the opted-in three-stage gesture should close after a three-second opening hold.");
        }
    }

    private static void LowConfidenceRelease()
    {
        var definition = Definition(("Indifferent", "Closed fist")); definition.MinimumConfidence = .25f;
        var run = new Replay(definition);
        run.Push(null, "Closed fist", rightConfidence: .30f);
        var first = run.Push(null, "Closed fist", 200, rightConfidence: .30f).Completion;
        Require(first is not null, "A stable sign above 25 percent failed.");
        for (int i = 0; i < 12; i++)
        {
            var held = run.Push(null, "Closed fist", 100, rightConfidence: .30f);
            Require(held.Completion is null && held.Status != GestureRuntimeStatus.Released,
                "A held low-confidence sign released or repeated through an implicit 55-percent threshold.");
        }
        run.Push(null, null);
        Require(run.Push(null, null, 250).Status == GestureRuntimeStatus.Released, "Actual release did not rearm.");
        run.Push(null, "Closed fist", rightConfidence: .30f);
        Require(run.Push(null, "Closed fist", 200, rightConfidence: .30f).Completion is { } repeated && repeated.Token != first!.Token,
            "Released low-confidence gesture did not get a new completion.");

        var shortOne = Definition(("Indifferent", "Open hand")); shortOne.MinimumConfidence = .25f;
        var longer = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist")); longer.MinimumConfidence = .25f;
        var prefix = new Replay(shortOne, longer);
        prefix.Push(null, "Open hand", rightConfidence: .30f);
        Require(prefix.Push(null, "Open hand", 200, rightConfidence: .30f).Status == GestureRuntimeStatus.Ambiguous,
            "Low-confidence short prefix executed.");
        for (int i = 0; i < 5; i++) Require(prefix.Push(null, "Open hand", 100, rightConfidence: .30f).Completion is null,
            "Suppressed low-confidence prefix restarted inside the same attempt.");
        prefix.Push(null, "Closed fist", rightConfidence: .30f);
        Require(prefix.Push(null, "Closed fist", 200, rightConfidence: .30f).Completion?.GestureId == longer.Id,
            "Suppression prevented the longer low-confidence sequence completing.");
    }

    private static void SharedPrefixPruning()
    {
        var close = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        var peace = Definition(("Indifferent", "Open hand"), ("Indifferent", "Peace and love"), ("Indifferent", "Thumb up"));
        var down = Definition(("Indifferent", "Open hand"), ("Indifferent", "Thumb down"), ("Indifferent", "Thumb up"));
        var run = new Replay(close, peace, down);
        run.Hold(null, "Open hand");
        run.Push(null, "Closed fist");
        Require(run.Push(null, "Closed fist", 100).Completion is null, "A fleeting fist executed Close.");
        Require(run.Hold(null, "Peace and love").MatchCount == 2, "Stable Peace did not select its branch.");
        Require(run.Hold(null, "Closed fist").Completion is null, "The rejected Close branch returned after Peace was confirmed.");
        Require(run.Hold(null, "Thumb down").Completion is null, "Another rejected branch restarted.");
        Require(run.Hold(null, "Thumb up").Completion?.GestureId == peace.Id, "The selected third stage did not finish.");
    }

    private static void LateConfidenceCatchup()
    {
        var lower = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"), ("Indifferent", "Thumb down"));
        var higher = Definition(("Indifferent", "Open hand"), ("Indifferent", "Peace and love")); higher.MinimumConfidence = .90f;
        var run = new Replay(lower, higher);
        run.Push(null, "Open hand", rightConfidence: .60f);
        Require(run.Push(null, "Open hand", 200, rightConfidence: .95f).MatchCount == 1, "Lower-threshold stage not confirmed.");
        run.Push(null, "Open hand", 200, rightConfidence: .95f); // Higher threshold catches up at existing depth 1.
        Require(run.Hold(null, "Closed fist").MatchCount == 2, "Late catch-up pruned the leading candidate.");
        Require(run.Hold(null, "Thumb down").Completion?.GestureId == lower.Id, "Leading sequence failed after late catch-up.");
    }

    private static void NoFreshRoot()
    {
        var active = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        var unrelated = Definition(("Indifferent", "Peace and love"), ("Indifferent", "Thumb up"));
        var run = new Replay(active, unrelated);
        run.Hold(null, "Open hand");
        Require(run.Hold(null, "Peace and love").Completion is null, "Unrelated root executed inside an attempt.");
        Require(run.Hold(null, "Thumb up").Completion is null, "Unrelated root accumulated stages inside an attempt.");
        Require(run.Hold(null, "Closed fist").Completion?.GestureId == active.Id, "Noise broke the original locked sequence.");
    }

    private static void FleetingRoot()
    {
        var fleeting = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        var intended = Definition(("Indifferent", "Peace and love"), ("Indifferent", "Thumb up"));
        var run = new Replay(fleeting, intended);
        run.Push(null, "Open hand"); run.Push(null, "Open hand", 20);
        Require(run.Hold(null, "Peace and love").MatchCount == 1, "A fleeting unconfirmed root locked out the intended root.");
        Require(run.Hold(null, "Thumb up").Completion?.GestureId == intended.Id, "Intended root did not finish after initial sign noise.");
    }

    private static void PrunedUntilTimeout()
    {
        var close = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        var other = Definition(("Indifferent", "Open hand"), ("Indifferent", "Peace and love"), ("Indifferent", "Thumb up"));
        close.Sequence.TimeWindowSeconds = other.Sequence.TimeWindowSeconds = 1;
        var run = new Replay(close, other);
        run.Hold(null, "Open hand");
        run.Hold(null, "Peace and love");
        Require(run.Hold(null, "Closed fist").Completion is null, "Pruned Close fired before timeout.");
        while (run.Time < 1001)
        {
            int elapsed = (int)Math.Min(100, 1001 - run.Time);
            Require(run.Push(null, null, elapsed).Completion is null, "Noise completed a pruned candidate.");
        }
        Require(run.Runtime.LastResult.Status == GestureRuntimeStatus.Cancelled, "Attempt did not expire at its original deadline.");
        run.Hold(null, "Open hand");
        Require(run.Hold(null, "Closed fist").Completion?.GestureId == close.Id, "Timeout did not permit a fresh Close attempt.");
    }

    private static void ConfiguredHold()
    {
        foreach (int hold in new[] { 50, 300 })
        {
            var definition = Definition(("Indifferent", "Open hand"));
            definition.Sequence.States[0].RightHoldMilliseconds = hold;
            definition.Sequence.States[0].LeftHoldMilliseconds = 10_000;
            var run = new Replay(definition);
            run.Push(null, "Open hand");
            Require(run.Push(null, "Open hand", hold - 1).Completion is null, "Configured hand hold was shortened.");
            Require(run.Push(null, "Open hand", 1).Completion is not null, "Configured hand hold or immediate Indifferent was not honored.");
        }
        var interrupted = Definition(("Indifferent", "Open hand")); interrupted.Sequence.States[0].RightHoldMilliseconds = 300;
        var noise = new Replay(interrupted);
        noise.Push(null, "Open hand"); noise.Push(null, "Open hand", 150);
        noise.Push(null, "Peace and love"); noise.Push(null, "Open hand");
        Require(noise.Push(null, "Open hand", 299).Completion is null, "Interrupted configured holds accumulated.");
        Require(noise.Push(null, "Open hand", 1).Completion is not null, "Fresh configured hold did not complete.");

        var paired = Definition(("Thumb up", "Thumb down"), ("Open hand", "Closed fist"));
        paired.Sequence.States[1].LeftHoldMilliseconds = 300;
        paired.Sequence.States[1].RightHoldMilliseconds = 50;
        var independent = new Replay(paired);
        independent.Hold("Thumb up", "Thumb down");
        independent.Push("Open hand", "Closed fist");
        independent.Push("Open hand", null, 150); // Only the right hold is interrupted.
        independent.Push("Open hand", "Closed fist", 100);
        Require(independent.Push("Open hand", "Closed fist", 50).Completion is not null,
            "Right-hand flicker erased the uninterrupted left-hand hold or used one shared hold clock.");

        var initial = Definition(("Open hand", "Closed fist"));
        initial.Sequence.States[0].LeftHoldMilliseconds = 300; initial.Sequence.States[0].RightHoldMilliseconds = 50;
        var firstPair = new Replay(initial);
        Require(firstPair.Push("Open hand", null).RemainingMilliseconds is null, "A partial initial pair started the timer.");
        firstPair.Push("Open hand", "Closed fist", 250);
        Require(firstPair.Push("Open hand", "Closed fist", 50).Completion is null, "Initial partial hand time leaked into the first full-pair hold.");
        Require(firstPair.Push("Open hand", "Closed fist", 249).Completion is null, "Initial left hold completed early.");
        Require(firstPair.Push("Open hand", "Closed fist", 1).Completion is not null, "Independent initial holds did not complete.");

        var repeatSign = Definition(("Open hand", "Closed fist"), ("Open hand", "Peace and love"));
        repeatSign.Sequence.States[0].LeftHoldMilliseconds = repeatSign.Sequence.States[0].RightHoldMilliseconds = 50;
        repeatSign.Sequence.States[1].LeftHoldMilliseconds = 300; repeatSign.Sequence.States[1].RightHoldMilliseconds = 50;
        var stages = new Replay(repeatSign);
        stages.Push("Open hand", "Closed fist"); stages.Push("Open hand", "Closed fist", 50);
        stages.Push("Open hand", "Peace and love");
        Require(stages.Push("Open hand", "Peace and love", 299).Completion is null, "Repeated sign reused the previous stage's shorter hold.");
        Require(stages.Push("Open hand", "Peace and love", 1).Completion is not null, "The second occurrence's longer hold was not honored.");

        var passive = Definition(("Not present", "Indifferent"), ("Thumb up", "Indifferent"));
        passive.Sequence.States[0].LeftHoldMilliseconds = 300;
        var preparation = new Replay(passive);
        preparation.Push(null, null, visible: false);
        var ready = preparation.Push(null, null, 300, visible: false);
        Require(ready.MatchCount == 1 && ready.RemainingMilliseconds is null, "Not present did not debounce outside the timed phase.");
        Require(preparation.Hold("Thumb up", null).Completion is not null, "Passive custom hold blocked the actual sign phase.");

        var fast = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"), ("Indifferent", "Thumb down"));
        foreach (var state in fast.Sequence.States) state.RightHoldMilliseconds = 50;
        var slow = Definition(("Indifferent", "Open hand"), ("Indifferent", "Peace and love"));
        foreach (var state in slow.Sequence.States) state.RightHoldMilliseconds = 300;
        var shared = new Replay(fast, slow);
        shared.Push(null, "Open hand");
        Require(shared.Push(null, "Open hand", 50).MatchCount == 1, "Fast shared-root hold did not confirm.");
        shared.Push(null, "Open hand", 250);
        shared.Push(null, "Closed fist");
        Require(shared.Push(null, "Closed fist", 50).MatchCount == 2, "Slow-root catch-up discarded the fast candidate.");
        shared.Push(null, "Thumb down");
        Require(shared.Push(null, "Thumb down", 50).Completion?.GestureId == fast.Id, "Fast candidate did not retain its configured hold.");

        var shortDeadline = Definition(("Indifferent", "Open hand"));
        shortDeadline.Sequence.States[0].RightHoldMilliseconds = 300; shortDeadline.Sequence.TimeWindowSeconds = .3;
        var deadline = new Replay(shortDeadline);
        deadline.Push(null, "Open hand");
        var timedOut = deadline.Push(null, "Open hand", 300);
        Require(timedOut.Completion is null && timedOut.Status == GestureRuntimeStatus.Cancelled,
            "Stable hold extended the total deadline or accepted at the expiration boundary.");
        foreach (int invalid in new[] { 0, -1, 10_001 })
        foreach (bool left in new[] { true, false })
        {
            var definition = Definition(("Open hand", "Closed fist"));
            if (left) definition.Sequence.States[0].LeftHoldMilliseconds = invalid;
            else definition.Sequence.States[0].RightHoldMilliseconds = invalid;
            try { new GestureRuntime().Configure([definition]); throw new InvalidOperationException("Invalid hand hold accepted."); }
            catch (ArgumentException) { }
        }
    }

    private static void PreciseBoundaries()
    {
        static GestureFrame Precise(long sequence, long ticks) => Frame(sequence, ticks / 10_000, null, "Open hand") with { PreciseTimestamp100ns = ticks };
        var definition = Definition(("Indifferent", "Open hand"));
        definition.Sequence.States[0].RightHoldMilliseconds = 1;
        definition.Sequence.TimeWindowSeconds = .1;
        var runtime = new GestureRuntime(); runtime.Configure([definition]);
        const long origin = 10_001;
        runtime.Process(Precise(1, origin));
        Require(runtime.Process(Precise(2, origin + 1)).Status == GestureRuntimeStatus.Holding,
            "Distinct fresh frames in the same integer millisecond were rejected as stale.");
        Require(runtime.Process(Precise(3, origin + 9_999)).Completion is null, "Integer-millisecond truncation confirmed a hand hold early.");
        Require(runtime.Process(Precise(4, origin + 10_000)).Completion is not null, "Exact precise hold boundary did not confirm.");

        definition.Sequence.States[0].RightHoldMilliseconds = 100;
        runtime.Configure([definition]); runtime.Process(Precise(1, origin));
        Require(runtime.Process(Precise(2, origin + 999_999)).Completion is null, "Precise hold fired one tick early.");
        var expired = runtime.Process(Precise(3, origin + 1_000_000));
        Require(expired.Completion is null && expired.Status == GestureRuntimeStatus.Cancelled && expired.RemainingMilliseconds == 0,
            "A completion was allowed at the exact precise expiration boundary.");
        runtime.Configure([definition]); runtime.Process(Precise(1, origin));
        Require(runtime.Expire100ns(origin + 999_999).RemainingMilliseconds == 1, "Display countdown did not round remaining partial milliseconds upward.");
        Require(runtime.Expire100ns(origin + 1_000_000).Status == GestureRuntimeStatus.Cancelled, "Precise timer expiry required another frame.");
        runtime.Configure([definition]);
        Require(runtime.Process(Frame(1, long.MaxValue)).Status == GestureRuntimeStatus.Cancelled, "Overflowing fallback timestamp was not rejected.");
        Require(runtime.Process(Frame(2, 1) with { PreciseTimestamp100ns = -1 }).Status == GestureRuntimeStatus.Cancelled,
            "Negative precise timestamp was not rejected.");
    }
    private static void Freshness()
    {
        var run = new Replay(Definition(("Open hand", "Closed fist")));
        run.Push("Open hand", "Closed fist");
        Require(run.Runtime.Process(Frame(run.Sequence, run.Time, "Open hand", "Closed fist")).Status == GestureRuntimeStatus.Cancelled, "Duplicate frame accepted.");
        Require(run.Push("Open hand", "Closed fist", 200).Completion is null, "Duplicate did not clear dwell.");
        run.Runtime.Expire(run.Time + 351);
        Require(run.Push("Open hand", "Closed fist", 351).Completion is null, "Camera gap completed a gesture.");
        Require(run.Hold("Open hand", "Closed fist").Completion is not null, "Fresh tracking did not recover.");
    }
    private static void Deadline()
    {
        var definition = Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
        definition.Sequence.TimeWindowSeconds = .3;
        var run = new Replay(definition);
        run.Hold("Open hand", "Closed fist");
        Require(run.Hold("Thumb up", "Closed fist").Completion is null, "A late finish fired.");
        Require(run.Runtime.LastResult.Status == GestureRuntimeStatus.Cancelled, "Timeout was not explained.");
    }
    private static void Rearm()
    {
        var run = new Replay(Definition(("Open hand", "Closed fist")));
        var first = run.Hold("Open hand", "Closed fist").Completion;
        Require(first is not null, "First completion missing.");
        for (int i = 0; i < 10; i++) Require(run.Push("Open hand", "Closed fist", 100).Completion is null, "Held pose repeated an action.");
        run.Push(null, null);
        Require(run.Push(null, null, 249).Status != GestureRuntimeStatus.Released, "Rearmed too quickly.");
        Require(run.Push(null, null, 1).Status == GestureRuntimeStatus.Released, "Release not recognized.");
        Require(run.Hold("Open hand", "Closed fist").Completion?.Token != first!.Token && run.Runtime.LastResult.Completion is not null, "New execution token missing.");
    }
    private static GestureDefinition RepeatCloseDefinition()
    {
        var definition = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        definition.Action = GestureDesktopAction.CloseWindow;
        definition.MinimumConfidence = .51f;
        definition.Sequence.TimeWindowSeconds = 1;
        foreach (var state in definition.Sequence.States)
            state.LeftHoldMilliseconds = state.RightHoldMilliseconds = 200;
        return definition;
    }
    private static GestureRuntimeResult HoldRightAt20Fps(Replay run, string sign, int hold = 200)
    {
        var result = run.Push(null, sign, 50, rightConfidence: .60f);
        Require(result.Completion is null, "The first frame completed a held sign.");
        for (int elapsed = 50; elapsed <= hold; elapsed += 50)
        {
            result = run.Push(null, sign, 50, rightConfidence: .60f);
            if (elapsed < hold) Require(result.Completion is null, "A sign completed before its configured hold.");
        }
        return result;
    }
    private static void RepeatedCloseAt20Fps()
    {
        var definition = RepeatCloseDefinition();
        var run = new Replay(definition);
        var tokens = new HashSet<Guid>();
        for (int attempt = 0; attempt < 4; attempt++)
        {
            var opening = HoldRightAt20Fps(run, "Open hand");
            Require(opening.MatchCount == 1 && opening.CurrentStateId == definition.Sequence.States[0].Id &&
                opening.RemainingMilliseconds == 800 && opening.StartedGestureIds?.Contains(definition.Id) == true,
                "Reopening needed a hidden release delay before the configured 200 ms hold.");
            var finish = HoldRightAt20Fps(run, "Closed fist").Completion;
            Require(finish is not null && finish.GestureId == definition.Id && tokens.Add(finish.Token),
                "A repeated 1-second Close failed or reused its execution token.");
        }
    }
    private static void RearmNoise()
    {
        var run = new Replay(RepeatCloseDefinition());
        HoldRightAt20Fps(run, "Open hand");
        Require(HoldRightAt20Fps(run, "Closed fist").Completion is not null, "Initial Close missing.");
        for (int frame = 0; frame < 40; frame++)
            Require(run.Push(null, "Closed fist", 50, rightConfidence: .60f).Completion is null,
                "Holding the completed fist repeated Close.");
        for (int attempt = 0; attempt < 3; attempt++)
        {
            // Three frames span only 100 ms: this is not a confirmed opening.
            for (int frame = 0; frame < 3; frame++)
                Require(run.Push(null, "Open hand", 50, rightConfidence: .60f).Completion is null,
                    "Brief reopening noise executed an action.");
            for (int frame = 0; frame < 8; frame++)
                Require(run.Push(null, "Closed fist", 50, rightConfidence: .60f).Completion is null,
                    "A transient opening rearmed the held finish.");
        }
        Require(HoldRightAt20Fps(run, "Open hand").MatchCount == 1, "Noise blocked a fresh full opening hold.");
        Require(HoldRightAt20Fps(run, "Closed fist").Completion is not null, "Valid Close could not follow reopening noise.");
    }
    private static void RearmLongHold()
    {
        var definition = RepeatCloseDefinition();
        definition.Sequence.States[0].RightHoldMilliseconds = 500;
        var run = new Replay(definition);
        HoldRightAt20Fps(run, "Open hand", 500);
        Require(HoldRightAt20Fps(run, "Closed fist").Completion is not null, "Initial long-hold Close failed.");
        run.Push(null, "Open hand", 50, rightConfidence: .60f);
        for (int elapsed = 50; elapsed <= 500; elapsed += 50)
        {
            var result = run.Push(null, "Open hand", 50, rightConfidence: .60f);
            Require(result.RemainingMilliseconds == 1000 - elapsed, "Rearming restarted the first-pair deadline.");
            Require(result.MatchCount == (elapsed == 500 ? 1 : 0), "Neutral release shortened or erased the configured 500 ms hold.");
        }
        Require(HoldRightAt20Fps(run, "Closed fist").Completion is not null, "Long-hold repeat did not complete within its original deadline.");
    }
    private static void RearmSharedRoots()
    {
        var close = RepeatCloseDefinition();
        var peace = RepeatCloseDefinition();
        peace.Sequence.States[1].RightSign = "Peace and love";
        var single = Definition(("Indifferent", "Thumb up"));
        single.MinimumConfidence = .51f;
        var run = new Replay(close, peace, single);
        HoldRightAt20Fps(run, "Open hand");
        Require(HoldRightAt20Fps(run, "Closed fist").Completion?.GestureId == close.Id, "Initial shared-root Close failed.");
        var opening = HoldRightAt20Fps(run, "Open hand");
        Require(opening.StartedGestureIds?.Contains(close.Id) == true && opening.StartedGestureIds.Contains(peace.Id),
            "Rearming chose one shared-root gesture before its branch was shown.");
        Require(HoldRightAt20Fps(run, "Peace and love").Completion?.GestureId == peace.Id, "The alternate shared-root branch was lost during rearm.");
        Require(HoldRightAt20Fps(run, "Thumb up").Completion?.GestureId == single.Id, "A different single-stage gesture could not rearm using its own hold.");
        for (int frame = 0; frame < 20; frame++)
            Require(run.Push(null, "Thumb up", 50, rightConfidence: .60f).Completion is null,
                "A held single-stage finish repeated without release.");
        Require(HoldRightAt20Fps(run, "Open hand").MatchCount == 1, "Shared roots did not recover after a single-stage gesture.");
        Require(HoldRightAt20Fps(run, "Closed fist").Completion?.GestureId == close.Id, "Close failed after the distinct single-stage gesture.");
    }
    private static void RearmPassivePreparation()
    {
        var definition = Definition(("Not present", "Indifferent"), ("Thumb up", "Indifferent"));
        var run = new Replay(definition);
        run.Push(null, null, visible: false);
        run.Push(null, null, 200, visible: false);
        Require(run.Hold("Thumb up", null).Completion is not null, "Initial passive preparation failed.");
        run.Push(null, null, visible: false);
        var waiting = run.Push(null, null, 200, visible: false);
        Require(waiting.Completion is null && waiting.Status != GestureRuntimeStatus.Released,
            "Absence alone bypassed the ordinary neutral release.");
        Require(run.Push(null, null, 50, visible: false).Status == GestureRuntimeStatus.Released,
            "Passive preparation could not release at 250 ms.");
        run.Push(null, null, visible: false);
        Require(run.Push(null, null, 200, visible: false).MatchCount == 1, "Passive preparation did not restart normally.");
        Require(run.Hold("Thumb up", null).Completion is not null, "Passive-start gesture did not repeat after ordinary release.");
    }
    private static void Ambiguous()
    {
        var run = new Replay(Definition(("Open hand", "Closed fist")), Definition(("Open hand", "Closed fist")));
        var result = run.Hold("Open hand", "Closed fist");
        Require(result.Status == GestureRuntimeStatus.Ambiguous && result.Completion is null, "Ambiguous sequence chose an action.");
    }
    private static void Prefix()
    {
        var shorter = Definition(("Open hand", "Closed fist"));
        var longer = Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
        var run = new Replay(shorter, longer);
        var prefix = run.Hold("Open hand", "Closed fist");
        Require(prefix.Status == GestureRuntimeStatus.Ambiguous && prefix.Completion is null, "Prefix executed prematurely.");
        Require(run.Hold("Thumb up", "Closed fist").Completion?.GestureId == longer.Id, "Longer continuation was blocked.");
        run.Push(null, null);
        run.Push(null, null, 250);
        Require(run.Hold("Open hand", "Closed fist").Status == GestureRuntimeStatus.Ambiguous,
            "Released prefix did not participate in the next attempt.");
    }
    private static void Branches()
    {
        var definition = Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
        var other = definition.Sequence.AddState("Thumb down", "Open hand", 0, 0);
        other.IsFinish = true;
        definition.Sequence.Connect(definition.Sequence.States[0].Id, other.Id);
        var run = new Replay(definition);
        run.Hold("Open hand", "Closed fist");
        Require(run.Hold("Thumb down", "Open hand").Completion?.StateId == other.Id, "Wrong branch selected.");
    }
    private static void Cycles()
    {
        var definition = Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"), ("Thumb down", "Closed fist"));
        definition.Sequence.Connect(definition.Sequence.States[1].Id, definition.Sequence.States[0].Id);
        var run = new Replay(definition);
        run.Hold("Open hand", "Closed fist");
        run.Hold("Thumb up", "Closed fist");
        run.Hold("Open hand", "Closed fist");
        run.Hold("Thumb up", "Closed fist");
        Require(run.Hold("Thumb down", "Closed fist").Completion is not null, "Valid loop failed.");
    }
    private static void DisabledAndSnapshot()
    {
        var disabled = Definition(("Open hand", "Closed fist"));
        disabled.Enabled = false;
        var enabled = Definition(("Open hand", "Closed fist"));
        var run = new Replay(disabled, enabled);
        enabled.Enabled = false;
        enabled.Sequence.States[0].LeftSign = "Thumb down";
        Require(run.Hold("Open hand", "Closed fist").Completion?.GestureId == enabled.Id, "Snapshot mutated or disabled duplicate participated.");
    }
    private static void AtomicConfigure()
    {
        var definition = Definition(("Open hand", "Closed fist"));
        var run = new Replay(definition);
        var invalid = definition.Clone();
        invalid.Sequence.States[0].RightSign = null;
        try { run.Runtime.Configure([invalid]); throw new InvalidOperationException("Invalid configuration accepted."); }
        catch (ArgumentException) { }
        Require(run.Hold("Open hand", "Closed fist").Completion?.GestureId == definition.Id, "Failed configure replaced valid runtime.");
    }
    private static void Capacity()
    {
        var definitions = Enumerable.Range(0, 1000).Select(_ => Definition(("Open hand", "Closed fist"))).ToArray();
        var run = new Replay(definitions);
        Require(run.Hold("Open hand", "Closed fist").Status == GestureRuntimeStatus.Ambiguous, "Large library chose an arbitrary action.");
        var stages = Enumerable.Range(0, 100).Select(index => (index % 2 == 0 ? "Thumb up" : "Thumb down", "Open hand")).ToArray();
        var longDefinition = Definition(stages);
        longDefinition.Sequence.TimeWindowSeconds = 60;
        var longRun = new Replay(longDefinition);
        GestureRuntimeResult? result = null;
        foreach (var (left, right) in stages) result = longRun.Hold(left, right);
        Require(result?.Completion is not null && result.MatchCount == 100, "100-stage sequence failed.");
    }

    internal static GestureDefinition Definition(params (string Left, string Right)[] stages)
    {
        var sequence = new GestureStateMachine();
        GestureState? prior = null;
        foreach (var (left, right) in stages)
        {
            var next = sequence.AddState(left, right, 80, sequence.States.Count * 120);
            if (prior is not null) { prior.IsFinish = false; sequence.Connect(prior.Id, next.Id); }
            next.IsFinish = true;
            prior = next;
        }
        return new GestureDefinition { Id = Guid.NewGuid(), Name = "Test gesture", Enabled = true, Action = GestureDesktopAction.MaximizeWindow, Sequence = sequence };
    }
    internal static GestureFrame Frame(long sequence, long timestamp, string? left = "Open hand", string? right = "Closed fist", float x = .5f, float y = .5f)
        => new(sequence, timestamp, new(true, 1, left, .95f, x, y), new(true, 2, right, .95f, x, y), false);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private sealed class Replay(params GestureDefinition[] definitions)
    {
        internal GestureRuntime Runtime { get; } = Create(definitions);
        internal long Sequence { get; private set; }
        internal long Time { get; private set; }
        internal GestureRuntimeResult Push(string? left, string? right, int elapsed = 1, float confidence = .95f, bool visible = true, long leftId = 1,
            float rightConfidence = .95f, bool rightVisible = true)
        {
            Time += elapsed;
            var frame = Frame(++Sequence, Time, left, right);
            return Runtime.Process(frame with { Left = frame.Left with { Confidence = confidence, Visible = visible, TrackId = leftId },
                Right = frame.Right with { Confidence = rightConfidence, Visible = rightVisible } });
        }
        internal GestureRuntimeResult Hold(string? left, string? right) { Push(left, right); return Push(left, right, 200); }
        private static GestureRuntime Create(GestureDefinition[] definitions) { var runtime = new GestureRuntime(); runtime.Configure(definitions); return runtime; }
    }
}
