// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (only interrupted live gesture attempts are written to the log)
using System.Globalization;
using System.Text;
using HandGI.Core.Util;

namespace HandGI.App;

// Keep a short tail of classifier observations so an expired attempt can explain which
// stage was waiting. No per-frame logging, images, or landmark coordinates are written.
internal sealed class GestureAttemptTrace
{
    private readonly GestureFrame?[] frames = new GestureFrame?[24];
    private int next, count;
    private long? lastWrite;
    private GestureRuntimeResult? waiting;

    internal void Clear()
    {
        next = count = 0;
        waiting = null;
        Array.Clear(frames);
    }

    internal void Observe(GestureRuntimeResult result, GestureFrame? frame, long now100ns, ILog log)
    {
        bool failed = result.Status is GestureRuntimeStatus.Cancelled or GestureRuntimeStatus.Ambiguous;
        bool timed = result.GestureId.HasValue && result.RemainingMilliseconds.HasValue && result.Completion is null && !failed;
        if (frame is not null && (timed || failed && waiting is not null))
        {
            frames[next] = frame;
            next = (next + 1) % frames.Length;
            count = Math.Min(count + 1, frames.Length);
        }
        if (timed)
        {
            waiting = result;
            return;
        }
        if (failed && waiting is { } stage && (lastWrite is null || now100ns - lastWrite.Value >= 20_000_000L))
        {
            lastWrite = now100ns;
            var text = new StringBuilder($"Gesture attempt ended: {stage.GestureName}; locked {stage.MatchCount}/{stage.TotalStages}; expected L={stage.ExpectedLeft}, R={stage.ExpectedRight}. {result.Message} Recent samples (ms before end, L/R):");
            for (int i = 0; i < count; i++)
            {
                var sample = frames[(next + frames.Length - count + i) % frames.Length]!;
                text.Append(' ').Append(Math.Max(0, now100ns / 10_000 - sample.TimestampMilliseconds))
                    .Append(':').Append(Describe(sample.Left)).Append('/').Append(Describe(sample.Right));
                if (sample.HandPresenceUncertain) text.Append('?');
            }
            log.Info(text.ToString());
        }
        if (waiting is not null) Clear();
    }

    private static string Describe(GestureHandSample hand)
    {
        if (!hand.Visible) return "absent";
        string score = hand.Confidence.ToString("0.000", CultureInfo.InvariantCulture);
        return $"{hand.TrackId}:{hand.Sign ?? "unknown"}@{score}";
    }
}
