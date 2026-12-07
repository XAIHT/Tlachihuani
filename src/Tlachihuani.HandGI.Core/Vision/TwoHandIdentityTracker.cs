// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (per-frame geometry; diagnostics use the engine logger)
namespace HandGI.Core.Vision;

/// <summary>
/// Assigns two independent observations to the subject's hands. Never derives handedness from
/// screen position: crossed hands keep their anatomical identity. Ambiguity ends the track rather
/// than allowing a sequence to continue with another hand. Pure geometry, independently testable.
/// </summary>
internal sealed class TwoHandIdentityTracker
{
    internal const float MinimumHandednessConfidence = .70f;
    private static readonly int[] PalmLandmarks = [0, 5, 9, 13, 17];
    private static long _nextTrackId;
    private readonly HandObservation _left = new();
    private readonly HandObservation _right = new();

    internal void Reset()
    {
        _left.Clear();
        _right.Clear();
    }

    internal void Lost(long trackId)
    {
        if (_left.TrackId == trackId) _left.Clear();
        if (_right.TrackId == trackId) _right.Clear();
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

        HandObservation? foundLeft = null, foundRight = null;
        bool ambiguousLeft = false, ambiguousRight = false;
        for (int i = 0; i < count; i++)
        {
            var observation = candidates[i];
            if (!observation.HasHand || !HandTracker.Finite(observation.Landmarks)) continue;
            int side = AnatomicalSide(observation.Handedness);
            if (side < 0)
            {
                probe?.Invoke("reject-ambiguous-side", observation.TrackId, observation.Roi, observation, observation.PalmScore);
                continue;
            }
            // A tracked crop can lock onto the other hand while the hands overlap. A confidence
            // flip must never transfer that crop's previous identity to the opposite lane.
            if (observation.TrackId != 0 &&
                ((side == 0 && observation.TrackId == _right.TrackId) ||
                 (side == 1 && observation.TrackId == _left.TrackId)))
            {
                probe?.Invoke("reset-side-flip", observation.TrackId, observation.Roi, observation, observation.PalmScore);
                Reset();
                return;
            }
            for (int j = 0; j < i; j++)
            {
                if (candidates[j].HasHand && SamePhysicalHand(observation, candidates[j]))
                {
                    probe?.Invoke("reset-duplicate-hand", observation.TrackId, observation.Roi, observation, observation.PalmScore);
                    Reset();
                    return; // two crops of one physical hand can never satisfy two lanes
                }
            }
            if (side == 0)
            {
                if (foundLeft is not null) ambiguousLeft = true;
                foundLeft = observation;
            }
            else
            {
                if (foundRight is not null) ambiguousRight = true;
                foundRight = observation;
            }
        }

        if (ambiguousLeft && foundLeft is not null) probe?.Invoke("reject-two-left", foundLeft.TrackId, foundLeft.Roi, foundLeft, foundLeft.PalmScore);
        if (ambiguousRight && foundRight is not null) probe?.Invoke("reject-two-right", foundRight.TrackId, foundRight.Roi, foundRight, foundRight.PalmScore);
        if (!ambiguousLeft && foundLeft is not null) Assign(foundLeft, _left, left, width, height);
        if (!ambiguousRight && foundRight is not null) Assign(foundRight, _right, right, width, height);
        left.CopyTo(_left);
        right.CopyTo(_right);
    }

    private static void Assign(HandObservation source, HandObservation previous, HandObservation output,
        int width, int height)
    {
        source.CopyTo(output);
        var center = Center(source);
        var oldCenter = Center(previous);
        float distance = MathF.Sqrt(MathF.Pow((center.X - oldCenter.X) / width, 2) +
                                    MathF.Pow((center.Y - oldCenter.Y) / height, 2));
        // A hand teleported across the frame is a new track, even when its side agrees. Movement
        // and timing cannot bridge a loss/reacquisition, model reset, or a camera restart.
        float allowance = Math.Max(.18f, Math.Max(previous.Roi.Width / width, previous.Roi.Height / height) * .8f);
        output.TrackId = previous.HasHand && distance <= allowance
            ? previous.TrackId : Interlocked.Increment(ref _nextTrackId);
    }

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
