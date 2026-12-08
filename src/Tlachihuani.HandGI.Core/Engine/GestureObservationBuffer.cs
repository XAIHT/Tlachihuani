// Tlachihuani — Angela López Mendoza · XAIHT. tlachihuani:trace-off (per-frame handoff)
using System.Runtime.InteropServices;

namespace HandGI.Core.Engine;

public readonly record struct GestureObservedHand(bool Visible, long TrackId, string? Sign, float Confidence,
    float CenterX, float CenterY, bool LandmarkCorroborated)
{
    /// <summary>Landmark shapes and the strongest named class, for the gesture lock only; never the reported sign.</summary>
    public bool OpenShape { get; init; }
    public bool FistShape { get; init; }
    public string? NamedSign { get; init; }
    public float NamedScore { get; init; }

    internal static GestureObservedHand From(HandFrame hand) => new(hand.HasHand, hand.TrackId, hand.SignName,
        hand.Confidence, hand.CenterX, hand.CenterY, hand.OpenPalmGeometrySupport > 0)
    {
        OpenShape = hand.OpenShape, FistShape = hand.FistShape, NamedSign = hand.NamedSign, NamedScore = hand.NamedScore,
    };
}

public readonly record struct GestureObservation(long Sequence, long Timestamp100ns, GestureObservedHand Left,
    GestureObservedHand Right, bool Mirror, bool HandPresenceUncertain, bool Recording, double Fps, nint Foreground)
{
    internal static GestureObservation From(FrameReport report) => new(report.Sequence, report.Timestamp100ns,
        GestureObservedHand.From(report.LeftHand), GestureObservedHand.From(report.RightHand), report.Mirror,
        report.HandPresenceUncertain, report.Recording, report.Fps, GetForegroundWindow());

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
}

// The engine's report gate owns this queue. No images, landmark arrays, or application titles are retained.
internal sealed class GestureObservationBuffer
{
    internal const int Capacity = 32;
    private readonly Queue<GestureObservation> observations = new(Capacity);
    private bool interrupted;
    private bool controlsChanged;
    internal long Dropped { get; private set; }
    internal int LargestBatch { get; private set; }
    internal void Reset(bool newControlSession = false)
    {
        observations.Clear();
        interrupted = true;
        controlsChanged |= newControlSession;
    }
    internal void ResetStatistics() { Dropped = 0; LargestBatch = 0; }
    internal bool Publish(GestureObservation observation)
    {
        bool overflow = observations.Count == Capacity;
        if (overflow)
        {
            Dropped += observations.Count;
            Reset();
        }
        observations.Enqueue(observation);
        return overflow;
    }

    internal int Drain(Span<GestureObservation> destination, out bool lostContinuity, out bool newControlSession)
    {
        if (destination.Length < observations.Count) throw new ArgumentException("The destination must hold all pending observations.");
        int count = 0;
        while (observations.TryDequeue(out var observation)) destination[count++] = observation;
        LargestBatch = Math.Max(LargestBatch, count);
        lostContinuity = interrupted;
        newControlSession = controlsChanged;
        interrupted = false;
        controlsChanged = false;
        return count;
    }
}
