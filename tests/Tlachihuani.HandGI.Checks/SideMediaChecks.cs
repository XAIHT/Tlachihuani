// Tlachihuani — Angela López Mendoza · XAIHT
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Gpu;
using HandGI.Core.Util;
using HandGI.Core.Vision;

// Offline fixture for the 27 December sequence. The inputs stay outside source
// control. Report aggregate measurements, never pixels or individual landmarks.
internal static class SideMediaChecks
{
    private const int LeftPhotos = 9, SidePhotos = 17, Controls = 12;
    private const int Width = 1280, Height = 720, Frames = 552;
    private const int FirstLeft = 275; // hand change during the empty interval
    private const string Left = HandFrame.LeftSideHand, Right = HandFrame.RightSideHand;

    internal static int Run(string output, string device, string clip, string[] files)
    {
        if (files.Length != SidePhotos + Controls || device is not ("cpu" or "gpu"))
            throw new ArgumentException("Use cpu or gpu and supply 9 left, 8 right and 12 tilted control photos.");
        Directory.CreateDirectory(output);
        using var log = new HandGiLog(output, echoConsole: true);
        int adapter = device == "cpu" ? OrtFactory.CpuAdapter :
            GpuCatalog.PickBest(GpuCatalog.Enumerate())?.DxgiIndex ?? throw new InvalidOperationException("No GPU.");
        using var tracker = new HandTracker(ModelCatalog.LoadVerified(ModelCatalog.Palm),
            ModelCatalog.LoadVerified(ModelCatalog.Hand), ModelCatalog.LoadGestures(),
            new HandTrackerOptions { DxgiIndex = adapter, AllowCpuFallback = adapter < 0 }, log);
        tracker.SecondHandEvery = 1;
        var primary = new HandObservation();
        var left = new HandObservation();
        var right = new HandObservation();
        var frame = new HandFrame();
        var profiles = new List<SideHandEvidence.Metrics>();
        var faces = new List<SideHandEvidence.Metrics>();
        int errors = 0;
        bool noise = clip == "--noise";

        string? Read(int width, int height, Microsoft.ML.OnnxRuntime.OrtValue tensor, List<SideHandEvidence.Metrics>? training = null)
        {
            tracker.Process(tensor, primary, left, right);
            if (training is not null && primary.HasHand && primary.Presence >= HandFrame.ClearPresence)
            {
                SideHandEvidence.Measure(primary.Landmarks, width, height, out var score);
                if (float.IsFinite(score.Score())) training.Add(score);
            }
            string? sign = null;
            for (int lane = 0; lane < 2; lane++)
            {
                var observation = lane == 0 ? left : right;
                if (!observation.HasHand) continue;
                frame.Set(observation, width, height, lane);
                var shape = HandFrame.Shape(observation, width, height, lane);
                if (GestureHandCondition.IsPalmDirection(frame.SignName))
                {
                    Console.WriteLine($"Unexpected horizontal palm in the side-hand controls: {frame.SignName}.");
                    errors++;
                }
                if (frame.SignName is not (Left or Right))
                {
                    if (shape.SideSign is not null) errors++;
                    sign ??= frame.SignName;
                    continue;
                }
                var sample = AppController.Sample(GestureObservedHand.From(frame));
                if (sign is not null || left.HasHand && right.HasHand || frame.SignName != (lane == 0 ? Left : Right) ||
                    frame.ClawOpen || frame.ClawClosed || frame.Corner != WindowCorner.None ||
                    frame.OpenShape || frame.FistShape || shape.SideSign != frame.SignName ||
                    !GestureHandCondition.Matches(sample, frame.SignName) ||
                    !GestureHandCondition.Sustains(sample, frame.SignName, GestureRuntime.DefaultMinimumConfidence) ||
                    GestureHandCondition.Sustains(sample, "Open hand", GestureRuntime.DefaultMinimumConfidence) ||
                    !ReadyGestures.All.Where(g => GestureFusion.ReadyScore(g, observation.Ready, shape) > 0)
                        .Select(g => g.Name).SequenceEqual([frame.SignName])) errors++;
                sign = frame.SignName;
            }
            return sign;
        }

        using (var first = new Bitmap(files[0]))
        {
            var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, first.Width, first.Height);
            tracker.Prepare(layout);
            var (bytes, pinned) = OrtFactory.PinnedBytes(layout.ByteLength);
            using var tensor = pinned;
            foreach (bool mirror in new[] { false, true })
            {
                int acquired = 0, steady = 0, hits = 0;
                for (int i = 0; i < files.Length; i++)
                {
                    using var image = new Bitmap(files[i]);
                    if (image.Size != first.Size) throw new ArgumentException("Expected equal photo sizes.");
                    if (mirror) image.RotateFlip(RotateFlipType.RotateNoneFlipX);
                    var data = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        int stride = image.Width * 4;
                        for (int y = 0; y < image.Height; y++)
                            Marshal.Copy(data.Scan0 + y * data.Stride, bytes, y * stride, stride);
                    }
                    finally { image.UnlockBits(data); }
                    if (noise)
                    {
                        var random = new Random(2712 + i);
                        for (int pixel = 0; pixel < bytes.Length; pixel += 4)
                        {
                            // Grain plus isolated dark/bright pixels in an in-memory
                            // camera buffer. The source image is never rewritten.
                            int grain = random.Next(-18, 19);
                            int impulse = random.Next(100);
                            for (int channel = 0; channel < 3; channel++)
                            {
                                int at = pixel + channel;
                                bytes[at] = impulse < 4 ? (byte)(impulse < 2 ? 0 : 255)
                                    : (byte)Math.Clamp(bytes[at] + grain, 0, 255);
                            }
                        }
                    }
                    tracker.ResetTracking();
                    string expected = (i < LeftPhotos) != mirror ? Left : Right;
                    int correct = 0;
                    for (int j = 0; j < 4; j++)
                    {
                        int before = errors;
                        var sign = Read(image.Width, image.Height, tensor, i < SidePhotos ? profiles : faces);
                        if (errors > before)
                            Console.WriteLine($"Conflict in photo {i + 1}, frame {j}, mirror={mirror}, sign={sign}.");
                        if (i >= SidePhotos)
                        {
                            if (sign is not (Left or Right)) continue;
                            Console.WriteLine($"Control {i + 1}, mirror={mirror}, read as {sign}.");
                            errors++;
                        }
                        else if (sign == expected) correct++;
                        else if (sign is not null)
                        {
                            Console.WriteLine($"Unexpected {sign} in photo {i + 1}, mirror={mirror}.");
                            errors++;
                        }
                    }
                    if (i < SidePhotos) Console.WriteLine($"Photo {i + 1}, mirror={mirror}, {correct}/4 matched.");
                    if (correct > 0) acquired++;
                    if (correct == 4) steady++;
                    hits += correct;
                }
                Console.WriteLine($"{(mirror ? "Mirrored" : "Original")} photos: {acquired}/{SidePhotos} acquired, " +
                    $"{steady} steady across four frames, {hits}/{SidePhotos * 4} matching frames.");
                // Severe corruption is a stress benchmark. Count dropouts separately
                // from wrong signs, which must never be accepted in either mode.
                // A missed original or a flip to another sign fails this fixture.
                int minimumAcquired = noise ? 4 : SidePhotos;
                int minimumSteady = noise ? 3 : mirror ? 8 : SidePhotos;
                if (acquired < minimumAcquired || steady < minimumSteady)
                {
                    Console.WriteLine("Insufficient acquisition or stability.");
                    errors++;
                }
            }
        }
        if (noise)
        {
            Console.WriteLine($"Noise replay, {errors} errors.");
            return errors == 0 ? 0 : 1;
        }
        // The first upright edge of each hand and part of each turn are
        // calibration examples. Keep the other frames separate for replay.
        var rightExamples = new List<SideHandEvidence.Metrics>();
        var leftExamples = new List<SideHandEvidence.Metrics>();
        var palmExamples = new List<SideHandEvidence.Metrics>();

        {
            var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, Width, Height);
            tracker.Prepare(layout);
            tracker.ResetTracking();
            var (bytes, pinned) = OrtFactory.PinnedBytes(layout.ByteLength);
            using var tensor = pinned;
            using var file = File.OpenRead(clip);
            if (file.Length != (long)Frames * bytes.Length) throw new ArgumentException("Expected 552 packed BGRA frames at 1280 × 720.");
            int[] seen = new int[2], longest = new int[2];
            int run = 0, palms = 0, edgeMatches = 0;
            long previousTrack = 0;
            for (int i = 0; i < Frames; i++)
            {
                file.ReadExactly(bytes);
                var examples = i switch
                {
                    <= 18 => rightExamples,
                    >= 300 and <= 312 => leftExamples,
                    >= 175 and <= 185 or >= 475 and <= 482 => palmExamples,
                    _ => null
                };
                string? sign = Read(Width, Height, tensor, examples);
                int lane = i < FirstLeft ? 1 : 0;
                if (examples == rightExamples || examples == leftExamples)
                {
                    if (sign == (lane == 0 ? Left : Right)) edgeMatches++;
                    else if (sign is not null)
                    {
                        Console.WriteLine($"Unexpected {sign} in side example at frame {i}.");
                        errors++;
                    }
                }
                if (sign is Left or Right)
                {
                    if (sign != (lane == 0 ? Left : Right) || i is >= 175 and <= 200 or >= 475 and <= 490 or >= 535) errors++;
                    seen[lane]++;
                    if (previousTrack != frame.TrackId) run = 0;
                    previousTrack = frame.TrackId;
                    longest[lane] = Math.Max(longest[lane], ++run);
                }
                else
                {
                    run = 0;
                    if (sign == "Open hand" && i is >= 175 and <= 200 or >= 475 and <= 490) palms++;
                }
                if (i % 100 == 0) Console.WriteLine($"Video frame {i}, camera off.");
            }
            Console.WriteLine($"Video: right {seen[1]}, left {seen[0]}, longest uninterrupted runs {longest[1]} and {longest[0]}, " +
                $"upright palms on turns {palms}/42, labeled side frames {edgeMatches}/32.");
            if (seen.Min() < 30 || longest.Min() < 15 || palms < 30) errors++;
        }
        Console.WriteLine($"Video fit: right {rightExamples.Count}, left {leftExamples.Count}, palms {palmExamples.Count}.");
        if (rightExamples.Count < 10 || leftExamples.Count < 7 || palmExamples.Count < 10) errors++;
        profiles.AddRange(rightExamples);
        profiles.AddRange(leftExamples);
        faces.AddRange(palmExamples);
        var separation = (from depth in Enumerable.Range(2, 5).Select(i => i * .25f)
                          from extension in Enumerable.Range(0, 17).Select(i => i * .25f)
                          from thumb in Enumerable.Range(0, 5).Select(i => i * .125f)
                          let upper = profiles.Max(v => v.Score(depth, extension, thumb))
                          let lower = faces.Min(v => v.Score(depth, extension, thumb))
                          let margin = (lower - upper) / MathF.Sqrt(1 + depth * depth + extension * extension + thumb * thumb)
                          orderby margin descending
                          select new { depth, extension, thumb, upper, lower, margin }).First();
        Console.WriteLine($"Best fit {separation}, midpoint {(separation.upper + separation.lower) / 2:F4}.");
        float high = profiles.Max(v => v.Score()), low = faces.Min(v => v.Score());
        Console.WriteLine($"Profile fit: {profiles.Count} profiles up to {high:F4}, {faces.Count} controls from {low:F4}, " +
            $"midpoint {(high + low) / 2:F4}, built-in {SideHandEvidence.MaximumProfile:F2}.");
        if (!(high < SideHandEvidence.MaximumProfile && SideHandEvidence.MaximumProfile < low)) errors++;
        Console.WriteLine($"{(errors == 0 ? "PASS" : "FAIL")} {device} side-hand replay, {errors} errors.");
        return errors == 0 ? 0 : 1;
    }
}
