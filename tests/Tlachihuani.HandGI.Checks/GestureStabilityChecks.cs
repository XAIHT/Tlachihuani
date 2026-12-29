// Tlachihuani — Angela López Mendoza · XAIHT
// Timed classifier observations through the full enabled library. No camera or desktop input.
using System.Text.Json;
using HandGI.App;
using static HandGI.App.GestureHandCondition;

internal static class GestureStabilityChecks
{
    private enum Trial { Clean, Unclear, Repeat, InterruptedRelease, Flash, WrongTrack, WrongPose, LostHand }

    internal static int Run(string settings)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(settings));
        var definitions = file.RootElement.GetProperty("HandGI").GetProperty("Gestures")
            .Deserialize<GestureDefinition[]>() ?? throw new InvalidDataException("Missing gestures.");
        foreach (var definition in definitions) GestureLibrary.Upgrade(definition);
        var enabled = definitions.Where(d => d.Enabled).ToArray();
        var runtime = new GestureRuntime();
        runtime.Configure(enabled);
        int errors = 0;
        foreach (Trial trial in Enum.GetValues<Trial>())
        {
            int count = 0, missed = 0, wrong = 0, extra = 0;
            foreach (var target in enabled)
            foreach (int fps in new[] { 15, 20, 24, 30, 60 })
            foreach (bool slow in new[] { false, true })
            {
                runtime.Reset();
                runtime.CountsSlowPictures = slow;
                var hits = Replay(runtime, target, fps, trial);
                int expected = trial switch
                {
                    Trial.Clean or Trial.Unclear => 1,
                    Trial.Repeat => 2,
                    Trial.InterruptedRelease => 1,
                    _ => 0
                };
                int correct = hits.Count(c => c.GestureId == target.Id && c.Action == target.Action);
                int other = hits.Count - correct;
                if (correct != expected || other != 0)
                {
                    if (errors++ < 4)
                        Console.WriteLine($"FAIL {trial} {target.Name} {fps} Hz slow={slow}: expected {expected}, got [{string.Join(", ", hits.Select(c => c.Name))}].");
                }
                count++;
                missed += Math.Max(0, expected - correct);
                wrong += other;
                extra += Math.Max(0, correct - expected);
            }
            Console.WriteLine($"{trial}: {count} trials, {missed} missed, {wrong} wrong, {extra} extra.");
        }
        return enabled.Length > 0 && errors == 0 ? 0 : 1;
    }

    private static List<GestureCompletion> Replay(GestureRuntime runtime, GestureDefinition target, int fps, Trial trial)
    {
        var hits = new List<GestureCompletion>();
        var sequence = target.Sequence;
        int picture = 0;
        int Intervals(int ms) => (ms * fps + 999) / 1000;
        void Push(GestureHandSample left, GestureHandSample right)
        {
            long t = picture * 10_000_000L / fps;
            var result = runtime.Process(new(++picture, t / 10_000, left, right, PreciseTimestamp100ns: t));
            if (result.Completion is { } hit) hits.Add(hit);
        }
        static GestureHandSample Input(string? condition, bool right) => condition switch
        {
            Indifferent or NotPresent => new(false, 0, null, 0, 0, 0),
            Present => new(true, right ? 2 : 1, null, 0, .5f, .5f),
            _ => SignTuningChecks.Pose(condition!, right)
        };

        // Follow the shipped paths in graph order, including the hand-in-view preparation.
        var start = sequence.States.Single(s => s.Id == sequence.StartStateId);
        var step = start;
        bool repeat = trial is Trial.Repeat or Trial.InterruptedRelease;
        for (int pass = 0; pass <= (repeat ? 1 : 0); pass++)
        {
            if (pass == 1)
            {
                var neutralLeft = Input(NeedsHand(start.LeftSign) ? Present : Indifferent, false);
                var neutralRight = Input(NeedsHand(start.RightSign) ? Present : Indifferent, true);
                int release = Intervals(GestureRuntime.ReleaseMilliseconds);
                for (int i = 0; i <= release; i++)
                {
                    if (trial == Trial.InterruptedRelease && i == release - 1)
                        Push(Input(step.LeftSign, false), Input(step.RightSign, true));
                    else Push(neutralLeft, neutralRight);
                }
                if (trial == Trial.InterruptedRelease)
                {
                    for (int i = 0; i <= fps; i++) Push(Input(step.LeftSign, false), Input(step.RightSign, true));
                    break;
                }
                step = !IsSign(start.LeftSign) && !IsSign(start.RightSign) &&
                    start.LeftSign != NotPresent && start.RightSign != NotPresent ? Next(start) : start;
            }

            while (true)
            {
                var left = Input(step.LeftSign, false);
                var right = Input(step.RightSign, true);
                bool sign = IsSign(step.LeftSign) || IsSign(step.RightSign);
                int intervals = Intervals(step.RequiredHoldMilliseconds + sequence.LockMilliseconds);
                // Two intervals around an isolated uncertain picture contribute no dwell.
                int end = intervals + (sign && trial == Trial.Unclear ? 2 : 0);
                if (pass == 1) end++;
                for (int i = 0; i <= end; i++)
                {
                    var a = left;
                    var b = right;
                    if (sign && trial == Trial.Unclear && i == Math.Max(2, end / 2))
                    {
                        if (IsSign(step.LeftSign)) a = Input(Present, false) with { Unclear = true };
                        else b = Input(Present, true) with { Unclear = true };
                    }
                    if (step.IsFinish && i > 0)
                    {
                        bool useRight = IsSign(step.RightSign);
                        ref var hand = ref (useRight ? ref b : ref a);
                        hand = trial switch
                        {
                            Trial.Flash => Input(Present, useRight),
                            Trial.WrongTrack => hand with { TrackId = 100 + i },
                            Trial.WrongPose => SignTuningChecks.Pose("Thumb down", useRight),
                            Trial.LostHand => Input(Indifferent, useRight),
                            _ => hand
                        };
                    }
                    Push(a, b);
                }
                if (step.IsFinish) break;
                step = Next(step);
            }
        }
        return hits;

        GestureState Next(GestureState current) =>
            sequence.States.Single(s => s.Id == sequence.Transitions.Single(e => e.From == current.Id).To);
    }
}
