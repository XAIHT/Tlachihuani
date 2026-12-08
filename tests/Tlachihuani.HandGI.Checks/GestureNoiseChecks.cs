// Tlachihuani — Angela López Mendoza · XAIHT
// Pure observed-frame replay of the noise layers (8 December research: 6,360 simulated designs on
// Angela's recordings). No camera, audio endpoint or Windows action is opened.
using HandGI.App;

internal static class GestureNoiseChecks
{
    internal static readonly (string Name, Action Run)[] Tests =
    [
        ("hysteresis: the hand's shape keeps a locked fist through dropouts longer than the lock time", ShapeKeepsLock),
        ("hysteresis: the same sign at half the confidence keeps the lock; below half it does not", HalfConfidenceKeepsLock),
        ("hysteresis never starts a lock, and a clearly shown other sign never keeps one", WeakNeverStarts),
        ("a sign that the hand's own shape contradicts is ignored", ShapeVeto),
        ("one glitch frame cannot start or back-date a stage; two frames start it from the first", LockConfirmation),
        ("two-stage Close finishes on shape-held fist frames, and not without them", NoisyClose),
    ];

    private static void ShapeKeepsLock()
    {
        foreach (bool shape in new[] { true, false })
        {
            var feed = new Feed(100, ("Closed fist", 200));
            feed.Push(0, "Closed fist", fist: true);
            feed.Push(33, "Closed fist", fist: true);
            GestureRuntimeResult? done = null;
            // The classifier loses the fist for 267 ms (> 100 ms lock); only the landmarks still show it.
            for (int t = 66; t <= 333 && done is null; t += 33)
                done = feed.Push(33, null, fist: shape, named: "Closed fist", namedScore: .1f).Completion is null ? null : feed.Last;
            if (shape)
                Require(done?.Completion is not null && feed.Time >= 300, "The fist shape did not keep the lock through the dropout.");
            else
                Require(done is null, "A dropout longer than the lock time kept the lock without any evidence.");
        }
    }

    private static void HalfConfidenceKeepsLock()
    {
        foreach (var (score, keeps) in new[] { (.30f, true), (.20f, false) })
        {
            // Lock time 0: any missing sample unlocks at once, so only the hysteresis can keep it.
            var feed = new Feed(0, ("Open hand", 200));
            feed.Push(0, "Open hand");
            feed.Push(33, "Open hand");
            bool done = false;
            for (int t = 66; t <= 330 && !done; t += 33)
                done = feed.Push(33, null, named: "Open hand", namedScore: score).Completion is not null;
            Require(done == keeps, keeps
                ? "Open hand at 30% (over half of 51%) did not keep its lock."
                : "Open hand at 20% (under half of 51%) kept its lock.");
        }
    }

    private static void WeakNeverStarts()
    {
        var feed = new Feed(100, ("Closed fist", 100));
        for (int t = 0; t <= 600; t += 33)
            Require(feed.Push(t == 0 ? 0 : 33, null, fist: true, named: "Closed fist", namedScore: .4f).Completion is null,
                "Weak evidence alone started and finished a stage.");
        var other = new Feed(0, ("Closed fist", 200));
        other.Push(0, "Closed fist", fist: true);
        other.Push(33, "Closed fist", fist: true);
        // Thumbs fold the same four fingers, but a clearly shown thumb is a different sign.
        for (int t = 66; t <= 400; t += 33)
            Require(other.Push(33, "Thumb up", .8f, fist: true).Completion is null,
                "A clearly shown thumb kept a fist lock because the fingers were folded.");
    }

    private static void ShapeVeto()
    {
        var fist = new Feed(0, ("Closed fist", 100));
        for (int t = 0; t <= 400; t += 33)
            Require(fist.Push(t == 0 ? 0 : 33, "Closed fist", .9f, open: true).Completion is null,
                "A fist reported over straight fingers was accepted.");
        var open = new Feed(0, ("Open hand", 100));
        for (int t = 0; t <= 400; t += 33)
            Require(open.Push(t == 0 ? 0 : 33, "Open hand", .9f, fist: true).Completion is null,
                "An open hand reported over folded fingers was accepted.");
        var agreeing = new Feed(0, ("Closed fist", 100));
        GestureRuntimeResult? last = null;
        for (int t = 0; t <= 200 && last?.Completion is null; t += 33) last = agreeing.Push(t == 0 ? 0 : 33, "Closed fist", .9f, fist: true);
        Require(last?.Completion is not null, "A fist over folded fingers was rejected.");
    }

    private static void LockConfirmation()
    {
        // Needs lock 100 + hold 100. A single glitch at 0 ms, then the real fist from 99 ms.
        var glitch = new Feed(100, ("Closed fist", 100));
        glitch.Push(0, "Closed fist");
        glitch.Push(33, null);
        glitch.Push(33, null);
        long? finished = null;
        for (int i = 0; i < 9 && finished is null; i++)
            if (glitch.Push(33, "Closed fist").Completion is not null) finished = glitch.Time;
        Require(finished is >= 299, $"A single glitch frame back-dated the stage (finished at {finished} ms).");
        // Two consecutive frames start the lock, dated from the first: ready exactly at 200 ms.
        var steady = new Feed(100, ("Closed fist", 100));
        Require(steady.Push(0, "Closed fist").Completion is null, "One frame finished a stage.");
        Require(steady.Push(50, "Closed fist").Completion is null && steady.Push(50, "Closed fist").Completion is null &&
            steady.Push(50, "Closed fist").Completion is null, "The stage finished before lock + hold.");
        Require(steady.Push(50, "Closed fist").Completion is not null, "The confirmed lock was not dated from its first frame.");
    }

    private static void NoisyClose()
    {
        foreach (bool shape in new[] { true, false })
        {
            // Angela's Close: open 300 ms, then fist 100 ms, lock 150 ms: 450 + 250 ms at least.
            var feed = new Feed(150, ("Open hand", 300), ("Closed fist", 100));
            int t = 0;
            for (; t <= 495; t += 33) feed.Push(t == 0 ? 0 : 33, "Open hand", open: true);
            feed.Push(33, "Closed fist", fist: true);
            feed.Push(33, "Closed fist", fist: true);
            bool done = false;
            // The fist is made, then the classifier drops it while the hand stays closed.
            for (int i = 0; i < 9 && !done; i++)
                done = feed.Push(33, null, fist: shape, named: "Closed fist", namedScore: .05f).Completion is not null;
            Require(done == shape, shape ? "Close did not finish on shape-held fist frames." :
                "Close finished on a fist dropout longer than the lock time.");
        }
    }

    private sealed class Feed
    {
        private readonly GestureRuntime _runtime = new();
        private long _sequence;
        internal long Time { get; private set; } = -1;
        internal GestureRuntimeResult? Last { get; private set; }

        internal Feed(int lockMilliseconds, params (string Right, int Hold)[] stages)
        {
            var sequence = new GestureStateMachine { LockMilliseconds = lockMilliseconds };
            GestureState? prior = null;
            foreach (var (right, hold) in stages)
            {
                var next = sequence.AddState(GestureHandCondition.Indifferent, right, 80, sequence.States.Count * 120);
                next.RightHoldMilliseconds = hold;
                if (prior is not null) { prior.IsFinish = false; sequence.Connect(prior.Id, next.Id); }
                next.IsFinish = true;
                prior = next;
            }
            _runtime.Configure([new GestureDefinition
            {
                Id = Guid.NewGuid(), Name = "Noise", Enabled = true, Action = GestureDesktopAction.MaximizeWindow,
                Sequence = sequence, MinimumConfidence = .51f,
            }]);
        }

        internal GestureRuntimeResult Push(int elapsed, string? sign, float confidence = .9f, bool open = false, bool fist = false,
            string? named = null, float namedScore = 0)
        {
            Time = Time < 0 ? 0 : Time + elapsed;
            var right = new GestureHandSample(true, 7, sign, sign is null ? 0 : confidence, .6f, .5f)
            {
                OpenShape = open, FistShape = fist,
                NamedSign = named ?? sign, NamedScore = named is null ? (sign is null ? 0 : confidence) : namedScore,
            };
            var left = new GestureHandSample(false, 0, null, 0, 0, 0);
            return Last = _runtime.Process(new GestureFrame(++_sequence, Time, left, right, Mirror: false));
        }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
