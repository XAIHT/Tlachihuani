// Tlachihuani — Angela López Mendoza · XAIHT
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gpu;
using HandGI.Core.Gestures;
using HandGI.Core.Util;
using HandGI.Core.Vision;

internal static class TiltPhotoChecks
{
    // Caller supplies equal groups of back-facing and palm-facing samples from the same right hand.
    // Start each image with no tracking history. Flip pixels before inference for opposite-hand coverage.
    internal static int Run(string output, string[] files, bool cpu = false)
    {
        if (files.Length == 0 || files.Length % 2 != 0) throw new ArgumentException("Supply equal groups, backs first.");
        Directory.CreateDirectory(output);
        using var log = new HandGiLog(output, echoConsole: true);
        using var first = new Bitmap(files[0]);
        var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, first.Width, first.Height);
        var gpu = cpu ? null : GpuCatalog.PickBest(GpuCatalog.Enumerate());
        using var tracker = new HandTracker(ModelCatalog.LoadVerified(ModelCatalog.Palm),
            ModelCatalog.LoadVerified(ModelCatalog.Hand), ModelCatalog.LoadGestures(),
            new HandTrackerOptions { DxgiIndex = gpu?.DxgiIndex ?? OrtFactory.CpuAdapter,
                AllowCpuFallback = gpu is null }, log);
        tracker.Prepare(layout);
        tracker.SecondHandEvery = 1;
        var (bytes, pinned) = OrtFactory.PinnedBytes(layout.ByteLength);
        using var tensor = pinned;
        int failed = 0;
        var depths = new List<(float Thumb, float Arch, bool Palm)>();
        Console.WriteLine($"Camera off. {gpu?.Name ?? "CPU"} · {first.Width}x{first.Height}");
        foreach (bool mirror in new[] { false, true })
        for (int i = 0; i < files.Length; i++)
        {
            using var image = new Bitmap(files[i]);
            if (image.Size != first.Size) throw new ArgumentException("Use photos of equal size.");
            if (mirror) image.RotateFlip(RotateFlipType.RotateNoneFlipX);
            var data = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                for (int row = 0; row < image.Height; row++)
                    Marshal.Copy(data.Scan0 + row * data.Stride, bytes, row * image.Width * 4, image.Width * 4);
            }
            finally { image.UnlockBits(data); }
            tracker.ResetTracking();
            var primary = new HandObservation();
            var left = new HandObservation();
            var right = new HandObservation();
            var hand = new HandFrame();
            string expected = (mirror ? "Left" : "Right") + (i < files.Length / 2 ? " tilted back of hand" : " tilted palm");
            bool ok = true;
            string history = "";
            for (int frame = 0; frame < 4; frame++)
            {
                tracker.Process(tensor, primary, left, right);
                history += right.HasHand ? "R" : left.HasHand ? "L" : "-";
                int lane = mirror ? 0 : 1;
                var observation = mirror ? left : right;
                hand.Set(observation, image.Width, image.Height, lane);
                var sample = AppController.Sample(GestureObservedHand.From(hand));
                var shape = HandFrame.Shape(observation, image.Width, image.Height, lane);
                if (right.HasHand == mirror || left.HasHand != mirror ||
                    !GestureHandCondition.Matches(sample, expected) ||
                    GestureHandCondition.Matches(sample, "Open hand") ||
                    GestureHandCondition.Sustains(sample, "Open hand", GestureRuntime.DefaultMinimumConfidence) ||
                    !ReadyGestures.All.Where(sign => GestureFusion.ReadyScore(sign, observation.Ready, shape) > 0)
                        .Select(sign => sign.Name).SequenceEqual([expected]))
                {
                    ok = false;
                    var d = TiltEvidence.Depth(primary.Landmarks);
                    var pose = OpenPalmEvidence.Measure(primary, image.Width, image.Height);
                    Console.WriteLine($"Check {i+1} flip={mirror} frame={frame+1} side={primary.Handedness:F4} " +
                        $"p={primary.Presence:F4} tilt={pose.Tilted} depth={d.Thumb:F4}/{d.Arch:F4}");
                }
            }
            var depth = TiltEvidence.Depth(primary.Landmarks);
            if (primary.HasHand) depths.Add((depth.Thumb, depth.Arch, i >= files.Length / 2));
            int side = right.HasHand ? 1 : left.HasHand ? 0 : -1;
            var obs = side == 1 ? right : left;
            if (!ok) failed++;
            var points = obs.Landmarks;
            double dx = 0, dy = 0;
            for (int j = 5; j <= 17; j += 4)
            {
                dx += points[(j+3)*3] - points[j*3];
                dy += points[j*3+1] - points[(j+3)*3+1];
            }
            Console.WriteLine($"{(ok ? "PASS" : "MISS")} {i+1,2} {(mirror ? "mirrored" : "original")} {side} " +
                $"{Math.Atan2(dx,dy)*180/Math.PI,5:f1} deg {obs.Presence:f3} side={obs.Handedness:f3} " +
                $"open={hand.OpenShape} back={hand.BackFacing} palm={hand.PalmFacing} claw={hand.ClawOpen} " +
                $"{hand.SignName ?? "-"} {hand.Confidence:f3} {history} depth={depth.Thumb:F4}/{depth.Arch:F4}");
        }
        Console.WriteLine($"Correct {files.Length*2-failed}/{files.Length*2} · originals and horizontal reflections.");
        if (depths.Count == files.Length * 2)
        {
            // Maximize the gap between classes on each depth axis. Reserve
            // the middle half of that gap for abstention. Print only aggregate
            // fitted parameters; no personal pictures or landmarks are saved.
            var palms = depths.Where(d => d.Palm).ToArray();
            var backs = depths.Where(d => !d.Palm).ToArray();
            static void Fit(string label, float low, float high)
            {
                if (low >= high) { Console.WriteLine($"No separation on {label}"); return; }
                float margin = (high - low) * .25f;
                Console.WriteLine($"Fitted {label} boundaries {low + margin:F3}, {high - margin:F3}");
            }
            Fit("thumb", palms.Max(p => p.Thumb), backs.Min(b => b.Thumb));
            Fit("arch", backs.Max(b => b.Arch), palms.Min(p => p.Arch));
        }
        return failed == 0 ? 0 : 1;
    }
}
