// Tlachihuani — Angela López Mendoza · XAIHT
// Pixel-level stress check for the four close/spread cycles in WIN_20261222_09_09_59_Pro.
// No camera, window API, action dispatch or saved video copies.
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gpu;
using HandGI.Core.Util;
using HandGI.Core.Vision;

internal static class ResizeNoiseChecks
{
    private static readonly Rectangle Display = new(0, 0, 2560, 1600);

    internal static int Run(string video, string timestamps, string settings, string output, int start, int count)
    {
        try
        {
            if (start < 0 || count < 1 || count > int.MaxValue - start)
                throw new ArgumentOutOfRangeException(nameof(count));
            var (resize, mirror, width, height) = ResizeRangeReplayChecks.ReadSetup(timestamps, settings);
            using var release = JsonDocument.Parse(File.ReadAllText(settings));
            var definitions = release.RootElement.GetProperty("HandGI").GetProperty("Gestures")
                .Deserialize<GestureDefinition[]>() ?? throw new InvalidDataException("Missing release gestures.");
            foreach (var gesture in definitions) GestureLibrary.Upgrade(gesture);
            if (definitions.Count(g => g.Enabled) != 7)
                throw new InvalidDataException("Expected all seven shipped gestures to be enabled.");
            var times = File.ReadLines(timestamps).Select(s => checked((long)decimal.Round(
                decimal.Parse(s, CultureInfo.InvariantCulture) * TimeSpan.TicksPerSecond, 0, MidpointRounding.AwayFromZero))).ToArray();
            var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, width, height);
            using var input = File.OpenRead(video);
            if (times.Length == 0 || input.Length != (long)layout.ByteLength * times.Length ||
                times.Zip(times.Skip(1)).Any(t => t.Second <= t.First))
                throw new InvalidDataException("Expected one strictly ordered timestamp per complete BGRA frame.");
            Directory.CreateDirectory(output);
            using var log = new HandGiLog(output, echoConsole: false);
            using var summary = File.CreateText(Path.Combine(output, "resize-noise.csv"));
            summary.WriteLine("variant,light,grain,blotch,seed,cadence,frames,locks,releases,waits,suppressed,unexpected,cycles,lock_frame,release_frame,first_min_full_frames,elapsed_s,result,detail");
            var gpu = GpuCatalog.PickBest(GpuCatalog.Enumerate());
            var palm = ModelCatalog.LoadVerified(ModelCatalog.Palm);
            var hand = ModelCatalog.LoadVerified(ModelCatalog.Hand);
            var models = ModelCatalog.LoadGestures();
            var (bytes, pinned) = OrtFactory.PinnedBytes(layout.ByteLength);
            using var tensor = pinned;
            Console.WriteLine($"Camera OFF. {gpu?.Name ?? "CPU"}, {width}x{height}, seven gestures. Simulated 2560x1600 at 144 DPI.");
            int failed = 0;
            for (int id = start; id < start + count; id++)
            {
                var clock = Stopwatch.StartNew();
                // One reference, then four increasing levels at three cadences. New seeds every round.
                int level = id == 0 ? 0 : 1 + (id - 1) % 12 / 3;
                int cadence = id == 0 ? 0 : (id - 1) % 3;
                int seed = unchecked(20261222 + id);
                float light = 1f - level * .075f, grain = level * 2f, blotch = level;
                var noise = level == 0 ? null : new CameraNoise(light, grain, blotch, seed);
                int[] stride = cadence switch { 0 => [1], 1 => [2], _ => [1, 2, 1, 1, 3, 1, 2] };
                string rate = cadence switch { 0 => "original", 1 => "half", _ => "uneven" };
                Console.WriteLine(FormattableString.Invariant($"Variant {id} of {start + count - 1} · {rate}, light {light:P1}, grain {grain}, patches {blotch}."));
                using var tracker = new HandTracker(palm, hand, models, new HandTrackerOptions
                    { DxgiIndex = gpu?.DxgiIndex ?? OrtFactory.CpuAdapter, AllowCpuFallback = gpu is null }, log);
                tracker.Prepare(layout);
                tracker.SecondHandEvery = 1;
                var primary = new HandObservation();
                var left = new HandObservation();
                var right = new HandObservation();
                var a = new HandFrame();
                var b = new HandFrame();
                var runtime = new GestureRuntime();
                runtime.Configure(definitions);
                CornerGrip? grip = null;
                var screen = Edges.Of(Display);
                var window = screen;
                (double Width, double Height) minimum = default;
                int frames = 0, locks = 0, releases = 0, waits = 0, suppressed = 0, unexpected = 0;
                int lockAt = -1, releaseAt = -1;
                var hits = new List<int>();
                var problems = new List<string>();
                void Note(string issue) { if (problems.Count < 4) problems.Add(issue); }
                input.Position = 0;
                for (int i = 0; i < times.Length; i += stride[frames % stride.Length], frames++)
                {
                    long offset = (long)i * layout.ByteLength;
                    if (input.Position != offset) input.Position = offset;
                    input.ReadExactly(bytes);
                    noise?.Apply(bytes, width, height, layout.Stride0, i);
                    tracker.Process(tensor, primary, left, right);
                    a.Set(left, width, height, 0);
                    b.Set(right, width, height, 1);
                    long t = times[i];
                    var frame = new GestureFrame(i + 1, t / 10_000,
                        AppController.Sample(GestureObservedHand.From(a)), AppController.Sample(GestureObservedHand.From(b)),
                        mirror, tracker.HasUnassignedHand, t);
                    var result = runtime.Process(frame);
                    bool locked = false;
                    if (grip is not null && grip.Update(frame) == GrabHold.Released)
                    {
                        releases++;
                        releaseAt = i;
                        if (hits.Count != 8 || t - times[0] < 347_500_000)
                            Note($"frame {i} early release after {hits.Count} endpoints ({grip.ReleaseReason})");
                        grip = null;
                    }
                    if (result.Completion is { } done)
                    {
                        if (done.GestureId != resize.Id || done.Action != GestureDesktopAction.ResizeWindow || !CornerGrip.Fits(done))
                        {
                            if (++unexpected == 1) Note($"frame {i} unexpected {done.Action}");
                        }
                        else if (grip is not null) suppressed++; // GestureCoordinator ignores repeated finishes while held.
                        else
                        {
                            if (++locks == 1) lockAt = i;
                            else Note($"frame {i} relock");
                            grip = new CornerGrip(done, frame) { DisplayDpi = 144 };
                            if (!grip.Anchored) Note($"frame {i} missing contacts");
                            minimum = WindowGestureActions.ResizeMinimum(done.LeftMotion, done.RightMotion, Display.Size, default);
                            locked = true;
                        }
                    }
                    if (grip is null) continue;
                    if (grip.State != GrabHold.Held) { waits++; continue; }
                    window = grip.Follow(window, screen, minimum, resizable: true, atLock: locked);
                    var box = WindowGestureActions.WholePixels(window);
                    if (!Display.Contains(box) || box.Width < 10 || box.Height < 10) Note($"frame {i} out of bounds");
                    if (locked && box == Display) Note($"frame {i} initial lock stayed maximized");
                    if (hits.Count % 2 == 0 ? box.Width == 10 && box.Height == 10 : box == Display)
                        hits.Add(i);
                }
                if (locks != 1 || releases != 1 || grip is not null) Note($"locks {locks} releases {releases}");
                if (hits.Count != 8) Note($"expected 8 endpoints reached {hits.Count}");
                string verdict = problems.Count == 0 ? "PASS" : "FAIL";
                if (problems.Count != 0) failed++;
                string detail = string.Join(" | ", problems);
                string endpoints = string.Join(" ", hits);
                summary.WriteLine(FormattableString.Invariant($"{id},{light:F3},{grain},{blotch},{seed},{rate},{frames},{locks},{releases},{waits},{suppressed},{unexpected},{hits.Count / 2},{lockAt},{releaseAt},{endpoints},{clock.Elapsed.TotalSeconds:F2},{verdict},\"{detail.Replace("\"", "\"\"")}\""));
                summary.Flush();
                Console.WriteLine(FormattableString.Invariant($"{verdict} {id} · {frames} frames in {clock.Elapsed.TotalSeconds:F2}s. Locks {locks}, release {releaseAt}, cycles {hits.Count / 2}, waits {waits}, suppressed {suppressed}, unexpected {unexpected}. {detail}"));
            }
            Console.WriteLine($"{(failed == 0 ? "PASS" : "FAIL")} {count - failed}/{count} pixel replays. Camera OFF.");
            return failed == 0 ? 0 : 1;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"FAIL resize video replay: {error}");
            return 1;
        }
    }
}
