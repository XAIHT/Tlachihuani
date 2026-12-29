// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame recognition; the coordinator logs completed actions)
using HandFrame = HandGI.Core.Engine.HandFrame;

namespace HandGI.App;

/// <summary>Both samples belong to this one camera frame. Coordinates precede preview mirroring.</summary>
internal sealed record GestureHandSample(bool Visible, long TrackId, string? Sign, float Confidence, float CenterX, float CenterY)
{
    internal bool LandmarkCorroborated { get; init; }
    /// <summary>The landmarks alone show an open hand (every digit straight).</summary>
    internal bool OpenShape { get; init; }
    /// <summary>The landmarks alone show the four fingers folded (a fist, or a thumb sign).</summary>
    internal bool FistShape { get; init; }
    /// <summary>Whether the fingers point up in camera pixels. Null if no angle was measured.</summary>
    internal bool? Upright { get; init; }
    /// <summary>The joints and the hand's side show its back to the camera; neither this nor PalmFacing: edge-on or unknown.</summary>
    internal bool BackFacing { get; init; }
    /// <summary>The joints and the hand's side show its palm to the camera.</summary>
    internal bool PalmFacing { get; init; }
    /// <summary>The classifier's strongest named sign ignoring "None", and its raw score.</summary>
    internal string? NamedSign { get; init; }
    internal float NamedScore { get; init; }
    /// <summary>Thumb tip to index fingertip over the hand's length, from the joints; NaN when it cannot be measured.</summary>
    internal float PinchRatio { get; init; } = float.NaN;
    /// <summary>The joints show a closed claw (Claw closed). Claw signs never come from the classifier.</summary>
    internal bool ClawClosed { get; init; }
    /// <summary>The joints show an open claw (Claw open).</summary>
    internal bool ClawOpen { get; init; }
    /// <summary>Weaker evidence that keeps a held closed claw (hysteresis); it never starts one.</summary>
    internal bool ClawClosedHeld { get; init; }
    /// <summary>Weaker evidence that keeps a held open claw (hysteresis); it never starts one.</summary>
    internal bool ClawOpenHeld { get; init; }
    /// <summary>The window corner the joints show this hand framing (the four Hand Frame signs); None without a frame.</summary>
    internal global::HandGI.Core.Vision.WindowCorner Corner { get; init; }
    /// <summary>Weaker evidence that keeps a held hand frame (hysteresis); it never starts one.</summary>
    internal global::HandGI.Core.Vision.WindowCorner CornerHeld { get; init; }
    /// <summary>The joints show a straight index finger over folded ones: no fist and no thumb sign.</summary>
    internal bool Framing { get; init; }
    /// <summary>The joints of a hand frame are out of the picture: neither holding nor letting go.</summary>
    internal bool CornerUnsure { get; init; }
    /// <summary>Optional lock contacts in the original camera frame, before preview mirroring.</summary>
    internal (float X, float Y)? ClawPoint { get; init; }
    internal (float X, float Y)? CornerPoint { get; init; }
    /// <summary>How far the hand can move before the camera stops seeing a held hand frame; null when unmeasured.</summary>
    internal global::HandGI.Core.Vision.FrameRoom? CornerRoom { get; init; }
    /// <summary>How far the hand can move before the camera stops seeing a held claw (camera coordinates); null when unmeasured.</summary>
    internal global::HandGI.Core.Vision.FrameRoom? ClawRoom { get; init; }
    /// <summary>How far the hand can move before any of its joints leaves the picture; null when unmeasured.</summary>
    internal global::HandGI.Core.Vision.FrameRoom? HandRoom { get; init; }
    /// <summary>A tracked hand whose picture is too unclear to start a sign: it cannot prove that a held sign ended.</summary>
    internal bool Unclear { get; init; }
    internal bool PossiblePalmDown { get; init; }
}
internal sealed record GestureFrame(long Sequence, long TimestampMilliseconds, GestureHandSample Left, GestureHandSample Right,
    bool Mirror = true, bool HandPresenceUncertain = false, long? PreciseTimestamp100ns = null)
{
    internal long Timestamp100ns => PreciseTimestamp100ns ?? checked(TimestampMilliseconds * 10_000);
}
internal enum GestureRuntimeStatus { Idle, WaitingForHands, Holding, Progress, Correct, Ambiguous, Released, Cancelled }
internal sealed record GestureCompletion(Guid Token, Guid GestureId, string Name, GestureDesktopAction Action,
    Guid StateId, string LeftSign, string RightSign, long LeftTrackId, long RightTrackId,
    float MinimumConfidence = GestureRuntime.DefaultMinimumConfidence, bool LeftLock = false, bool RightLock = false)
{
    /// <summary>A locked finish sign holds what the gesture grabbed until that sign is released.</summary>
    internal bool Holds => LeftLock || RightLock;
    internal GestureModifier LeftModifier { get; init; }
    internal GestureModifier RightModifier { get; init; }
    internal bool HasModifier => LeftModifier != GestureModifier.None || RightModifier != GestureModifier.None;
    internal bool ModifierOnly => HasModifier &&
        !GestureHandCondition.NeedsHand(LeftModifier != GestureModifier.None ? RightSign : LeftSign);
    internal GestureMotionSettings LeftMotion { get; init; } = GestureMotionSettings.Default;
    internal GestureMotionSettings RightMotion { get; init; } = GestureMotionSettings.Default;
}
internal sealed record GestureRuntimeResult(GestureRuntimeStatus Status, string Message, Guid? GestureId = null,
    string? GestureName = null, Guid? CurrentStateId = null, int MatchCount = 0, int TotalStages = 0,
    string? ExpectedLeft = null, string? ExpectedRight = null, IReadOnlyList<Guid>? StartedGestureIds = null,
    GestureCompletion? Completion = null, long? RemainingMilliseconds = null, bool TimerPaused = false, Guid? ExpectedStateId = null);

/// <summary>
/// Pure, camera-independent recognizer. Confirmed stages belong to one timed attempt.
/// Only an outgoing stage can advance. A sign that disappears for less than the gesture's
/// lock time stays locked. Each stage needs lock time + its hold, at least; a completed stage
/// stays parked while held. The timer counts only the moves between signs.
/// Noise rejection (see LaneHold): a lock starts on two consecutive clear samples, it is kept by
/// weaker evidence than it took to start it (hysteresis), and a sign that the hand's own shape
/// contradicts is ignored (GestureHandCondition.Contradicted).
/// Present (a hand in view, any sign) prepares a gesture untimed, like Not present; if that hand
/// leaves for HandAbsenceMilliseconds before the first sign, it must settle in view again.
/// </summary>
internal sealed class GestureRuntime
{
    internal const int DwellMilliseconds = 200;
    /// <summary>Consecutive matching camera frames that start a lock; the lock is dated from the first.</summary>
    internal const int ConfirmFrames = 2;
    /// <summary>A locked sign is kept while it stays the strongest named sign at this share of the confidence.</summary>
    internal const float KeepConfidenceRatio = .5f;
    internal const int ReleaseMilliseconds = 250;
    internal const int MaximumFrameGapMilliseconds = 350;
    internal const float DefaultMinimumConfidence = .55f;
    internal const float MinimumConfidence = .25f;
    /// <summary>
    /// Locked stages survive brief tracking loss. A hand that the next stage needs and that has
    /// really left the camera this long ends that candidate, so a later, unrelated movement can
    /// never finish it. An unassigned (uncertain) hand never counts as absent.
    /// </summary>
    internal const int HandAbsenceMilliseconds = 500;
    /// <summary>The time between two pictures that the configured holds were made for: a camera at 30 pictures a second.</summary>
    private const long UsualPicture100ns = 333_334;
    private const long MaximumPictureCredit100ns = 1_000_000;
    /// <summary>
    /// The processor or a small graphics chip does the work, so pictures come slower than the camera takes them. A sign
    /// was shown before its first picture and after its last one: what each gap exceeds 1/30 s then counts as held, and
    /// a sign still needs two pictures. Off, or at 30 pictures a second, the timing is exactly the configured one.
    /// The shorter of the last two gaps decides, so one hiccup adds nothing.
    /// </summary>
    internal bool CountsSlowPictures { get; set; }
    private long _lastGap100ns, _pictureCredit100ns;
    private Candidate[] _candidates = [];
    private Candidate[]? _beforeModifier;
    private GestureCompletion? _heldKey;

    // A modifier-only finish normally latches its entire pair, including
    // Indifferent. While the key is down, listen only for matching Tab
    // gestures requiring the free hand. Never run unrelated desktop actions.
    internal void FollowModifier(GestureCompletion? active)
    {
        if (active?.Token == _heldKey?.Token) return;
        ClearCandidates();
        _releaseSince100ns = null;
        if (_beforeModifier is not null)
        {
            _candidates = _beforeModifier;
            _beforeModifier = null;
            // Keep the free hand's last Tab latched across key-up. In particular,
            // releasing Alt while the other hand stays posed cannot issue a
            // fresh standalone shortcut or reopen the application switcher.
            // A dropped key or an interrupted hold must not immediately
            // reacquire from the same static pose.
            if (_heldKey is { } old)
                _releasePairs.Add(new(old.LeftSign, old.RightSign, old.LeftMotion.Confidence(old.MinimumConfidence),
                    old.RightMotion.Confidence(old.MinimumConfidence), old.LeftMotion, old.RightMotion));
        }
        _heldKey = active;
        if (active is null) return;
        bool left = active.LeftModifier != GestureModifier.None;
        _beforeModifier = _candidates;
        _candidates = _candidates.Where(c => c.Definition.Action == active.Action &&
            c.States.Values.Any(state => state.IsFinish &&
                GestureHandCondition.NeedsHand(left ? state.RightSign : state.LeftSign) &&
                (left ? state.RightModifier : state.LeftModifier) == GestureModifier.None)).ToArray();
        if (active.ModifierOnly) _releasePairs.Clear();
    }
    // A passive start can accumulate hand-absence evidence before the attempt clock begins.
    // Such libraries use the full matcher even while idle. So do starts that ask for Present:
    // a hand in view with any sign cannot be looked up by its sign.
    private HashSet<(string Left, string Right)>? _idleStartPairs;
    private long _lastSequence = -1, _lastTimestamp100ns = -1;
    private GestureFrame? _lastFrame;
    private long? _attemptStartedAt100ns;
    private int _frontierDepth;
    private readonly List<ReleaseCondition> _releasePairs = [];
    private long? _releaseSince100ns;
    private long? _leftAbsentSince100ns, _rightAbsentSince100ns;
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
        _beforeModifier = null;
        _heldKey = null;
        _candidates = prepared.ToArray();
        // Claws and hand frames come from the joints, not the classifier's named sign, so a lookup by that sign cannot find them.
        _idleStartPairs = _candidates.All(candidate => HasSign(candidate.StartState) && !AsksPresence(candidate.StartState) &&
                !GestureHandCondition.IsJointSign(candidate.StartState.LeftSign) && !GestureHandCondition.IsJointSign(candidate.StartState.RightSign))
            ? _candidates.Select(candidate => (candidate.StartState.LeftSign!, candidate.StartState.RightSign!)).ToHashSet()
            : null;
        Reset();
    }

    internal void Reset(string? reason = null)
    {
        FollowModifier(null);
        _releasePairs.Clear();
        InterruptObservations(reason);
    }

    internal void InterruptObservations(string? reason)
    {
        FollowModifier(null);
        ClearCandidates();
        _lastSequence = _lastTimestamp100ns = -1;
        _lastFrame = null;
        _releaseSince100ns = null;
        _leftAbsentSince100ns = _rightAbsentSince100ns = null;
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
        long sincePrevious100ns = _lastTimestamp100ns >= 0 && !gap ? timestamp - _lastTimestamp100ns : 0;
        _pictureCredit100ns = CountsSlowPictures
            ? Math.Clamp(Math.Min(sincePrevious100ns, _lastGap100ns) - UsualPicture100ns, 0, MaximumPictureCredit100ns) : 0;
        _lastGap100ns = sincePrevious100ns;
        _lastSequence = frame.Sequence;
        _lastTimestamp100ns = timestamp;
        _lastFrame = frame;
        if (ExpireCandidates(timestamp)) return TimeOut();
        if (gap) return Cancel("Tracking paused. Start the gesture again.");
        TrackAbsence(frame, timestamp);
        ForgetDepartedPresence(timestamp);
        if (_attemptStartedAt100ns.HasValue && AbandonDepartedCandidates(timestamp))
            return Cancel("Your hand left the camera. Start the gesture again.");

        if (_releasePairs.Count != 0)
        {
            // An unassigned hand can neither prove absence nor deny presence, so it releases nothing.
            bool uncertainAbsence = frame.HandPresenceUncertain && _releasePairs.Any(pair =>
                pair.Left is GestureHandCondition.NotPresent or GestureHandCondition.Present ||
                pair.Right is GestureHandCondition.NotPresent or GestureHandCondition.Present);
            if (!uncertainAbsence && !_releasePairs.Any(pair => pair.StillHeld(frame)))
            {
                // A moving, edge-on palm often alternates with an apparent
                // open claw. Suspend only the rearm clock. A deliberate
                // different start may still lock through ObserveRearmStarts.
                if (_releasePairs.Any(pair => pair.PalmUncertain(frame))) _releaseSince100ns = null;
                else _releaseSince100ns ??= timestamp;
                // A deliberately held, different first stage is itself a release.
                // Count its configured holds now, not after an extra neutral delay.
                bool released = _releaseSince100ns is long since && timestamp - since >= ReleaseMilliseconds * 10_000L;
                bool firstStageReady = ObserveRearmStarts(frame, released);
                if (firstStageReady || released)
                {
                    _releasePairs.Clear();
                    _releaseSince100ns = null;
                    if (!_attemptStartedAt100ns.HasValue)
                    {
                        // Only passive Present evidence can exist here. Keep it for the next
                        // frame. Returning to the old finish before release clears it below.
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
            {
                TrackHolding(timestamp);
                return LastResult = _attemptStartedAt100ns.HasValue ? Feedback(timestamp, []) :
                    LastResult with { Message = "Relax or change your hands before repeating the gesture.", Completion = null, StartedGestureIds = null, RemainingMilliseconds = null };
            }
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
            if (!candidate.ConfirmOverlap(frame)) { candidate.Eliminate(); continue; }
            GestureState? next = null;
            candidate.PendingId = null;
            candidate.KeepParked(frame);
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
                // A locked stage is kept, and may finish, on weaker evidence than it took to start.
                bool ready = candidate.Observe(state, frame, _pictureCredit100ns, out bool held);
                if (pair || held) candidate.PendingId = state.Id;
                if (ready) { next = state; break; }
            }
            if (next is null) continue;
            if (!candidate.SignStageAccepted && HasSign(next))
            {
                candidate.SignStageAccepted = true;
                started.Add(candidate.Definition.Id);
            }
            candidate.Accept(next);
            candidate.MatchCount++;
            // Passive preparation before the first actual sign is not a timed stage.
            if (candidate.SignStageAccepted) candidate.Depth++;
            accepted.Add(candidate);
            if (next.IsFinish && candidate.SignStageAccepted) completed.Add(candidate);
        }
        TrackHolding(timestamp);

        int acceptedDepth = accepted.Count == 0 ? 0 : accepted.Max(candidate => candidate.Depth);
        if (acceptedDepth > _frontierDepth)
        {
            _frontierDepth = acceptedDepth;
            long sharedStart = accepted.Where(candidate => candidate.Depth == acceptedDepth && candidate.StartedAt100ns.HasValue)
                .Min(candidate => candidate.StartedAt100ns!.Value);
            foreach (var candidate in _candidates.Where(candidate => !candidate.Eliminated))
            {
                // A candidate that advanced on this very frame agrees with it, even on held evidence.
                bool agrees = candidate.Depth == acceptedDepth && candidate.CurrentId is Guid id &&
                    (accepted.Contains(candidate) || Compatible(candidate.States[id], frame));
                // A stricter-confidence candidate can still be holding the shared sign.
                // Present also matches every sign, but an unfinished preparation cannot
                // join the attempt or inherit its clock just because a hand is visible.
                // Only advancing a new frontier prunes; late catch-up cannot undo it.
                if (!agrees && candidate.Depth == acceptedDepth - 1)
                    agrees = candidate.Expected.Any(state =>
                        (candidate.SignStageAccepted || HasSign(state)) && Compatible(state, frame));
                if (!agrees && acceptedDepth == 1 && candidate.Depth == 0)
                    agrees = candidate.MayShareClawOpening(accepted, frame);
                if (!agrees) candidate.Eliminate();
                else if (!candidate.AwaitingOverlap) candidate.StartedAt100ns ??= sharedStart;
            }
        }
        completed.RemoveAll(candidate => candidate.Eliminated);
        if (completed.Count > 1)
        {
            foreach (var candidate in completed) Latch(candidate, candidate.States[candidate.CurrentId!.Value], frame);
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
                Latch(winner, finish, frame);
                foreach (var other in pendingFinishes) Latch(other, other.States[other.PendingId!.Value], frame);
                ClearCandidates();
                return LastResult = new(GestureRuntimeStatus.Ambiguous,
                    "More than one gesture can finish with these hands. Change or disable the overlapping definitions; no action was performed.", StartedGestureIds: started);
            }
            bool isPrefix = _candidates.Any(other => other != winner && !other.Eliminated && !other.Suppressed &&
                ((other.Depth == winner.Depth && other.CurrentId is Guid current && !other.States[current].IsFinish && Compatible(other.States[current], frame)) ||
                 (other.Depth == winner.Depth - 1 && other.Expected.Any(state => !state.IsFinish && Compatible(state, frame)))));
            if (isPrefix)
            {
                winner.Suppressed = true;
                return LastResult = Describe(winner, GestureRuntimeStatus.Ambiguous,
                    "This finish also starts a longer gesture. Continue the longer sequence, or change the overlapping definitions.", started, timestamp);
            }
            var completion = new GestureCompletion(Guid.NewGuid(), winner.Definition.Id, winner.Definition.Name,
                winner.Definition.Action, finish.Id, finish.LeftSign!, finish.RightSign!,
                GestureHandCondition.NeedsHand(finish.LeftSign) ? frame.Left.TrackId : 0,
                GestureHandCondition.NeedsHand(finish.RightSign) ? frame.Right.TrackId : 0,
                winner.Definition.MinimumConfidence,
                finish.LeftLock && GestureHandCondition.IsSign(finish.LeftSign),
                finish.RightLock && GestureHandCondition.IsSign(finish.RightSign))
                { LeftMotion = finish.LeftMotion, RightMotion = finish.RightMotion,
                    LeftModifier = finish.LeftModifier, RightModifier = finish.RightModifier };
            Latch(winner, finish, frame);
            var result = Describe(winner, GestureRuntimeStatus.Correct, "READY — your gesture is correct!", started, timestamp) with { Completion = completion };
            ClearCandidates();
            return LastResult = result;
        }
        return LastResult = Feedback(timestamp, started);
    }

    private bool ObserveRearmStarts(GestureFrame frame, bool released)
    {
        StartAttempt(frame);
        bool ready = false;
        foreach (var candidate in _candidates)
        {
            if (candidate.Eliminated || candidate.Suppressed) continue;
            var state = candidate.States[candidate.Definition.Sequence.StartStateId!.Value];
            if (!HasSign(state))
            {
                // A hand can settle in view while the previous pose is being released.
                // Do not advance early, reuse this time for a sign, or prefill an absence.
                // If a named root is in flight, the main walk accepts ready stages itself.
                if (AsksPresence(state) && state.LeftSign != GestureHandCondition.NotPresent &&
                    state.RightSign != GestureHandCondition.NotPresent &&
                    candidate.Observe(state, frame, _pictureCredit100ns, out _) &&
                    released && !_attemptStartedAt100ns.HasValue)
                {
                    candidate.Accept(state);
                    candidate.MatchCount++;
                }
                continue;
            }
            bool pair = Matches(state, frame, candidate.Definition.MinimumConfidence);
            if (!candidate.FirstPairObserved)
            {
                if (!pair || !candidate.StartedAt100ns.HasValue) continue;
                candidate.FirstPairObserved = true;
            }
            bool stageReady = candidate.Observe(state, frame, _pictureCredit100ns, out bool held);
            candidate.PendingId = pair || held ? state.Id : null;
            if (stageReady) ready = true;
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

    // The first actual pair anchors each candidate. Time while a sign stays locked — while it
    // locks or after, parked — is never charged; only the moves between signs are.
    // A timed-out or pruned definition cannot start anew inside someone else's attempt.
    private bool ExpireCandidates(long now)
    {
        if (!_attemptStartedAt100ns.HasValue) return false;
        foreach (var candidate in _candidates.Where(candidate => !candidate.Eliminated))
        {
            if (candidate.StartedAt100ns is not long start) continue;
            if (candidate.Elapsed100ns(now, start) >= Duration100ns(candidate))
                candidate.Eliminate();
        }
        return !_candidates.Any(candidate => !candidate.Eliminated && !candidate.Suppressed && candidate.StartedAt100ns.HasValue);
    }
    private void TrackHolding(long now)
    {
        foreach (var candidate in _candidates)
            if (!candidate.Eliminated && !candidate.Suppressed) candidate.TrackHolding(now);
    }
    private void TrackAbsence(GestureFrame frame, long timestamp)
    {
        // An unassigned hand could be either one, so uncertainty restarts both absence clocks.
        bool certain = !frame.HandPresenceUncertain;
        _leftAbsentSince100ns = certain && frame.Left is { Visible: false } ? _leftAbsentSince100ns ?? timestamp : null;
        _rightAbsentSince100ns = certain && frame.Right is { Visible: false } ? _rightAbsentSince100ns ?? timestamp : null;
    }

    // A locked candidate whose every next stage needs a hand that has left the camera cannot
    // finish with this movement. Returns true when no started candidate remains.
    private bool AbandonDepartedCandidates(long now)
    {
        bool leftGone = Gone(_leftAbsentSince100ns, now), rightGone = Gone(_rightAbsentSince100ns, now);
        if (!leftGone && !rightGone) return false;
        bool abandoned = false;
        foreach (var candidate in _candidates)
        {
            if (candidate.Eliminated || candidate.Suppressed || !candidate.SignStageAccepted) continue;
            // A stage that asks for a hand to be out of view stays parked on that absence.
            var current = candidate.CurrentId is Guid id ? candidate.States[id] : null;
            bool left = leftGone && current?.LeftSign != GestureHandCondition.NotPresent;
            bool right = rightGone && current?.RightSign != GestureHandCondition.NotPresent;
            if ((left || right) && candidate.Expected.All(state => (left && GestureHandCondition.NeedsHand(state.LeftSign)) ||
                                                (right && GestureHandCondition.NeedsHand(state.RightSign))))
            {
                candidate.Eliminate();
                abandoned = true;
            }
        }
        return abandoned && !_candidates.Any(candidate => !candidate.Eliminated && !candidate.Suppressed && candidate.StartedAt100ns.HasValue);
    }

    // A passive Present stage only shows that the hand stayed in view before the first sign. When that
    // hand really leaves the camera, the candidate starts over, so the hand must settle in view again.
    private void ForgetDepartedPresence(long now)
    {
        bool leftGone = Gone(_leftAbsentSince100ns, now), rightGone = Gone(_rightAbsentSince100ns, now);
        if (!leftGone && !rightGone) return;
        foreach (var candidate in _candidates)
        {
            if (candidate.Eliminated || candidate.SignStageAccepted || candidate.StartedAt100ns.HasValue ||
                candidate.CurrentId is not Guid id) continue;
            var current = candidate.States[id];
            if ((leftGone && current.LeftSign == GestureHandCondition.Present) ||
                (rightGone && current.RightSign == GestureHandCondition.Present))
                candidate.Clear();
        }
    }
    private static bool Gone(long? since, long now) => since is long start && now - start >= HandAbsenceMilliseconds * 10_000L;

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
                leading.Parked ? "Stage locked. Hold it as long as you like, then show the next stage." :
                leading.CurrentId.HasValue ? "Stage locked. Show the next stage; other signs are ignored." : "The timer is running. Show the first stage again.", started, now);
        return IdleFeedback(_candidates.FirstOrDefault(candidate => !candidate.Eliminated)?.StartState, started);
    }

    private GestureRuntimeResult IdleFeedback(GestureState? firstState, IReadOnlyList<Guid> started)
    {
        return new(firstState is not null && _lastFrame is not null && !RequiredTracksVisible(firstState, _lastFrame) ? GestureRuntimeStatus.WaitingForHands : GestureRuntimeStatus.Idle,
            "Show the first stage. Follow each hand's sign or condition.", ExpectedLeft: firstState?.LeftSign, ExpectedRight: firstState?.RightSign, StartedGestureIds: started, ExpectedStateId: firstState?.Id);
    }

    internal static bool ValidTrack(GestureHandSample hand) => hand is not null && hand.Visible && hand.TrackId > 0 &&
        float.IsFinite(hand.CenterX) && float.IsFinite(hand.CenterY) && hand.CenterX is >= 0 and <= 1 && hand.CenterY is >= 0 and <= 1;
    internal static (string Left, string Right)? RecognizedPair(GestureFrame frame, float minimumConfidence = DefaultMinimumConfidence) =>
        float.IsFinite(minimumConfidence) && minimumConfidence is >= MinimumConfidence and <= .99f &&
        !frame.Left.Unclear && !frame.Right.Unclear &&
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
    private void Latch(Candidate candidate, GestureState state, GestureFrame frame)
    {
        bool tab = GestureLibrary.ModifierFor(candidate.Definition.Action) != GestureModifier.None;
        _releasePairs.Add(new(state.LeftSign!, state.RightSign!,
            state.LeftMotion.Confidence(candidate.Definition.MinimumConfidence), state.RightMotion.Confidence(candidate.Definition.MinimumConfidence),
            tab ? state.LeftMotion : null, tab ? state.RightMotion : null,
            frame.Left.TrackId, frame.Right.TrackId));
    }

    private sealed class ReleaseCondition(string leftSign, string rightSign, float Confidence, float RightConfidence,
        GestureMotionSettings? LeftMotion, GestureMotionSettings? RightMotion, long LeftTrack = 0, long RightTrack = 0)
    {
        internal string Left { get; } = leftSign;
        internal string Right { get; } = rightSign;

        // An unclear picture of the same hand is not evidence that the user let go.
        // This can only suppress repeats. It never grants a completion or holds a key.
        private static bool Unreleased(GestureHandSample hand, string condition, float confidence, long track) =>
            GestureHandCondition.Matches(hand, condition, confidence) ||
            hand is { Unclear: true } && hand.TrackId == track && CanRecover(hand, condition, confidence);

        internal bool PalmUncertain(GestureFrame frame)
        {
            if (LeftMotion is not null || RightMotion is not null) return false;
            if (frame.HandPresenceUncertain && frame.Left is { Visible: false } && frame.Right is { Visible: false })
                return Left == GestureHandCondition.LeftPalmDown || Right == GestureHandCondition.RightPalmDown;
            static bool Possible(GestureHandSample hand, string condition, long track) =>
                hand is { PossiblePalmDown: true, ClawClosed: false, FistShape: false,
                          Framing: false, Corner: global::HandGI.Core.Vision.WindowCorner.None } &&
                ValidTrack(hand) && hand.TrackId == track && (condition switch
                {
                    GestureHandCondition.LeftPalmDown =>
                        hand.Sign is null or HandFrame.LeftTiltedBack or HandFrame.LeftTiltedPalm,
                    GestureHandCondition.RightPalmDown =>
                        hand.Sign is null or HandFrame.RightTiltedBack or HandFrame.RightTiltedPalm,
                    _ => false,
                });
            bool left = Possible(frame.Left, Left, LeftTrack);
            bool right = Possible(frame.Right, Right, RightTrack);
            // A weak second detection blocks a fresh Not present match, but
            // does not establish that the other hand deliberately returned.
            // A clear second hand or a relaxed palm can still prove release.
            if (Left == GestureHandCondition.LeftPalmDown && Right == GestureHandCondition.NotPresent &&
                frame.Right is { Unclear: true } && ValidTrack(frame.Right))
                return left || Unreleased(frame.Left, Left, Confidence, LeftTrack);
            if (Right == GestureHandCondition.RightPalmDown && Left == GestureHandCondition.NotPresent &&
                frame.Left is { Unclear: true } && ValidTrack(frame.Left))
                return right || Unreleased(frame.Right, Right, RightConfidence, RightTrack);
            return left && (right || Unreleased(frame.Right, Right, RightConfidence, RightTrack)) ||
                right && Unreleased(frame.Left, Left, Confidence, LeftTrack);
        }

        internal bool StillHeld(GestureFrame frame)
        {
            if (LeftMotion is null || RightMotion is null)
            {
                if (!Unreleased(frame.Left, Left, Confidence, LeftTrack) ||
                    !Unreleased(frame.Right, Right, RightConfidence, RightTrack) ||
                    GestureHandCondition.NeedsHand(Left) && GestureHandCondition.NeedsHand(Right) &&
                        frame.Left.TrackId == frame.Right.TrackId) return false;
                // A confirmed return before release can have a new tracker ID.
                // A later blurred picture must compare with that confirmation,
                // never with a different hand seen only in an unclear picture.
                if (Left == GestureHandCondition.LeftPalmDown && !frame.Left.Unclear)
                    LeftTrack = frame.Left.TrackId;
                if (Right == GestureHandCondition.RightPalmDown && !frame.Right.Unclear)
                    RightTrack = frame.Right.TrackId;
                return true;
            }
            // A weak reading that sustains a key cannot rearm the same Tab.
            return frame.HandPresenceUncertain ||
                GrabTracker.Keeps(frame.Left, Left, Confidence, (float)(LeftMotion.KeepConfidencePercent / 100)) &&
                GrabTracker.Keeps(frame.Right, Right, RightConfidence, (float)(RightMotion.KeepConfidencePercent / 100));
        }
    }
    private static long Duration100ns(Candidate candidate) => (long)Math.Ceiling(candidate.Definition.Sequence.TimeWindowSeconds * 10_000_000d);
    private static bool HasSign(GestureState state) => GestureHandCondition.IsSign(state.LeftSign) || GestureHandCondition.IsSign(state.RightSign);
    private static bool AsksPresence(GestureState state) =>
        state.LeftSign == GestureHandCondition.Present || state.RightSign == GestureHandCondition.Present;
    // Candidate pruning compares the observed signs only. Each sign's actual
    // confidence is still required to start or complete its own stage.
    private static bool Compatible(GestureState state, GestureFrame frame)
        => GestureHandCondition.Matches(frame, state.LeftSign, state.RightSign, MinimumConfidence);
    private static bool Matches(GestureState state, GestureFrame frame, float confidence)
        => GestureHandCondition.Matches(frame, state.LeftSign, state.RightSign,
            state.LeftMotion.Confidence(confidence), state.RightMotion.Confidence(confidence));
    private static bool RequiredTracksVisible(GestureState state, GestureFrame frame) =>
        (!GestureHandCondition.NeedsHand(state.LeftSign) || ValidTrack(frame.Left)) &&
        (!GestureHandCondition.NeedsHand(state.RightSign) || ValidTrack(frame.Right)) &&
        (!GestureHandCondition.NeedsHand(state.LeftSign) || !GestureHandCondition.NeedsHand(state.RightSign) || frame.Left.TrackId != frame.Right.TrackId);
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
            TimerPaused: candidate.TimerPaused, ExpectedStateId: expected.Id);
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
        private readonly long _lock100ns;
        // The completed stage stays parked while its sign stays locked.
        private StageHold? _park;
        private long _paused100ns, _lastTracked100ns = -1;
        private bool _holding;
        private (GestureState State, long Track, long Time)? _overlap;
        internal bool AwaitingOverlap => _overlap.HasValue;

        // The thumb gap can confirm Claw open one picture before straight fingers
        // turn upright enough for Open hand or Back of the hand. Retain only a
        // matching face on that same hand. This picture earns no sign or hold.
        internal bool MayShareClawOpening(List<Candidate> accepted, GestureFrame frame)
        {
            if (Expected.Length != 1 || Expected[0] is not { IsFinish: false } state) return false;
            bool left = state.RightSign == GestureHandCondition.Indifferent;
            if (!left && state.LeftSign != GestureHandCondition.Indifferent) return false;
            var sign = left ? state.LeftSign : state.RightSign;
            if (sign is not ("Open hand" or GestureHandCondition.BackOfHand)) return false;
            var hand = left ? frame.Left : frame.Right;
            if (!ValidTrack(hand) || hand is not { Sign: null, ClawOpen: true, OpenShape: true, Unclear: false } ||
                hand.BackFacing == hand.PalmFacing || hand.BackFacing != (sign == GestureHandCondition.BackOfHand))
                return false;
            foreach (var winner in accepted)
            {
                if (winner.Depth != 1 || winner.CurrentId is not Guid id) continue;
                var start = winner.States[id];
                if (start.IsFinish || (left ? start.LeftSign : start.RightSign) != GestureHandCondition.ClawOpen ||
                    (left ? start.RightSign : start.LeftSign) != GestureHandCondition.Indifferent) continue;
                _overlap = (state, hand.TrackId, frame.Timestamp100ns);
                return true;
            }
            return false;
        }

        internal bool ConfirmOverlap(GestureFrame frame)
        {
            if (_overlap is not { } pending) return true;
            _overlap = null;
            var hand = pending.State.RightSign == GestureHandCondition.Indifferent ? frame.Left : frame.Right;
            if (frame.Timestamp100ns - pending.Time >= RecoveryLimit100ns ||
                hand is not { ClawOpen: true } || hand.TrackId != pending.Track ||
                !Matches(pending.State, frame, Definition.MinimumConfidence)) return false;
            StartedAt100ns ??= frame.Timestamp100ns;
            return true;
        }

        internal bool Parked => _park is not null && CurrentId is Guid id && _park.Locked(States[id]);
        internal bool TimerPaused => _holding;
        internal GestureState StartState => _start[0];
        internal GestureState[] Expected => CurrentId is Guid id ? Next[id] : _start;
        internal Candidate(GestureDefinition definition)
        {
            Definition = definition;
            _lock100ns = definition.Sequence.LockMilliseconds * 10_000L;
            States = definition.Sequence.States.ToDictionary(state => state.Id);
            _start = [States[definition.Sequence.StartStateId!.Value]];
            var edges = States.Keys.ToDictionary(id => id, _ => new List<GestureState>());
            foreach (var edge in definition.Sequence.Transitions) edges[edge.From].Add(States[edge.To]);
            Next = edges.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray());
        }
        internal bool Observe(GestureState state, GestureFrame frame, long credit100ns, out bool held)
        {
            if (!_holds.TryGetValue(state.Id, out var hold)) _holds[state.Id] = hold = new StageHold();
            return hold.Update(state, frame, Definition.MinimumConfidence, _lock100ns, credit100ns, out held);
        }
        // Keeps the parked stage's lock current, so brief noise never unparks it.
        internal void KeepParked(GestureFrame frame)
        {
            if (_park is not null && CurrentId is Guid id) _park.Update(States[id], frame, Definition.MinimumConfidence, _lock100ns, 0, out _);
        }
        internal void Accept(GestureState next)
        {
            _park = _holds.GetValueOrDefault(next.Id);
            CurrentId = next.Id;
            ClearPending();
        }
        // The timer runs only while no relevant sign is locked: neither the parked stage nor a
        // next stage that is locking. An interval is excused only when both its ends held.
        internal void TrackHolding(long now)
        {
            // A parked preparation must not freeze a running first-sign deadline.
            // A confirmed absence later in the sequence can still park normally.
            bool holding = SignStageAccepted && Parked ||
                Expected.Any(state => _holds.TryGetValue(state.Id, out var hold) && hold.Holding(state));
            if (holding && _holding && StartedAt100ns is long start && _lastTracked100ns >= start)
                _paused100ns += now - _lastTracked100ns;
            _holding = holding;
            _lastTracked100ns = now;
        }
        internal long Elapsed100ns(long now, long start)
        {
            // No-frame UI polls freeze the clock at the last frame that still held a sign.
            // The next real observation either confirms the interval or charges it in full.
            long observed = _holding && _lastTracked100ns >= start && now - _lastTracked100ns <= MaximumFrameGapMilliseconds * 10_000L
                ? _lastTracked100ns : now;
            return observed - start - _paused100ns;
        }
        internal void ClearPending() { PendingId = null; _holds.Clear(); }
        internal void Eliminate() { Eliminated = true; ClearPending(); _park = null; }
        internal void Clear()
        {
            CurrentId = null; ClearPending(); StartedAt100ns = null;
            _overlap = null;
            _park = null; _paused100ns = 0; _lastTracked100ns = -1; _holding = false;
            MatchCount = Depth = 0; Suppressed = SignStageAccepted = FirstPairObserved = Eliminated = false;
        }
    }
    private sealed class StageHold
    {
        private readonly LaneHold _left = new(), _right = new();
        private long lastObservation = -1;
        private bool lastMatch, lastReady;
        // `held`: every lane matches this frame, clearly or on the weaker evidence that keeps a lock.
        internal bool Update(GestureState state, GestureFrame frame, float confidence, long lock100ns, long credit100ns, out bool held)
        {
            // Rearming can pass this same frame to the main walk. It is one observation,
            // never the two consecutive pictures required by a default lock.
            if (lastObservation == frame.Timestamp100ns) { held = lastMatch; return lastReady; }
            lastObservation = frame.Timestamp100ns;
            bool distinct = !GestureHandCondition.NeedsHand(state.LeftSign) || !GestureHandCondition.NeedsHand(state.RightSign) ||
                frame.Left.TrackId != frame.Right.TrackId;
            bool leftReady = _left.Update(state.LeftSign, state.LeftHoldMilliseconds, frame.Left, state.LeftMotion, confidence,
                distinct && (!frame.HandPresenceUncertain || state.LeftSign != GestureHandCondition.NotPresent), frame.Timestamp100ns, lock100ns, credit100ns,
                out bool leftHeld);
            bool rightReady = _right.Update(state.RightSign, state.RightHoldMilliseconds, frame.Right, state.RightMotion, confidence,
                distinct && (!frame.HandPresenceUncertain || state.RightSign != GestureHandCondition.NotPresent), frame.Timestamp100ns, lock100ns, credit100ns,
                out bool rightHeld);
            lastMatch = held = leftHeld && rightHeld;
            return lastReady = leftReady && rightReady;
        }
        // Every hand this stage constrains holds a live lock. Indifferent hands do not count.
        internal bool Locked(GestureState state) =>
            (state.LeftSign != GestureHandCondition.Indifferent || state.RightSign != GestureHandCondition.Indifferent) &&
            (state.LeftSign == GestureHandCondition.Indifferent || _left.Locked) &&
            (state.RightSign == GestureHandCondition.Indifferent || _right.Locked);
        // For the timer: a lane waiting for its confirming sample is already held. A glitch that is
        // never confirmed still costs time, because an interval is excused only when both ends hold.
        internal bool Holding(GestureState state) =>
            (state.LeftSign != GestureHandCondition.Indifferent || state.RightSign != GestureHandCondition.Indifferent) &&
            (state.LeftSign == GestureHandCondition.Indifferent || _left.Holding) &&
            (state.RightSign == GestureHandCondition.Indifferent || _right.Holding);
    }
    private const long RecoveryLimit100ns = 80 * 10_000L;
    private sealed class LaneHold
    {
        // Lock detection: a lock starts on ConfirmFrames consecutive matching samples of one hand
        // and is dated from the first of them, so one glitch frame can never start (or back-date)
        // a stage while a real sign loses no time — as a PLL or a tracker confirms a target.
        // Hysteresis: a locked sign is kept by weaker evidence than it took to start it, as an
        // op-amp Schmitt trigger or Canny's two thresholds: the hand's shape still shows it, or it
        // is still the strongest named sign at half the confidence; never while another sign is
        // clearly shown (GestureHandCondition.Sustains).
        // The lock survives every interruption shorter than the lock time — no sign, another sign,
        // low confidence or a lost hand — measured from the first missing sample to the moment the
        // sign is seen again. At the limit, only an isolated uncertain picture between two
        // clear readings can recover a short inherited lock. A different hand unlocks at once.
        // The lane is ready after lock time + hold, counted from the lock's first sample, on a
        // sample that matches. Holding longer keeps it ready: every hold is an "at least". A sign of
        // a visible hand is also credited with the time that slow pictures stand for (_pictureCredit100ns).
        private long _track, _since100ns, _firstSeen100ns, _firstSeenTrack;
        private long? _missingSince100ns;
        // At 15–30 fps a single uncertain picture outlasts a 25 ms lock. Bound both
        // intervals, and never join two separate runs of intermittent evidence.
        private long _lastClear100ns = -1, _recoverFrom100ns = -1;
        private bool _recovered;
        private int _seen;
        private long _unclearSince = -1, _support, _observations;
        internal bool Locked { get; private set; }
        /// <summary>Locked, or seen and waiting for its confirming sample (held for the timer).</summary>
        internal bool Holding => Locked || _seen > 0;

        internal bool Update(string? condition, int milliseconds, GestureHandSample hand, GestureMotionSettings motion, float confidence, bool eligible,
            long now, long lock100ns, long credit100ns, out bool matched)
        {
            confidence = motion.Confidence(confidence);
            lock100ns = motion.LockTime(lock100ns);
            long tolerance = motion.MissingToleranceMilliseconds < 0 ? lock100ns : (long)motion.MissingToleranceMilliseconds * 10_000;
            matched = eligible && GestureHandCondition.Matches(hand, condition, confidence);
            if (condition == GestureHandCondition.Indifferent) return matched;
            long track = GestureHandCondition.NeedsHand(condition) ? hand.TrackId : 0;
            long previousClear = _lastClear100ns;
            _lastClear100ns = matched ? now : -1;
            if (Locked && track != 0 && ValidTrack(hand) && track != _track) Locked = false;
            if (Locked && _missingSince100ns is long missing && now - missing >= tolerance)
            {
                if (matched && _recoverFrom100ns >= 0 && now - missing < RecoveryLimit100ns)
                {
                    // Resume only on a fresh full-confidence match. Neither interval
                    // touching the uncertain reading can pay for lock time or dwell.
                    _since100ns += now - _recoverFrom100ns;
                    _recovered = true;
                    credit100ns = 0;
                }
                else Locked = false;
            }
            _recoverFrom100ns = -1;
            if (!matched && Locked && eligible && track == _track)
                matched = GestureHandCondition.Sustains(hand, condition, confidence, (float)(motion.KeepConfidencePercent / 100));
            // Bridge only ambiguous observations on the same tracked hand. They never count
            // as matching frames or grant permission to finish a gesture.
            if (!Locked && _seen > 0)
            {
                if (!matched && _unclearSince < 0) _unclearSince = now;
                if (!eligible || track != _firstSeenTrack || !ValidTrack(hand) || !matched && motion.RequiredEvidencePercent == 100 ||
                    _unclearSince >= 0 && now - _unclearSince >= motion.PrelockGapMilliseconds * 10_000 ||
                    !matched && (GestureHandCondition.Contradicted(hand, condition) ||
                        GestureHandCondition.IsSign(hand.Sign) && hand.Sign != condition && hand.Confidence >= confidence))
                    _seen = 0;
                else if (!matched) { _observations++; return false; }
            }
            _unclearSince = -1;
            if (!matched)
            {
                _seen = 0;
                if (Locked)
                {
                    if (!_recovered && _missingSince100ns is null && previousClear >= 0 &&
                        now - previousClear < RecoveryLimit100ns && motion.MissingToleranceMilliseconds < 0 &&
                        lock100ns is > 0 and < RecoveryLimit100ns && _support >= 2 &&
                        eligible && track == _track && CanRecover(hand, condition, confidence))
                        _recoverFrom100ns = previousClear;
                    _missingSince100ns ??= now;
                    _observations++;
                    if (motion.RequiredEvidencePercent == 100 || now - _missingSince100ns.Value >= tolerance) Locked = false;
                }
                return false;
            }
            if (!Locked)
            {
                if (_seen > 0 && track != _firstSeenTrack) _seen = 0;
                if (_seen++ == 0)
                {
                    _firstSeen100ns = now;
                    _firstSeenTrack = track;
                    _support = _observations = 0;
                }
                _support++;
                _observations++;
                // Signs and Present are confirmed; an explicit absence keeps its single-sample behaviour.
                if (_seen < (GestureHandCondition.NeedsHand(condition) ? motion.ConfirmationFrames : 1)) return false;
                Locked = true;
                _seen = 0;
                _since100ns = _firstSeen100ns;
                _track = track;
                _recovered = false;
            }
            else { _support++; _observations++; }
            _missingSince100ns = null;
            if (_support * 100d < motion.RequiredEvidencePercent * _observations) return false;
            if (GestureHandCondition.NeedsHand(condition)) now += credit100ns;
            return now - _since100ns >= lock100ns + milliseconds * 10_000L;
        }
    }

    private static bool CanRecover(GestureHandSample hand, string? condition, float confidence) =>
        GestureHandCondition.IsSign(condition) && ValidTrack(hand) &&
        float.IsFinite(hand.Confidence) && hand.Confidence is >= 0 and <= 1 &&
        !GestureHandCondition.Contradicted(hand, condition) &&
        (!GestureHandCondition.IsSign(hand.Sign) || hand.Sign == condition || hand.Confidence < confidence) &&
        !hand.ClawClosed && !hand.ClawOpen && hand.Corner == default;
}
