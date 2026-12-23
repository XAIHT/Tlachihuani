// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (checked once per camera observation)
namespace HandGI.App;

internal sealed partial class WindowGestureActions
{
    private readonly IGestureTabKeyboard tabKeyboard;
    private readonly GestureTabKeys tabKeys;
    private GestureCompletion? owner;
    private bool originalMirror;
    private long lastCapture;
    private nint originalForeground;

    internal WindowGestureActions(IGestureTabKeyboard keyboard)
    {
        tabKeyboard = keyboard;
        tabKeys = new GestureTabKeys(keyboard);
    }

    internal GestureCompletion? ModifierOwner => owner;
    internal GestureModifier HeldModifier => owner is null ? GestureModifier.None : tabKeys.Held;

    internal void ReleaseModifier()
    {
        owner = null;
        tabKeys.Release();
    }

    internal void CloseKeyboard()
    {
        owner = null;
        tabKeys.Dispose();
    }

    // Only the activating hand owns the key. A changing, hidden or relaxed second
    // hand must leave it down so another Tab can advance the same switcher.
    internal void ObserveModifier(GestureFrame frame, GestureDispatchGuard guard)
    {
        if (owner is not { } held) return;
        bool left = held.LeftModifier != GestureModifier.None;
        var hand = left ? frame.Left : frame.Right;
        var other = left ? frame.Right : frame.Left;
        var motion = left ? held.LeftMotion : held.RightMotion;
        long timestamp = frame.Timestamp100ns;
        if (!guard.AllowsInput || originalMirror != frame.Mirror || timestamp <= lastCapture ||
            timestamp - lastCapture > GestureRuntime.MaximumFrameGapMilliseconds * 10_000L ||
            frame.HandPresenceUncertain || !GestureRuntime.ValidTrack(hand) ||
            hand.TrackId != (left ? held.LeftTrackId : held.RightTrackId) ||
            other.Visible && other.TrackId == hand.TrackId ||
            held.Action == GestureDesktopAction.CtrlTab && tabKeyboard.Foreground != originalForeground ||
            !GrabTracker.Keeps(hand, left ? held.LeftSign : held.RightSign,
                motion.Confidence(held.MinimumConfidence), (float)(motion.KeepConfidencePercent / 100)))
        {
            ReleaseModifier();
            return;
        }
        lastCapture = timestamp;
        tabKeys.Refresh();
        if (tabKeys.Held == GestureModifier.None) owner = null;
    }

    private WindowActionResult ExecuteTab(GestureCompletion step, GestureFrame frame, GestureDispatchGuard guard,
        nint foreground)
    {
        if (_ownedTestWindows is not null || _verifiedExternalTestWindow is not null)
            return new(false, "Window-scoped checks cannot send application or tab shortcuts.");
        var key = GestureLibrary.ModifierFor(step.Action);
        bool repeat = owner is not null;
        bool left = step.LeftModifier != GestureModifier.None;
        if (frame.HandPresenceUncertain || foreground == 0 || step.Holds ||
            step.HasModifier && ((left ? step.LeftModifier : step.RightModifier) != key ||
                left && step.RightModifier != GestureModifier.None ||
                !GestureHandCondition.NeedsHand(left ? step.LeftSign : step.RightSign) ||
                (left ? frame.Left.TrackId != step.LeftTrackId : frame.Right.TrackId != step.RightTrackId)) ||
            owner is { } held && (step.Action != held.Action || step.ModifierOnly ||
                step.HasModifier && left != (held.LeftModifier != GestureModifier.None) ||
                !GestureHandCondition.NeedsHand(held.LeftModifier != GestureModifier.None ? step.RightSign : step.LeftSign) ||
                lastCapture != frame.Timestamp100ns))
        {
            ReleaseModifier();
            return new(false, "Key lock ended. Check both hands and try again.");
        }

        StopMoving();
        bool sent = repeat ? tabKeys.Repeat(key, guard, foreground)
            : step.ModifierOnly ? tabKeys.Hold(key, guard, foreground)
            : tabKeys.Tap(key, step.HasModifier, guard, foreground);
        if (!sent)
        {
            ReleaseModifier();
            return new(false, $"Could not send {key}. Release keyboard modifiers and repeat the gesture.");
        }
        if (step.HasModifier && !repeat)
        {
            owner = step;
            originalMirror = frame.Mirror;
            originalForeground = foreground;
            lastCapture = frame.Timestamp100ns;
        }
        return new(true, step.ModifierOnly ? $"{key} held. Use your other hand to advance."
            : owner is null ? $"{key}+Tab pressed." : $"Tab pressed. {key} stays held.");
    }
}
