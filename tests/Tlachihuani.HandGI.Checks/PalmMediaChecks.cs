// Tlachihuani — Angela López Mendoza · XAIHT
// Offline calibration only. Keep pictures, landmarks and filenames out of all reports.
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Gpu;
using HandGI.Core.Util;
using HandGI.Core.Vision;
using Microsoft.ML.OnnxRuntime;

internal static class PalmMediaChecks
{
    private const string LU = HandFrame.LeftPalmUp, LD = HandFrame.LeftPalmDown;
    private const string RU = HandFrame.RightPalmUp, RD = HandFrame.RightPalmDown;

    internal static int Run(string output, string device, string source, string[] files)
    {
        // The common replay command accepts an output path. This replay only prints aggregate counts.
        _ = output;
        bool photos = source is "--photos" or "--noise";
        if (device is not ("cpu" or "gpu") || (photos ? files.Length != 43 :
            source is not ("--short-video" or "--long-video") || files.Length != 0 || !Console.IsInputRedirected))
            throw new ArgumentException("Choose cpu or gpu. Supply 43 photos for --photos or --noise, or pipe packed BGRA for --short-video or --long-video.");
        int adapter = device == "cpu" ? OrtFactory.CpuAdapter :
            GpuCatalog.PickBest(GpuCatalog.Enumerate())?.DxgiIndex ?? throw new InvalidOperationException("No GPU.");
        using var log = new HandGiLog(null);
        using var tracker = new HandTracker(ModelCatalog.LoadVerified(ModelCatalog.Palm),
            ModelCatalog.LoadVerified(ModelCatalog.Hand), ModelCatalog.LoadGestures(),
            new HandTrackerOptions { DxgiIndex = adapter, AllowCpuFallback = adapter < 0 }, log);
        tracker.SecondHandEvery = 1;
        var primary = new HandObservation();
        HandObservation[] lanes = [new(), new()];
        var frame = new HandFrame();
        int conflicts = 0, falseDetections = 0, regressions = 0;

        string? Read(OrtValue tensor, FrameLayout layout, bool empty)
        {
            tracker.Process(tensor, primary, lanes[0], lanes[1]);
            string? observed = null;
            bool detected = false;
            for (int lane = 0; lane < lanes.Length; lane++)
            {
                var hand = lanes[lane];
                if (!hand.HasHand) continue;
                frame.Set(hand, layout.Width, layout.Height, lane);
                var shape = HandFrame.Shape(hand, layout.Width, layout.Height, lane);
                var sample = AppController.Sample(GestureObservedHand.From(frame));
                if (frame.SignName is { } sign)
                    observed = observed is null ? sign : observed + " + " + sign;
                string? exclusive = GestureHandCondition.IsExclusivePose(frame.SignName) ? frame.SignName : null;
                bool consistent = shape.ExclusiveSign == exclusive &&
                    (exclusive is null || GestureHandCondition.Suits(exclusive, lane == 1));
                foreach (var ready in ReadyGestures.All)
                {
                    bool matches = GestureHandCondition.Matches(sample, ready.Name);
                    detected |= matches;
                    // Each palm must agree even on a miss. An exclusive pose rules out every other sign.
                    if (exclusive is null && ready.Source != ReadySignSource.PalmDirection) continue;
                    bool selected = ready.Name == exclusive;
                    consistent &= matches == selected &&
                        GestureHandCondition.Sustains(sample, ready.Name, GestureRuntime.DefaultMinimumConfidence) == selected &&
                        GestureFusion.ReadyScore(ready, hand.Ready, shape) == (selected ? 1 : 0);
                }
                if (!consistent) conflicts++;
            }
            // Static recognition can still see a single unassigned crop.
            // Include that path in the empty controls without awarding a hit
            // to a palm that never acquired its anatomical lane.
            if (primary.HasHand && !lanes[0].HasHand && !lanes[1].HasHand)
            {
                int side = TwoHandIdentityTracker.AnatomicalSide(primary.Handedness);
                var shape = HandFrame.Shape(primary, layout.Width, layout.Height, side);
                foreach (var ready in ReadyGestures.All)
                {
                    if (ready.Source != ReadySignSource.PalmDirection) continue;
                    bool selected = GestureFusion.ReadyScore(ready, primary.Ready, shape) == 1;
                    detected |= selected;
                    if (selected != (shape.ExclusiveSign == ready.Name)) conflicts++;
                }
            }
            if (empty && (observed is not null || detected)) falseDetections++;
            return observed;
        }

        Console.WriteLine($"Camera off. Palm replay {source} on {device}.");
        if (photos)
        {
            foreach (bool mirror in new[] { false, true })
            {
                var counts = new Counts();
                int acquired = 0, steady = 0;
                for (int i = 0; i < files.Length; i++)
                {
                    string? expected = i switch
                    {
                        <= 13 => mirror ? LU : RU, <= 24 => mirror ? RU : LU,
                        <= 32 => mirror ? LD : RD, <= 41 => mirror ? RD : LD, _ => null
                    };
                    using var image = new Bitmap(files[i]);
                    if (mirror) image.RotateFlip(RotateFlipType.RotateNoneFlipX);
                    var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, image.Width, image.Height);
                    tracker.Prepare(layout);
                    var (bytes, pinned) = OrtFactory.PinnedBytes(layout.ByteLength);
                    using var tensor = pinned;
                    CopyPixels(image, bytes, source == "--noise" ? 2712 + i : null);
                    tracker.ResetTracking();
                    int hits = 0;
                    for (int j = 0; j < 4; j++)
                        if (counts.Add(expected, Read(tensor, layout, empty: i == 42))) hits++;
                    if (hits > 0) acquired++;
                    if (hits == 4) steady++;
                }
                Console.WriteLine($"{(mirror ? "Reflections" : "Originals")} acquired {acquired}/42, steady {steady}/42, 4 empty readings.");
                counts.Print();
                // Compare each direction separately. Good palm-up coverage
                // must not mask lost palm-down examples on the same device.
                bool baseline = (source, device, mirror) switch
                {
                    ("--photos", "gpu", false) => acquired >= 30 && steady >= 26 && counts.Meets(32, 16, 39, 29, 0),
                    ("--photos", "cpu", false) => acquired >= 30 && steady >= 26 && counts.Meets(32, 20, 39, 25, 3),
                    ("--photos", "gpu", true) => acquired >= 25 && steady >= 24 && counts.Meets(36, 12, 31, 20, 4),
                    ("--photos", "cpu", true) => acquired >= 25 && steady >= 23 && counts.Meets(36, 16, 27, 19, 4),
                    ("--noise", "gpu", false) => acquired >= 27 && steady >= 22 && counts.Meets(26, 20, 37, 18, 4),
                    ("--noise", "gpu", true) => acquired >= 26 && steady >= 22 && counts.Meets(43, 16, 19, 18, 0),
                    ("--noise", "cpu", false) => acquired >= 29 && steady >= 23 && counts.Meets(32, 20, 37, 20, 4),
                    ("--noise", "cpu", true) => acquired >= 24 && steady >= 22 && counts.Meets(44, 16, 19, 15, 1),
                    _ => throw new InvalidOperationException("Missing palm replay baseline.")
                };
                if (!counts.CoversAllDirections || !baseline)
                {
                    Console.WriteLine("Insufficient palm direction coverage or stability.");
                    regressions++;
                }
                if (!mirror && source == "--photos" && counts.WrongPalm != 0)
                {
                    Console.WriteLine("Original photo reported the wrong palm direction or hand.");
                    regressions++;
                }
            }
        }
        else
        {
            var counts = new Counts();
            bool shortClip = source == "--short-video";
            int length = shortClip ? 509 : 1179;
            var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, 1920, 1080);
            tracker.Prepare(layout);
            var (bytes, pinned) = OrtFactory.PinnedBytes(layout.ByteLength);
            using var tensor = pinned;
            using var input = Console.OpenStandardInput();
            for (int i = 0; i < length; i++)
            {
                input.ReadExactly(bytes);
                string? expected = shortClip ? i switch
                {
                    <= 75 => LU, >= 98 and <= 164 => LD, >= 192 and <= 264 => RU, >= 314 and <= 339 => RD, _ => null
                } : i switch
                {
                    >= 90 and <= 290 or >= 890 and <= 1148 => LU,
                    >= 318 and <= 390 or >= 404 and <= 444 => RU,
                    >= 458 and <= 670 => RD, >= 703 and <= 861 => LD, _ => null
                };
                counts.Add(expected, Read(tensor, layout, empty: shortClip && i >= 365));
                if ((i + 1) % 100 == 0) Console.WriteLine($"Read {i + 1}/{length} frames.");
            }
            if (input.ReadByte() != -1) throw new InvalidDataException($"Expected exactly {length} packed BGRA frames.");
            counts.Print();
            bool baseline = device != "gpu" || (shortClip
                ? counts.Meets(76, 33, 47, 20, 2)
                : counts.Meets(326, 88, 87, 122, 12));
            if (!counts.CoversAllDirections || counts.WrongPalm != 0 || !baseline)
            {
                Console.WriteLine("A labeled video interval reported a wrong palm or fell below its direction baseline.");
                regressions++;
            }
        }
        Console.WriteLine($"Consistency conflicts {conflicts}, signs on empty frames {falseDetections}, regression checks failed {regressions}.");
        return conflicts == 0 && falseDetections == 0 && regressions == 0 ? 0 : 1;
    }

    private sealed class Counts
    {
        private readonly List<(string? Expected, string? Observed)> readings = [];
        internal bool CoversAllDirections => new[] { LU, LD, RU, RD }.All(sign =>
            readings.Any(r => r.Expected == sign && r.Observed == sign));
        internal bool Meets(int leftUp, int leftDown, int rightUp, int rightDown, int maxWrong) =>
            Hits(LU) >= leftUp && Hits(LD) >= leftDown && Hits(RU) >= rightUp && Hits(RD) >= rightDown &&
            readings.Count(r => r.Expected is not null && r.Observed is not null && r.Expected != r.Observed) <= maxWrong;

        private int Hits(string sign) => readings.Count(r => r.Expected == sign && r.Observed == sign);
        internal int WrongPalm => readings.Count(r => r.Expected is not null && r.Observed is not null &&
            r.Observed.Split(" + ").Any(s => GestureHandCondition.IsPalmDirection(s) && s != r.Expected));

        internal bool Add(string? expected, string? observed)
        {
            readings.Add((expected, observed));
            return expected is not null && observed == expected;
        }

        internal void Print()
        {
            static string Names(IEnumerable<string?> signs) => string.Join(", ", signs.GroupBy(s => s ?? "none")
                .OrderByDescending(g => g.Count()).Select(g => $"{g.Key}={g.Count()}"));
            Console.WriteLine($"Observed across {readings.Count} frames: {Names(readings.Select(r => r.Observed))}");
            foreach (string sign in new[] { LU, LD, RU, RD })
            {
                var seen = readings.Where(r => r.Expected == sign).Select(r => r.Observed).ToArray();
                var wrong = seen.Where(s => s is not null && s != sign).ToArray();
                Console.WriteLine($"{sign}: {seen.Count(s => s == sign)}/{seen.Length} hits, {seen.Count(s => s is null)} misses, " +
                    $"{wrong.Length} wrong" + (wrong.Length == 0 ? "" : $" ({Names(wrong)})"));
            }
        }
    }

    private static void CopyPixels(Bitmap image, byte[] bytes, int? noiseSeed)
    {
        var data = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int stride = image.Width * 4;
            for (int y = 0; y < image.Height; y++)
                Marshal.Copy(data.Scan0 + y * data.Stride, bytes, y * stride, stride);
        }
        finally { image.UnlockBits(data); }
        if (noiseSeed is not int seed) return;
        var random = new Random(seed);
        for (int pixel = 0; pixel < bytes.Length; pixel += 4)
        {
            int grain = random.Next(-18, 19), impulse = random.Next(100);
            for (int i = pixel; i < pixel + 3; i++)
                bytes[i] = impulse < 4 ? (byte)(impulse < 2 ? 0 : 255) : (byte)Math.Clamp(bytes[i] + grain, 0, 255);
        }
    }
}
