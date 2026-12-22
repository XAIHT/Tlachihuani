// Tlachihuani — Angela López Mendoza · XAIHT
// Offline replay of GestureVideoReplayChecks' observations. No camera or desktop action.
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Vision;

internal static class ResizeRangeReplayChecks
{
    private static readonly Edges Screen = new(0, 0, 2560, 1600);
    private const int Minimum = 10;

    internal static int Run(string path, string config, string output)
    {
        try
        {
            Directory.CreateDirectory(output);
            var (resize, mirror, width, height) = ReadSetup(path, config);
            var runtime = new GestureRuntime();
            runtime.Configure([resize]);
            Console.WriteLine($"Replay {resize.Name} ({resize.Id}), camera {width}x{height}, target {Screen.Width}x{Screen.Height}, minimum {Minimum}x{Minimum}.");
            using var csv = File.CreateText(Path.Combine(output, "resize-range.csv"));
            using var events = File.CreateText(Path.Combine(output, "resize-transitions.log"));
            csv.WriteLine("frame,seconds,elapsed_100ns,status,stages,lock,hold,waiting,window_x,window_y,width,height," +
                "thumb_thumb_px,index_index_px,L_index_R_thumb_px,L_thumb_R_index_px," +
                string.Join(",", new[] { "L", "R" }.SelectMany(side => Hand.Columns.Split(',').Select(c => side + "_" + c))));
            int count = 0, locks = 0, held = 0, waiting = 0;
            bool small = false, full = false, passed = false;
            string previous = "";
            CornerGrip? grip = null;
            var window = Screen;
            double smallestArea = double.PositiveInfinity, largestArea = 0;
            string narrow = "none", wide = "none";
            foreach (var (index, seconds, frame, left, right) in ReadFrames(path, mirror, width, height))
            {
                count++;
                long time = frame.Timestamp100ns;
                string at = FormattableString.Invariant($"frame {index} at {seconds:F3}s");
                var result = runtime.Process(frame);
                if (grip is not null && grip.Update(frame) == GrabHold.Released)
                {
                    events.WriteLine($"{at} lock {locks} released: {grip.ReleaseReason}");
                    grip = null;
                }
                bool started = false;
                if (grip is null && result.Completion is { } done && CornerGrip.Fits(done))
                {
                    grip = new CornerGrip(done, frame);
                    if (!grip.Anchored) throw new InvalidDataException($"Missing lock contacts at {at}.");
                    locks++;
                    small = full = false;
                    started = true;
                    Console.WriteLine($"Lock {locks} on {at}: {done.LeftSign} / {done.RightSign}.");
                }
                string state = $"lock {(grip is null ? 0 : locks)} {grip?.State} {grip?.Waiting} | {result.Status} {result.MatchCount} {result.CurrentStateId}";
                if (state != previous) events.WriteLine($"{at} {state} | {result.Message}");
                previous = state;
                Rectangle? rect = null;
                if (grip is not null)
                {
                    if (grip.State == GrabHold.Held)
                    {
                        held++;
                        window = grip.Follow(window, Screen, (Minimum, Minimum), resizable: true, atLock: started);
                    }
                    else waiting++;
                    rect = WindowGestureActions.WholePixels(window);
                    var box = rect.Value;
                    if (box.X < 0 || box.Y < 0 || box.Right > Screen.Right || box.Bottom > Screen.Bottom ||
                        box.Width < Minimum || box.Height < Minimum)
                        throw new InvalidDataException($"Invalid target {box} on {at}.");
                    int area = box.Width * box.Height;
                    string size = $"{box.Width}x{box.Height} in lock {locks} on {at}";
                    if (area < smallestArea) { smallestArea = area; narrow = size; }
                    if (area > largestArea) { largestArea = area; wide = size; }
                    if (grip.State == GrabHold.Held)
                    {
                        bool minimum = box.Width == Minimum && box.Height == Minimum;
                        bool maximum = box.Width == Screen.Width && box.Height == Screen.Height;
                        if (minimum && !small || maximum && !full)
                        {
                            Console.WriteLine($"Reached {size}.");
                            events.WriteLine($"Reached {size}.");
                        }
                        small |= minimum;
                        full |= maximum;
                        passed |= small && full;
                    }
                }
                var cells = new List<object?> { index, seconds, time, result.Status, result.MatchCount, grip is null ? 0 : locks,
                    grip?.State, grip?.Waiting, rect?.X, rect?.Y, rect?.Width, rect?.Height,
                    Gap(left.Thumb, right.Thumb), Gap(left.Index, right.Index), Gap(left.Index, right.Thumb), Gap(left.Thumb, right.Index) };
                left.Append(cells, grip?.Camera(false));
                right.Append(cells, grip?.Camera(true));
                csv.WriteLine(string.Join(",", cells.Select(c => Convert.ToString(c, CultureInfo.InvariantCulture))));
            }
            Console.WriteLine($"{count} observations, {locks} locks, {held} held, {waiting} waiting. Minimum area: {narrow}. Maximum area: {wide}.");
            Console.WriteLine(passed ? "PASS both extremes reached in one continuous lock. Camera OFF."
                : "FAIL no single lock reached both extremes. Inspect resize-range.csv and resize-transitions.log.");
            return passed ? 0 : 1;
        }
        catch (Exception error) { Console.Error.WriteLine($"FAIL Resize range: {error}"); return 1; }
    }

    internal static (GestureDefinition Resize, bool Mirror, int Width, int Height) ReadSetup(string path, string config)
    {
        using var release = JsonDocument.Parse(File.ReadAllText(config));
        var section = release.RootElement.GetProperty("HandGI");
        bool mirror = section.GetProperty("Settings").GetProperty("Mirror").GetBoolean();
        var resize = section.GetProperty("Gestures").EnumerateArray()
            .Single(g => g.GetProperty("Name").GetString() == "Resize Window").Deserialize<GestureDefinition>()!;
        GestureLibrary.Upgrade(resize); // The release master stores the original two-frame Move action.
        if (!resize.Enabled || resize.Action != GestureDesktopAction.ResizeWindow)
            throw new InvalidDataException("Resize Window must be enabled and load as Resize window.");
        int width = 1280, height = 720;
        string metadata = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "summary.json");
        if (File.Exists(metadata))
        {
            using var summary = JsonDocument.Parse(File.ReadAllText(metadata));
            width = summary.RootElement.GetProperty("Width").GetInt32();
            height = summary.RootElement.GetProperty("Height").GetInt32();
        }
        return (resize, mirror, width, height);
    }

    internal static IEnumerable<(long Index, double Seconds, GestureFrame Frame, Hand Left, Hand Right)> ReadFrames(
        string path, bool mirror, int width, int height)
    {
        int count = 0;
        long priorTime = -1;
        foreach (string line in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            long time = root.GetProperty("Elapsed100ns").GetInt64();
            long index = root.GetProperty("Frame").GetInt64();
            double seconds = root.GetProperty("SourceSeconds").GetDouble();
            string at = FormattableString.Invariant($"frame {index} at {seconds:F3}s");
            if (time <= priorTime) throw new InvalidDataException($"Out-of-order timestamp at {at}.");
            priorTime = time;
            var left = Read(root.GetProperty("Left"), 0, width, height);
            var right = Read(root.GetProperty("Right"), 1, width, height);
            var frame = new GestureFrame(++count, time / 10_000, left.Sample, right.Sample, mirror,
                root.GetProperty("HasUnassignedHand").GetBoolean(), time);
            yield return (index, seconds, frame, left, right);
        }
    }

    private static float? Gap(Vector2? a, Vector2? b) => a is { } p && b is { } q ? Vector2.Distance(p, q) : null;

    // Points are mirrored like the paired grip. Fractions use the corresponding camera dimension.
    internal sealed record Hand(GestureHandSample Sample, float? Presence = null, Vector2? Thumb = null, Vector2? Index = null,
        float? RelativeWidth = null, float? RelativeHeight = null, float? PalmSpan = null)
    {
        internal const string Columns = "track,presence,sign,corner,retained,unsure,contact_x,contact_y,mapped_x,mapped_y," +
            "bbox_width,bbox_height,palm_span_px,thumb_x_px,thumb_y_px,index_x_px,index_y_px,pinch_px";

        internal void Append(List<object?> cells, CameraView? mapped)
        {
            var contact = Sample.CornerPoint;
            cells.AddRange([Sample.TrackId, Presence, Sample.Sign, Sample.Corner, Sample.CornerHeld, Sample.CornerUnsure,
                1f - contact?.X, contact?.Y, mapped?.X, mapped?.Y, RelativeWidth, RelativeHeight, PalmSpan,
                Thumb?.X, Thumb?.Y, Index?.X, Index?.Y, Gap(Thumb, Index)]);
        }
    }

    private static Hand Read(JsonElement source, int side, int width, int height)
    {
        if (!source.GetProperty("Seen").GetBoolean()) return new(new(false, 0, null, 0, 0, 0));
        var observation = new HandObservation
        {
            HasHand = true, TrackId = source.GetProperty("TrackId").GetInt64(),
            Presence = source.GetProperty("Presence").GetSingle(), Handedness = source.GetProperty("RawHandedness").GetSingle()
        };
        var joints = observation.Landmarks;
        Copy(source.GetProperty("LandmarksXYZ"), joints);
        Copy(source.GetProperty("Scores"), observation.Ready);
        var hand = new HandFrame();
        hand.Set(observation, width, height, side);
        var sample = AppController.Sample(GestureObservedHand.From(hand));
        Vector2 Point(int i) => new(width - joints[i * 3], joints[i * 3 + 1]);
        var points = Enumerable.Range(0, joints.Length / 3).Select(Point).ToArray();
        return new(sample, observation.Presence, Point(4), Point(8),
            (points.Max(p => p.X) - points.Min(p => p.X)) / width, (points.Max(p => p.Y) - points.Min(p => p.Y)) / height,
            Vector2.Distance(Point(5), Point(17)));

        static void Copy(JsonElement values, float[] target)
        {
            if (values.GetArrayLength() != target.Length) throw new InvalidDataException("Incomplete hand observation.");
            int i = 0;
            foreach (var value in values.EnumerateArray()) target[i++] = value.GetSingle();
        }
    }
}
