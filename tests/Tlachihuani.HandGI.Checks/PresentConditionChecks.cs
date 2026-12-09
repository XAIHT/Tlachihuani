// Tlachihuani — Angela López Mendoza · XAIHT
// Pure observed-frame replay of the Present hand condition (8 December): the hand is in the camera
// view, with any sign. No camera, audio endpoint or Windows action is opened.
using HandGI.App;

internal static class PresentConditionChecks
{
    private const string Present = GestureHandCondition.Present, Any = GestureHandCondition.Indifferent,
        Absent = GestureHandCondition.NotPresent;

    internal static readonly (string Name, Action Run)[] Tests =
    [
        ("Present: a tracked hand in view satisfies it with any sign or none; an absent or untracked hand does not", PresentMatches),
        ("Present: the hand settles in view for its hold before the first sign counts, and the timer waits for that sign", PresentSettles),
        ("Present: a hand that arrives open and stays open settles, then holds the palm stage, without changing pose", PresentArrivesOpen),
        ("Present: a hand that leaves for 500 ms must settle again; a shorter dropout keeps the stage", PresentForgotten),
        ("Present can lead into a sign, but cannot follow one, share a branch with one, or finish alone", PresentRules),
        ("Present in both hands needs two different hands", PresentTwoHands),
        ("a start that pairs Present with a sign still starts while idle", PresentIdleStart),
    ];

    private static void PresentMatches()
    {
        var unclear = new GestureHandSample(true, 3, null, 0, .5f, .5f);
        Require(GestureHandCondition.Matches(unclear, Present), "A tracked hand with no clear sign did not satisfy Present.");
        foreach (string sign in GestureStateMachine.Signs)
            Require(GestureHandCondition.Matches(unclear with { Sign = sign, Confidence = .3f }, Present),
                "A hand showing " + sign + " at low confidence did not satisfy Present.");
        Require(!GestureHandCondition.Matches(unclear with { Visible = false }, Present), "A hand out of view satisfied Present.");
        Require(!GestureHandCondition.Matches(unclear with { TrackId = 0 }, Present), "An untracked hand satisfied Present.");
        Require(!GestureHandCondition.Matches(unclear with { CenterX = float.NaN }, Present), "A malformed sample satisfied Present.");
        Require(!GestureHandCondition.Matches((GestureHandSample?)null, Present), "A missing sample satisfied Present.");
        Require(GestureHandCondition.Overlaps(Present, "Open hand") && GestureHandCondition.Overlaps(Present, Any) &&
            GestureHandCondition.Overlaps(Present, Present) && !GestureHandCondition.Overlaps(Present, Absent),
            "Present overlaps the wrong conditions.");
        Require(!GestureHandCondition.Repeats(Present, "Open hand") && GestureHandCondition.Repeats("Open hand", Present) &&
            GestureHandCondition.Repeats(Present, Present) && !GestureHandCondition.Repeats(Absent, Present),
            "Present's change rule between stages is wrong.");
        Require(GestureStateMachine.HandConditions.Contains(Present) && !GestureStateMachine.Signs.Contains(Present) &&
            GestureHandCondition.IsCondition(Present) && !GestureHandCondition.IsSign(Present) && GestureHandCondition.NeedsHand(Present),
            "Present is missing from the editor choices, or it became a classifier sign.");
    }

    private static void PresentSettles()
    {
        // Close with a settle stage: the right hand in view (any sign) for 200 ms, then a palm, then a fist.
        var close = GestureRuntimeChecks.Definition((Any, Present), (Any, "Open hand"), (Any, "Closed fist"));
        close.Action = GestureDesktopAction.CloseWindow;
        close.Sequence.TimeWindowSeconds = 1.5;
        var feed = new Feed(close);
        feed.Push(0, null, null, rightVisible: false);
        Require(feed.Push(300, null, null, rightVisible: false) is { MatchCount: 0, RemainingMilliseconds: null, Completion: null },
            "Present was satisfied with no hand in view.");
        // The hand comes in already open. Present holds first: two readings, then its 200 ms.
        feed.Push(33, null, "Open hand");
        Require(feed.Push(100, null, "Open hand") is { MatchCount: 0, RemainingMilliseconds: null },
            "Present finished before its hold.");
        Require(feed.Push(100, null, "Open hand") is { MatchCount: 1, RemainingMilliseconds: null, Completion: null },
            "Present did not finish after its hold, or it started the timer.");
        // With Present done, any other sign may be held as long as you like: the timer waits for the palm.
        for (int i = 0; i < 10; i++)
            Require(feed.Push(300, null, "Closed fist") is { MatchCount: 1, RemainingMilliseconds: null, Completion: null },
                "The time limit ran before the first sign, or a fist skipped the palm.");
        // The palm then needs its own two readings and hold; the timer starts with that sign.
        Require(feed.Push(33, null, "Open hand") is { MatchCount: 1, RemainingMilliseconds: 1500 },
            "The palm counted at once, or the timer was charged before the first sign.");
        Require(feed.Push(200, null, "Open hand") is { MatchCount: 2, Completion: null }, "The palm did not lock after its hold.");
        feed.Push(33, null, "Closed fist");
        var done = feed.Push(200, null, "Closed fist");
        Require(done.Completion?.Action == GestureDesktopAction.CloseWindow && done.MatchCount == 3,
            "Present, palm and fist did not close the window.");
    }

    private static void PresentArrivesOpen()
    {
        // Close window as Present, palm, fist: the hand comes into view already open and stays open.
        var feed = new Feed(GestureRuntimeChecks.Definition((Any, Present), (Any, "Open hand"), (Any, "Closed fist")));
        feed.Push(0, null, "Open hand");
        Require(feed.Push(200, null, "Open hand") is { MatchCount: 1, Completion: null }, "Present did not settle on an open hand.");
        // The palm stage starts its own two readings and hold only after Present has settled.
        Require(feed.Push(33, null, "Open hand") is { MatchCount: 1 }, "The palm stage reused Present's hold.");
        Require(feed.Push(200, null, "Open hand") is { MatchCount: 2, Completion: null },
            "A hand that stayed open did not move on to the palm stage.");
        feed.Push(33, null, "Closed fist");
        Require(feed.Push(200, null, "Closed fist") is { MatchCount: 3, Completion: not null },
            "Present, a palm that never changed pose, and a fist did not complete the gesture.");
    }

    private static void PresentForgotten()
    {
        foreach (var (away, keeps) in new[] { (300, true), (600, false) })
        {
            var feed = new Feed(GestureRuntimeChecks.Definition((Any, Present), (Any, "Open hand"), (Any, "Closed fist")));
            feed.Push(0, null, null);
            Require(feed.Push(200, null, null) is { MatchCount: 1 }, "Present did not settle with a hand in view and no clear sign.");
            feed.Push(33, null, null, rightVisible: false);
            GestureRuntimeResult gone = feed.Push(100, null, null, rightVisible: false);
            for (int t = 200; t <= away; t += 100) gone = feed.Push(100, null, null, rightVisible: false);
            Require(gone.MatchCount == (keeps ? 1 : 0), keeps
                ? "A 300 ms dropout made the hand settle again."
                : "A hand that left for 600 ms kept its Present stage.");
            // The hand comes back already open. After a short dropout the palm continues the gesture;
            // after a real departure Present must hold again first.
            feed.Push(33, null, "Open hand");
            var back = feed.Push(200, null, "Open hand");
            Require(back.MatchCount == (keeps ? 2 : 1), keeps
                ? "After a short dropout the palm did not continue the gesture."
                : "After the hand left, the palm counted before Present settled again.");
        }
    }

    private static void PresentRules()
    {
        Require(GestureRuntimeChecks.Definition((Any, Present), (Any, "Open hand")).Sequence.Validate() is null,
            "Present followed by a sign was rejected.");
        Require(GestureRuntimeChecks.Definition((Any, Absent), (Any, Present), (Any, "Open hand")).Sequence.Validate() is null,
            "A hand that comes into view (Not present, then Present) was rejected as no change.");
        // A sign, then Present: the sign already shows the hand is in view, so nothing changes.
        var follow = new GestureStateMachine();
        var palm = follow.AddState(Any, "Open hand", 0, 0);
        var present = follow.AddState(Any, Present, 0, 120);
        Throws<InvalidOperationException>(() => follow.Connect(palm.Id, present.Id), "A sign followed by Present was connected.");
        follow.Transitions.Add(new GestureTransition(palm.Id, present.Id));
        palm.IsFinish = false; present.IsFinish = true;
        Require(follow.Validate() is not null, "A saved sign-then-Present diagram passed validation.");
        // Present and a sign can match the same hand, so they cannot be alternative branches.
        var branches = new GestureStateMachine();
        var root = branches.AddState(Any, Absent, 0, 0);
        var toPresent = branches.AddState(Any, Present, 0, 120);
        var toPalm = branches.AddState(Any, "Open hand", 120, 120);
        branches.Connect(root.Id, toPresent.Id);
        Throws<InvalidOperationException>(() => branches.Connect(root.Id, toPalm.Id), "Present and a sign were accepted as branches.");
        // Present alone, or with absence or indifference, can never trigger an action.
        foreach (var lonely in new[] { (Any, Present), (Present, Present), (Absent, Present), (Present, Any) })
            Require(GestureRuntimeChecks.Definition(lonely).Sequence.Validate() is not null,
                "A hand merely in view could trigger an action: " + lonely);
    }

    private static void PresentTwoHands()
    {
        var one = new GestureHandSample(true, 5, null, 0, .5f, .5f);
        var frame = new GestureFrame(1, 0, one, one);
        Require(!GestureHandCondition.Matches(frame, Present, Present), "One physical hand satisfied Present in both hands.");
        Require(GestureHandCondition.Matches(frame with { Right = one with { TrackId = 6 } }, Present, Present),
            "Two different hands in view did not satisfy Present in both hands.");
    }

    private static void PresentIdleStart()
    {
        // The left hand in view (any sign) while the right hand opens, then closes.
        var feed = new Feed(GestureRuntimeChecks.Definition((Present, "Open hand"), (Present, "Closed fist")));
        feed.Push(0, null, "Open hand", leftVisible: true);
        Require(feed.Push(200, null, "Open hand", leftVisible: true) is { MatchCount: 1 },
            "A start that pairs Present with a sign could not start while idle.");
        feed.Push(33, "Thumb up", "Closed fist", leftVisible: true);
        Require(feed.Push(200, "Thumb up", "Closed fist", leftVisible: true).Completion is not null,
            "Present in the other hand did not accept a sign there.");
        var alone = new Feed(GestureRuntimeChecks.Definition((Present, "Open hand"), (Present, "Closed fist")));
        alone.Push(0, null, "Open hand");
        Require(alone.Push(200, null, "Open hand") is { MatchCount: 0, Completion: null },
            "Present was satisfied with that hand out of view.");
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException(message);
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    /// <summary>Camera-off frames: each hand shows a sign (null = in view, no clear sign) or is out of view.</summary>
    private sealed class Feed(GestureDefinition definition)
    {
        private readonly GestureRuntime runtime = Create(definition);
        private long sequence, time = -1;

        internal GestureRuntimeResult Push(int elapsed, string? left, string? right, bool leftVisible = false, bool rightVisible = true)
        {
            time = time < 0 ? 0 : time + elapsed;
            return runtime.Process(new GestureFrame(++sequence, time, Hand(left, leftVisible, 1), Hand(right, rightVisible, 2)));
        }

        private static GestureHandSample Hand(string? sign, bool visible, long track) =>
            visible ? new GestureHandSample(true, track, sign, .95f, .5f, .5f) : new GestureHandSample(false, 0, null, 0, 0, 0);

        private static GestureRuntime Create(GestureDefinition definition)
        {
            var runtime = new GestureRuntime();
            runtime.Configure([definition]);
            return runtime;
        }
    }
}
