// Tlachihuani — Angela López Mendoza · XAIHT
// Replays public MediaPipe test photographs through the actual pixel-to-sign pipeline.
// Never opens a camera, writes audio, or sends any window action.
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Gpu;
using HandGI.Core.Util;
using HandGI.Core.Vision;

internal static class RealHandReplayChecks
{
    private sealed record Fixture(string Name, Bitmap Image, string? Left, string? Right, bool RejectPair = false);
    private sealed record HandResult(bool Seen, long TrackId, string? Sign, float Confidence, float Handedness,
        float Presence, float[] Probabilities);
    private sealed record FrameResult(string Fixture, int Adapter, int Frame, HandResult Left, HandResult Right,
        bool PrimarySeen, float PrimaryHandedness, float[] PrimaryProbabilities, int GpuRuns,
        float PalmScore, RotatedRect PrimaryRoi);
    private sealed record AcquisitionResult(string Fixture, int Adapter, int FirstMatchFrame,
        int StableAcquisitionFrame, double StableAcquisitionAt30FpsMs, int RequiredStableFrames);

    public static int Run(string output, string fixtures)
    {
        Directory.CreateDirectory(output);
        var failures = new List<string>();
        var observations = new List<FrameResult>();
        var acquisition = new List<AcquisitionResult>();
        var cases = new List<Fixture>();
        using var log = new HandGiLog(output, echoConsole: true);
        try
        {
            Bitmap Load(string name) => new(Path.Combine(fixtures, name));
            var thumb = Load("thumb_up.jpg");
            // Official thumb_up/fist/victory_landmarks.pbtxt goldens explicitly label these
            // photographs Right. Side expectations follow those annotations, not visual guesses.
            cases.Add(new("thumb-up-official-photo", thumb, null, "Thumb up"));
            var leftThumb = new Bitmap(thumb);
            leftThumb.RotateFlip(RotateFlipType.RotateNoneFlipX);
            cases.Add(new("left-thumb-up-horizontally-mirrored-official-photo", leftThumb, "Thumb up", null));
            var down = new Bitmap(thumb);
            down.RotateFlip(RotateFlipType.Rotate180FlipNone);
            cases.Add(new("thumb-down-rotated-thumb-up-photo", down, null, "Thumb down"));
            var leftDown = new Bitmap(down);
            leftDown.RotateFlip(RotateFlipType.RotateNoneFlipX);
            cases.Add(new("left-thumb-down-horizontally-mirrored-rotated-photo", leftDown, "Thumb down", null));
            var fist = Load("fist.jpg");
            cases.Add(new("closed-fist-official-photo", fist, null, "Closed fist"));
            var victory = Load("victory.jpg");
            cases.Add(new("peace-and-love-official-photo", victory, null, "Peace and love"));
            var leftVictory = new Bitmap(victory);
            leftVictory.RotateFlip(RotateFlipType.RotateNoneFlipX);
            cases.Add(new("left-peace-and-love-horizontally-mirrored-official-photo", leftVictory, "Peace and love", null));
            using var leftHands = Load("left_hands.jpg");
            using var rightHands = Load("right_hands.jpg");
            var openLeft = leftHands.Clone(new Rectangle(0, 0, leftHands.Width / 2, leftHands.Height), PixelFormat.Format32bppArgb);
            var openRight = rightHands.Clone(new Rectangle(rightHands.Width / 2, 0, rightHands.Width - rightHands.Width / 2, rightHands.Height), PixelFormat.Format32bppArgb);
            // Both crops show the nails and the back of an upright, spread hand.
            // Keep the capture names stable for comparison with earlier replays.
            cases.Add(new("open-left-hand-crop-of-official-photo", openLeft, HandFrame.BackOfHand, null));
            cases.Add(new("open-right-hand-crop-of-official-photo", openRight, null, HandFrame.BackOfHand));
            cases.Add(new("open-left-hand-crop-with-context-margin", Margin(openLeft), HandFrame.BackOfHand, null));
            cases.Add(new("open-right-hand-crop-with-context-margin", Margin(openRight), null, HandFrame.BackOfHand));
            cases.Add(new("two-open-hands-composite-photos", Pair(openLeft, openRight), HandFrame.BackOfHand, HandFrame.BackOfHand));
            using var leftFist = new Bitmap(fist);
            leftFist.RotateFlip(RotateFlipType.RotateNoneFlipX);
            cases.Add(new("right-thumb-left-fist-composite-photos", Pair(thumb, leftFist), "Closed fist", "Thumb up"));
            cases.Add(new("two-left-hands-must-not-satisfy-both-lanes", new Bitmap(leftHands), null, null, RejectPair: true));
            cases.Add(new("unsupported-pointing-sign", Load("pointing_up.jpg"), null, null));
            var blank = new Bitmap(640, 480, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(blank)) graphics.Clear(Color.FromArgb(220, 220, 220));
            cases.Add(new("empty-frame-after-real-hands", blank, null, null));

            byte[] palmModel = ModelCatalog.LoadVerified(ModelCatalog.Palm);
            byte[] handModel = ModelCatalog.LoadVerified(ModelCatalog.Hand);
            var gestures = ModelCatalog.LoadGestures();
            var adapters = new List<int> { OrtFactory.CpuAdapter };
            var gpu = GpuCatalog.PickBest(GpuCatalog.Enumerate());
            if (gpu is not null) adapters.Add(gpu.DxgiIndex);
            else Console.WriteLine("SKIP Real photograph GPU replay: no supported GPU found; CPU replay still runs.");
            foreach (var fixture in cases) fixture.Image.Save(Path.Combine(output, fixture.Name + ".png"), ImageFormat.Png);

            foreach (int adapter in adapters)
            {
                using var tracker = new HandTracker(palmModel, handModel, gestures,
                    new HandTrackerOptions { DxgiIndex = adapter, AllowCpuFallback = adapter < 0 }, log);
                foreach (var fixture in cases)
                {
                    Console.WriteLine($"REPLAY {fixture.Name} on {(adapter < 0 ? "CPU" : "GPU " + adapter)}");
                    var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, fixture.Image.Width, fixture.Image.Height);
                    var (bytes, frame) = OrtFactory.PinnedBytes(layout.ByteLength);
                    using (frame)
                    {
                        CopyBgra(fixture.Image, bytes);
                        tracker.Prepare(layout);
                        tracker.ResetTracking();
                        var primary = new HandObservation();
                        var left = new HandObservation();
                        var right = new HandObservation();
                        long stableLeft = 0, stableRight = 0;
                        int fixtureStart = observations.Count;
                        for (int index = 0; index < 30; index++)
                        {
                            tracker.Process(frame, primary, left, right);
                            var l = Snapshot(left, layout, side: 0);
                            var r = Snapshot(right, layout, side: 1);
                            // None of the public photographs shows an edge-on upright hand, even during acquisition.
                            Check(l.Sign is not (HandFrame.LeftSideHand or HandFrame.RightSideHand) &&
                                r.Sign is not (HandFrame.LeftSideHand or HandFrame.RightSideHand),
                                $"{fixture.Name}, adapter {adapter}, frame {index}: false side sign {Describe(l)} / {Describe(r)}", failures);
                            Check(!HandGI.App.GestureHandCondition.IsPalmDirection(l.Sign) && !HandGI.App.GestureHandCondition.IsPalmDirection(r.Sign),
                                $"{fixture.Name}, adapter {adapter}, frame {index}: false palm direction {Describe(l)} / {Describe(r)}", failures);
                            observations.Add(new(fixture.Name, adapter, index, l, r, primary.HasHand,
                                primary.Handedness, primary.Ready.ToArray(), primary.GpuRuns, primary.PalmScore, primary.Roi));
                            // Bounded acquisition, then a continuous held-pose requirement. At
                            // 30fps ten frames allow at most 333 ms for initial crop convergence;
                            // every one of the remaining 20 frames must match without flicker.
                            // All acquisition frames and their actual model scores remain in JSON.
                            if (index < 10) continue;
                            Check(l.Sign == fixture.Left && r.Sign == fixture.Right,
                                $"{fixture.Name}, adapter {adapter}, frame {index}: expected Left={fixture.Left ?? "none"}, Right={fixture.Right ?? "none"}; got {Describe(l)} / {Describe(r)}", failures);
                            if (fixture.Left is not null)
                            {
                                Check(l.Seen && l.Confidence >= .55f, $"{fixture.Name}: left sign is below the configured default confidence", failures);
                                if (stableLeft != 0) Check(l.TrackId == stableLeft, $"{fixture.Name}: left identity changed on a stationary real hand", failures);
                                stableLeft = l.TrackId;
                            }
                            if (fixture.Right is not null)
                            {
                                Check(r.Seen && r.Confidence >= .55f, $"{fixture.Name}: right sign is below the configured default confidence", failures);
                                if (stableRight != 0) Check(r.TrackId == stableRight, $"{fixture.Name}: right identity changed on a stationary real hand", failures);
                                stableRight = r.TrackId;
                            }
                            if (fixture.Left is not null && fixture.Right is not null)
                                Check(l.TrackId != r.TrackId, $"{fixture.Name}: independent hands share an identity", failures);
                            if (fixture.RejectPair)
                                Check(!(l.Seen && r.Seen), "Two left-hand photographs were incorrectly accepted as anatomical Left and Right.", failures);
                            if (fixture.Name == "empty-frame-after-real-hands")
                                Check(!primary.HasHand && !l.Seen && !r.Seen, "An empty frame retained a hand.", failures);
                            if (fixture.Name == "unsupported-pointing-sign")
                                Check(primary.HasHand && (l.Seen || r.Seen),
                                    "The unsupported pointing photograph never reached the sign classifier.", failures);
                        }
                        var frames = observations.Skip(fixtureStart).ToList();
                        // Challenge the geometric fallback with real non-palm joints and the
                        // same ambiguous None/Open scores used for an actual palm. Strong
                        // original predictions alone would never exercise this safeguard.
                        if (fixture.Name is "closed-fist-official-photo" or "peace-and-love-official-photo" or
                            "unsupported-pointing-sign" or "thumb-up-official-photo" or "thumb-down-rotated-thumb-up-photo")
                        {
                            var observed = right.HasHand ? right : left;
                            var probe = new HandObservation(); observed.CopyTo(probe);
                            Array.Clear(probe.Ready); probe.Ready[0] = .55f; probe.Ready[4] = .45f;
                            var report = new HandFrame();
                            report.Set(probe, layout.Width, layout.Height, side: right.HasHand ? 1 : 0);
                            Check(observed.HasHand && report.OpenPalmGeometrySupport == 0 && report.SignName is null,
                                $"{fixture.Name}: its landmark shape must reject a simulated borderline Open score", failures);
                        }
                        bool Correct(FrameResult result) => result.Left.Sign == fixture.Left && result.Right.Sign == fixture.Right &&
                            (fixture.Left is null || result.Left.Seen && result.Left.Confidence >= .55f) &&
                            (fixture.Right is null || result.Right.Seen && result.Right.Confidence >= .55f) &&
                            (!fixture.RejectPair || !(result.Left.Seen && result.Right.Seen)) &&
                            (fixture.Name != "unsupported-pointing-sign" || result.PrimarySeen && (result.Left.Seen || result.Right.Seen)) &&
                            (fixture.Name != "empty-frame-after-real-hands" || !result.PrimarySeen && !result.Left.Seen && !result.Right.Seen);
                        int firstMatch = frames.FindIndex(result => Correct(result));
                        int stableAcquisition = frames.FindLastIndex(result => !Correct(result)) + 1;
                        acquisition.Add(new(fixture.Name, adapter, firstMatch, stableAcquisition,
                            stableAcquisition * (1000d / 30), 20));
                        Check(stableAcquisition <= 10, $"{fixture.Name}: stable acquisition needed {stableAcquisition} frames, limit 10", failures);
                        Console.WriteLine($"ACQUISITION {fixture.Name}: first match frame {firstMatch}, stable from frame {stableAcquisition} ({stableAcquisition * (1000d / 30):0} ms at 30 fps), then 20 required stable frames.");
                    }
                    Console.WriteLine($"RESULT {fixture.Name}: {Describe(observations[^1].Left)} / {Describe(observations[^1].Right)}");
                }
            }
        }
        catch (Exception exception)
        {
            failures.Add(exception.ToString());
        }
        finally
        {
            foreach (var fixture in cases) fixture.Image.Dispose();
            File.WriteAllText(Path.Combine(output, "real-hand-replay.json"), JsonSerializer.Serialize(new
            {
                CameraOpened = false,
                Source = "https://storage.googleapis.com/mediapipe-assets/ (official MediaPipe testdata)",
                HandednessAnnotations = "https://github.com/google-ai-edge/mediapipe/tree/v0.10.14/mediapipe/tasks/testdata/vision; thumb_up_landmarks.pbtxt, fist_landmarks.pbtxt and victory_landmarks.pbtxt each label Right.",
                Limits = "Public photographs and explicitly named deterministic rotations/crops/composites; not Angela's hands, a natural two-hand video or live-camera acceptance.",
                Frames = observations,
                Acquisition = acquisition,
                Failures = failures,
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        foreach (string failure in failures) Console.WriteLine("FAIL " + failure);
        Console.WriteLine($"{(failures.Count == 0 ? "PASS" : "FAIL")} Real photographs: {observations.Count} replayed frames, {failures.Count} failures; camera never opened.");
        return failures.Count == 0 ? 0 : 1;
    }

    private static HandResult Snapshot(HandObservation observation, FrameLayout layout, int side)
    {
        var report = new HandFrame();
        report.Set(observation, layout.Width, layout.Height, side);
        return new(report.HasHand, report.TrackId, report.SignName, report.Confidence,
            observation.Handedness, observation.Presence, observation.Ready.ToArray());
    }

    private static string Describe(HandResult hand) =>
        $"{hand.Sign ?? "none"} {hand.Confidence:P0}, seen={hand.Seen}, side={hand.Handedness:0.000}, id={hand.TrackId}";

    private static void Check(bool condition, string message, List<string> failures)
    {
        if (!condition) failures.Add(message);
    }

    private static Bitmap Pair(Bitmap left, Bitmap right)
    {
        var bitmap = new Bitmap(1000, 600, PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.White);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        Draw(left, new Rectangle(20, 20, 460, 560));
        Draw(right, new Rectangle(520, 20, 460, 560));
        return bitmap;

        void Draw(Bitmap source, Rectangle area)
        {
            float scale = Math.Min(area.Width / (float)source.Width, area.Height / (float)source.Height);
            var destination = new RectangleF(area.X + (area.Width - source.Width * scale) / 2,
                area.Y + (area.Height - source.Height * scale) / 2, source.Width * scale, source.Height * scale);
            graphics.DrawImage(source, destination);
        }
    }

    private static Bitmap Margin(Bitmap image)
    {
        var bitmap = new Bitmap(image.Width + 120, image.Height + 120, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap)) graphics.Clear(Color.White);
        int row = image.Width * 4;
        var pixels = new byte[row * image.Height];
        CopyBgra(image, pixels);
        var data = bitmap.LockBits(new Rectangle(60, 60, image.Width, image.Height),
            ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < data.Height; y++) Marshal.Copy(pixels, y * row, data.Scan0 + y * data.Stride, row);
        }
        finally { bitmap.UnlockBits(data); }
        return bitmap;
    }

    private static void CopyBgra(Bitmap image, byte[] destination)
    {
        // Copy the decoded pixels directly. Rendering through Graphics can scale a fixture to its print DPI.
        var data = image.LockBits(new Rectangle(Point.Empty, image.Size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            int row = data.Width * 4;
            for (int y = 0; y < data.Height; y++) Marshal.Copy(data.Scan0 + y * data.Stride, destination, y * row, row);
        }
        finally { image.UnlockBits(data); }
    }
}
