// Tlachihuani — Angela López Mendoza · XAIHT
// Vary the timing of measured observations. This does not run inference or dispatch desktop input.
using System.Globalization;
using System.Text.Json;
using HandGI.App;

internal static class GestureVideoCadenceChecks
{
    internal sealed record Observation(decimal SourceSeconds, long Elapsed100ns, GestureHandSample Left,
        GestureHandSample Right, bool Uncertain);
    internal sealed record Window(decimal Start, decimal End);
    private sealed record Hit(decimal SourceSeconds, long Playback100ns, string Action, bool Valid);
    private sealed record Trial(string Preset, double WindowSeconds, decimal Speed, int RequestedFps, int PhaseQuarter,
        string Sampling, int DeliveredFrames, double MaximumGapMs, int StageOneLocks, int Timeouts,
        Hit[] Emitted, int Missing, int Extra, bool Passed);

    internal static int Run(string[] args)
    {
        try
        {
            if (args.Length is < 5 or > 7)
                throw new ArgumentException("--gesture-video-cadence <video frames.jsonl> <expected Close intervals TSV> <gesture library base path> <fresh output> [comparison time window in seconds] [gesture-file=<absolute .handgi.json>]");
            string output = FreshOutputPath(args[4]);
            var frames = ReadObservations(args[1]);
            var windows = ReadWindows(args[2]);
            var library = new GestureLibrary(Path.GetFullPath(args[3]));
            var saved = library.Items.Single(g => g.Enabled && g.Action == GestureDesktopAction.CloseWindow &&
                g.Name.Equals("Close", StringComparison.OrdinalIgnoreCase));
            var presets = new List<(string Name, GestureDefinition Gesture)> { ("Saved", saved) };
            double? comparisonWindow = null;
            string? exported = null;
            foreach (string option in args.Skip(5))
            {
                if (option.StartsWith("gesture-file=", StringComparison.Ordinal) && exported is null &&
                    Path.IsPathFullyQualified(option["gesture-file=".Length..]))
                    exported = Path.GetFullPath(option["gesture-file=".Length..]);
                else if (comparisonWindow is null && double.TryParse(option, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out double seconds) && double.IsFinite(seconds))
                    comparisonWindow = seconds;
                else
                    throw new ArgumentException($"Invalid or duplicate cadence comparison option: {option}");
            }
            if (comparisonWindow is double window)
            {
                var comparison = saved.Clone();
                comparison.Sequence.TimeWindowSeconds = window;
                presets.Add(("Comparison", comparison));
            }
            Directory.CreateDirectory(output);
            if (exported is not null)
            {
                var isolated = new GestureLibrary(Path.Combine(output, "imported-gesture.library.json"));
                var imported = isolated.Get(isolated.Import(exported)) ?? throw new InvalidDataException("The exported gesture could not be read.");
                if (imported.Action != GestureDesktopAction.CloseWindow)
                    throw new InvalidDataException("This analysis scores Close window intervals. The exported action must be Close window.");
                imported.Enabled = true;
                presets.Add(("Exported", imported));
            }
            foreach (var (name, definition) in presets)
                if (GestureLibrary.ValidateDefinition(definition) is string problem)
                    throw new InvalidDataException($"{name}: {problem}");
            var rows = new List<Trial>();
            using var details = File.CreateText(Path.Combine(output, "trials.jsonl"));
            foreach (var (name, definition) in presets)
            foreach (decimal speed in new[] { .85m, 1m, 1.15m })
            {
                // Speed changes only the interval between the measured source frames. Reference
                // labels remain attached to their original source seconds for all comparisons.
                long[] times = frames.Select(f => (long)decimal.Round(f.Elapsed100ns / speed)).ToArray();
                Record(Enumerable.Range(0, frames.Length), 0, 0, "Original PTS");
                foreach (int fps in new[] { 10, 15, 20 })
                foreach (int offset in new[] { 0, 1, 2, 3 })
                foreach (string mode in new[] { "Regular", "Variable", "Drop every seventh", "Variable + drop every seventh" })
                    Record(Resample(times, fps, offset, mode.StartsWith("Variable", StringComparison.Ordinal),
                        mode.Contains("seventh", StringComparison.Ordinal)), fps, offset, mode);

                void Record(IEnumerable<int> indices, int fps, int phase, string mode)
                {
                    var runtime = new GestureRuntime();
                    runtime.Configure([definition]);
                    var hits = new List<Hit>();
                    long last = -1, maxGap = 0;
                    int count = 0, locks = 0, timeouts = 0;
                    foreach (int index in indices)
                    {
                        var source = frames[index];
                        long when = times[index];
                        if (last >= 0) maxGap = Math.Max(maxGap, when - last);
                        last = when;
                        var frame = new GestureFrame(++count, when / 10_000, source.Left, source.Right,
                            Mirror: true, HandPresenceUncertain: source.Uncertain, PreciseTimestamp100ns: when);
                        int oldCount = runtime.LastResult.MatchCount;
                        var result = runtime.Process(frame);
                        if (oldCount == 0 && result.MatchCount == 1) locks++;
                        if (result.Status == GestureRuntimeStatus.Cancelled && result.RemainingMilliseconds == 0) timeouts++;
                        if (result.Completion is { } completion)
                            hits.Add(new(source.SourceSeconds, when, completion.Action.ToString(),
                                completion.Action == GestureDesktopAction.CloseWindow && completion.GestureId == definition.Id &&
                                GestureMotion.MatchesCompletion(completion, frame)));
                    }
                    int matched = windows.Count(w => hits.Any(h => h.Valid && h.SourceSeconds >= w.Start && h.SourceSeconds <= w.End));
                    int missing = windows.Count - matched, extra = hits.Count - matched;
                    var trial = new Trial(name, definition.Sequence.TimeWindowSeconds, speed, fps, phase, mode, count,
                        maxGap / 10_000d, locks, timeouts, hits.ToArray(), missing, extra, missing == 0 && extra == 0);
                    rows.Add(trial);
                    details.WriteLine(JsonSerializer.Serialize(trial));
                }
            }
            var groups = rows.GroupBy(r => new { r.Preset, r.WindowSeconds, r.Speed, r.RequestedFps, r.Sampling })
                .Select(g => new { g.Key, Passed = g.Count(t => t.Passed), Trials = g.Count(),
                    Missing = g.Sum(t => t.Missing), Extra = g.Sum(t => t.Extra), MaxGapMs = g.Max(t => t.MaximumGapMs) }).ToArray();
            var baselines = rows.Where(r => r.Speed == 1 && r.Sampling == "Original PTS").ToArray();
            var summary = new { CameraOpened = false, ActionsDispatched = 0, InferenceRepeated = false,
                Interpretation = "Temporal sensitivity on the same optical observations. A resampled tick selects only the latest captured source frame. No observations are duplicated or interpolated.",
                SourceFrames = frames.Length, ExpectedIntervals = windows, saved.MinimumConfidence, saved.Id,
                Stages = saved.Sequence.States.Select(s => new { s.LeftSign, s.RightSign, s.LeftHoldMilliseconds, s.RightHoldMilliseconds }),
                PresetDefinitions = presets.Select(p => new { Preset = p.Name, p.Gesture.Id, p.Gesture.Name,
                    Action = p.Gesture.Action.ToString(), p.Gesture.MinimumConfidence, ExportFile = p.Name == "Exported" ? Path.GetFileName(exported) : null,
                    p.Gesture.Sequence.TimeWindowSeconds, p.Gesture.Sequence.WaitWhileOpeningPoseHeld, p.Gesture.Sequence.StartStateId,
                    p.Gesture.Sequence.States, p.Gesture.Sequence.Transitions }),
                Baselines = baselines, Groups = groups, Passed = rows.Count(r => r.Passed), Total = rows.Count };
            File.WriteAllText(Path.Combine(output, "summary.json"), JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
            foreach (var trial in baselines)
                Console.WriteLine($"Original PTS {trial.Preset} ({trial.WindowSeconds:0.0} s): {trial.Emitted.Length} Close completions, {trial.Missing} missed, {trial.Extra} extra.");
            Console.WriteLine($"Cadence analysis: {summary.Passed}/{summary.Total} schedules matched the labeled recording.");
            return summary.Passed == summary.Total ? 0 : 1;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 2; }
    }

    private static IEnumerable<int> Resample(long[] times, int fps, int phase, bool variable, bool drop)
    {
        decimal step = 10_000_000m / fps;
        decimal[] intervals = variable ? [.75m, 1.15m, .90m, 1.20m] : [1m];
        int next = 0, prev = -1, delivered = 0, tick = 0;
        // The last polling opportunity after the last capture can consume that last frame.
        for (decimal now = phase * step / 4; now <= times[^1] + 1.2m * step; now += step * intervals[tick++ % intervals.Length])
        {
            while (next < times.Length && times[next] <= now) next++;
            int selected = next - 1;
            if (selected < 0 || prev == selected) continue;
            prev = selected;
            if (drop && ++delivered % 7 == 0) continue;
            yield return selected;
        }
    }

    internal static string FreshOutputPath(string path)
    {
        string output = Path.GetFullPath(path);
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string profiles = Path.GetDirectoryName(profile) ?? profile;
        if (output.Equals(profiles, StringComparison.OrdinalIgnoreCase) ||
            output.StartsWith(profiles + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Use an output folder outside Windows user profiles.");
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            throw new IOException("Choose a fresh output folder for the temporal analysis.");
        return output;
    }

    internal static Observation[] ReadObservations(string path)
    {
        var frames = File.ReadLines(path).Select(ReadFrame).ToArray();
        if (frames.Length == 0 || frames[0].Elapsed100ns != 0 ||
            frames.Zip(frames.Skip(1)).Any(pair => pair.First.Elapsed100ns >= pair.Second.Elapsed100ns ||
                pair.First.SourceSeconds >= pair.Second.SourceSeconds))
            throw new InvalidDataException("Video observations must begin at elapsed zero with increasing source timestamps.");
        return frames;
    }

    internal static List<Window> ReadWindows(string path)
    {
        var windows = new List<Window>();
        foreach (string line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#')) continue;
            var fields = line.Split('\t', StringSplitOptions.TrimEntries);
            if (fields.Length is < 2 or > 3) throw new InvalidDataException("Expected tab-separated start and end seconds.");
            var interval = new Window(decimal.Parse(fields[0], CultureInfo.InvariantCulture), decimal.Parse(fields[1], CultureInfo.InvariantCulture));
            if (interval.End < interval.Start || windows.Count > 0 && windows[^1].End >= interval.Start)
                throw new InvalidDataException("Expected nonoverlapping, ordered Close intervals.");
            windows.Add(interval);
        }
        return windows;
    }

    private static Observation ReadFrame(string line)
    {
        using var doc = JsonDocument.Parse(line);
        var item = doc.RootElement;
        return new(item.GetProperty("SourceSeconds").GetDecimal(), item.GetProperty("Elapsed100ns").GetInt64(),
            Hand(item.GetProperty("Left")), Hand(item.GetProperty("Right")), item.GetProperty("HasUnassignedHand").GetBoolean());

        static GestureHandSample Hand(JsonElement h) => new(h.GetProperty("Seen").GetBoolean(), h.GetProperty("TrackId").GetInt64(),
            h.GetProperty("Sign").GetString(), h.GetProperty("Confidence").GetSingle(), h.GetProperty("CenterX").GetSingle(),
            h.GetProperty("CenterY").GetSingle())
        { LandmarkCorroborated = h.TryGetProperty("OpenPalmGeometrySupport", out var support) && support.GetSingle() > 0 };
    }
}
