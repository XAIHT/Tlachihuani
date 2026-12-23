// Tlachihuani — Angela López Mendoza · XAIHT
// Simulate the keyboard, blocked input and watchdog in memory. Never switch an actual window or tab.
using HandGI.App;
using HandGI.Core.Gestures;
using HandGI.Core.Input;
using HandGI.Core.Util;
using Key = HandGI.App.WindowGestureActions.CloseKey;

internal sealed class FakeGestureTabKeyboard : IGestureTabKeyboard
{
    internal HashSet<ushort> Down { get; } = [];
    internal List<Key> Sent { get; } = [];
    internal List<Key[]> Batches { get; } = [];
    internal Queue<int> Limits { get; } = new();
    public bool OnInputDesktop { get; set; } = true;
    public nint Foreground { get; set; } = 1;
    public bool IsDown(ushort key) => Down.Contains(key);

    public int Send(Key[] keys)
    {
        if (!Monitor.IsEntered(PageKeys.KeyboardGate) || !OnInputDesktop)
            throw new InvalidOperationException("A key escaped the input gate.");
        Batches.Add(keys);
        int count = Limits.TryDequeue(out int limit) ? Math.Min(limit, keys.Length) : keys.Length;
        foreach (var stroke in keys.Take(count))
        {
            Sent.Add(stroke);
            if (stroke.Up) Down.Remove(stroke.Key);
            else Down.Add(stroke.Key);
        }
        return count;
    }
}

internal static class GestureTabKeysChecks
{
    private const ushort Tab = 0x09, Alt = 0xA4, Ctrl = 0xA2;
    private const int Gap = GestureRuntime.MaximumFrameGapMilliseconds;

    internal static void Run()
    {
        Chords(GestureModifier.Alt, Alt, GestureAction.AltTab);
        Chords(GestureModifier.Ctrl, Ctrl, GestureAction.CtrlTab);
        QueuedShortcut();
        Contention();
        PartialDelivery();
        Watchdog();
        Require(!GestureTabKeys.Busy, "The keyboard is still reserved.");
        Console.WriteLine("PASS Alt+Tab and Ctrl+Tab on a simulated keyboard, including holds, contention, interrupted delivery and watchdog recovery.");
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static void Chords(GestureModifier modifier, ushort vk, GestureAction action)
    {
        var keyboard = new FakeGestureTabKeyboard();
        using var keys = new GestureTabKeys(keyboard, new Clock());
        Require(!keys.PressShortcut(GestureAction.PageDown) && !keys.Hold(GestureModifier.None) && !keys.Repeat(modifier) &&
                !keys.Tap((GestureModifier)99, true) && keyboard.Batches.Count == 0, "Unrecognized input must stay inert.");
        Require(keys.PressShortcut(action) && keyboard.Batches.Single().SequenceEqual(
            [new Key(vk, false), new(Tab, false), new(Tab, true), new(vk, true)]) && keyboard.Down.Count == 0,
            $"{modifier}+Tab should be one complete batch.");
        keyboard.Batches.Clear();
        Require(keys.Hold(modifier) && keys.Hold(modifier) && keys.Held == modifier &&
                keyboard.Batches.Single().SequenceEqual([new Key(vk, false)]), "Hold must press once and wait for Tab.");
        using var second = new GestureTabKeys(keyboard, new Clock());
        Require(!second.PressShortcut(action) && !second.Hold(modifier), "Another sign cannot borrow a held modifier.");
        second.Release();
        Parallel.For(0, 12, _ => Require(keys.Repeat(modifier), "Repeat was dropped."));
        Require(keyboard.Batches.Count == 13 && keyboard.Batches.Skip(1).All(batch =>
            batch.SequenceEqual([new Key(Tab, false), new(Tab, true)])), "Each repeat must send one Tab pair only.");
        keys.Release();
        keys.Release();
        Require(keyboard.Batches.Count == 14 && keyboard.Batches.Last().SequenceEqual([new Key(vk, true)]) &&
            keyboard.Down.Count == 0 && keys.Held == GestureModifier.None, "Exactly one release ends a hold.");
        Require(keys.Tap(modifier, true) && keyboard.Batches.Last().SequenceEqual(
            [new Key(vk, false), new(Tab, false), new(Tab, true)]), "The first tap can keep the modifier down.");
        Require(keys.Tap(modifier, false) && keyboard.Batches.Last().SequenceEqual(
            [new Key(Tab, false), new(Tab, true), new(vk, true)]) && keyboard.Down.Count == 0, "The final tap can release it.");
    }

    private static void QueuedShortcut()
    {
        using var log = new HandGiLog(null);
        var keyboard = new FakeGestureTabKeyboard();
        using var keys = new GestureTabKeys(keyboard, new Clock());
        long generation = 7;
        long captured = QpcClock.Now100ns() - 4_000_000;
        var queue = new PageKeys(log, (action, window, allowed) => keys.PressShortcut(action, window, allowed),
            () => (generation, captured), (current, _) => current == generation);
        Require(queue.Press(GestureAction.AltTab) is not null, "Enqueuing an old frame restarted its lifetime.");
        captured = QpcClock.Now100ns();
        bool Current() => queue.IsCurrent(7, captured);
        Require(Current() && !keys.PressShortcut(GestureAction.CtrlTab, 2, Current),
            "A queued shortcut followed the foreground to another window.");
        generation++;
        Require(!keys.PressShortcut(GestureAction.AltTab, 1, Current) && keyboard.Batches.Count == 0,
            "A stale generation sent a shortcut at the keyboard boundary.");
    }

    private static void Contention()
    {
        var keyboard = new FakeGestureTabKeyboard { OnInputDesktop = false };
        using var keys = new GestureTabKeys(keyboard, new Clock());
        Require(!keys.Hold(GestureModifier.Ctrl), "An unavailable desktop accepted input.");
        keyboard.OnInputDesktop = true;
        Require(!keys.Tap(GestureModifier.Alt, true, expectedForeground: 2), "A stale foreground accepted input.");
        keyboard.Foreground = 0;
        Require(!keys.Tap(GestureModifier.Ctrl, false), "A missing foreground accepted input.");
        keyboard.Foreground = 1;
        foreach (ushort key in new ushort[] { Tab, 0x10, 0x11, 0x12, 0x5B, 0x5C, 0xA0, 0xA1, Ctrl, 0xA3, Alt, 0xA5 })
        {
            keyboard.Down.Add(key);
            Require(!keys.Tap(GestureModifier.Alt, false) && !keys.Hold(GestureModifier.Ctrl) &&
                keyboard.Down.Remove(key) && keyboard.Batches.Count == 0, $"Interfered with held key {key:X2}.");
        }
        Require(keys.Hold(GestureModifier.Alt), "Alt hold refused.");
        keyboard.Down.Add(0xA5);
        Require(!keys.Repeat(GestureModifier.Alt) && keyboard.Down.SetEquals([0xA5]),
            "A real right Alt press must survive release of our left Alt.");
        keyboard.Down.Clear();
        Require(keys.Hold(GestureModifier.Ctrl), "Ctrl hold refused.");
        keyboard.Down.Clear();
        Require(!keys.Repeat(GestureModifier.Ctrl) && keyboard.Sent.All(key => key.Key != Tab),
            "Losing the modifier must never send a bare Tab.");
        Require(keys.Hold(GestureModifier.Alt) && !keys.Tap(GestureModifier.Ctrl, true) && keyboard.Down.Count == 0,
            "A conflicting modifier must not produce Ctrl+Alt+Tab.");
    }

    private static void PartialDelivery()
    {
        for (int n = 0; n < 4; n++)
        {
            var keyboard = new FakeGestureTabKeyboard();
            using var keys = new GestureTabKeys(keyboard, new Clock());
            keyboard.Limits.Enqueue(n);
            if (n == 2) keyboard.Limits.Enqueue(1); // Windows accepts only Tab-up on the first recovery too.
            Require(!keys.Tap(GestureModifier.Alt, false) && keyboard.Down.Count == 0 &&
                keyboard.Sent.Count(key => key.Key == Tab && !key.Up) == (n >= 2 ? 1 : 0) &&
                keyboard.Sent.Skip(n).All(key => key.Up) &&
                keyboard.Sent.Count == (n == 0 ? 0 : n == 1 ? 2 : 4), $"Bad recovery for {n} accepted strokes.");
        }
        var blocked = new FakeGestureTabKeyboard();
        var time = new Clock();
        using var held = new GestureTabKeys(blocked, time);
        Require(held.Hold(GestureModifier.Ctrl), "Ctrl did not start.");
        foreach (int limit in new[] { 1, 0, 0, 0 }) blocked.Limits.Enqueue(limit);
        Require(!held.Repeat(GestureModifier.Ctrl) && held.Held == GestureModifier.None && GestureTabKeys.Busy &&
            !held.Tap(GestureModifier.Alt, false), "Blocked releases should prevent all new presses.");
        time.Advance(150);
        Require(!GestureTabKeys.Busy && blocked.Down.Count == 0 && blocked.Sent.SequenceEqual(
            [new Key(Ctrl, false), new(Tab, false), new(Tab, true), new(Ctrl, true)]), "Delayed recovery changed the shortcut.");
    }

    private static void Watchdog()
    {
        var keyboard = new FakeGestureTabKeyboard();
        var time = new Clock();
        using var keys = new GestureTabKeys(keyboard, time);
        Require(keys.Hold(GestureModifier.Alt), "Watchdog hold refused.");
        time.Advance(Gap - 1);
        keys.Refresh();
        time.Advance(1);
        time.FireQueued();
        Require(keys.Held == GestureModifier.Alt && keyboard.Sent.Count == 1, "An old callback ended a fresh hold.");
        time.Advance(Gap);
        keys.Refresh();
        Require(keys.Held == GestureModifier.None && keyboard.Down.Count == 0 && !keys.Repeat(GestureModifier.Alt) &&
            keyboard.Sent.Count == 2, "A late repeat rearmed Alt after the hold expired.");
        Require(keys.Hold(GestureModifier.Ctrl), "Next hold refused.");
        keyboard.OnInputDesktop = false;
        keys.Refresh();
        keys.Dispose();
        time.Advance(500);
        Require(GestureTabKeys.Busy && keyboard.Sent.Count == 3, "Tried to inject on a different desktop.");
        keyboard.OnInputDesktop = true;
        time.Advance(500);
        Require(!GestureTabKeys.Busy && keyboard.Down.Count == 0 && keyboard.Sent.Count == 4 &&
            !keys.Hold(GestureModifier.Ctrl), "Cleanup did not survive disposal or the disposed object accepted input.");
    }

    private sealed class Clock : TimeProvider
    {
        private long now, due = long.MaxValue;
        private Action? queued;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => now;
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            queued = () => callback(state);
            var timer = new Alarm(this);
            timer.Change(dueTime, period);
            return timer;
        }
        internal void FireQueued() => queued?.Invoke();
        internal void Advance(int milliseconds)
        {
            now += milliseconds;
            if (now < due) return;
            due = long.MaxValue;
            FireQueued();
        }
        private sealed class Alarm(Clock clock) : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                clock.due = dueTime == Timeout.InfiniteTimeSpan ? long.MaxValue : clock.now + (long)dueTime.TotalMilliseconds;
                return true;
            }
            public void Dispose() => clock.due = long.MaxValue;
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }
}
