// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (reads every camera frame for the Try it page)
namespace HandGI.App;

/// <summary>
/// What each hand shows, for the Last signs list on the Try it page: every condition a gesture stage can
/// ask of a hand (Present, Not present, the five classifier signs, Claw open and Claw closed), and never
/// Indifferent, which every hand always satisfies. Signs are read exactly as a gesture reads them
/// (<see cref="GestureHandCondition"/>, at the default confidence), so one hand can show two at once: an
/// open hand is also an open claw.
/// A hand's line is written only when what it shows has changed and stayed changed. The new reading must
/// show for <see cref="SignMilliseconds"/> if it is a sign, <see cref="PresentMilliseconds"/> if it is a hand
/// in view with no sign, and <see cref="AbsentMilliseconds"/> if the hand is gone, because moving from one
/// sign to the next passes through frames with no sign. Meanwhile a different reading that ends within a
/// gesture's lock time is a flicker, as long as the new reading still shows in two frames out of three.
/// So a held sign is listed once, a hand that stays in view without a sign is listed once, as Present, and
/// a hand that wavers between two readings adds no lines until it settles on one.
/// </summary>
internal sealed class HandSignWatch
{
    /// <summary>
    /// A sign must show this long to be listed: longer than the 32–128 ms in which the classifier can lose a
    /// held sign, shorter than the 560 ms or more that a deliberate hold lasts.
    /// </summary>
    internal const int SignMilliseconds = 300;
    /// <summary>A hand in view with no sign must stay so this long: moving between two signs passes through such frames.</summary>
    internal const int PresentMilliseconds = 800;
    /// <summary>A hand must be gone this long: the time after which a gesture also counts it as gone.</summary>
    internal const int AbsentMilliseconds = GestureRuntime.HandAbsenceMilliseconds;
    /// <summary>A different reading that ends within a gesture's lock time is a flicker and changes nothing.</summary>
    internal const int FlickerMilliseconds = GestureStateMachine.DefaultLockMilliseconds;

    private const int PresentBit = 1 << 29, AbsentBit = 1 << 30;

    /// <summary>One hand's new condition, settled. More than one sign means the hand shows them together.</summary>
    internal sealed record Change(bool LeftHand, IReadOnlyList<string> Conditions)
    {
        internal string Hand => LeftHand ? "Left hand" : "Right hand";
        internal string Shows => string.Join("  +  ", Conditions);
    }

    private readonly Lane left = new(true), right = new(false);
    private long? lastSequence;

    /// <summary>Forgets what was listed. A hand then counts as out of view until a frame shows it.</summary>
    internal void Reset()
    {
        left.Reset();
        right.Reset();
        lastSequence = null;
    }

    /// <summary>
    /// Reads the newest camera frame (null while the camera is off) and returns the hands whose condition has
    /// just settled on something new. A frame already read is ignored.
    /// </summary>
    internal IReadOnlyList<Change> Observe(GestureFrame? frame)
    {
        if (frame is null)
        {
            Reset();
            return [];
        }
        if (frame.Sequence == lastSequence) return [];
        lastSequence = frame.Sequence;
        var first = left.Observe(frame.Left, frame.HandPresenceUncertain, frame.TimestampMilliseconds);
        var second = right.Observe(frame.Right, frame.HandPresenceUncertain, frame.TimestampMilliseconds);
        if (first is null) return second is null ? [] : [second];
        return second is null ? [first] : [first, second];
    }

    /// <summary>
    /// What one frame shows of one hand, as condition bits; 0 when the frame cannot tell. A sign in
    /// <paramref name="keep"/> is kept by the weaker evidence that keeps a held sign (hysteresis).
    /// </summary>
    internal static int Read(GestureHandSample? hand, bool uncertain, int keep = 0)
    {
        if (hand is null) return 0;
        // A detected hand whose side was not assigned is not proof that this hand is gone.
        if (!hand.Visible) return uncertain ? 0 : AbsentBit;
        // A hand being picked up has no track yet: no sign, and not Present yet either.
        if (!GestureRuntime.ValidTrack(hand)) return 0;
        var signs = GestureStateMachine.Signs;
        int bits = 0;
        for (int i = 0; i < signs.Count; i++)
        {
            bool kept = (keep & 1 << i) != 0 && GestureHandCondition.Sustains(hand, signs[i], GestureRuntime.DefaultMinimumConfidence);
            if (kept || GestureHandCondition.Matches(hand, signs[i])) bits |= 1 << i;
        }
        return bits == 0 ? PresentBit : bits;
    }

    /// <summary>The names of the conditions in <paramref name="bits"/>, in the order the sign lists use.</summary>
    internal static IReadOnlyList<string> Conditions(int bits)
    {
        if (bits == AbsentBit) return [GestureHandCondition.NotPresent];
        if (bits == PresentBit) return [GestureHandCondition.Present];
        var signs = GestureStateMachine.Signs;
        var names = new List<string>(2);
        for (int i = 0; i < signs.Count; i++)
            if ((bits & 1 << i) != 0) names.Add(signs[i]);
        return names;
    }

    private static int SettleMilliseconds(int bits) =>
        bits == PresentBit ? PresentMilliseconds : bits == AbsentBit ? AbsentMilliseconds : SignMilliseconds;

    private sealed class Lane(bool leftHand)
    {
        // What the list last showed for this hand. Before anything is listed, the hand counts as out of view.
        private int listed = AbsentBit;
        // A different reading on its way to the list: when it first and last showed, and in how many frames it
        // showed (hits) and how many brief other readings it outlasted (misses).
        private int candidate, hits, misses;
        private long since, seen;

        internal void Reset()
        {
            listed = AbsentBit;
            Start(0, 0);
        }

        internal Change? Observe(GestureHandSample? hand, bool uncertain, long now)
        {
            int bits = Read(hand, uncertain, listed);
            if (bits == 0) return null;
            // The camera clock started again (a new session): what was forming is forgotten.
            if (now < seen) Start(0, now);
            if (candidate != 0 && bits == candidate)
            {
                seen = now;
                hits++;
            }
            // A brief different reading is a flicker, while the new reading still shows in two frames out of three.
            else if (candidate != 0 && now - seen < FlickerMilliseconds && 2 * (misses + 1) <= hits) misses++;
            else Start(bits == listed ? 0 : bits, now);
            if (candidate == 0 || seen - since < SettleMilliseconds(candidate)) return null;
            listed = candidate;
            Start(0, now);
            return new Change(leftHand, Conditions(listed));
        }

        private void Start(int bits, long now)
        {
            candidate = bits;
            since = seen = now;
            hits = 1;
            misses = 0;
        }
    }
}
