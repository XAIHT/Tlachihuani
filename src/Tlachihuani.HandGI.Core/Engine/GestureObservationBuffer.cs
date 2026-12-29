// Tlachihuani — Angela López Mendoza · XAIHT. tlachihuani:trace-off (per-frame handoff)
using System.Runtime.InteropServices;

namespace HandGI.Core.Engine;

public readonly record struct GestureObservedHand(bool Visible, long TrackId, string? Sign, float Confidence,
    float CenterX, float CenterY, bool LandmarkCorroborated)
{
    /// <summary>Landmark shapes and the strongest named class, for the gesture lock only; never the reported sign.</summary>
    public bool OpenShape { get; init; }
    public bool? Upright { get; init; }
    public bool FistShape { get; init; }
    /// <summary>Which face of the hand the camera sees (from the joints and the hand's side); neither: edge-on or unknown.</summary>
    public bool BackFacing { get; init; }
    public bool PalmFacing { get; init; }
    public string? NamedSign { get; init; }
    public float NamedScore { get; init; }
    /// <summary>Claw facts from the finger joints (ClawEvidence); the gap is NaN when it cannot be measured.</summary>
    public float PinchRatio { get; init; }
    public bool ClawClosed { get; init; }
    public bool ClawOpen { get; init; }
    public bool ClawClosedHeld { get; init; }
    public bool ClawOpenHeld { get; init; }
    /// <summary>The window corner a hand frame shows, or still holds on weaker evidence (CornerEvidence); None without one.</summary>
    public Vision.WindowCorner Corner { get; init; }
    public Vision.WindowCorner CornerHeld { get; init; }
    /// <summary>Index straight, the other fingers folded: no fist and no thumb sign.</summary>
    public bool Framing { get; init; }
    /// <summary>The joints of a hand frame are out of the picture: neither holding nor letting go.</summary>
    public bool CornerUnsure { get; init; }
    public (float X, float Y)? ClawPoint { get; init; }
    public (float X, float Y)? CornerPoint { get; init; }
    /// <summary>How far the hand can move before a held claw, a held hand frame, or any of its joints, leaves the picture; null when unmeasured.</summary>
    public Vision.FrameRoom? ClawRoom { get; init; }
    public Vision.FrameRoom? CornerRoom { get; init; }
    public Vision.FrameRoom? HandRoom { get; init; }
    /// <summary>The hand is tracked, but its picture is too unclear to start a sign (blur, a hand crossing the face).</summary>
    public bool Unclear { get; init; }
    /// <summary>Weak same-pose evidence for the release latch only.</summary>
    public bool PossiblePalmDown { get; init; }

    internal static GestureObservedHand From(HandFrame hand) => new(hand.HasHand, hand.TrackId, hand.SignName,
        hand.Confidence, hand.CenterX, hand.CenterY, hand.OpenPalmGeometrySupport > 0)
    {
        OpenShape = hand.OpenShape, Upright = hand.Upright, FistShape = hand.FistShape, NamedSign = hand.NamedSign, NamedScore = hand.NamedScore,
        BackFacing = hand.BackFacing, PalmFacing = hand.PalmFacing,
        PinchRatio = hand.HasHand ? hand.PinchRatio : float.NaN, ClawClosed = hand.ClawClosed, ClawOpen = hand.ClawOpen,
        ClawClosedHeld = hand.ClawClosedHeld, ClawOpenHeld = hand.ClawOpenHeld,
        Corner = hand.Corner, CornerHeld = hand.CornerHeld, Framing = hand.Framing, CornerUnsure = hand.CornerUnsure,
        ClawPoint = hand.HasHand ? hand.ClawPoint : null, CornerPoint = hand.HasHand ? hand.CornerPoint : null,
        ClawRoom = hand.HasHand ? hand.ClawRoom : null, CornerRoom = hand.HasHand ? hand.CornerRoom : null,
        HandRoom = hand.HasHand ? hand.HandRoom : null,
        Unclear = hand.HasHand && hand.Presence is > 0 and < HandFrame.ClearPresence,
        PossiblePalmDown = hand.HasHand && hand.PossiblePalmDown,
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
