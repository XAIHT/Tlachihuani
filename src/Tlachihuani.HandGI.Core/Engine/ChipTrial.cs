// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (runs on every camera frame and in tight GPU and training loops; its own messages reach Tlachihuani.log through the HandGI log bridge)
using HandGI.Core.Capture;
using HandGI.Core.Gpu;
using HandGI.Core.Util;
using HandGI.Core.Vision;

namespace HandGI.Core.Engine;

/// <summary>
/// A graphics chip that gets ready while the processor already works on the camera. Windows prepares a chip's
/// programs the first time they run, which took 14 seconds on one laptop (later starts: one), so nobody waits for it.
/// The chip must also read a test picture as the processor does: a driver that calculates wrongly would hide hands.
/// </summary>
internal sealed class ChipTrial
{
    /// <summary>Scores, signs and joint places all run from 0 to 1; working chips were within a hundred thousandth.</summary>
    internal const float LargestDifference = .005f;

    private readonly Task<double> _work;
    private volatile bool _abandoned;

    /// <param name="processor">The same models on the processor, only for the test picture; released here.</param>
    public ChipTrial(HandTracker tracker, HandTracker processor, HandTrackerOptions options, string name, FrameLayout layout, ILog log)
    {
        Tracker = tracker;
        Options = options;
        Name = name;
        _work = Task.Factory.StartNew(() => Run(processor, layout, log), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    public HandTracker Tracker { get; }
    public HandTrackerOptions Options { get; }
    public string Name { get; }
    public bool Ready => _work.IsCompleted;

    /// <summary>The usual time for one picture without a hand, in milliseconds; NaN when the chip cannot do the work.</summary>
    public double PictureMs => _work.Result;

    /// <summary>The chip is not needed (any more): its tracker is released as soon as its thread is done with it.</summary>
    public void Abandon()
    {
        _abandoned = true;
        _work.ContinueWith(_ => Tracker.Dispose(), TaskScheduler.Default);
    }

    private double Run(HandTracker processor, FrameLayout layout, ILog log)
    {
        Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; // the camera's pictures come first
        using var reference = processor;
        try
        {
            if (_abandoned) return double.NaN;
            Tracker.Prepare(layout);
            var (bytes, picture) = OrtFactory.PinnedBytes(layout.ByteLength);
            using (picture)
            {
                HandObservation primary = new(), left = new(), right = new();
                var runs = new List<double>();
                for (int run = 0; run < 10 && !_abandoned; run++)
                {
                    long start = QpcClock.Now100ns();
                    Tracker.Process(picture, primary, left, right);
                    if (run >= 3) runs.Add(QpcClock.MsSince(start)); // the first ones only warm up
                }
                Tracker.ResetTracking();
                if (_abandoned || runs.Count == 0) return double.NaN;

                DrawTest(bytes);
                reference.Prepare(layout);
                float apart = Difference(Tracker.Answers(picture), reference.Answers(picture));
                if (!(apart <= LargestDifference))
                {
                    log.Warn($"{Name} reads a test picture differently from the processor (by {apart:0.0000}), so HandGI does not use it.");
                    return double.NaN;
                }
                runs.Sort();
                return runs[runs.Count / 2];
            }
        }
        catch (Exception ex)
        {
            log.Warn($"{Name} cannot run the hand models: {ex.Message}");
            return double.NaN;
        }
    }

    /// <summary>Soft shapes and fine stripes, the same on every computer, in whatever form the camera delivers its pictures.</summary>
    internal static void DrawTest(Span<byte> picture)
    {
        for (int i = 0; i < picture.Length; i++)
            picture[i] = (byte)(128 + 70 * MathF.Sin(i * .0113f) * MathF.Sin(i * .0000171f) + 40 * MathF.Sin(i * .31f));
    }

    /// <summary>The largest difference between two devices' answers; not a number when one of them is not.</summary>
    internal static float Difference(float[] first, float[] second)
    {
        if (first.Length != second.Length) return float.NaN;
        float largest = 0;
        for (int i = 0; i < first.Length; i++) largest = MathF.Max(largest, MathF.Abs(first[i] - second[i])); // NaN wins
        return largest;
    }
}
