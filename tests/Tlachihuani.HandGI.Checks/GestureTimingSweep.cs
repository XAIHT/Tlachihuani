// Tlachihuani — Angela López Mendoza · XAIHT
// Deterministic camera-off timelines. The same physical labels, scores and durations are
// sampled at four rates and four offsets. No OS action is dispatched.
using HandGI.App;

internal static class GestureTimingSweep
{
    private const string Palm = "Open hand", Fist = "Closed fist", Peace = "Peace and love";
    private const GestureDesktopAction Close = GestureDesktopAction.CloseWindow, Other = GestureDesktopAction.MaximizeWindow;
    private enum Expect { Match, Reject, Boundary }
    private sealed record Segment(int Ms, string? Sign, float Score = .90f, bool RightVisible = true);
    private sealed record Scenario(string Name, Segment[] Timeline, GestureDesktopAction Intent = Close,
        Expect Expected = Expect.Match, double Limit = 1, int Hold = 200, bool DropOneReading = false,
        int Lock = 0, int Missing = -1);
    private sealed record Hit(GestureDesktopAction Action, double AtMs, double TransitionMs);

    internal static int Run()
    {
        Scenario[] scenarios =
        [
            new("quick-transition", [new(300, Palm), new(60, null), new(350, Fist)]),
            new("normal-transition", [new(340, Palm), new(160, null), new(350, Fist)]),
            new("slow-transition", [new(320, Palm), new(340, null), new(400, Fist)]),
            new("same-label-score-dip", [new(115, Palm), new(40, Palm, .505f), new(185, Palm),
                new(100, null), new(360, Fist)], Missing: 80),
            new("tracked-unknown-frame", [new(140, Palm), new(36, null), new(190, Palm), new(95, null), new(380, Fist)], Missing: 80),
            new("one-missing-reading", [new(365, Palm), new(95, null), new(380, Fist)], DropOneReading: true, Lock: 25),
            new("strict-missing-reading", [new(365, Palm), new(95, null), new(380, Fist)], Expected: Expect.Reject, DropOneReading: true),
            new("strict-score-dip", [new(115, Palm), new(80, Palm, .505f), new(185, Palm),
                new(100, null), new(360, Fist)], Expected: Expect.Reject),
            new("strict-unknown-frame", [new(140, Palm), new(80, null), new(190, Palm),
                new(95, null), new(380, Fist)], Expected: Expect.Reject),
            new("brief-fist-then-peace", [new(320, Palm), new(100, Fist), new(40, null), new(380, Peace)], Other),
            new("held-finish", [new(320, Palm), new(80, null), new(1800, Fist)]),
            new("wrong-order", [new(450, Fist), new(75, null), new(450, Palm)], GestureDesktopAction.None, Expect.Reject),
            new("required-hand-absent", [new(310, Palm), new(400, Fist, RightVisible: false)],
                GestureDesktopAction.None, Expect.Reject),
            new("sustained-wrong-sign", [new(310, Palm), new(650, "Thumb down")], GestureDesktopAction.None, Expect.Reject),
            new("just-under-acquisition-score", [new(340, Palm, .505f), new(100, null), new(350, Fist)], Expected: Expect.Reject),
            new("fist-shorter-than-hold", [new(320, Palm), new(70, null), new(140, Fist)], Expected: Expect.Reject),
            new("near-sampling-boundary", [new(225, Palm), new(90, null), new(350, Fist)], Expected: Expect.Boundary),
            new("held-time-excluded", [new(350, Palm), new(760, null), new(420, Fist)]),
            new("long-motion-1s-limit", [new(350, Palm), new(1100, null), new(420, Fist)], Expected: Expect.Reject),
            new("same-motion-1.6s-limit", [new(350, Palm), new(1100, null), new(420, Fist)], Limit: 1.6),
            new("short-pose-80ms-holds", [new(205, Palm), new(60, null), new(205, Fist)], Limit: .6, Hold: 80)
        ];
        int total = 0, errors = 0, intended = 0, missed = 0, incorrect = 0, duplicate = 0;
        Console.WriteLine("All latencies are milliseconds. Onset = start of timeline; final = onset of intended terminal pose.");
        Console.WriteLine("Misses include intended gestures shorter than configured holds or longer than the deadline.");
        Console.WriteLine("condition | fps | rule | trials | intendedClose | correctClose | missedClose | correctOther | incorrect | duplicate | onset min..max | final min..max | violations");
        foreach (var scenario in scenarios)
        foreach (int fps in new[] { 15, 20, 30, 60 })
        {
            // A recovered picture outside the inherited tolerance costs both adjacent
            // intervals. Require a hit exactly when the sampled timeline still covers the hold.
            bool checkPalmCoverage = scenario.DropOneReading && scenario.Lock > 0 && 1000 > fps * scenario.Lock;
            Expect rule = checkPalmCoverage ? Expect.Boundary : scenario.Expected;
            int correctClose = 0, correctOther = 0, bad = 0, repeated = 0, violations = 0;
            var onsets = new List<double>();
            var finals = new List<double>();
            for (int offset = 0; offset < 4; offset++)
            {
                var hits = Sample(scenario, fps, offset, out long observedPalmTicks);
                int correct = hits.Count(hit => hit.Action == scenario.Intent && rule != Expect.Reject);
                bad += hits.Count - correct;
                repeated += hits.Count - hits.Select(hit => hit.Action).Distinct().Count();
                if (correct > 0)
                {
                    if (scenario.Intent == Close) correctClose++;
                    else correctOther++;
                    double first = hits.First(hit => hit.Action == scenario.Intent).AtMs;
                    string endSign = scenario.Intent == Other ? Peace : Fist;
                    double final = first - scenario.Timeline.TakeWhile(part => part.Sign != endSign).Sum(part => part.Ms);
                    onsets.Add(first);
                    finals.Add(final);
                    if (final + .001 < scenario.Hold + scenario.Lock ||
                        hits.Any(h => h.TransitionMs >= scenario.Limit * 1000))
                        violations++;
                }
                if (rule == Expect.Match ? hits.Count != 1 || correct != 1 : hits.Count != correct || correct > 1)
                    violations++;
                if (checkPalmCoverage && correct != (observedPalmTicks >= (scenario.Hold + scenario.Lock) * 10_000L ? 1 : 0))
                    violations++;
            }
            int wantsClose = scenario.Intent == Close ? 4 : 0;
            total += 4; intended += wantsClose; missed += wantsClose - correctClose;
            incorrect += bad; duplicate += repeated; errors += violations;
            Console.WriteLine(FormattableString.Invariant(
                $"{scenario.Name} | {fps} | {rule} | 4 | {wantsClose} | {correctClose} | {wantsClose - correctClose} | {correctOther} | {bad} | {repeated} | {Range(onsets)} | {Range(finals)} | {violations}"));
        }
        Console.WriteLine($"Timing sweep: trials={total}; intendedClose={intended}; missedClose={missed}; incorrect={incorrect}; duplicates={duplicate}; violations={errors}.");
        return errors == 0 ? 0 : 1;
    }

    private static string Range(List<double> values) => values.Count == 0 ? "-" :
        FormattableString.Invariant($"{values.Min():0.0}..{values.Max():0.0}");

    private static List<Hit> Sample(Scenario scenario, int fps, int offset, out long observedPalmTicks)
    {
        GestureDefinition Sequence(string end, GestureDesktopAction action)
        {
            var definition = GestureRuntimeChecks.Definition(("Indifferent", Palm), ("Indifferent", end));
            definition.Action = action;
            definition.Sequence.TimeWindowSeconds = scenario.Limit;
            definition.MinimumConfidence = .51f;
            definition.Sequence.LockMilliseconds = scenario.Lock;
            foreach (var stage in definition.Sequence.States)
            {
                stage.RightHoldMilliseconds = scenario.Hold;
                // At 15 fps the dip can be the second picture, before confirmation.
                stage.RightMotion = new()
                {
                    PrelockGapMilliseconds = Math.Max(0, scenario.Missing),
                    MissingToleranceMilliseconds = scenario.Missing
                };
            }
            return definition;
        }
        var runtime = new GestureRuntime();
        runtime.Configure([Sequence(Fist, Close), Sequence(Peace, Other)]);
        var hits = new List<Hit>();
        Segment[] segments = [..scenario.Timeline, new(350, null, 0, false)];
        int segment = 0;
        bool missingReadingInjected = false;
        observedPalmTicks = 0;
        long? previousPalmTicks = null;
        long lastPalm = 0;
        long? firstFinish = null;
        long endTime = segments[0].Ms * 10_000L;
        for (int frameNumber = 0; ; frameNumber++)
        {
            long ticks = (long)Math.Round((4L * frameNumber + offset) * 10_000_000d / (fps * 4));
            while (ticks >= endTime)
            {
                if (++segment == segments.Length) return hits;
                endTime += segments[segment].Ms * 10_000L;
            }
            var pose = segments[segment];
            // Exactly one missing label on a still-visible right hand at every cadence.
            // The remaining palm segment lasts less than a fresh 200 ms hold.
            if (scenario.DropOneReading && !missingReadingInjected && ticks >= 1_700_000)
            {
                pose = pose with { Sign = null, Score = 0 };
                missingReadingInjected = true;
            }
            // Ground truth for short-lock recovery: count only camera
            // intervals with a qualifying palm at both ends, independent of runtime state.
            if (pose.Sign == Palm && pose.RightVisible && pose.Score >= .51f)
            {
                if (previousPalmTicks is long last) observedPalmTicks += ticks - last;
                lastPalm = ticks;
                previousPalmTicks = ticks;
            }
            else previousPalmTicks = null;
            if (pose.Sign == (scenario.Intent == Other ? Peace : Fist)) firstFinish ??= ticks;
            var frame = GestureRuntimeChecks.Frame(frameNumber + 1, ticks / 10_000, null, pose.Sign);
            var result = runtime.Process(frame with { PreciseTimestamp100ns = ticks,
                Right = frame.Right with { Confidence = pose.Score, Visible = pose.RightVisible } });
            if (result.Completion is { } completion)
                hits.Add(new(completion.Action, ticks / 10_000d, ((firstFinish ?? ticks) - lastPalm) / 10_000d));
        }
    }
}
