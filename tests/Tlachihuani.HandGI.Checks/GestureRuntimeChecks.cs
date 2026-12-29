// Tlachihuani — Angela López Mendoza · XAIHT
// Pure observed-frame replay. No camera, audio endpoint or Windows action is opened.
using HandGI.App;
using HandGI.Core.Engine;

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
            ("a hand that leaves the camera cannot carry a locked stage into a later movement", HandAbsence),
            ("unknown and intermediate signs preserve stages and reset only pending dwell", LockedNoise),
            ("20 FPS Close survives a classification dropout in each hold and fires once", CloseWithDropouts),
            ("sampled installed Close attempt, modelled from the December 6 log", LoggedClose),
            ("with no lock time, every dropout restarts the hold and only the dropout uses the time limit", DropoutBudget),
            ("one missed reading at 15 and 20 FPS stays inside the lock time", CadenceDropout),
            ("a slow device's pictures count for the time they stand for; at 30 a second nothing changes", SlowPictures),
            ("missed readings inside the lock time keep it at a changing frame rate; longer gaps open it", ChangingCadence),
            ("a real opposing sign or a different hand cannot bridge a classification gap", DropoutBoundaries),
            ("borderline scores can sustain only an acquired same-track sign for a bounded interval", BorderlineLimits),
            ("interrupted first holds keep their original countdown and exact deadline", FixedCountdown),
            ("a sign missing for less than the lock time stays locked; longer unlocks it", LockTime),
            ("every stage needs lock time + its hold, at least; the timer counts only the moves (Angela's example)", AtLeastHolds),
            ("every held stage stays parked, and noise inside the lock time never unparks it", ParkedTimer),
            ("a stage that asks for an absent hand parks on that absence", NotPresentParking),
            ("both hands absent, then a long right palm and a fist, close the window", ParkingAfterPreparation),
            ("25-percent release latches and prefixes use configured confidence", LowConfidenceRelease),
            ("only a stable shared-prefix branch eliminates its alternatives", SharedPrefixPruning),
            ("late high-confidence catch-up does not eliminate the leading sequence", LateConfidenceCatchup),
            ("a passive hand in view cannot keep an unrelated gesture alive", PassiveDeadline),
            ("unrelated roots cannot start inside an attempt", NoFreshRoot),
            ("a fleeting root sign cannot eliminate a different root before confirmation", FleetingRoot),
            ("pruned branches remain gone until timeout starts a new attempt", PrunedUntilTimeout),
            ("independent per-hand stage holds govern confirmation and never use the time limit", ConfiguredHold),
            ("precise monotonic timestamps preserve hold and timeout boundaries", PreciseBoundaries),
            ("stale frames and camera stalls cannot finish", Freshness),
            ("holding never uses the time limit; a slow move between signs does", Deadline),
            ("completed gesture requires release before repeating", Rearm),
            ("a moving palm resists duplicate activation and still accepts deliberate release", MovingPalm),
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
        tests = [.. tests, .. GestureNoiseChecks.Tests, .. PresentConditionChecks.Tests];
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

    private static void HandAbsence()
    {
        // 8 December video 4: a fist locked the first stage, the hand left the camera for two
        // seconds, and an open hand on its return finished an action nobody asked for.
        var gesture = Definition(("Indifferent", "Closed fist"), ("Indifferent", "Open hand"));
        gesture.Sequence.TimeWindowSeconds = 5;
        var gone = new Replay(gesture);
        Require(gone.Hold(null, "Closed fist").MatchCount == 1, "The first stage did not lock.");
        GestureRuntimeResult? departed = null;
        for (int i = 0; i < 6; i++) departed = gone.Push(null, null, 100, rightVisible: false);
        Require(departed!.Status == GestureRuntimeStatus.Cancelled, "A hand that left the camera kept its locked stage.");
        gone.Push(null, "Open hand", 100);
        Require(gone.Push(null, "Open hand", 200).Completion is null, "A later open hand finished a gesture whose hand had left.");

        // A brief loss keeps the stage. An unassigned hand might be either one, so it never counts as gone.
        foreach (bool uncertain in new[] { false, true })
        {
            var brief = new Replay(gesture);
            brief.Hold(null, "Closed fist");
            for (int i = 0; i < (uncertain ? 12 : 4); i++)
                Require(brief.Push(null, null, 100, rightVisible: false, uncertain: uncertain).Status != GestureRuntimeStatus.Cancelled,
                    uncertain ? "An unassigned hand was treated as gone." : "A brief tracking loss erased a locked stage.");
            brief.Push(null, "Open hand", 100);
            Require(brief.Push(null, "Open hand", 200).Completion is not null, "The locked stage did not finish after the hand returned.");
        }

        // Only hands the next stage needs matter: an ignored hand may leave.
        var ignored = new Replay(gesture);
        ignored.Hold(null, "Closed fist");
        for (int i = 0; i < 8; i++) ignored.Push(null, "Closed fist", 100, visible: false);
        ignored.Push(null, "Open hand", 100);
        Require(ignored.Push(null, "Open hand", 200).Completion is not null, "The absent ignored hand ended the gesture.");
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
        close.Sequence.LockMilliseconds = 100;
        var run = new Replay(close);
        GestureRuntimeResult Observe(string? sign, float score = .51f) =>
            run.Push(null, sign, 50, rightConfidence: score);

        // Each hold has one missed classification (55 ms) inside the 100 ms lock time, so the
        // hold keeps running and needs lock + hold = 300 ms from its first sample. Use the exact
        // saved score threshold on qualifying samples and realistic frame jitter.
        foreach (var sign in new[] { "Open hand", "Closed fist" })
        {
            Observe(sign); Observe(sign); Observe(sign);
            var dip = sign == "Open hand" ? Observe(null, .92f) : Observe(sign, .47f);
            Require(dip.Completion is null, "A missing classification finished a gesture.");
            run.Push(null, sign, 55, rightConfidence: .51f);
            var shortHold = Observe(sign);
            Require(shortHold.MatchCount == (sign == "Open hand" ? 0 : 1) && shortHold.Completion is null,
                "A stage finished before lock time + hold.");
            var locked = Observe(sign);
            Require(locked.MatchCount == (sign == "Open hand" ? 1 : 2), "A missed classification inside the lock time broke the lock.");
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
        // This quick attempt fits lock times from 51 ms (to bridge the .509 dip at 841-891 ms)
        // to 80 ms (its palm lasted 280 ms: lock + 200 ms hold must fit). The 150 ms default
        // asks for a 350 ms palm instead, so this check names its own lock time.
        close.Sequence.LockMilliseconds = 70;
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

        // With no lock time a dropout restarts the hold; only the dropout itself uses the time limit.
        var timed = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        timed.Sequence.TimeWindowSeconds = .5;
        var restart = new Replay(timed);
        restart.Hold(null, "Open hand");
        restart.Push(null, "Closed fist", 1);
        restart.Push(null, "Closed fist", 100);
        restart.Push(null, null, 50); restart.Push(null, "Closed fist", 50);
        Require(restart.Push(null, "Closed fist", 199).Completion is null, "A hold kept its time across a dropout with no lock time.");
        Require(restart.Push(null, "Closed fist", 1).Completion is not null, "A restarted hold used up the time limit.");
    }

    private static void CadenceDropout()
    {
        // One missed reading at 20 and 15 FPS stays inside a 100 ms lock: the hold keeps running.
        foreach (int period in new[] { 50, 67 })
        {
            var gesture = Definition(("Indifferent", "Open hand"));
            gesture.Sequence.LockMilliseconds = 100;
            var run = new Replay(gesture);
            run.Push(null, "Open hand");
            run.Push(null, "Open hand", period);
            run.Push(null, "Open hand", period);
            run.Push(null, null, period);
            GestureRuntimeResult result;
            do result = run.Push(null, "Open hand", period);
            while (result.Completion is null && run.Time < 1_000);
            Require(result.Completion is not null && run.Time - 1 >= 300 && run.Time - 1 - period < 300,
                $"One missed reading at a {period} ms frame period broke the lock, or the hold finished before lock time + hold.");
        }
    }

    private static void SlowPictures()
    {
        // The sign's first picture to the one that finishes a 25 ms lock and a 100 ms hold.
        static long Finishes(int period, bool slowDevice, int hiccupAt = -1, bool otherHandAway = false)
        {
            var gesture = Definition((otherHandAway ? GestureHandCondition.NotPresent : "Indifferent", "Open hand"));
            gesture.Sequence.LockMilliseconds = 25;
            gesture.Sequence.States[0].LeftHoldMilliseconds = 200;
            gesture.Sequence.States[0].RightHoldMilliseconds = 100;
            var run = new Replay(gesture);
            run.Runtime.CountsSlowPictures = slowDevice;
            for (int i = 0; i < 4; i++) run.Push(null, null, period);
            long first = run.Time + period;
            for (int i = 0; run.Time < 5_000; i++)
                if (run.Push(null, "Open hand", i == hiccupAt ? 90 : period, visible: !otherHandAway).Completion is not null) return run.Time - first;
            return -1;
        }
        Require(Finishes(80, true) == 80 && Finishes(80, false) == 160 && Finishes(100, true) == 100 && Finishes(100, false) == 200,
            "A slow device's second picture of a sign did not count for the time it stands for.");
        Require(Finishes(250, true) == 250, "A single picture finished a hold.");
        Require(Finishes(33, true) == Finishes(33, false) && Finishes(16, true) == Finishes(16, false),
            "A slow device changed the timing although the pictures came at 30 a second or faster.");
        for (int picture = 1; picture < 4; picture++)
            Require(Finishes(33, true, picture) == Finishes(33, false, picture), "One hiccup of the camera shortened a hold.");
        Require(Finishes(100, true, otherHandAway: true) == Finishes(100, false, otherHandAway: true),
            "The absence of a hand was shortened; only pictures that show a hand stand for more time.");
    }

    private static void ChangingCadence()
    {
        // 60 FPS, then two missed readings at 30 FPS: 66 ms missing stays inside a 100 ms lock.
        var gesture = Definition(("Indifferent", "Open hand"));
        gesture.Sequence.LockMilliseconds = 100;
        var run = new Replay(gesture);
        run.Push(null, "Open hand");
        for (int i = 0; i < 8; i++) run.Push(null, "Open hand", 16);
        run.Push(null, null, 33); run.Push(null, null, 33);
        for (int i = 0; i < 3; i++)
            Require(run.Push(null, "Open hand", 33).Completion is null, "A hold finished before lock time + hold.");
        Require(run.Push(null, "Open hand", 33).Completion is not null,
            "Two missed readings inside the lock time broke it when the frame rate changed.");

        // Four missed readings span 132 ms: the 100 ms lock opens and the hold starts again.
        var longer = new Replay(gesture);
        longer.Push(null, "Open hand"); longer.Push(null, "Open hand", 100);
        for (int i = 0; i < 4; i++) longer.Push(null, null, 33);
        Require(longer.Push(null, "Open hand", 33).Completion is null, "A sign missing longer than the lock time kept its hold.");
        Require(longer.Push(null, "Open hand", 299).Completion is null, "A broken lock kept its earlier hold.");
        Require(longer.Push(null, "Open hand", 1).Completion is not null, "A fresh lock after a long gap could not finish.");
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

    private static void LockTime()
    {
        // Lock 100 ms + hold 200 ms: the stage needs 300 ms from its first matching sample.
        var gesture = Definition(("Indifferent", "Open hand"));
        gesture.Sequence.LockMilliseconds = 100;
        var run = new Replay(gesture);
        run.Push(null, "Open hand");
        Require(run.Push(null, "Open hand", 200).Completion is null, "A stage finished before lock time + hold.");
        run.Push(null, null, 40);
        run.Push(null, "Thumb up", 40);
        Require(run.Push(null, "Open hand", 19).Completion is null, "A stage finished before lock time + hold after noise.");
        Require(run.Push(null, "Open hand", 1).Completion is not null, "A sign missing for less than the lock time lost its lock.");

        // Missing for the lock time or longer unlocks it, and the hold starts again.
        var broken = new Replay(gesture);
        broken.Push(null, "Open hand"); broken.Push(null, "Open hand", 150);
        broken.Push(null, null, 10);
        Require(broken.Push(null, "Open hand", 100).Completion is null, "A sign missing for the whole lock time kept its lock.");
        Require(broken.Push(null, "Open hand", 299).Completion is null, "A broken lock kept its earlier hold.");
        Require(broken.Push(null, "Open hand", 1).Completion is not null, "A fresh lock could not finish.");

        // Another physical hand unlocks at once, even inside the lock time.
        var left = Definition(("Open hand", "Indifferent"));
        left.Sequence.LockMilliseconds = 100;
        var swapped = new Replay(left);
        swapped.Push("Open hand", null, leftId: 3); swapped.Push("Open hand", null, 150, leftId: 3);
        Require(swapped.Push("Open hand", null, 150, leftId: 4).Completion is null, "Another hand continued the first hand's lock.");
        Require(swapped.Push("Open hand", null, 299, leftId: 4).Completion is null, "The new hand inherited the first hand's hold.");
        Require(swapped.Push("Open hand", null, 1, leftId: 4).Completion is not null, "The new hand could not finish its own hold.");

        // A zero lock time tolerates nothing.
        var strict = Definition(("Indifferent", "Open hand"));
        strict.Sequence.LockMilliseconds = 0;
        var zero = new Replay(strict);
        zero.Push(null, "Open hand"); zero.Push(null, "Open hand", 150);
        zero.Push(null, null, 1);
        Require(zero.Push(null, "Open hand", 49).Completion is null, "A zero lock time kept its lock through a missing sample.");
        Require(zero.Push(null, "Open hand", 200).Completion is not null, "A zero lock time could not finish a fresh hold.");
    }

    private static void AtLeastHolds()
    {
        // Angela's example: 0.5 s to move, lock 10 ms, Open hand 300 ms, then Closed fist 190 ms.
        var close = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        close.Action = GestureDesktopAction.CloseWindow;
        close.Sequence.TimeWindowSeconds = .5;
        close.Sequence.LockMilliseconds = 10;
        close.Sequence.States[0].RightHoldMilliseconds = 300;
        close.Sequence.States[1].RightHoldMilliseconds = 190;
        var run = new Replay(close);
        run.Push(null, "Open hand");
        Require(run.Push(null, "Open hand", 309).MatchCount == 0, "The open hand locked before 10 + 300 ms.");
        var parked = run.Push(null, "Open hand", 1);
        Require(parked.MatchCount == 1 && parked.TimerPaused, "The open hand did not park after 310 ms.");
        for (int i = 0; i < 30; i++) parked = run.Push(null, "Open hand", 100);
        Require(parked.MatchCount == 1 && parked.Status != GestureRuntimeStatus.Cancelled && parked.RemainingMilliseconds == 500,
            "Holding the open hand longer used up the time limit.");
        run.Push(null, "Closed fist", 33);
        Require(run.Push(null, "Closed fist", 199).Completion is null, "The fist finished before 10 + 190 ms.");
        Require(run.Push(null, "Closed fist", 1).Completion?.Action == GestureDesktopAction.CloseWindow,
            "Open hand held for three seconds, then a 200 ms fist, did not close the window.");

        // Moving slowly between the signs is what the time limit measures.
        var slow = new Replay(close);
        slow.Push(null, "Open hand"); slow.Push(null, "Open hand", 310);
        GestureRuntimeResult? moving = null;
        for (int i = 0; i < 8 && moving?.Status != GestureRuntimeStatus.Cancelled; i++) moving = slow.Push(null, null, 100);
        Require(moving?.Status == GestureRuntimeStatus.Cancelled, "Half a second of moving between signs did not end the attempt.");
        slow.Push(null, "Closed fist", 1);
        Require(slow.Push(null, "Closed fist", 200).Completion is null, "A fist after the time ran out closed the window.");

        var quick = new Replay(close);
        quick.Push(null, "Open hand"); quick.Push(null, "Open hand", 310);
        for (int i = 0; i < 3; i++) quick.Push(null, null, 100);
        quick.Push(null, "Closed fist", 100);
        Require(quick.Push(null, "Closed fist", 200).Completion is not null, "A move shorter than the time limit could not finish.");

        // A UI poll without frames freezes a held stage's clock; a stalled camera still ends it.
        var stopped = new Replay(close);
        stopped.Push(null, "Open hand"); stopped.Push(null, "Open hand", 310);
        Require(stopped.Runtime.Expire(stopped.Time + 100).RemainingMilliseconds == 500, "A UI-only poll used a held stage's time.");
        Require(stopped.Runtime.Expire(stopped.Time + GestureRuntime.MaximumFrameGapMilliseconds + 1).Status == GestureRuntimeStatus.Cancelled,
            "A stalled camera froze a gesture indefinitely.");
    }

    private static void ParkedTimer()
    {
        // Every completed stage stays parked while held: the timer waits in a middle stage too.
        var three = Definition(("Indifferent", "Open hand"), ("Indifferent", "Peace and love"), ("Indifferent", "Closed fist"));
        three.Sequence.TimeWindowSeconds = .5;
        var walk = new Replay(three);
        walk.Hold(null, "Open hand");
        var middle = walk.Hold(null, "Peace and love");
        for (int i = 0; i < 20; i++) middle = walk.Push(null, "Peace and love", 100);
        Require(middle.MatchCount == 2 && middle.TimerPaused && middle.RemainingMilliseconds == 500,
            "Holding a completed middle stage used up the time limit.");
        Require(walk.Hold(null, "Closed fist").Completion is not null, "The last stage could not finish after a long middle hold.");

        // Brief noise inside the lock time never unparks a stage.
        var noisy = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        noisy.Sequence.TimeWindowSeconds = .3;
        noisy.Sequence.LockMilliseconds = 100;
        var shaky = new Replay(noisy);
        shaky.Push(null, "Open hand"); shaky.Push(null, "Open hand", 300);
        for (int i = 0; i < 20; i++)
        {
            var dip = shaky.Push(null, i % 2 == 0 ? null : "Peace and love", 50);
            Require(dip.Status != GestureRuntimeStatus.Cancelled, "A brief misreading unparked the stage and used the time limit.");
            shaky.Push(null, "Open hand", 50);
        }
        shaky.Push(null, "Closed fist", 1);
        Require(shaky.Push(null, "Closed fist", 300).Completion is not null, "The fist could not finish after a noisy parked open hand.");
    }

    private static void NotPresentParking()
    {
        // A stage that asks for the hand to be out of view parks on that absence.
        var away = Definition(("Indifferent", "Open hand"), ("Indifferent", "Not present"), ("Indifferent", "Closed fist"));
        away.Sequence.TimeWindowSeconds = .5;
        var trip = new Replay(away);
        trip.Hold(null, "Open hand");
        trip.Push(null, null, 1, rightVisible: false);
        var gone = trip.Push(null, null, 200, rightVisible: false);
        for (int i = 0; i < 20; i++) gone = trip.Push(null, null, 100, rightVisible: false);
        Require(gone.MatchCount == 2 && gone.Status != GestureRuntimeStatus.Cancelled,
            "A stage that asks for an absent hand was abandoned while the hand stayed away.");
        Require(trip.Hold(null, "Closed fist").Completion is not null, "The fist could not finish after the away stage.");

        // A one-stage gesture finishes at once; a passive start never starts the timer.
        Require(new Replay(Definition(("Open hand", "Indifferent"))).Hold("Open hand", null) is { Completion: not null },
            "A one-stage gesture waited instead of finishing.");
        var passive = new Replay(Definition(("Not present", "Indifferent"), ("Open hand", "Indifferent")));
        passive.Push(null, null, visible: false);
        Require(passive.Push(null, null, 200, visible: false) is { MatchCount: 1, RemainingMilliseconds: null },
            "A passive start started the timer.");
        Require(passive.Hold("Open hand", null) is { MatchCount: 2, Completion: not null },
            "The first actual sign did not complete its finish.");
    }

    private static void ParkingAfterPreparation()
    {
        // Both hands absent, then a long right palm, then a fist: the palm parks, so it closes.
        var graph = Definition(("Not present", "Not present"), ("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        graph.Action = GestureDesktopAction.CloseWindow;
        graph.Sequence.TimeWindowSeconds = 1.5;
        var run = new Replay(graph);
        run.Push(null, null, visible: false, rightVisible: false);
        for (int i = 0; i < 10; i++)
            Require(run.Push(null, null, 200, visible: false, rightVisible: false) is { MatchCount: 1, RemainingMilliseconds: null, Completion: null },
                "Hands-absent preparation started the timer.");
        var opening = run.Hold(null, "Open hand");
        Require(opening.MatchCount == 2 && opening.TimerPaused && opening.RemainingMilliseconds == 1500,
            "The first actual sign after preparation did not park, or it used the time limit.");
        for (int i = 0; i < 30; i++)
            Require(run.Push(null, "Open hand", 100) is { TimerPaused: true, RemainingMilliseconds: 1500 },
                "A continuously held palm after preparation used the time limit.");
        Require(run.Hold(null, "Closed fist").Completion?.Action == GestureDesktopAction.CloseWindow,
            "A three-second palm, then a fist, did not close the window.");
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

        higher.MinimumConfidence = lower.MinimumConfidence;
        higher.Sequence.States[0].RightMotion = new GestureMotionSettings { ConfidencePercent = 90 };
        var perSign = new Replay(lower, higher);
        perSign.Push(null, "Open hand", rightConfidence: .65f);
        perSign.Push(null, "Open hand", 200, rightConfidence: .65f);
        perSign.Push(null, "Open hand", 40, rightConfidence: .95f);
        perSign.Push(null, "Open hand", 200, rightConfidence: .95f);
        Require(perSign.Hold(null, "Peace and love").Completion?.GestureId == higher.Id,
            "A stricter per-hand candidate was lost while the same starting sign grew clearer.");
    }

    private static void PassiveDeadline()
    {
        // A short Back → Open command starts before the other command has settled.
        // In the recording the hand remained visible for another 43 seconds.
        var page = Definition(("Indifferent", GestureHandCondition.BackOfHand), ("Indifferent", "Open hand"));
        page.Sequence.TimeWindowSeconds = .2;
        page.Sequence.States[0].RightHoldMilliseconds = 50;
        var window = Definition(("Indifferent", GestureHandCondition.Present),
            ("Indifferent", "Closed fist"), ("Indifferent", "Open hand"));
        var run = new Replay(window, page);
        run.Push(null, GestureHandCondition.BackOfHand);
        Require(run.Push(null, GestureHandCondition.BackOfHand, 50).GestureId == page.Id,
            "The shorter root was not confirmed.");
        run.Push(null, null, 150);
        Require(run.Push(null, null, 100).Status == GestureRuntimeStatus.Cancelled,
            "Another gesture borrowed the opening sign and kept its clock parked on Present.");
        run.Push(null, GestureHandCondition.BackOfHand);
        run.Push(null, GestureHandCondition.BackOfHand, 50);
        Require(run.Hold(null, "Open hand").Completion?.GestureId == page.Id,
            "A fresh page command remained blocked after timeout.");

        // With preparation already complete, one flash must not freeze the first-sign timer.
        window.Sequence.TimeWindowSeconds = .2;
        run = new Replay(window);
        run.Hold(null, null);
        run.Push(null, "Closed fist");
        run.Push(null, null, 100);
        Require(run.Push(null, null, 100).Status == GestureRuntimeStatus.Cancelled,
            "Present kept an unconfirmed first sign alive.");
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
        // Only moving uses the time: the attempt ends one second after its last held stage let go.
        for (int i = 0; i < 20 && run.Runtime.LastResult.Status != GestureRuntimeStatus.Cancelled; i++)
            Require(run.Push(null, null, 100).Completion is null, "Noise completed a pruned candidate.");
        Require(run.Runtime.LastResult.Status == GestureRuntimeStatus.Cancelled && run.Time <= 1_500,
            "The attempt did not expire one second after its last held stage let go.");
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
        shortDeadline.Sequence.States[0].RightHoldMilliseconds = 300; shortDeadline.Sequence.TimeWindowSeconds = .1;
        var deadline = new Replay(shortDeadline);
        deadline.Push(null, "Open hand");
        Require(deadline.Push(null, "Open hand", 300).Completion is not null,
            "A held sign used up the time limit; holding must never count against it.");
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
        Require(runtime.Process(Precise(3, origin + 1_000_000)).Completion is not null,
            "A hold as long as the time limit did not finish; holding must never use the time limit.");

        // Only moving between signs uses the time. Check its exact boundary during a move.
        static GestureFrame Moving(long sequence, long ticks) => Frame(sequence, ticks / 10_000, null, null) with { PreciseTimestamp100ns = ticks };
        var move = Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
        move.Sequence.States[0].RightHoldMilliseconds = 1;
        move.Sequence.TimeWindowSeconds = .1;
        runtime.Configure([move]);
        runtime.Process(Precise(1, origin));
        Require(runtime.Process(Precise(2, origin + 10_000)).MatchCount == 1, "The 1 ms opening hold did not lock.");
        runtime.Process(Moving(3, origin + 10_001));
        Require(runtime.Expire100ns(origin + 1_009_999).RemainingMilliseconds == 1, "Display countdown did not round remaining partial milliseconds upward.");
        var expired = runtime.Expire100ns(origin + 1_010_000);
        Require(expired.Status == GestureRuntimeStatus.Cancelled && expired.RemainingMilliseconds == 0, "Precise timer expiry required another frame.");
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
        // Holding never uses the time limit; a slow move between the signs does.
        var definition = Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
        definition.Sequence.TimeWindowSeconds = .3;
        var run = new Replay(definition);
        run.Hold("Open hand", "Closed fist");
        Require(run.Hold("Thumb up", "Closed fist").Completion is not null, "Holding the stages used up the time limit.");
        var slow = new Replay(definition);
        slow.Hold("Open hand", "Closed fist");
        bool timedOut = false;
        for (int i = 0; i < 4; i++) timedOut |= slow.Push(null, "Closed fist", 100).Status == GestureRuntimeStatus.Cancelled;
        Require(timedOut, "A slow move between the signs did not run out of time, or the timeout was not explained.");
        Require(slow.Hold("Thumb up", "Closed fist").Completion is null, "A late finish fired after the time ran out.");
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
    private static void MovingPalm()
    {
        const string sign = HandFrame.LeftPalmDown;
        var palm = Definition((sign, GestureHandCondition.Indifferent));
        var claw = Definition((GestureHandCondition.ClawOpen, GestureHandCondition.Indifferent));
        var runtime = new GestureRuntime();
        long n = 0;
        GestureRuntimeResult Push(string? pose, bool possible = false, long id = 1, bool uncertain = false)
        {
            n++;
            var frame = Frame(n, n * 50, pose, null);
            return runtime.Process(frame with
            {
                Left = frame.Left with { PossiblePalmDown = possible, ClawOpen = possible && pose is null,
                    TrackId = id, Visible = id > 0 },
                Right = frame.Right with { Visible = false, TrackId = 0 }, HandPresenceUncertain = uncertain
            });
        }
        int Hold(string? pose, bool possible = false, long id = 1, bool uncertain = false) =>
            Enumerable.Range(0, 10).Count(_ => Push(pose, possible, id, uncertain).Completion is not null);

        runtime.Configure([palm]);
        Require(Hold(null, true) == 0 && Hold(sign) == 1, "Possible pose supplied a completion.");
        Require(Hold(null, true) == 0 && Hold(sign) == 0, "An ambiguous thumb gap repeated a palm.");
        Require(Hold(null, id: 0, uncertain: true) == 0 && Hold(sign) == 0, "Unassigned hand rearmed a palm.");
        Require(Hold(null, id: 0) == 0 && Hold(sign) == 1, "Confirmed departure blocked the next palm.");
        Require(Hold(null, true, id: 3) == 0 && Hold(sign, id: 3) == 1, "A new track inherited weak evidence.");
        Require(Hold(sign, id: 4) == 0 && Hold(null, true, id: 4) == 0 && Hold(sign, id: 4) == 0,
            "A confirmed return on a new track left the old release ID behind.");
        Require(Hold(null, id: 0) == 0 && Hold(sign, id: 5) == 1,
            "A confirmed return prevented a deliberate release.");
        runtime.Configure([palm]);
        Require(Hold(sign) == 1 && Hold(HandFrame.LeftTiltedBack, true) == 0 && Hold(sign) == 0,
            "A palm-compatible tilt fired the same palm twice.");
        Require(Hold(HandFrame.LeftTiltedBack) == 0 && Hold(sign) == 1,
            "A clear tilt could not release a palm.");
        Require(Hold(HandFrame.LeftTiltedPalm, true, id: 2) == 0 && Hold(sign, id: 2) == 1,
            "A different hand inherited the previous palm's release.");
        runtime.Configure([palm, Definition((HandFrame.LeftTiltedBack, GestureHandCondition.Indifferent))]);
        Require(Hold(sign) == 1 && Hold(HandFrame.LeftTiltedBack, true) == 1,
            "A configured tilt could not start after the palm.");
        runtime.Configure([palm, claw]);
        Require(Hold(sign) == 1 && Hold(null, true) == 1, "A configured claw could not start after the palm.");
        runtime.Configure([Definition((sign, GestureHandCondition.NotPresent))]);
        void SecondHand(bool unclear)
        {
            for (int i = 0; i < 10; i++)
            {
                var frame = Frame(++n, n * 50, sign, null);
                Require(runtime.Process(frame with { Right = frame.Right with { Unclear = unclear } }).Completion is null,
                    "A visible second hand passed Not present.");
            }
        }
        SecondHand(true);
        Require(Hold(sign) == 1, "An absent second hand blocked a palm.");
        SecondHand(true);
        Require(Hold(sign) == 0, "A weak second track repeated the held palm.");
        SecondHand(false);
        Require(Hold(sign) == 1, "A clear second hand did not release the one-hand gesture.");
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
                opening.RemainingMilliseconds == 1000 && opening.StartedGestureIds?.Contains(definition.Id) == true,
                "Reopening needed a hidden release delay before the configured 200 ms hold, or the hold used the time limit.");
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
            Require(result.RemainingMilliseconds == 1000, "Holding the long opening sign while rearming used the time limit.");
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
        // Most checks measure holds to the millisecond; lock-time behavior has its own checks.
        var sequence = new GestureStateMachine { LockMilliseconds = 0 };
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

    // Use the measured camera-frame output in the matcher, Practice, Last signs and key sessions.
    internal static GestureObservedHand ObservedPalm(string sign)
    {
        int side = sign is HandFrame.LeftPalmUp or HandFrame.LeftPalmDown ? 0 : 1;
        bool up = sign is HandFrame.LeftPalmUp or HandFrame.RightPalmUp;
        var hand = new HandFrame();
        hand.Set(PalmDirectionChecks.Pose(side, up), 1280, 720, side);
        Require(hand.SignName == sign, $"Invalid palm fixture for {sign}, saw {hand.SignName}.");
        return GestureObservedHand.From(hand);
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private sealed class Replay(params GestureDefinition[] definitions)
    {
        internal GestureRuntime Runtime { get; } = Create(definitions);
        internal long Sequence { get; private set; }
        internal long Time { get; private set; }
        internal GestureRuntimeResult Push(string? left, string? right, int elapsed = 1, float confidence = .95f, bool visible = true, long leftId = 1,
            float rightConfidence = .95f, bool rightVisible = true, bool uncertain = false)
        {
            Time += elapsed;
            var frame = Frame(++Sequence, Time, left, right);
            return Runtime.Process(frame with { Left = frame.Left with { Confidence = confidence, Visible = visible, TrackId = leftId },
                Right = frame.Right with { Confidence = rightConfidence, Visible = rightVisible }, HandPresenceUncertain = uncertain });
        }
        internal GestureRuntimeResult Hold(string? left, string? right) { Push(left, right); return Push(left, right, 200); }
        private static GestureRuntime Create(GestureDefinition[] definitions) { var runtime = new GestureRuntime(); runtime.Configure(definitions); return runtime; }
    }
}
