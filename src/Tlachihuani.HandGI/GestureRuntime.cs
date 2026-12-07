// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame recognition; the coordinator logs completed actions)
namespace HandGI.App;

/// <summary>Both samples belong to this one camera frame. Coordinates precede preview mirroring.</summary>
internal sealed record GestureHandSample(bool Visible, long TrackId, string? Sign, float Confidence, float CenterX, float CenterY)
{
    internal bool LandmarkCorroborated { get; init; }
}
internal sealed record GestureFrame(long Sequence, long TimestampMilliseconds, GestureHandSample Left, GestureHandSample Right,
    bool Mirror = true, bool HandPresenceUncertain = false, long? PreciseTimestamp100ns = null)
{
    internal long Timestamp100ns => PreciseTimestamp100ns ?? checked(TimestampMilliseconds * 10_000);
}
internal enum GestureRuntimeStatus { Idle, WaitingForHands, Holding, Progress, Correct, Ambiguous, Released, Cancelled }
internal sealed record GestureCompletion(Guid Token, Guid GestureId, string Name, GestureDesktopAction Action,
    Guid StateId, string LeftSign, string RightSign, long LeftTrackId, long RightTrackId,
    float MinimumConfidence = GestureRuntime.DefaultMinimumConfidence);
internal sealed record GestureRuntimeResult(GestureRuntimeStatus Status, string Message, Guid? GestureId = null,
    string? GestureName = null, Guid? CurrentStateId = null, int MatchCount = 0, int TotalStages = 0,
    string? ExpectedLeft = null, string? ExpectedRight = null, IReadOnlyList<Guid>? StartedGestureIds = null,
    GestureCompletion? Completion = null, long? RemainingMilliseconds = null, bool OpeningPoseHeld = false);

/// <summary>
/// Pure, camera-independent recognizer. Confirmed stages belong to one timed attempt.
/// Only an outgoing stage can advance. Brief classification gaps can pause a same-track sign hold.
/// </summary>
internal sealed class GestureRuntime
{
    internal const int DwellMilliseconds = 200;
    internal const int ReleaseMilliseconds = 250;
    internal const int MaximumFrameGapMilliseconds = 350;
    internal const float DefaultMinimumConfidence = .55f;
    internal const float MinimumConfidence = .25f;
    private Candidate[] _candidates = [];
    // A passive start can accumulate hand-absence evidence before the attempt clock begins.
    // Such libraries use the full matcher even while idle.
    private HashSet<(string Left, string Right)>? _idleStartPairs;
    private long _lastSequence = -1, _lastTimestamp100ns = -1;
    private double _framePeriod100ns;
    private int _cadenceSamples;
    // A 40 ms classification dropout can land just after a good sample and end just
    // before the next good sample. Either edge can cost up to one camera period.
    private long UnclassifiedBudget100ns => _cadenceSamples < 2 ? 120 * 10_000L :
        (long)Math.Clamp(2 * _framePeriod100ns + 40 * 10_000, 60 * 10_000, 165 * 10_000);
    private GestureFrame? _lastFrame;
    private long? _attemptStartedAt100ns;
    private int _frontierDepth;
    private readonly HashSet<ReleaseCondition> _releasePairs = [];
    private long? _releaseSince100ns;
    internal GestureRuntimeResult LastResult { get; private set; } = new(GestureRuntimeStatus.Idle, "Show the first pair of signs.");

    internal void Configure(IEnumerable<GestureDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var snapshot = definitions.Take(1001).ToArray();
        if (snapshot.Length > 1000) throw new ArgumentException("A gesture library can contain up to 1,000 gestures.", nameof(definitions));
        var ids = new HashSet<Guid>();
        var prepared = new List<Candidate>();
        foreach (var definition in snapshot)
        {
            if (definition is null || definition.Id == Guid.Empty || !ids.Add(definition.Id))
                throw new ArgumentException("Every gesture needs its own identifier.", nameof(definitions));
            if (!definition.Enabled) continue;
            var problem = definition.Sequence?.Validate();
            if (definition.Sequence is null || problem is not null)
                throw new ArgumentException($"{definition.Name}: {problem ?? "The sequence is missing."}", nameof(definitions));
            if (!Enum.IsDefined(definition.Action)) throw new ArgumentException("Choose a supported action.", nameof(definitions));
            var actionProblem = GestureLibrary.ActionProblem(definition.Sequence, definition.Action);
            if (actionProblem is not null) throw new ArgumentException($"{definition.Name}: {actionProblem}", nameof(definitions));
            if (!float.IsFinite(definition.MinimumConfidence) || definition.MinimumConfidence is < MinimumConfidence or > .99f)
                throw new ArgumentException("Set sign confidence between 25% and 99%.", nameof(definitions));
            prepared.Add(new Candidate(definition.Clone()));
        }
        _candidates = prepared.ToArray();
        _idleStartPairs = _candidates.All(candidate => HasSign(candidate.StartState))
            ? _candidates.Select(candidate => (candidate.StartState.LeftSign!, candidate.StartState.RightSign!)).ToHashSet()
            : null;
        Reset();
    }

    internal void Reset(string? reason = null)
    {
        _releasePairs.Clear();
        InterruptObservations(reason);
    }

    internal void InterruptObservations(string? reason)
    {
        ClearCandidates();
        _lastSequence = _lastTimestamp100ns = -1;
        _cadenceSamples = 0;
        _framePeriod100ns = 0;
        _lastFrame = null;
        _releaseSince100ns = null;
        LastResult = new(reason is null ? GestureRuntimeStatus.Idle : GestureRuntimeStatus.Cancelled,
            reason ?? "Show the first pair of signs.");
    }

    internal GestureRuntimeResult Expire(long nowMilliseconds)
    {
        if (nowMilliseconds < 0) return LastResult;
        try { return Expire100ns(checked(nowMilliseconds * 10_000)); }
        catch (OverflowException) { return Cancel("Invalid camera time. Start the gesture again."); }
    }

    internal GestureRuntimeResult Expire100ns(long now100ns)
    {
        if (now100ns < 0 || now100ns < _lastTimestamp100ns) return LastResult;
        if (ExpireCandidates(now100ns)) return TimeOut();
        if (_lastTimestamp100ns >= 0 && now100ns - _lastTimestamp100ns > MaximumFrameGapMilliseconds * 10_000L)
            return Cancel("Camera frames stopped. Start the gesture again.");
        if (_attemptStartedAt100ns.HasValue) return LastResult = Feedback(now100ns, []);
        return LastResult;
    }

    internal GestureRuntimeResult Process(GestureFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        long timestamp;
        try { timestamp = frame.Timestamp100ns; }
        catch (OverflowException) { return Cancel("Invalid camera time. Start the gesture again."); }
        if (frame.TimestampMilliseconds < 0 || timestamp < 0 || timestamp / 10_000 != frame.TimestampMilliseconds ||
            frame.Sequence < 0 || frame.Sequence <= _lastSequence || timestamp <= _lastTimestamp100ns)
            return Cancel("An old camera frame was ignored. Start the gesture again.");
        bool gap = _lastTimestamp100ns >= 0 && timestamp - _lastTimestamp100ns > MaximumFrameGapMilliseconds * 10_000L;
        if (_lastTimestamp100ns >= 0)
        {
            long interval = timestamp - _lastTimestamp100ns;
            if (interval is >= 80_000 and <= 900_000)
            {
                // Adapt to slower delivery as soon as it is observed; smooth the return to
                // faster delivery so a single short interval does not discard a pending hold.
                _framePeriod100ns = _cadenceSamples == 0 ? interval : Math.Max(interval, .75 * _framePeriod100ns + .25 * interval);
                _cadenceSamples = Math.Min(2, _cadenceSamples + 1);
            }
            else if (gap) _cadenceSamples = 0;
        }
        _lastSequence = frame.Sequence;
        _lastTimestamp100ns = timestamp;
        _lastFrame = frame;
        if (ExpireCandidates(timestamp, frame)) return TimeOut();
        if (gap) return Cancel("Tracking paused. Start the gesture again.");

        if (_releasePairs.Count != 0)
        {
            bool uncertainAbsence = frame.HandPresenceUncertain && _releasePairs.Any(pair =>
                pair.Left == GestureHandCondition.NotPresent || pair.Right == GestureHandCondition.NotPresent);
            if (!uncertainAbsence && !_releasePairs.Any(pair => GestureHandCondition.Matches(frame, pair.Left, pair.Right, pair.Confidence)))
            {
                _releaseSince100ns ??= timestamp;
                // A deliberately held, different first stage is itself a release.
                // Count its configured holds now, not after an extra neutral delay.
                bool firstStageReady = ObserveRearmStarts(frame);
                if (firstStageReady || timestamp - _releaseSince100ns >= ReleaseMilliseconds * 10_000L)
                {
                    _releasePairs.Clear();
                    _releaseSince100ns = null;
                    if (!_attemptStartedAt100ns.HasValue)
                    {
                        ClearCandidates();
                        return LastResult = new(GestureRuntimeStatus.Released, "Ready for the next gesture.");
                    }
                    // Continue this frame with the same holds and first-pair clock.
                    // Longer holds must also survive the ordinary 250 ms release.
                }
            }
            else
            {
                _releaseSince100ns = null;
                // Returning to the completed pose before a different start locks
                // is noise, not permission to execute that pose again.
                ClearCandidates();
            }
            if (_releasePairs.Count != 0)
                return LastResult = _attemptStartedAt100ns.HasValue ? Feedback(timestamp, []) :
                    LastResult with { Message = "Relax or change your hands before repeating the gesture.", Completion = null, StartedGestureIds = null, RemainingMilliseconds = null };
        }

        if (!_attemptStartedAt100ns.HasValue && _idleStartPairs is not null && !MayStart(_idleStartPairs, frame))
            return LastResult = IdleFeedback(_candidates.Length == 0 ? null : _candidates[0].StartState, []);

        StartAttempt(frame);
        var started = new List<Guid>();
        var completed = new List<Candidate>();
        var accepted = new List<Candidate>();
        foreach (var candidate in _candidates)
        {
            if (candidate.Eliminated || candidate.Suppressed) continue;
            GestureState? next = null;
            candidate.PendingId = null;
            foreach (var state in candidate.Expected)
            {
                // The initial actual-sign holds begin only once the entire pair first
                // qualifies. After that, every outgoing stage tracks its lanes independently.
                bool pair = Matches(state, frame, candidate.Definition.MinimumConfidence);
                if (!candidate.SignStageAccepted && !candidate.FirstPairObserved && HasSign(state))
                {
                    if (!pair || !candidate.StartedAt100ns.HasValue) continue;
                    candidate.FirstPairObserved = true;
                }
                if (pair) candidate.PendingId = state.Id;
                if (candidate.Observe(state, frame, UnclassifiedBudget100ns) && pair) { next = state; break; }
            }
            if (next is null) continue;
            if (!candidate.SignStageAccepted && HasSign(next))
            {
                candidate.SignStageAccepted = true;
                started.Add(candidate.Definition.Id);
                // Untimed preparation can precede the first actual sign. Only its first
                // confirmation may enter this wait, even when a graph loops through it.
                if (!next.IsFinish && candidate.Definition.Sequence.WaitWhileOpeningPoseHeld)
                    candidate.BeginOpeningWait(next, frame);
            }
            candidate.CurrentId = next.Id;
            candidate.ClearPending();
            candidate.MatchCount++;
            // Passive preparation before the first actual sign is not a timed stage.
            if (candidate.SignStageAccepted) candidate.Depth++;
            accepted.Add(candidate);
            if (next.IsFinish && candidate.SignStageAccepted) completed.Add(candidate);
        }

        int acceptedDepth = accepted.Count == 0 ? 0 : accepted.Max(candidate => candidate.Depth);
        if (acceptedDepth > _frontierDepth)
        {
            _frontierDepth = acceptedDepth;
            long sharedStart = accepted.Where(candidate => candidate.Depth == acceptedDepth && candidate.StartedAt100ns.HasValue)
                .Min(candidate => candidate.StartedAt100ns!.Value);
            foreach (var candidate in _candidates.Where(candidate => !candidate.Eliminated))
            {
                bool agrees = candidate.Depth == acceptedDepth && candidate.CurrentId is Guid id &&
                    Matches(candidate.States[id], frame, MinimumConfidence);
                // A stricter-confidence candidate can still be holding the shared stage.
                // Only advancing a new frontier prunes; late catch-up cannot undo it.
                if (!agrees && candidate.Depth == acceptedDepth - 1)
                    agrees = candidate.Expected.Any(state => Matches(state, frame, MinimumConfidence));
                if (!agrees) candidate.Eliminate();
                else candidate.StartedAt100ns ??= sharedStart;
            }
        }
        completed.RemoveAll(candidate => candidate.Eliminated);
        if (completed.Count > 1)
        {
            foreach (var candidate in completed) Latch(candidate, candidate.States[candidate.CurrentId!.Value]);
            ClearCandidates();
            return LastResult = new(GestureRuntimeStatus.Ambiguous,
                "This sequence matches more than one gesture. Change or disable the overlapping gestures; no action was performed.", StartedGestureIds: started);
        }
        if (completed.Count == 1)
        {
            var winner = completed[0];
            var finish = winner.States[winner.CurrentId!.Value];
            var pendingFinishes = _candidates.Where(other => other != winner && !other.Eliminated && !other.Suppressed &&
                other.PendingId is Guid id && other.States[id].IsFinish &&
                Matches(other.States[id], frame, other.Definition.MinimumConfidence)).ToArray();
            if (pendingFinishes.Length != 0)
            {
                Latch(winner, finish);
                foreach (var other in pendingFinishes) Latch(other, other.States[other.PendingId!.Value]);
                ClearCandidates();
                return LastResult = new(GestureRuntimeStatus.Ambiguous,
                    "More than one gesture can finish with these hands. Change or disable the overlapping definitions; no action was performed.", StartedGestureIds: started);
            }
            bool isPrefix = _candidates.Any(other => other != winner && !other.Eliminated && !other.Suppressed &&
                ((other.Depth == winner.Depth && other.CurrentId is Guid current && !other.States[current].IsFinish && Matches(other.States[current], frame, MinimumConfidence)) ||
                 (other.Depth == winner.Depth - 1 && other.Expected.Any(state => !state.IsFinish && Matches(state, frame, MinimumConfidence)))));
            if (isPrefix)
            {
                winner.Suppressed = true;
                return LastResult = Describe(winner, GestureRuntimeStatus.Ambiguous,
                    "This finish also starts a longer gesture. Continue the longer sequence, or change the overlapping definitions.", started, timestamp);
            }
            var completion = new GestureCompletion(Guid.NewGuid(), winner.Definition.Id, winner.Definition.Name,
                winner.Definition.Action, finish.Id, finish.LeftSign!, finish.RightSign!,
                GestureHandCondition.IsSign(finish.LeftSign) ? frame.Left.TrackId : 0,
                GestureHandCondition.IsSign(finish.RightSign) ? frame.Right.TrackId : 0,
                winner.Definition.MinimumConfidence);
            Latch(winner, finish);
            var result = Describe(winner, GestureRuntimeStatus.Correct, "READY — your gesture is correct!", started, timestamp) with { Completion = completion };
            ClearCandidates();
            return LastResult = result;
        }
        return LastResult = Feedback(timestamp, started);
    }

    private bool ObserveRearmStarts(GestureFrame frame)
    {
        StartAttempt(frame);
        bool ready = false;
        foreach (var candidate in _candidates)
        {
            if (candidate.Eliminated || candidate.Suppressed) continue;
            var state = candidate.States[candidate.Definition.Sequence.StartStateId!.Value];
            // Absence/indifference alone still requires the normal neutral release.
            if (!HasSign(state)) continue;
            bool pair = Matches(state, frame, candidate.Definition.MinimumConfidence);
            if (!candidate.FirstPairObserved)
            {
                if (!pair || !candidate.StartedAt100ns.HasValue) continue;
                candidate.FirstPairObserved = true;
            }
            candidate.PendingId = pair ? state.Id : null;
            if (candidate.Observe(state, frame, UnclassifiedBudget100ns) && pair) ready = true;
        }
        return ready;
    }

    // A negative lookup rules out every root. A positive lookup leaves the actual per-gesture
    // confidence, distinct-track test and hold times to the existing matcher.
    private static bool MayStart(HashSet<(string Left, string Right)> starts, GestureFrame frame)
    {
        if (frame.Left is null || frame.Right is null) return false;
        string? left = ObservedCondition(frame.Left, frame.HandPresenceUncertain);
        string? right = ObservedCondition(frame.Right, frame.HandPresenceUncertain);
        return (left is not null && starts.Contains((left, GestureHandCondition.Indifferent))) ||
            (right is not null && starts.Contains((GestureHandCondition.Indifferent, right))) ||
            (left is not null && right is not null && starts.Contains((left, right)));
    }

    private static string? ObservedCondition(GestureHandSample hand, bool uncertain)
    {
        if (!hand.Visible) return uncertain ? null : GestureHandCondition.NotPresent;
        return ValidTrack(hand) && hand.Confidence is >= MinimumConfidence and <= 1 && GestureHandCondition.IsSign(hand.Sign)
            ? hand.Sign : null;
    }

    private void StartAttempt(GestureFrame frame)
    {
        // An unconfirmed glimpse must not choose the root. Each eligible root gets a
        // fixed first-pair clock; the first confirmed stage freezes the shared cohort.
        if (_frontierDepth > 0) return;
        foreach (var candidate in _candidates.Where(candidate => !candidate.Eliminated && !candidate.StartedAt100ns.HasValue))
        {
            if (candidate.Expected.Any(state => HasSign(state) && Matches(state, frame, candidate.Definition.MinimumConfidence)))
            {
                candidate.StartedAt100ns = frame.Timestamp100ns;
                _attemptStartedAt100ns ??= frame.Timestamp100ns;
            }
        }
    }

    // The first actual pair anchors each candidate, including its initial hold.
    // Optional opening waits exclude only intervals supported by that same locked pose.
    // A timed-out or pruned definition cannot start anew inside someone else's attempt.
    private bool ExpireCandidates(long now, GestureFrame? frame = null)
    {
        if (!_attemptStartedAt100ns.HasValue) return false;
        foreach (var candidate in _candidates.Where(candidate => !candidate.Eliminated))
        {
            if (candidate.StartedAt100ns is not long start) continue;
            if (candidate.OpeningPoseHeld && frame is not null) candidate.UpdateOpeningWait(frame);
            if (candidate.Elapsed100ns(now, start) >= Duration100ns(candidate))
                candidate.Eliminate();
        }
        return !_candidates.Any(candidate => !candidate.Eliminated && !candidate.Suppressed && candidate.StartedAt100ns.HasValue);
    }
    private GestureRuntimeResult TimeOut()
    {
        ClearCandidates();
        return LastResult = new(GestureRuntimeStatus.Cancelled, "Time ran out. Start the gesture again.", RemainingMilliseconds: 0);
    }
    private GestureRuntimeResult Feedback(long now, IReadOnlyList<Guid> started)
    {
        var leading = _candidates.Where(candidate => !candidate.Eliminated && !candidate.Suppressed &&
                (candidate.CurrentId.HasValue || candidate.PendingId.HasValue || candidate.StartedAt100ns.HasValue))
            .OrderByDescending(candidate => candidate.Depth).ThenByDescending(candidate => candidate.MatchCount)
            .ThenByDescending(candidate => candidate.PendingId.HasValue).FirstOrDefault();
        if (leading is not null)
            return Describe(leading, leading.PendingId.HasValue ? GestureRuntimeStatus.Holding :
                leading.CurrentId.HasValue ? GestureRuntimeStatus.Progress : GestureRuntimeStatus.Idle,
                leading.PendingId.HasValue ? "Correct hand conditions — hold briefly." :
                leading.OpeningPoseHeld ? "Opening pose locked. Change to the next stage when ready." :
                leading.CurrentId.HasValue ? "Stage locked. Show the next stage; other signs are ignored." : "The timer is running. Show the first stage again.", started, now);
        return IdleFeedback(_candidates.FirstOrDefault(candidate => !candidate.Eliminated)?.StartState, started);
    }

    private GestureRuntimeResult IdleFeedback(GestureState? firstState, IReadOnlyList<Guid> started)
    {
        return new(firstState is not null && _lastFrame is not null && !RequiredTracksVisible(firstState, _lastFrame) ? GestureRuntimeStatus.WaitingForHands : GestureRuntimeStatus.Idle,
            "Show the first stage. Follow each hand's sign or condition.", ExpectedLeft: firstState?.LeftSign, ExpectedRight: firstState?.RightSign, StartedGestureIds: started);
    }

    internal static bool ValidTrack(GestureHandSample hand) => hand is not null && hand.Visible && hand.TrackId > 0 &&
        float.IsFinite(hand.CenterX) && float.IsFinite(hand.CenterY) && hand.CenterX is >= 0 and <= 1 && hand.CenterY is >= 0 and <= 1;
    internal static (string Left, string Right)? RecognizedPair(GestureFrame frame, float minimumConfidence = DefaultMinimumConfidence) =>
        float.IsFinite(minimumConfidence) && minimumConfidence is >= MinimumConfidence and <= .99f &&
        ValidTrack(frame.Left) && ValidTrack(frame.Right) && frame.Left.TrackId != frame.Right.TrackId &&
        float.IsFinite(frame.Left.Confidence) && float.IsFinite(frame.Right.Confidence) &&
        frame.Left.Confidence >= minimumConfidence && frame.Left.Confidence <= 1 && frame.Right.Confidence >= minimumConfidence && frame.Right.Confidence <= 1 &&
        frame.Left.Sign is not null && frame.Right.Sign is not null &&
        GestureStateMachine.Signs.Contains(frame.Left.Sign) && GestureStateMachine.Signs.Contains(frame.Right.Sign)
            ? (frame.Left.Sign, frame.Right.Sign) : null;

    private GestureRuntimeResult Cancel(string message)
    {
        ClearCandidates();
        // A camera hiccup must not erase a completed-pose release latch.
        return LastResult = new(GestureRuntimeStatus.Cancelled, message);
    }
    private void ClearCandidates()
    {
        foreach (var candidate in _candidates) candidate.Clear();
        _attemptStartedAt100ns = null;
        _frontierDepth = 0;
    }
    private void Latch(Candidate candidate, GestureState state)
        => _releasePairs.Add(new(state.LeftSign!, state.RightSign!, candidate.Definition.MinimumConfidence));
    private sealed record ReleaseCondition(string Left, string Right, float Confidence);
    private static long Duration100ns(Candidate candidate) => (long)Math.Ceiling(candidate.Definition.Sequence.TimeWindowSeconds * 10_000_000d);
    private static bool HasSign(GestureState state) => GestureHandCondition.IsSign(state.LeftSign) || GestureHandCondition.IsSign(state.RightSign);
    private static bool Matches(GestureState state, GestureFrame frame, float confidence)
        => GestureHandCondition.Matches(frame, state.LeftSign, state.RightSign, confidence);
    private static bool RequiredTracksVisible(GestureState state, GestureFrame frame) =>
        (!GestureHandCondition.IsSign(state.LeftSign) || ValidTrack(frame.Left)) &&
        (!GestureHandCondition.IsSign(state.RightSign) || ValidTrack(frame.Right)) &&
        (!GestureHandCondition.IsSign(state.LeftSign) || !GestureHandCondition.IsSign(state.RightSign) || frame.Left.TrackId != frame.Right.TrackId);
    private static GestureRuntimeResult Describe(Candidate candidate, GestureRuntimeStatus status, string message, IReadOnlyList<Guid> started, long now)
    {
        var current = candidate.CurrentId is Guid id ? candidate.States[id] : null;
        var expected = candidate.PendingId is Guid pending ? candidate.States[pending] :
            current is null ? candidate.States[candidate.Definition.Sequence.StartStateId!.Value] :
            current.IsFinish ? current : candidate.Next[current.Id].FirstOrDefault() ?? current;
        long? remaining = candidate.StartedAt100ns is long start
            ? Math.Max(0, (long)Math.Ceiling((Duration100ns(candidate) - candidate.Elapsed100ns(now, start)) / 10_000d)) : null;
        return new(status, message, candidate.Definition.Id, candidate.Definition.Name, current?.Id, candidate.MatchCount,
            candidate.States.Count, expected.LeftSign, expected.RightSign, started, RemainingMilliseconds: remaining,
            OpeningPoseHeld: candidate.OpeningPoseHeld);
    }
    private sealed class Candidate
    {
        internal GestureDefinition Definition { get; }
        internal Dictionary<Guid, GestureState> States { get; }
        internal Dictionary<Guid, GestureState[]> Next { get; }
        internal Guid? CurrentId, PendingId;
        internal long? StartedAt100ns;
        internal int MatchCount, Depth;
        internal bool Suppressed, SignStageAccepted, FirstPairObserved, Eliminated;
        private readonly Dictionary<Guid, StageHold> _holds = [];
        private readonly GestureState[] _start;
        private long? _lastOpening100ns;
        private long _heldOpening100ns, _openingLeftTrack, _openingRightTrack;
        internal bool OpeningPoseHeld => _lastOpening100ns.HasValue;
        internal GestureState StartState => _start[0];
        internal GestureState[] Expected => CurrentId is Guid id ? Next[id] : _start;
        internal Candidate(GestureDefinition definition)
        {
            Definition = definition;
            States = definition.Sequence.States.ToDictionary(state => state.Id);
            _start = [States[definition.Sequence.StartStateId!.Value]];
            var edges = States.Keys.ToDictionary(id => id, _ => new List<GestureState>());
            foreach (var edge in definition.Sequence.Transitions) edges[edge.From].Add(States[edge.To]);
            Next = edges.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray());
        }
        internal bool Observe(GestureState state, GestureFrame frame, long unclassifiedBudget)
        {
            if (!_holds.TryGetValue(state.Id, out var hold)) _holds[state.Id] = hold = new StageHold();
            return hold.Update(state, frame, Definition.MinimumConfidence, unclassifiedBudget);
        }
        internal void BeginOpeningWait(GestureState opening, GestureFrame frame)
        {
            _lastOpening100ns = frame.Timestamp100ns;
            _openingLeftTrack = GestureHandCondition.IsSign(opening.LeftSign) ? frame.Left.TrackId : 0;
            _openingRightTrack = GestureHandCondition.IsSign(opening.RightSign) ? frame.Right.TrackId : 0;
        }
        internal void UpdateOpeningWait(GestureFrame frame)
        {
            long previous = _lastOpening100ns!.Value;
            long interval = frame.Timestamp100ns - previous;
            // While waiting, the currently locked state is the opening sign. Its outgoing
            // conditions are distinct, so they cannot advance without ending this wait.
            if (interval > MaximumFrameGapMilliseconds * 10_000L || !Matches(States[CurrentId!.Value], frame, Definition.MinimumConfidence) ||
                (_openingLeftTrack != 0 && _openingLeftTrack != frame.Left.TrackId) ||
                (_openingRightTrack != 0 && _openingRightTrack != frame.Right.TrackId))
            {
                // Charge the interval leading into departure/uncertainty. This attempt can
                // never enter the opening wait again, even if a cycle revisits the start.
                _lastOpening100ns = null;
                return;
            }
            _heldOpening100ns += interval;
            _lastOpening100ns = frame.Timestamp100ns;
        }
        internal long Elapsed100ns(long now, long start)
        {
            // No-frame UI polls leave the display at the last confirmed observation.
            // The next real observation either confirms the interval or charges it in full.
            long observed = _lastOpening100ns is long last && now - last <= MaximumFrameGapMilliseconds * 10_000L ? last : now;
            return observed - start - _heldOpening100ns;
        }
        internal void ClearPending() { PendingId = null; _holds.Clear(); }
        internal void Eliminate() { Eliminated = true; ClearPending(); }
        internal void Clear()
        {
            CurrentId = null; ClearPending(); StartedAt100ns = null;
            _heldOpening100ns = 0; _lastOpening100ns = null;
            MatchCount = Depth = 0; Suppressed = SignStageAccepted = FirstPairObserved = Eliminated = false;
        }
    }
    private sealed class StageHold
    {
        private readonly LaneHold _left = new(), _right = new();
        internal bool Update(GestureState state, GestureFrame frame, float confidence, long unclassifiedBudget)
        {
            bool distinct = !GestureHandCondition.IsSign(state.LeftSign) || !GestureHandCondition.IsSign(state.RightSign) ||
                frame.Left.TrackId != frame.Right.TrackId;
            bool leftReady = _left.Update(state.LeftSign, state.LeftHoldMilliseconds, frame.Left, confidence,
                distinct && (!frame.HandPresenceUncertain || state.LeftSign != GestureHandCondition.NotPresent), frame.Timestamp100ns, unclassifiedBudget);
            bool rightReady = _right.Update(state.RightSign, state.RightHoldMilliseconds, frame.Right, confidence,
                distinct && (!frame.HandPresenceUncertain || state.RightSign != GestureHandCondition.NotPresent), frame.Timestamp100ns, unclassifiedBudget);
            return leftReady && rightReady;
        }
    }
    private sealed class LaneHold
    {
        // One missing decision at 20 FPS separates the neighboring decisions by about 100 ms.
        // An acquired pose can also dip just below its threshold. Its contribution falls
        // linearly to zero over two percentage points. Only a full-strength sample can lock.
        private const long MaximumBorderlineTime100ns = 200 * 10_000L;
        private const float ContinuationMargin = .02f;
        private enum Evidence { None, Unclassified, Borderline, Match }
        private Evidence _previous;
        private long _track, _lastTime100ns, _unclassified100ns, _borderline100ns;
        private double _previousWeight, _supported100ns;

        internal bool Update(string? condition, int milliseconds, GestureHandSample hand, float confidence, bool eligible, long now, long unclassifiedBudget)
        {
            bool matches = eligible && GestureHandCondition.Matches(hand, condition, confidence);
            if (condition == GestureHandCondition.Indifferent) return matches;
            long required100ns = milliseconds * 10_000L;
            bool namedSign = GestureHandCondition.IsSign(condition);
            long track = namedSign ? hand.TrackId : 0;
            Evidence current = Evidence.Match;
            double weight = 1;
            if (!matches)
            {
                if (_previous == Evidence.None || !eligible || !namedSign || !ValidTrack(hand) || track != _track ||
                    hand.Confidence is not (>= 0 and <= 1) || (hand.Sign is not null && hand.Confidence >= confidence))
                {
                    _previous = Evidence.None;
                    return false;
                }
                bool borderline = hand.Sign == condition && hand.Confidence > confidence - ContinuationMargin;
                current = borderline ? Evidence.Borderline : Evidence.Unclassified;
                weight = borderline ? Math.Clamp(1d - ((double)confidence - hand.Confidence) / ContinuationMargin, 0, 1) : 0;
            }

            if (_previous != Evidence.None && track == _track)
            {
                long elapsed = now - _lastTime100ns;
                if (_previous == Evidence.Unclassified || current == Evidence.Unclassified)
                    _unclassified100ns += elapsed; // Neither interval bordering a missing observation is positive evidence.
                else
                {
                    if (_previous == Evidence.Borderline || current == Evidence.Borderline) _borderline100ns += elapsed;
                    _supported100ns += elapsed * ((_previousWeight + weight) / 2);
                }
                // Bound total interruptions per lane/hold, even if alternating noise never
                // produces one long gap. A fresh qualifying sample can start over immediately.
                if (_unclassified100ns > Math.Min(required100ns, unclassifiedBudget) ||
                    _borderline100ns > Math.Min(required100ns, MaximumBorderlineTime100ns)) _previous = Evidence.None;
            }
            if (_previous == Evidence.None || track != _track)
            {
                if (!matches) return false;
                _supported100ns = 0;
                _unclassified100ns = 0;
                _borderline100ns = 0;
                _track = track;
            }
            _previous = current;
            _previousWeight = weight;
            _lastTime100ns = now;
            return matches && _supported100ns >= required100ns;
        }
    }
}
