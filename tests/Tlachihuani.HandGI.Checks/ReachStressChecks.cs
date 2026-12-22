// Tlachihuani — Angela López Mendoza · XAIHT
// Offline regression for the four spread/close cycles in WIN_20261222_09_09_59_Pro.
// Times are annotations for the assertions only. The recognizer receives the original observations.
using HandGI.App;

internal static class ReachStressChecks
{
    private static readonly (double Start, double End, bool Full)[] Holds =
    [
        (2, 4, false), (7.7, 9.3, true),
        (10.5, 11.3, false), (13, 18, true),
        (19.5, 21, false), (22.5, 27.8, true),
        (28.7, 29.5, false), (31, 34.75, true)
    ];

    public static int Run(string frames, string settings, string output)
    {
        try
        {
            var (resize, mirror, width, height) = ResizeRangeReplayChecks.ReadSetup(frames, settings);
            var clip = ResizeRangeReplayChecks.ReadFrames(frames, mirror, width, height)
                .Select(sample => (sample.Index, sample.Frame)).ToArray();
            if (clip.Length == 0) throw new InvalidDataException("The recording contains no observations.");

            (string Name, Rectangle Bounds, int Dpi)[] displays =
            [
                ("laptop", new(0, 0, 2560, 1600), 144),
                ("left", new(-1920, 160, 1920, 1080), 96),
                ("portrait", new(-320, -1920, 1080, 1920), 120),
                ("4k", new(2560, -280, 3840, 2160), 192)
            ];
            // Vary the skipped frames, retaining the actual timestamp and sequence of every kept sample.
            (string Name, int[] Steps)[] cadences =
            [
                ("recorded", [1]), ("half", [2]), ("uneven", [1, 1, 2, 1, 3, 1, 2, 1, 1, 2, 1])
            ];
            Directory.CreateDirectory(output);
            var csv = Path.Combine(output, "reach-stress.csv");
            using var log = File.CreateText(csv);
            log.WriteLine("cadence,display,dpi,monitor_x,monitor_y,monitor_width,monitor_height,frame,elapsed_100ns,delta_100ns," +
                "status,stages,lock,event,grip,cycle,expected,x,y,width,height,problem");
            int failed = 0;
            Console.WriteLine($"Camera OFF. {clip.Length} recorded observations from {width}x{height}. Checking target geometry only.");
            foreach (var (cadence, steps) in cadences)
                foreach (var (display, bounds, dpi) in displays)
                    if (!Replay(resize, clip, cadence, steps, display, bounds, dpi, log)) failed++;
            int total = displays.Length * cadences.Length;
            Console.WriteLine($"{(failed == 0 ? "PASS" : "FAIL")} {total - failed}/{total} resize replays. See {csv}.");
            return failed == 0 ? 0 : 1;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"FAIL resize stress replay: {error}");
            return 1;
        }
    }

    private static bool Replay(GestureDefinition resize, (long Index, GestureFrame Frame)[] clip,
        string cadence, int[] steps, string display, Rectangle bounds, int dpi, StreamWriter log)
    {
        var runtime = new GestureRuntime();
        runtime.Configure([resize]);
        var screen = Edges.Of(bounds);
        var window = screen;
        var exact = new int[Holds.Length];
        var held = new int[Holds.Length];
        var samples = new int[Holds.Length];
        var transitions = new int[Holds.Length];
        var problems = new List<string>();
        CornerGrip? grip = null;
        (double Width, double Height) minimum = default;
        long first = clip[0].Frame.Timestamp100ns, previous = first;
        int count = 0, locks = 0, releases = 0, waits = 0;
        bool progressed = false;
        for (int i = 0; i < clip.Length; i += steps[count % steps.Length], count++)
        {
            var (index, frame) = clip[i];
            long elapsed = frame.Timestamp100ns - first, delta = frame.Timestamp100ns - previous;
            previous = frame.Timestamp100ns;
            double seconds = elapsed / (double)TimeSpan.TicksPerSecond;
            var result = runtime.Process(frame);
            string change = "", problem = "";
            if (locks == 0 && result.Completion is null && result.MatchCount > 0) progressed = true;
            if (grip is not null)
            {
                // A held action owns the window. Another classifier result cannot create a second grip.
                if (grip.Update(frame) == GrabHold.Released)
                {
                    releases++;
                    change = "release";
                    if (seconds <= Holds[^1].End) problem = "early release";
                    grip = null;
                }
            }
            else if (result.Completion is { } done)
            {
                if (done.Action != GestureDesktopAction.ResizeWindow || !CornerGrip.Fits(done))
                    throw new InvalidDataException($"Unexpected completion on frame {index}.");
                grip = new CornerGrip(done, frame) { DisplayDpi = dpi };
                if (!grip.Anchored) throw new InvalidDataException($"No paired contacts on frame {index}.");
                minimum = WindowGestureActions.ResizeMinimum(done.LeftMotion, done.RightMotion, bounds.Size, default);
                locks++;
                change = "lock";
                if (locks > 1) problem = "relocked";
            }

            if (grip is not null)
            {
                var before = window;
                window = grip.Follow(window, screen, minimum, resizable: true, atLock: change == "lock");
                if (grip.State != GrabHold.Held)
                {
                    waits++;
                    if (before != window) problem = "moved during tracking gap";
                }
            }
            var box = WindowGestureActions.WholePixels(window);
            if (!bounds.Contains(box) || box.Width < 10 || box.Height < 10) problem = "out of bounds";
            if (change == "lock" && box == bounds) problem = "initial lock stayed maximized";
            int cycle = 0;
            string expected = "";
            for (int j = 0; j < Holds.Length; j++)
            {
                var (start, end, full) = Holds[j];
                if (seconds > end) continue;
                cycle = j / 2 + 1;
                if (seconds < start)
                {
                    if (grip?.State == GrabHold.Held && box.Width > 10 && box.Width < bounds.Width &&
                        box.Height > 10 && box.Height < bounds.Height) transitions[j]++;
                    break;
                }
                expected = full ? "full" : "10x10";
                samples[j]++;
                if (grip?.State == GrabHold.Held) held[j]++;
                bool reached = full ? box == bounds : box.Width == 10 && box.Height == 10;
                if (grip is not null && reached) exact[j]++;
                else problem = "unstable endpoint";
                break;
            }
            if (problem.Length != 0 && problems.Count < 3) problems.Add($"frame {index} {problem}");
            log.WriteLine(FormattableString.Invariant(
                $"{cadence},{display},{dpi},{bounds.X},{bounds.Y},{bounds.Width},{bounds.Height},{index},{elapsed},{delta},{result.Status},{result.MatchCount},{(grip is null ? 0 : locks)},{change},{grip?.State},{cycle},{expected},{box.X},{box.Y},{box.Width},{box.Height},{problem}"));
        }

        if (!progressed) problems.Add("missing first stage");
        if (locks != 1 || releases != 1 || grip is not null) problems.Add($"locks={locks} releases={releases}");
        for (int j = 0; j < Holds.Length; j++)
        {
            if (samples[j] == 0 || held[j] == 0 || exact[j] != samples[j] || transitions[j] == 0)
                problems.Add($"hold {j + 1} exact={exact[j]}/{samples[j]} tracked={held[j]} intermediate={transitions[j]}");
        }
        string verdict = problems.Count == 0 ? "PASS" : "FAIL";
        string details = problems.Count == 0 ? "four cycles in one lock and release" : string.Join(" | ", problems);
        Console.WriteLine($"{verdict} {cadence} {display} {bounds.Width}x{bounds.Height} at {dpi} DPI. " +
            $"{count} frames, {waits} paused, {exact.Sum()}/{samples.Sum()} endpoint observations. {details}.");
        return problems.Count == 0;
    }
}
