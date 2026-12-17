// Tlachihuani — Angela López Mendoza · XAIHT
using System.Diagnostics;
using System.Reflection;
using HandGI.App;

internal static class GestureStartIndexChecks
{
    private const string Any = GestureHandCondition.Indifferent;
    private const string Absent = GestureHandCondition.NotPresent;
    private static readonly GestureHandSample Missing = new(false, 0, null, 0, 0, 0);
    // Use the production fallback for a differential reference without adding a product setting.
    private static readonly FieldInfo Index = typeof(GestureRuntime).GetField("_idleStartPairs", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("Cannot select the full matcher for differential checks.");

    internal static int Run()
    {
        CheckFirstFrames();
        CheckSequences();
        foreach (int count in new[] { 1, 10, 100, 1000 })
        {
            var definitions = SharedStart(count);
            foreach (string scenario in new[] { "empty", "unrelated", "shared start and finish" })
            {
                var frames = Enumerable.Range(0, 1280).Select(i => BenchmarkFrame(i, scenario)).ToArray();
                Measure(definitions, frames, scenario, indexed: false);
                Measure(definitions, frames, scenario, indexed: true);
            }
        }
        return 0;
    }

    private static GestureRuntime Configure(GestureDefinition[] definitions, bool indexed)
    {
        var runtime = new GestureRuntime();
        runtime.Configure(definitions);
        if (!indexed) Index.SetValue(runtime, null);
        return runtime;
    }

    private static GestureHandSample Seen(string? sign, long track = 1, float score = .9f)
        => new(true, track, sign, score, .5f, .5f);

    private static void CheckFirstFrames()
    {
        int comparisons = 0;
        var inputs = GestureStateMachine.Signs.Select(sign => Seen(sign)).Concat(new[] {
            Missing, Seen(null), Seen("unknown"), Seen(Absent), Seen(Any), Seen("Open hand", 0),
            Seen("Closed fist", score: .24f), Seen("Open hand", score: .25f),
            Seen("Closed fist", score: float.NaN), Seen("Closed fist") with { CenterX = float.NaN },
            Seen(null) with { Corner = HandGI.Core.Vision.WindowCorner.UpperLeft, Framing = true },
            Seen(null) with { Corner = HandGI.Core.Vision.WindowCorner.LowerRight, Framing = true }
        }).ToArray();
        foreach (string left in GestureStateMachine.HandConditions)
        foreach (string right in GestureStateMachine.HandConditions)
        {
            if (!GestureHandCondition.IsSign(left) && !GestureHandCondition.IsSign(right)) continue;
            if (!GestureHandCondition.Suits(left, false) || !GestureHandCondition.Suits(right, true)) continue;
            var definition = GestureRuntimeChecks.Definition((left, right));
            definition.MinimumConfidence = .25f;
            var reference = Configure([definition], false);
            var indexed = Configure([definition], true);
            foreach (var l in inputs)
            foreach (var r in inputs)
            foreach (bool uncertain in new[] { false, true })
            {
                reference.Reset(); indexed.Reset();
                var rightSample = r.TrackId > 0 ? r with { TrackId = 2 } : r;
                var frame = new GestureFrame(1, 0, l, rightSample, HandPresenceUncertain: uncertain);
                Compare(reference.Process(frame), indexed.Process(frame));
                comparisons++;
            }
        }
        Console.WriteLine($"PASS {comparisons} indexed vs full first frames, including optional hands and uncertainty.");
    }

    private static void CheckSequences()
    {
        var passive = GestureRuntimeChecks.Definition((Absent, Absent), (Any, "Open hand"), (Any, "Closed fist"));
        var shortGesture = GestureRuntimeChecks.Definition((Any, "Open hand"));
        var shared = SharedStart(3);
        var strict = shared[1].Clone();
        strict.Id = Guid.NewGuid();
        strict.MinimumConfidence = .99f;
        GestureDefinition[][] libraries = [[], shared, [passive, .. shared], [shortGesture, .. shared], [strict, .. shared]];
        foreach (var library in libraries)
        {
            var reference = Configure(library, false);
            var indexed = Configure(library, true);
            foreach (int i in Enumerable.Range(0, 400))
            {
                var frame = BenchmarkFrame(i, "shared start and finish");
                if (i % 37 == 0) frame = frame with { HandPresenceUncertain = true };
                if (i % 61 == 0) frame = frame with { Left = frame.Right };
                if (i % 73 == 0) frame = frame with { Right = frame.Right with { TrackId = 99 } };
                Compare(reference.Process(frame), indexed.Process(frame));
                Compare(reference.Expire(frame.TimestampMilliseconds + 5), indexed.Expire(frame.TimestampMilliseconds + 5));
            }
        }
        Console.WriteLine("PASS indexed vs full sequences, passive preparation, ambiguity, holds, expiry checks and release.");
    }

    private static void Compare(GestureRuntimeResult expected, GestureRuntimeResult actual)
    {
        bool sameStarts = expected.StartedGestureIds is null ? actual.StartedGestureIds is null :
            actual.StartedGestureIds is not null && actual.StartedGestureIds.SequenceEqual(expected.StartedGestureIds);
        // Each independent matcher generates its own fresh completion token.
        var comparable = actual with { StartedGestureIds = expected.StartedGestureIds,
            Completion = actual.Completion is null ? null : actual.Completion with { Token = expected.Completion?.Token ?? Guid.Empty } };
        if (!sameStarts || comparable != expected)
            throw new InvalidOperationException($"Full matcher: {expected}. Indexed matcher: {actual}.");
    }

    private static GestureDefinition[] SharedStart(int count)
        => Enumerable.Range(0, count).Select(i => GestureRuntimeChecks.Definition((Any, "Open hand"),
            (Any, i == 0 ? "Closed fist" : "Peace and love"))).ToArray();

    private static GestureFrame BenchmarkFrame(int i, string scenario)
    {
        int step = i % 48;
        var right = scenario switch
        {
            "empty" => Missing,
            "unrelated" => Seen("Thumb down", 2),
            _ when step is >= 8 and < 18 => Seen("Open hand", 2),
            _ when step is >= 18 and < 20 => Seen(null, 2),
            _ when step is >= 20 and < 32 => Seen("Closed fist", 2),
            _ => Missing,
        };
        return new(i + 1, i * 33L, Missing, right);
    }

    private static void Measure(GestureDefinition[] definitions, GestureFrame[] frames, string scenario, bool indexed)
    {
        const int warmup = 256;
        var runtime = Configure(definitions, indexed);
        for (int i = 0; i < warmup; i++) runtime.Process(frames[i]);
        var samples = new long[frames.Length - warmup];
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = warmup; i < frames.Length; i++)
        {
            long start = Stopwatch.GetTimestamp();
            runtime.Process(frames[i]);
            samples[i - warmup] = Stopwatch.GetTimestamp() - start;
        }
        allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
        Array.Sort(samples);
        double microseconds = 1_000_000d / Stopwatch.Frequency;
        Console.WriteLine($"BENCH count={definitions.Length} workload={scenario} indexed={indexed} " +
            $"median_us={samples[samples.Length / 2] * microseconds:F2} p95_us={samples[(samples.Length - 1) * 95 / 100] * microseconds:F2} " +
            $"bytes/frame={(double)allocated / samples.Length:F1}");
    }
}
