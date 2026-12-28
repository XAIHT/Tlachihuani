// Tlachihuani — Angela López Mendoza · XAIHT
// Explicit frame fixtures and persistence only. This suite never opens a camera or sends an action.
using System.Text.Json;
using HandGI.App;

internal static class OptionalHandChecks
{
    private const string Absent = "Not present", Any = "Indifferent";
    internal static int Run(string destination)
    {
        string output = Path.GetFullPath(destination);
        string profiles = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!;
        if (output.StartsWith(profiles + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep verification files outside Windows user profiles.");
        Directory.CreateDirectory(output);
        var tests = new (string Name, Action Run)[]
        {
            ("both hand choices distinguish absence, indifference and an unfinished selection", Choices),
            ("left-only and right-only sequences require the opposite hand to be absent", OneHandSequences),
            ("palm turns complete on the same tracked hand with the other hand absent or ignored", PalmTurns),
            ("a visible unrecognized hand is not absent", AbsenceIsNotUnrecognized),
            ("uncertain hand assignment cannot certify absence but may be ignored", UncertainPresence),
            ("ignored hand visibility, identity and confidence do not interrupt dwell", IgnoredHandChanges),
            ("confirmed stages survive temporary hand loss and reacquisition", RequiredTracking),
            ("a specified hand may intentionally disappear at the next stage", SignToAbsence),
            ("ignored-hand changes cannot release and repeat a held completion", WildcardRelease),
            ("required hand confidence and fresh-frame checks still apply", ConfidenceAndFreshness),
            ("wildcard branches cannot choose an arbitrary destination", OverlappingBranches),
            ("overlapping consecutive conditions require an actual observable change", OverlappingTransition),
            ("absence may prepare a gesture but a wholly passive path cannot activate it", PassiveStarts),
            ("the screenshot Close gesture saves, reloads and completes once after an untimed empty wait", () => AbsentStartScreenshot(output)),
            ("target capture waits for the first accepted sign, including a sign at the finish", DelayedTargetCapture),
            ("an absent start still enforces the actual-sign confidence and time window", AbsentStartConfidenceAndTimeout),
            ("minimum gesture duration excludes the untimed absent preparation stage", () => AbsentStartTiming(output)),
            ("uncertain, duplicate and interrupted frames cannot establish an absent start", AbsentStartFreshness),
            ("interrupted initial dwell preserves preparation and times only unheld moments", AbsentStartPendingTracking),
            ("overlapping enabled gestures remain ambiguous", AmbiguousCompletions),
            ("an optional-hand short sequence cannot execute inside a longer one", OptionalPrefix),
            ("ignored-hand identity changes do not cancel a different one-hand candidate", IndependentCandidates),
            ("optional choices survive snapshots, export and import without enabling imports", () => Persistence(output)),
            ("a Present stage saves, reloads and imports unchanged", () => PresentPersistence(output)),
            ("existing five-sign diagrams keep their exact hand requirements", () => ExistingGraph(output)),
            ("Move window requires a tracked sign at every finish", () => MoveFinishValidation(output))
        };
        int failed = 0;
        var lines = new List<string>();
        foreach (var test in tests)
        {
            try { test.Run(); lines.Add("PASS " + test.Name); }
            catch (Exception error) { failed++; lines.Add("FAIL " + test.Name + ": " + error); }
            Console.WriteLine(lines[^1]);
        }
        string summary = $"Optional-hand checks: {tests.Length - failed}/{tests.Length} passed. Camera OFF; no desktop actions.";
        Console.WriteLine(summary); lines.Add(summary);
        File.WriteAllLines(Path.Combine(output, "optional-hands-results.txt"), lines);
        return failed == 0 ? 0 : 1;
    }

    private static GestureHandSample Hand(string? sign, long id = 1, float confidence = .95f, float x = .4f)
        => new(true, id, sign, confidence, x, .5f);
    private static GestureHandSample Missing => new(false, 0, null, 0, 0, 0);
    private static GestureDefinition Definition(params (string Left, string Right)[] stages)
        => GestureRuntimeChecks.Definition(stages);
    private static void Choices()
    {
        // Eight shared signs, four hand frames, four tilts, two side hands and four palm directions.
        Require(GestureStateMachine.Signs.Count == 22 && GestureStateMachine.Signs.Count(GestureHandCondition.IsTilted) == 4 &&
            GestureStateMachine.Signs.Count(GestureHandCondition.IsSideHand) == 2 &&
            GestureStateMachine.Signs.Count(GestureHandCondition.IsPalmDirection) == 4 &&
            !GestureStateMachine.Signs.Contains(Absent) && !GestureStateMachine.Signs.Contains(Any),
            "The sign catalog must contain all twenty-two signs and exclude presence conditions.");
        Require(GestureStateMachine.HandConditions.Count == 25 && GestureStateMachine.HandConditions.Contains(Absent) && GestureStateMachine.HandConditions.Contains(Any) &&
            GestureStateMachine.HandConditions.Contains(GestureHandCondition.Present) && !GestureStateMachine.Signs.Contains(GestureHandCondition.Present),
            "The twenty-five editor choices are incomplete.");
        var incomplete = new GestureStateMachine(); incomplete.AddState(null, "Thumb up", 0, 0);
        Require(incomplete.Validate() is not null, "An unselected hand silently became absent or indifferent.");
    }
    private static void OneHandSequences()
    {
        foreach (bool right in new[] { false, true })
        {
            var definition = right ? Definition((Absent, "Open hand"), (Absent, "Closed fist"))
                : Definition(("Open hand", Absent), ("Closed fist", Absent));
            var replay = new Replay(definition);
            var first = replay.Hold(right ? Missing : Hand("Open hand"), right ? Hand("Open hand", 2) : Missing);
            Require(first.MatchCount == 1 && first.Completion is null, "One-hand start was not accepted.");
            var last = replay.Hold(right ? Missing : Hand("Closed fist"), right ? Hand("Closed fist", 2) : Missing);
            Require(last.Completion is not null, "One-hand finish was not recognized.");
            Require((right ? last.Completion!.LeftTrackId : last.Completion!.RightTrackId) == 0,
                "Absent hand leaked a tracked identity into completion.");
        }
    }
    private static void PalmTurns()
    {
        foreach (var (right, up, down) in new[]
        {
            (false, GestureHandCondition.LeftPalmUp, GestureHandCondition.LeftPalmDown),
            (true, GestureHandCondition.RightPalmUp, GestureHandCondition.RightPalmDown)
        })
        foreach (string other in new[] { Absent, Any })
        {
            var definition = right ? Definition((other, up), (other, down)) : Definition((up, other), (down, other));
            var replay = new Replay(definition);
            var palmUp = AppController.Sample(GestureRuntimeChecks.ObservedPalm(up));
            var palmDown = AppController.Sample(GestureRuntimeChecks.ObservedPalm(down));
            GestureRuntimeResult Hold(GestureHandSample hand, GestureHandSample opposite) =>
                right ? replay.Hold(opposite, hand) : replay.Hold(hand, opposite);
            var incidental = Hand("Thumb up", 3);
            if (other == Absent)
                Require(Hold(palmUp, incidental).MatchCount == 0, $"A visible second hand satisfied {other} during {up}.");
            Require(Hold(palmUp, other == Absent ? Missing : incidental).MatchCount == 1, $"Missed {up} with {other}.");
            Require(Hold(palmUp, Missing).Completion is null, $"Holding {up} also matched {down}.");
            var finish = Hold(palmDown, Missing).Completion;
            Require(finish is not null && finish.LeftSign == (right ? other : down) && finish.RightSign == (right ? down : other),
                $"The turn to {down} with {other} did not finish the gesture.");
        }
    }

    private static void AbsenceIsNotUnrecognized()
    {
        foreach (bool right in new[] { false, true })
        {
            var replay = new Replay(right ? Definition((Absent, "Thumb up")) : Definition(("Thumb up", Absent)));
            var unknown = Hand(null, 7, 0);
            Require(replay.Hold(right ? unknown : Hand("Thumb up"), right ? Hand("Thumb up", 2) : unknown).Completion is null,
                "Visible unrecognized hand satisfied Not present.");
            var result = replay.Hold(right ? Missing : Hand("Thumb up"), right ? Hand("Thumb up", 2) : Missing);
            Require(result.Completion is not null, "Removing the forbidden hand did not recover recognition.");
        }
    }
    private static void IgnoredHandChanges()
    {
        foreach (bool right in new[] { false, true })
        {
            var replay = new Replay(right ? Definition((Any, "Thumb up")) : Definition(("Thumb up", Any)));
            GestureRuntimeResult Push(GestureHandSample unused, int elapsed) => replay.Push(right ? unused : Hand("Thumb up"), right ? Hand("Thumb up", 2) : unused, elapsed);
            Require(Push(Missing, 1).Completion is null, "Indifferent removed the active hand's dwell.");
            Require(Push(Hand(null, 41, 0), 100).Completion is null, "Dwell completed before 200 ms.");
            var result = Push(Hand("Closed fist", 99, float.NaN), 100);
            Require(result.Completion is not null, "Ignored hand reset dwell when it appeared or changed identity/confidence.");
            Require((right ? result.Completion!.LeftTrackId : result.Completion!.RightTrackId) == 0,
                "Ignored hand identity became an action requirement.");
        }
    }
    private static void UncertainPresence()
    {
        foreach (string condition in new[] { Absent, Any })
        {
            var runtime = new GestureRuntime(); runtime.Configure([Definition((condition, "Thumb up"))]);
            var frame = new GestureFrame(1, 1000, Missing, Hand("Thumb up", 2), HandPresenceUncertain: true);
            runtime.Process(frame);
            var result = runtime.Process(frame with { Sequence = 2, TimestampMilliseconds = 1200 });
            Require((result.Completion is not null) == (condition == Any),
                "Unassigned detected hand was treated incorrectly for " + condition);
        }
    }
    private static void RequiredTracking()
    {
        foreach (bool right in new[] { false, true })
        foreach (bool replacement in new[] { false, true })
        {
            var replay = new Replay(right ? Definition((Any, "Open hand"), (Any, "Thumb up")) : Definition(("Open hand", Any), ("Thumb up", Any)));
            replay.Hold(right ? Missing : Hand("Open hand"), right ? Hand("Open hand", 2) : Missing);
            var changed = replacement ? Hand("Thumb up", 77) : Missing;
            var result = replay.Push(right ? Missing : changed, right ? changed : Missing);
            Require(result.Status != GestureRuntimeStatus.Cancelled && result.MatchCount == 1 && result.Completion is null,
                "Intermediate tracking noise erased the confirmed start.");
            var recovered = Hand("Thumb up", 88);
            var complete = replay.Hold(right ? Missing : recovered, right ? recovered : Missing).Completion;
            Require(complete is not null && (right ? complete.RightTrackId : complete.LeftTrackId) == 88,
                "A fresh stable expected stage did not finish with its current hand identity.");
        }
    }
    private static void SignToAbsence()
    {
        var replay = new Replay(Definition(("Open hand", "Closed fist"), (Absent, "Thumb up")));
        replay.Hold(Hand("Open hand"), Hand("Closed fist", 2));
        var result = replay.Hold(Missing, Hand("Thumb up", 2));
        Require(result.Completion is not null && result.Completion.LeftTrackId == 0, "An intentional hand-removal stage was treated as accidental loss.");
    }
    private static void WildcardRelease()
    {
        var replay = new Replay(Definition(("Thumb up", Any)));
        var first = replay.Hold(Hand("Thumb up"), Missing).Completion;
        Require(first is not null, "First match failed.");
        for (int i = 0; i < 8; i++)
        {
            var unused = i % 2 == 0 ? Missing : Hand(null, 50 + i, 0);
            var result = replay.Push(Hand("Thumb up"), unused, 100);
            Require(result.Completion is null && result.Status != GestureRuntimeStatus.Released, "Ignored hand rearmed a held gesture.");
        }
        replay.Push(Hand("Open hand"), Missing);
        Require(replay.Push(Hand("Open hand"), Missing, 249).Status != GestureRuntimeStatus.Released, "Release dwell was shortened.");
        Require(replay.Push(Hand("Open hand"), Missing, 1).Status == GestureRuntimeStatus.Released, "Required-hand change did not release.");
        var next = replay.Hold(Hand("Thumb up"), Hand(null, 99, 0)).Completion;
        Require(next is not null && next.Token != first!.Token, "A new gesture did not acquire a fresh execution token.");
    }
    private static void ConfidenceAndFreshness()
    {
        var definition = Definition(("Thumb up", Any)); definition.MinimumConfidence = .90f;
        var replay = new Replay(definition);
        Require(replay.Hold(Hand("Thumb up", confidence: .89f), Missing).Completion is null, "Active sign ignored its saved confidence threshold.");
        replay.Push(Hand("Thumb up", confidence: .95f), Missing);
        Require(replay.Push(Hand("Thumb up", confidence: .95f), Missing, 351).Completion is null, "A camera gap completed an optional-hand stage.");
        Require(replay.Hold(Hand("Thumb up", confidence: .95f), Missing).Completion is not null, "Fresh qualified frames did not recover.");
        var stale = replay.Runtime.Process(new GestureFrame(replay.Sequence, replay.Time, Hand("Thumb up"), Missing));
        Require(stale.Status == GestureRuntimeStatus.Cancelled && stale.Completion is null, "A duplicate frame was accepted after completion.");
    }
    private static void OverlappingBranches()
    {
        var graph = Definition(("Open hand", "Closed fist"), ("Thumb up", Any)).Sequence;
        var competing = graph.AddState("Thumb up", Absent, 0, 240); competing.IsFinish = true;
        Throws<InvalidOperationException>(() => graph.Connect(graph.States[0].Id, competing.Id));
        graph.Transitions.Add(new GestureTransition(graph.States[0].Id, competing.Id));
        Require(graph.Validate() is not null, "Deserialization accepted overlapping wildcard destinations.");
    }
    private static void OverlappingTransition()
    {
        var graph = new GestureStateMachine();
        var first = graph.AddState("Thumb up", Any, 0, 0);
        var next = graph.AddState("Thumb up", Absent, 0, 120);
        first.IsFinish = false; next.IsFinish = true;
        Throws<InvalidOperationException>(() => graph.Connect(first.Id, next.Id));
    }
    private static void PassiveStarts()
    {
        foreach (var left in new[] { Absent, Any })
        foreach (var right in new[] { Absent, Any })
        {
            var graph = new GestureStateMachine(); graph.AddState(left, right, 0, 0);
            Require(graph.Validate() is not null, "An empty scene could complete a gesture: " + left + "/" + right);
        }
        Require(ScreenshotDefinition().Sequence.Validate() is null,
            "An absent preparation stage followed by actual signs was rejected.");
        foreach (var pair in new[] { (Absent, Any), (Any, Absent) })
        {
            var graph = pair.Item1 == Absent
                ? Definition(pair, ("Open hand", Any)).Sequence
                : Definition(pair, (Any, "Open hand")).Sequence;
            Require(graph.Validate() is null, "A one-hand absent preparation stage was rejected.");
        }
    }
    private static GestureDefinition ScreenshotDefinition()
    {
        var definition = Definition((Absent, Absent), (Any, "Open hand"), (Any, "Closed fist"));
        definition.Name = "Close";
        definition.Action = GestureDesktopAction.CloseWindow;
        definition.MinimumConfidence = .80f;
        definition.Sequence.TimeWindowSeconds = 1;
        return definition;
    }
    private static void AbsentStartScreenshot(string output)
    {
        string directory = Path.Combine(output, "absent-start-library-" + Guid.NewGuid().ToString("N"));
        var definition = ScreenshotDefinition();
        var library = new GestureLibrary(Path.Combine(directory, "gestures.library.json"));
        library.Upsert(definition);
        var reloaded = new GestureLibrary(library.BasePath).Get(definition.Id)!;
        Require(reloaded.Name == "Close" && reloaded.Action == GestureDesktopAction.CloseWindow &&
            reloaded.MinimumConfidence == .80f && reloaded.Sequence.TimeWindowSeconds == 1 && reloaded.Enabled,
            "The screenshot gesture's name, action, confidence, time or enable state changed during reload.");
        Require(JsonSerializer.Serialize(reloaded.Sequence) == JsonSerializer.Serialize(definition.Sequence),
            "Reload changed the absent start or either right-hand sign.");
        var store = new GestureStateMachineStore(Path.Combine(directory, "close.gesture.json"));
        store.Save(definition.Sequence);
        Require(JsonSerializer.Serialize(store.Load()) == JsonSerializer.Serialize(definition.Sequence),
            "Diagram snapshots rejected or changed the absent preparation stage.");

        var replay = new Replay(reloaded);
        var baseline = replay.Hold(Missing, Missing);
        Require(baseline.MatchCount == 1 && baseline.Completion is null && NoStarts(baseline),
            "The empty baseline must accept stage 1 without capturing a target or completing.");
        for (int i = 0; i < 12; i++)
        {
            var waiting = replay.Push(Missing, Missing, 200);
            Require(waiting.MatchCount == 1 && waiting.Status != GestureRuntimeStatus.Cancelled &&
                waiting.Completion is null && NoStarts(waiting),
                "Waiting for the first actual sign consumed the 1-second window or triggered an action.");
        }
        Require(NoStarts(replay.Push(Missing, Hand("Open hand", 2))), "Target captured before the first sign completed its dwell.");
        var open = replay.Push(Missing, Hand("Open hand", 2), 200);
        Require(open.MatchCount == 2 && open.Completion is null && open.StartedGestureIds?.SequenceEqual([definition.Id]) == true,
            "The first accepted actual sign did not capture exactly this gesture's target.");
        var finish = replay.Hold(Missing, Hand("Closed fist", 2));
        Require(finish.Status == GestureRuntimeStatus.Correct && finish.MatchCount == 3 &&
            finish.Completion is { } completion && completion.GestureId == definition.Id && completion.Action == GestureDesktopAction.CloseWindow &&
            completion.LeftTrackId == 0 && completion.RightTrackId == 2 && NoStarts(finish),
            "The exact screenshot sequence did not complete Close window after an untimed preparation wait.");
        for (int i = 0; i < 10; i++)
            Require(replay.Push(Missing, Hand("Closed fist", 2), 200).Completion is null,
                "Holding the screenshot's finish repeated Close window.");
    }
    private static bool NoStarts(GestureRuntimeResult result) => result.StartedGestureIds is null || result.StartedGestureIds.Count == 0;
    private static void DelayedTargetCapture()
    {
        var definition = Definition((Absent, Absent), (Any, "Thumb up"));
        var replay = new Replay(definition);
        Require(NoStarts(replay.Hold(Missing, Missing)), "Passive preparation captured a window.");
        var pending = replay.Push(Missing, Hand("Thumb up", 2));
        Require(NoStarts(pending) && pending.Completion is null, "Pending sign captured a window before dwell.");
        var finish = replay.Push(Missing, Hand("Thumb up", 2), 200);
        Require(finish.Completion?.GestureId == definition.Id && finish.StartedGestureIds?.SequenceEqual([definition.Id]) == true,
            "A first actual sign that is also the finish must report target capture with completion.");
    }
    private static void AbsentStartConfidenceAndTimeout()
    {
        var replay = new Replay(ScreenshotDefinition());
        replay.Hold(Missing, Missing);
        Require(replay.Hold(Missing, Hand("Open hand", 2, .79f)).MatchCount == 1,
            "The absent start bypassed the saved 80% sign threshold.");
        Require(replay.Hold(Missing, Hand("Closed fist", 2)).Completion is null,
            "A fist completed without the required qualified open-hand stage.");
        Require(replay.Hold(Missing, Hand("Open hand", 2, .80f)).MatchCount == 2,
            "A sign at the saved confidence threshold was not accepted.");
        // Holding the confirmed open hand never uses the 1-second limit...
        for (int i = 0; i < 5; i++)
            Require(replay.Push(Missing, Hand("Open hand", 2), 200).Status != GestureRuntimeStatus.Cancelled,
                "Holding the confirmed open hand used up the 1-second time limit.");
        // ...but moving on to the fist does: an unclear hand for a second ends the attempt.
        GestureRuntimeResult? timedOut = null;
        for (int i = 0; i < 6 && timedOut is null; i++)
        {
            var result = replay.Push(Missing, Hand(null, 2, 0), 200);
            if (result.Status == GestureRuntimeStatus.Cancelled) timedOut = result;
        }
        Require(timedOut is not null && timedOut.Completion is null,
            "The 1-second time limit did not apply to the move from the open hand to the fist.");
        Require(replay.Hold(Missing, Hand("Closed fist", 2)).Completion is null,
            "The expired screenshot gesture completed from stale progress.");
    }
    private static void AbsentStartTiming(string output)
    {
        string directory = Path.Combine(output, "absent-timing-library-" + Guid.NewGuid().ToString("N"));
        var library = new GestureLibrary(Path.Combine(directory, "gestures.library.json"));
        var quick = Definition((Absent, Absent), (Any, "Thumb up"));
        quick.Name = "Quick prepared thumb";
        // Holding a sign never uses the time limit, so even 0.2 s is enough for a held sign.
        quick.Sequence.TimeWindowSeconds = .2;
        library.Upsert(quick);
        Require(new GestureLibrary(library.BasePath).Get(quick.Id)!.Enabled,
            "The 0.3-second prepared single-sign gesture could not be enabled and reloaded.");
        var quickReplay = new Replay(quick);
        quickReplay.Hold(Missing, Missing);
        Require(quickReplay.Hold(Missing, Hand("Thumb up", 2)).Completion is not null,
            "The prepared single-sign gesture could not complete within its 0.3-second budget.");

        var screenshot = ScreenshotDefinition();
        screenshot.Sequence.TimeWindowSeconds = .4;
        library.Upsert(screenshot);
        var replay = new Replay(screenshot);
        replay.Hold(Missing, Missing);
        replay.Hold(Missing, Hand("Open hand", 2));
        Require(replay.Hold(Missing, Hand("Closed fist", 2)).Completion is not null,
            "The two-sign phase could not complete within its valid 0.5-second budget.");
    }
    private static void AbsentStartFreshness()
    {
        var uncertain = new Replay(ScreenshotDefinition());
        Require(uncertain.Push(Missing, Missing, uncertain: true).MatchCount == 0 &&
            uncertain.Push(Missing, Missing, 200, uncertain: true).MatchCount == 0,
            "An inference/assignment error was interpreted as an absent-hand baseline.");
        Require(uncertain.Hold(Missing, Hand("Open hand", 2)).MatchCount == 0 &&
            uncertain.Hold(Missing, Hand("Closed fist", 2)).Completion is null,
            "An uncertain empty scene armed the screenshot gesture.");

        var duplicate = new Replay(ScreenshotDefinition());
        duplicate.Hold(Missing, Missing);
        var stale = duplicate.Runtime.Process(new GestureFrame(duplicate.Sequence, duplicate.Time, Missing, Missing));
        Require(stale.Status == GestureRuntimeStatus.Cancelled && NoStarts(stale), "Duplicate frame preserved an armed preparation stage.");
        Require(duplicate.Hold(Missing, Hand("Open hand", 2)).MatchCount == 0 &&
            duplicate.Hold(Missing, Hand("Closed fist", 2)).Completion is null,
            "The gesture completed after its absent baseline was invalidated by a stale frame.");

        var interrupted = new Replay(ScreenshotDefinition());
        interrupted.Push(Missing, Missing);
        Require(interrupted.Push(Missing, Missing, 351).Status == GestureRuntimeStatus.Cancelled,
            "A camera gap was counted as the absent baseline's dwell.");
        Require(interrupted.Hold(Missing, Hand("Open hand", 2)).MatchCount == 0 &&
            interrupted.Hold(Missing, Hand("Closed fist", 2)).Completion is null,
            "The gesture completed without a fresh absent baseline after a camera gap.");
    }
    private static void AbsentStartPendingTracking()
    {
        // Only time with no locked condition uses the timer. A hand that disappears returns to the
        // absent preparation, which is held again; a new track showing the same sign restarts the
        // hold but keeps a sign locked. A different sign on a new track is the only real interruption.
        foreach (var (changed, afterChange, afterOpen) in new[]
            { (Missing, 1000, 1000), (Hand("Thumb up", 77), 900, 899), (Hand("Open hand", 77), 1000, 1000) })
        {
            var replay = new Replay(ScreenshotDefinition());
            Require(replay.Hold(Missing, Missing).MatchCount == 1, "Absent preparation was not accepted.");
            var pending = replay.Push(Missing, Hand("Open hand", 2));
            Require(pending.Status == GestureRuntimeStatus.Holding && pending.MatchCount == 1 && NoStarts(pending),
                "The first actual sign did not enter pending dwell without capturing a window.");
            var changedResult = replay.Push(Missing, changed, 100);
            Require(changedResult.Status != GestureRuntimeStatus.Cancelled && changedResult.MatchCount == 1 &&
                changedResult.Completion is null && NoStarts(changedResult),
                "Intermediate tracking noise discarded the passive preparation or accepted an unstable sign.");
            Require(changedResult.RemainingMilliseconds == afterChange,
                "The interrupted first-sign hold restarted the timer, or the interruption was timed wrongly.");
            var open = replay.Hold(Missing, Hand("Open hand", 2));
            Require(open.MatchCount == 2 && open.StartedGestureIds?.Count == 1 && open.RemainingMilliseconds == afterOpen,
                "The first sign did not recover after a new full hold, or holding it used the timer.");
            Require(replay.Hold(Missing, Hand("Closed fist", 2)).Completion is not null,
                "The gesture did not complete after a fresh stable expected sign within its time limit.");
        }
    }
    private static void AmbiguousCompletions()
    {
        var replay = new Replay(Definition(("Thumb up", Any)), Definition(("Thumb up", Absent)));
        var result = replay.Hold(Hand("Thumb up"), Missing);
        Require(result.Status == GestureRuntimeStatus.Ambiguous && result.Completion is null, "Overlapping gesture definitions chose an action.");
        Require(replay.Push(Hand("Thumb up"), Hand(null, 44, 0), 300).Completion is null, "Changing only ignored/absent lane dispatched a latched ambiguous action.");
    }
    private static void OptionalPrefix()
    {
        var shorter = Definition(("Open hand", Any));
        var longer = Definition(("Open hand", Absent), ("Thumb up", Absent));
        var replay = new Replay(shorter, longer);
        var first = replay.Hold(Hand("Open hand"), Missing);
        Require(first.Status == GestureRuntimeStatus.Ambiguous && first.Completion is null, "Optional short prefix executed before its longer gesture.");
        Require(replay.Hold(Hand("Thumb up"), Missing).Completion?.GestureId == longer.Id, "The longer optional-hand sequence could not finish.");
    }
    private static void IndependentCandidates()
    {
        var left = Definition(("Open hand", Any), ("Thumb up", Any));
        var right = Definition((Any, "Closed fist"), (Any, "Thumb down"));
        var replay = new Replay(left, right);
        replay.Hold(Hand("Open hand"), Hand("Closed fist", 2));
        replay.Push(Hand("Open hand"), Hand(null, 99, 0));
        Require(replay.Hold(Hand("Thumb up"), Hand(null, 100, 0)).Completion?.GestureId == left.Id,
            "A different candidate's required-hand cancellation erased this candidate's valid progress.");
    }
    private static void Persistence(string output)
    {
        string directory = Path.Combine(output, "optional-library-" + Guid.NewGuid().ToString("N"));
        var library = new GestureLibrary(Path.Combine(directory, "gestures.library.json"));
        var first = Definition(("Open hand", Absent), ("Thumb up", Any)); first.Name = "Left hand only";
        var second = Definition((Absent, "Open hand"), (Any, "Thumb down")); second.Name = "Right hand only";
        library.Upsert(first); library.Upsert(second);
        var reopened = new GestureLibrary(library.BasePath);
        Require(reopened.Get(first.Id)!.Enabled && reopened.Get(second.Id)!.Enabled, "Accepted optional-hand states lost their enable flags.");
        Require(JsonSerializer.Serialize(reopened.Get(first.Id)!.Sequence) == JsonSerializer.Serialize(first.Sequence), "Snapshot changed the optional conditions.");
        string export = Path.Combine(directory, "optional.handgi.json"); reopened.Export(second.Id, export);
        Guid imported = reopened.Import(export);
        Require(!reopened.Get(imported)!.Enabled && JsonSerializer.Serialize(reopened.Get(imported)!.Sequence) == JsonSerializer.Serialize(second.Sequence),
            "Import changed hand conditions or activated the imported gesture.");
        var store = new GestureStateMachineStore(Path.Combine(directory, "move-window.gesture.json")); store.Save(first.Sequence);
        Require(JsonSerializer.Serialize(store.Load()) == JsonSerializer.Serialize(first.Sequence), "Diagram snapshot lost the two new conditions.");
    }
    private static void PresentPersistence(string output)
    {
        string directory = Path.Combine(output, "present-library-" + Guid.NewGuid().ToString("N"));
        var library = new GestureLibrary(Path.Combine(directory, "gestures.library.json"));
        var close = Definition((Any, GestureHandCondition.Present), (Any, "Open hand"), (Any, "Closed fist"));
        close.Name = "Close after settling"; close.Action = GestureDesktopAction.CloseWindow;
        library.Upsert(close);
        var reopened = new GestureLibrary(library.BasePath);
        Require(reopened.Get(close.Id) is { Enabled: true } saved &&
            JsonSerializer.Serialize(saved.Sequence) == JsonSerializer.Serialize(close.Sequence),
            "Reload changed or rejected the Present stage.");
        string export = Path.Combine(directory, "present.handgi.json"); reopened.Export(close.Id, export);
        Guid imported = reopened.Import(export);
        Require(!reopened.Get(imported)!.Enabled && JsonSerializer.Serialize(reopened.Get(imported)!.Sequence) == JsonSerializer.Serialize(close.Sequence),
            "Import changed the Present stage or activated the imported gesture.");
        var store = new GestureStateMachineStore(Path.Combine(directory, "close.gesture.json")); store.Save(close.Sequence);
        Require(JsonSerializer.Serialize(store.Load()) == JsonSerializer.Serialize(close.Sequence), "The diagram snapshot lost the Present stage.");
    }
    private static void ExistingGraph(string output)
    {
        var original = Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
        string serialized = JsonSerializer.Serialize(original.Sequence);
        var loaded = JsonSerializer.Deserialize<GestureStateMachine>(serialized)!;
        Require(loaded.Validate() is null && JsonSerializer.Serialize(loaded) == serialized, "Existing format-2 graph changed during load.");
        var replay = new Replay(original);
        Require(replay.Hold(Hand("Open hand"), Missing).MatchCount == 0, "An existing explicit hand requirement became optional.");
    }
    private static void MoveFinishValidation(string output)
    {
        string directory = Path.Combine(output, "move-library-" + Guid.NewGuid().ToString("N"));
        var library = new GestureLibrary(Path.Combine(directory, "gestures.library.json"));
        var item = Definition(("Open hand", Absent), (Absent, Absent)); item.Name = "No motion anchor"; item.Action = GestureDesktopAction.MoveWindow;
        item.Enabled = false;
        library.Upsert(item);
        Throws<InvalidOperationException>(() => library.SetEnabled(item.Id, true));
        Require(!library.Get(item.Id)!.Enabled, "An unmovable finish was enabled.");
    }
    private static void Throws<T>(Action action) where T : Exception
    { try { action(); } catch (T) { return; } throw new InvalidOperationException("Expected " + typeof(T).Name); }
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private sealed class Replay(params GestureDefinition[] definitions)
    {
        internal GestureRuntime Runtime { get; } = Create(definitions);
        internal long Sequence { get; private set; }
        internal long Time { get; private set; }
        internal GestureRuntimeResult Push(GestureHandSample left, GestureHandSample right, int elapsed = 1, bool uncertain = false)
        { Time += elapsed; return Runtime.Process(new GestureFrame(++Sequence, Time, left, right, HandPresenceUncertain: uncertain)); }
        internal GestureRuntimeResult Hold(GestureHandSample left, GestureHandSample right)
        { Push(left, right); return Push(left, right, 200); }
        private static GestureRuntime Create(GestureDefinition[] definitions)
        { var runtime = new GestureRuntime(); runtime.Configure(definitions); return runtime; }
    }
}
