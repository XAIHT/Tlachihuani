// Tlachihuani — Angela López Mendoza · XAIHT
using System.Globalization;
using System.Text.Json;
using HandGI.App;
using static GestureVideoCadenceChecks;

internal static class GestureRecordingSessionChecks
{
    private sealed record Clip(string Name, Observation[] Frames, Window Expected, long JoinInterval100ns);
    private sealed record Hit(int LocalFrame, decimal SourceSeconds, long Session100ns, string Action, bool Eligible);

    internal static int Run(string[] args)
    {
        try
        {
            if (args.Length is not (4 or 5))
                throw new ArgumentException("--gesture-recording-session <manifest.tsv> <exported Close gesture> <fresh output> [laps]");
            int laps = args.Length == 5 ? int.Parse(args[4], CultureInfo.InvariantCulture) : 1;
            if (laps < 1) throw new ArgumentOutOfRangeException(nameof(laps));
            var clips = ReadClips(Path.GetFullPath(args[1]));
            string output = FreshOutputPath(args[3]);
            Directory.CreateDirectory(output);
            var library = new GestureLibrary(Path.Combine(output, "session.library.json"));
            var gesture = library.Get(library.Import(args[2])) ?? throw new InvalidDataException("Cannot load exported gesture.");
            if (gesture.Action != GestureDesktopAction.CloseWindow) throw new InvalidDataException("Expected a Close window gesture.");
            gesture.Enabled = true; // This clone only participates in offline recognition.
            var runtime = new GestureRuntime();
            runtime.Configure([gesture]);
            var tokens = new HashSet<Guid>();
            long sequence = 0, previous = -1;
            long expectedCount = checked((long)laps * clips.Count), missing = 0, extra = 0, emitted = 0;
            using var trials = File.CreateText(Path.Combine(output, "clips.jsonl"));
            for (int lap = 0; lap < laps; lap++)
            foreach (var clip in clips)
            {
                // All measured intervals inside the film stay intact. At each splice, wait one
                // typical incoming frame interval. Never insert a synthetic empty-hand frame.
                var hits = new List<Hit>();
                long start = previous < 0 ? 0 : checked(previous + clip.JoinInterval100ns);
                for (int i = 0; i < clip.Frames.Length; i++)
                {
                    var source = clip.Frames[i];
                    long when = checked(start + source.Elapsed100ns);
                    var frame = new GestureFrame(++sequence, when / 10_000, source.Left, source.Right,
                        Mirror: true, HandPresenceUncertain: source.Uncertain, PreciseTimestamp100ns: when);
                    var result = runtime.Process(frame);
                    if (result.Completion is { } completion)
                    {
                        bool unique = tokens.Add(completion.Token);
                        bool eligible = unique && completion.GestureId == gesture.Id &&
                            completion.Action == GestureDesktopAction.CloseWindow && GestureMotion.MatchesCompletion(completion, frame);
                        hits.Add(new(i, source.SourceSeconds, when, completion.Action.ToString(), eligible));
                    }
                    previous = when;
                }
                int matched = hits.Any(h => h.Eligible && h.SourceSeconds >= clip.Expected.Start && h.SourceSeconds <= clip.Expected.End) ? 1 : 0;
                missing += 1 - matched;
                extra += hits.Count - matched;
                emitted += hits.Count;
                trials.WriteLine(JsonSerializer.Serialize(new { Lap = lap + 1, Clip = clip.Name, clip.Expected, Frames = clip.Frames.Length,
                    SessionStart100ns = start, SessionEnd100ns = previous, Hits = hits, Missing = 1 - matched, Extra = hits.Count - matched }));
            }
            var summary = new { Mode = "Continuous replay of recorded hand observations at native timestamps", CameraOpened = false,
                InferenceRepeated = false, DesktopActionsDispatched = 0, MatcherInstances = 1, Laps = laps,
                GestureFile = Path.GetFileName(args[2]), gesture.Name, gesture.MinimumConfidence, gesture.Sequence.TimeWindowSeconds,
                gesture.Sequence.WaitWhileOpeningPoseHeld, ClipOrder = clips.Select(c => c.Name), SourceFramesPerLap = clips.Sum(c => c.Frames.Length),
                TotalFrames = sequence, Expected = expectedCount, Emitted = emitted, Missing = missing, Extra = extra, Passed = missing == 0 && extra == 0 };
            File.WriteAllText(Path.Combine(output, "summary.json"), JsonSerializer.Serialize(summary, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"Continuous observation replay: {clips.Count} recordings × {laps} laps, {sequence} frames. " +
                $"{emitted}/{expectedCount} Close completions, {missing} missing, {extra} extra. No native actions.");
            return summary.Passed ? 0 : 1;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 2; }
    }

    private static List<Clip> ReadClips(string manifest)
    {
        var clips = new List<Clip>();
        string parent = Path.GetDirectoryName(manifest)!;
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in File.ReadLines(manifest))
        {
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#')) continue;
            string[] fields = line.Split('\t', StringSplitOptions.TrimEntries);
            if (fields.Length != 3 || fields.Any(string.IsNullOrWhiteSpace)) throw new InvalidDataException("Expected label, frames.jsonl and interval TSV.");
            string path = Path.GetFullPath(fields[1], parent);
            if (!paths.Add(path)) throw new InvalidDataException("Use the laps argument to repeat recordings.");
            var frames = ReadObservations(path);
            var windows = ReadWindows(Path.GetFullPath(fields[2], parent));
            if (frames.Length < 2 || windows.Count != 1) throw new InvalidDataException($"{fields[0]} needs at least two frames and exactly one labeled interval.");
            var intervals = frames.Zip(frames.Skip(1), (a, b) => b.Elapsed100ns - a.Elapsed100ns).Order().ToArray();
            clips.Add(new(fields[0], frames, windows[0], intervals[intervals.Length / 2]));
        }
        if (clips.Count == 0) throw new InvalidDataException("The manifest contains no recordings.");
        return clips;
    }
}
