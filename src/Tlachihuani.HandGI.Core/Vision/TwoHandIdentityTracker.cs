// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (per-frame geometry; diagnostics use the engine logger)
namespace HandGI.Core.Vision;

/// <summary>
/// Assigns two independent observations to the subject's hands. Never derives handedness from
/// screen position: crossed hands keep their anatomical identity. Each lane remembers its hand for
/// a few frames (position, track and accumulated side evidence), so one unclear or mislabelled
/// frame does not end a track, and a hand lost for a moment is reacquired with its identity. The
/// subject has one hand per side: a lane is kept when the other hand visibly holds the opposite
/// lane. A hand that keeps contradicting its lane without that explanation is withheld and then
/// released; it is never moved to the opposite lane with its old identity. Pure geometry,
/// independently testable.
/// </summary>
internal sealed class TwoHandIdentityTracker
{
    internal const float MinimumHandednessConfidence = .70f;
    /// <summary>Frames a lost lane stays reacquirable near its last position (about 0.4 s at 30 FPS).</summary>
    internal const int MaximumLostFrames = 12;
    /// <summary>Per-frame decay of a lane's accumulated side evidence (log-odds).</summary>
    internal const float EvidenceDecay = .85f;
    /// <summary>
    /// Accumulated evidence a lane needs before the other hand can vouch for it: at least two
    /// consecutive clear labels. A lane taken by one wrong label cannot be held that way.
    /// </summary>
    internal const float EstablishedBelief = 4f;
    private const float EvidenceFloor = .02f;
    private const int Unanchored = -1, Withheld = -2, Invalid = -3;
    private static readonly int[] PalmLandmarks = [0, 5, 9, 13, 17];
    private static long _nextTrackId;
    private readonly Lane[] _lanes = [new(), new()];

    private sealed class Lane
    {
        internal readonly HandObservation Last = new();
        internal int Age = int.MaxValue;
        internal float Belief;
        internal bool Known => Last.HasHand && Age <= MaximumLostFrames;

        internal void Forget()
        {
            Last.Clear();
            Age = int.MaxValue;
            Belief = 0;
        }
    }

    internal void Reset()
    {
        _lanes[0].Forget();
        _lanes[1].Forget();
    }

    /// <summary>
    /// The pinned OpenCV Zoo model's scalar is P(anatomical Right) on an unmirrored frame.
    /// Upstream demo: opencv_zoo/models/handpose_estimation_mediapipe/demo.py. MediaPipe Tasks'
    /// hand_landmarks_detector_graph.cc maps binary index 0 (the raw scalar) to Right, and
    /// index 1 (1-scalar) to Left. Official thumb_up/fist/victory landmark goldens label Right.
    /// Preview mirroring never changes this conversion.
    /// </summary>
    internal static int AnatomicalSide(float rawHandedness)
    {
        if (!float.IsFinite(rawHandedness) || rawHandedness < 0 || rawHandedness > 1) return -1;
        if (Math.Max(rawHandedness, 1 - rawHandedness) < MinimumHandednessConfidence) return -1;
        return rawHandedness > .5f ? 1 : 0; // 0 = subject's Left, 1 = subject's Right
    }

    /// <summary>Bounded log-odds that a raw handedness scalar belongs to <paramref name="side"/>.</summary>
    internal static float Evidence(float rawHandedness, int side)
    {
        if (!float.IsFinite(rawHandedness) || rawHandedness < 0 || rawHandedness > 1) return 0;
        float probability = Math.Clamp(side == 1 ? rawHandedness : 1 - rawHandedness, EvidenceFloor, 1 - EvidenceFloor);
        return MathF.Log(probability / (1 - probability));
    }

    internal void Update(HandObservation[] candidates, int count, int width, int height,
        HandObservation left, HandObservation right, HandCandidateProbe? probe = null)
    {
        left.Clear();
        right.Clear();
        if (width <= 0 || height <= 0 || count < 0 || count > candidates.Length)
        {
            Reset();
            return;
        }
        foreach (var lane in _lanes)
            if (lane.Known) lane.Belief *= EvidenceDecay;

        Span<int> anchor = count <= 8 ? stackalloc int[count] : new int[count];
        Span<bool> byTrack = count <= 8 ? stackalloc bool[count] : new bool[count];
        for (int i = 0; i < count; i++)
        {
            var observation = candidates[i];
            anchor[i] = Invalid;
            if (!observation.HasHand || !HandTracker.Finite(observation.Landmarks)) continue;
            for (int j = 0; j < i; j++)
            {
                if (anchor[j] != Invalid && SamePhysicalHand(observation, candidates[j]))
                {
                    probe?.Invoke("reset-duplicate-hand", observation.TrackId, observation.Roi, observation, observation.PalmScore);
                    Reset();
                    return; // two crops of one physical hand can never satisfy two lanes
                }
            }
            anchor[i] = Anchor(observation, width, height, out bool tracked);
            byTrack[i] = tracked;
        }

        // A lane continues one hand. When two candidates claim it, its tracked crop keeps it;
        // otherwise neither inherits the lane's identity.
        for (int i = 0; i < count; i++)
            for (int j = i + 1; j < count && anchor[i] >= 0; j++)
            {
                if (anchor[j] != anchor[i]) continue;
                if (byTrack[i] && !byTrack[j]) anchor[j] = Unanchored;
                else if (byTrack[j] && !byTrack[i]) anchor[i] = Unanchored;
                else anchor[i] = anchor[j] = Unanchored;
            }

        // Position alone is weaker than two clear labels: a palm crop near a lane whose own label
        // confidently says the other side yields that lane to a new hand that clearly claims it.
        for (int i = 0; i < count; i++)
        {
            int side = anchor[i];
            if (side < 0 || byTrack[i] || AnatomicalSide(candidates[i].Handedness) != 1 - side) continue;
            for (int j = 0; j < count; j++)
                if (j != i && anchor[j] == Unanchored && AnatomicalSide(candidates[j].Handedness) == side)
                {
                    anchor[i] = Unanchored;
                    break;
                }
        }

        // Every continuing hand is judged against evidence gathered before any decision.
        Span<bool> explained = count <= 8 ? stackalloc bool[count] : new bool[count];
        for (int i = 0; i < count; i++)
            explained[i] = anchor[i] >= 0 && _lanes[anchor[i]].Belief >= EstablishedBelief &&
                OppositeLaneSpokenFor(candidates, anchor, count, i, anchor[i]);
        Span<int> owner = [-1, -1];
        for (int i = 0; i < count; i++)
        {
            int side = anchor[i];
            if (side < 0) continue;
            var observation = candidates[i];
            var lane = _lanes[side];
            int observed = AnatomicalSide(observation.Handedness);
            bool contradicts = observed == 1 - side;
            // The other hand visibly holding the opposite lane explains a contradicting label:
            // it neither weakens this lane nor moves the hand.
            float belief = lane.Belief + (contradicts && explained[i] ? 0 : Evidence(observation.Handedness, side));
            if (belief < 0)
            {
                probe?.Invoke("drop-disputed-lane", lane.Last.TrackId, observation.Roi, observation, observation.PalmScore);
                lane.Forget();
                anchor[i] = Withheld;
                continue;
            }
            lane.Belief = belief;
            if (contradicts && !explained[i])
            {
                probe?.Invoke("withhold-contradicted-side", lane.Last.TrackId, observation.Roi, observation, observation.PalmScore);
                anchor[i] = Withheld;
                continue;
            }
            if (!byTrack[i]) probe?.Invoke("reacquire-lane", lane.Last.TrackId, observation.Roi, observation, observation.PalmScore);
            else if (observed < 0) probe?.Invoke("keep-lane-unclear-side", lane.Last.TrackId, observation.Roi, observation, observation.PalmScore);
            else if (contradicts) probe?.Invoke("keep-lane-opposite-held", lane.Last.TrackId, observation.Roi, observation, observation.PalmScore);
            owner[side] = i;
        }

        // A new hand takes a lane from its own confident evidence, never from a continuing hand.
        Span<int> claim = [-1, -1];
        Span<int> claims = [0, 0];
        for (int i = 0; i < count; i++)
        {
            if (anchor[i] != Unanchored) continue;
            var observation = candidates[i];
            int side = AnatomicalSide(observation.Handedness);
            if (side < 0)
            {
                probe?.Invoke("reject-ambiguous-side", observation.TrackId, observation.Roi, observation, observation.PalmScore);
                continue;
            }
            if (owner[side] >= 0)
            {
                probe?.Invoke("reject-lane-held", observation.TrackId, observation.Roi, observation, observation.PalmScore);
                continue;
            }
            claim[side] = i;
            claims[side]++;
        }
        for (int side = 0; side < 2; side++)
        {
            if (claims[side] == 1) owner[side] = claim[side];
            else if (claims[side] > 1)
            {
                var last = candidates[claim[side]];
                probe?.Invoke(side == 0 ? "reject-two-left" : "reject-two-right", last.TrackId, last.Roi, last, last.PalmScore);
            }
        }

        for (int side = 0; side < 2; side++)
        {
            var lane = _lanes[side];
            var output = side == 0 ? left : right;
            int index = owner[side];
            if (index < 0)
            {
                if (lane.Last.HasHand && ++lane.Age > MaximumLostFrames) lane.Forget();
                continue;
            }
            var source = candidates[index];
            source.CopyTo(output);
            if (anchor[index] == side) output.TrackId = lane.Last.TrackId;
            else
            {
                // A new hand keeps the identity only where this lane's hand just was. A hand
                // teleported across the frame is a new track, even when its side agrees.
                bool nearby = lane.Known && Distance(source, lane.Last, width, height) <= Allowance(lane.Last, width, height);
                output.TrackId = nearby ? lane.Last.TrackId : Interlocked.Increment(ref _nextTrackId);
                lane.Belief = (nearby ? lane.Belief : 0) + Evidence(source.Handedness, side);
            }
            output.CopyTo(lane.Last);
            lane.Age = 0;
        }
    }

    // A tracked crop continues the lane it was cut from. A fresh palm crop continues the nearest
    // recently seen lane, unless it is about as close to both (hands held together).
    private int Anchor(HandObservation observation, int width, int height, out bool byTrack)
    {
        byTrack = false;
        if (observation.TrackId != 0)
            for (int side = 0; side < 2; side++)
                if (_lanes[side].Known && _lanes[side].Last.TrackId == observation.TrackId)
                {
                    byTrack = true;
                    return side;
                }
        int nearest = Unanchored;
        float nearestDistance = float.MaxValue, otherDistance = float.MaxValue;
        for (int side = 0; side < 2; side++)
        {
            var lane = _lanes[side];
            if (!lane.Known) continue;
            float distance = Distance(observation, lane.Last, width, height);
            if (distance > Allowance(lane.Last, width, height)) continue;
            if (distance < nearestDistance)
            {
                otherDistance = nearestDistance;
                nearestDistance = distance;
                nearest = side;
            }
            else otherDistance = Math.Min(otherDistance, distance);
        }
        return nearest >= 0 && otherDistance < 2 * nearestDistance + .05f ? Unanchored : nearest;
    }

    // The subject has one hand per side. The opposite lane is spoken for when a different hand
    // continues it with supporting evidence, or is new and confidently claims it.
    private static bool OppositeLaneSpokenFor(HandObservation[] candidates, ReadOnlySpan<int> anchor, int count, int self, int side)
    {
        int opposite = 1 - side;
        for (int j = 0; j < count; j++)
        {
            if (j == self) continue;
            var other = candidates[j];
            if (anchor[j] == opposite ? Evidence(other.Handedness, opposite) > 0
                : anchor[j] == Unanchored && AnatomicalSide(other.Handedness) == opposite)
                return true;
        }
        return false;
    }

    private static float Distance(HandObservation a, HandObservation b, int width, int height)
    {
        var (ax, ay) = Center(a);
        var (bx, by) = Center(b);
        return MathF.Sqrt(MathF.Pow((ax - bx) / width, 2) + MathF.Pow((ay - by) / height, 2));
    }

    private static float Allowance(HandObservation previous, int width, int height) =>
        Math.Max(.18f, Math.Max(previous.Roi.Width / width, previous.Roi.Height / height) * .8f);

    internal static (float X, float Y) Center(HandObservation observation)
    {
        var lm = observation.Landmarks;
        return ((lm[0] + lm[15] + lm[27] + lm[39] + lm[51]) / 5,
                (lm[1] + lm[16] + lm[28] + lm[40] + lm[52]) / 5);
    }

    internal static bool SamePhysicalHand(HandObservation a, HandObservation b)
    {
        float distance = 0;
        foreach (int index in PalmLandmarks)
        {
            float dx = a.Landmarks[index * 3] - b.Landmarks[index * 3];
            float dy = a.Landmarks[index * 3 + 1] - b.Landmarks[index * 3 + 1];
            distance += dx * dx + dy * dy;
        }
        float smaller = Math.Min(Math.Max(a.Roi.Width, a.Roi.Height), Math.Max(b.Roi.Width, b.Roi.Height));
        float threshold = Math.Max(8, smaller * .12f);
        return distance / 5 <= threshold * threshold;
    }

    /// <summary>Suppress anchors for the same palm before choosing independent hand crops.</summary>
    internal static int SelectPalms(ReadOnlySpan<float> candidates, Span<int> selected, float threshold,
        int width, int height)
    {
        int count = 0;
        for (int i = 0; i < candidates.Length / HandGraphs.CandidateStride && count < selected.Length; i++)
        {
            var candidate = candidates.Slice(i * HandGraphs.CandidateStride, HandGraphs.CandidateStride);
            if (!HandTracker.Finite(candidate) || candidate[0] < threshold || candidate[0] > 1) continue;
            if (candidate[3] <= candidate[1] || candidate[4] <= candidate[2]) continue;
            if (!HandGeometry.IsUsable(HandGeometry.FromPalm(candidate), width, height)) continue;
            bool duplicate = false;
            for (int j = 0; j < count; j++)
            {
                var other = candidates.Slice(selected[j] * HandGraphs.CandidateStride, HandGraphs.CandidateStride);
                float intersection = Math.Max(0, Math.Min(candidate[3], other[3]) - Math.Max(candidate[1], other[1])) *
                                     Math.Max(0, Math.Min(candidate[4], other[4]) - Math.Max(candidate[2], other[2]));
                float area = Math.Max(0, candidate[3] - candidate[1]) * Math.Max(0, candidate[4] - candidate[2]);
                float otherArea = Math.Max(0, other[3] - other[1]) * Math.Max(0, other[4] - other[2]);
                float union = area + otherArea - intersection;
                if (union > 0 && intersection / union > .30f) { duplicate = true; break; }
            }
            if (!duplicate) selected[count++] = i;
        }
        return count;
    }
}
