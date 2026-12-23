// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (heartbeats run for each tracked frame)
using System.Runtime.InteropServices;
using System.Text;
using HandGI.Core.Gestures;
using HandGI.Core.Input;
using Key = HandGI.App.WindowGestureActions.CloseKey;

namespace HandGI.App;

internal interface IGestureTabKeyboard
{
    bool OnInputDesktop { get; }
    nint Foreground { get; }
    bool IsDown(ushort key);
    int Send(Key[] keys);
}

/// <summary>
/// A single owner of a left Alt or Ctrl press. A tap uses one SendInput batch.
/// Hold and repeat share the same press until release, interruption or a stalled camera.
/// </summary>
internal sealed class GestureTabKeys : IDisposable
{
    private const ushort Tab = 0x09, LeftCtrl = 0xA2, LeftAlt = 0xA4;
    private static readonly TimeSpan MaxGap = TimeSpan.FromMilliseconds(GestureRuntime.MaximumFrameGapMilliseconds);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(100);
    private static readonly GestureTabKeys Shortcuts = new();
    // The page-key worker, the UI and the watchdog all serialize at the same boundary.
    private static GestureTabKeys? owner;
    private readonly IGestureTabKeyboard keyboard;
    private readonly TimeProvider time;
    private ITimer? watchdog;
    private long heartbeat;
    private GestureModifier modifier;
    private bool tabDown, releasing, disposed;

    internal GestureTabKeys() : this(WindowGestureActions.TabKeyboard) { }
    internal GestureTabKeys(IGestureTabKeyboard keyboard, TimeProvider? time = null)
    {
        this.keyboard = keyboard;
        this.time = time ?? TimeProvider.System;
    }

    internal static bool Busy { get { lock (PageKeys.KeyboardGate) return owner is not null; } }
    internal GestureModifier Held { get { lock (PageKeys.KeyboardGate) return releasing ? GestureModifier.None : modifier; } }

    internal static bool TryShortcut(GestureAction action, nint foreground, Func<bool> allowed)
        => Shortcuts.PressShortcut(action, foreground, allowed);

    internal bool PressShortcut(GestureAction action, nint? expectedForeground = null, Func<bool>? allowed = null) =>
        Press(action switch
        {
            GestureAction.AltTab => GestureModifier.Alt,
            GestureAction.CtrlTab => GestureModifier.Ctrl,
            _ => GestureModifier.None
        }, tap: true, keepHeld: false, default, expectedForeground, staticAllowed: allowed);

    internal bool Hold(GestureModifier modifier, GestureDispatchGuard guard = default, nint? expectedForeground = null)
        => Press(modifier, tap: false, keepHeld: true, guard, expectedForeground);

    internal bool Tap(GestureModifier modifier, bool keepHeld, GestureDispatchGuard guard = default, nint? expectedForeground = null)
        => Press(modifier, tap: true, keepHeld, guard, expectedForeground);

    // A repeat belongs to the original hold. If the watchdog released it while the
    // frame was being processed, do not begin a fresh shortcut on another window.
    internal bool Repeat(GestureModifier modifier, GestureDispatchGuard guard = default, nint? expectedForeground = null)
        => Press(modifier, tap: true, keepHeld: true, guard, expectedForeground, repeat: true);

    private bool Press(GestureModifier requested, bool tap, bool keepHeld, GestureDispatchGuard guard, nint? expectedForeground,
        bool repeat = false, Func<bool>? staticAllowed = null)
    {
        lock (PageKeys.KeyboardGate)
        {
            if (disposed || releasing || (owner is not null && owner != this) || (repeat && owner != this) ||
                requested is not (GestureModifier.Alt or GestureModifier.Ctrl)) return false;
            if ((modifier != GestureModifier.None && (modifier != requested || Elapsed >= MaxGap)) ||
                !KeyboardReady() || !ForegroundMatches(expectedForeground) || !guard.AllowsInput || staticAllowed?.Invoke() == false)
            {
                ReleaseOwned();
                return false;
            }

            ushort key = requested == GestureModifier.Alt ? LeftAlt : LeftCtrl;
            List<Key> batch = new(4);
            if (modifier == GestureModifier.None) batch.Add(new(key, false));
            if (tap)
            {
                batch.Add(new(Tab, false));
                batch.Add(new(Tab, true));
            }
            if (!keepHeld) batch.Add(new(key, true));
            if (batch.Count > 0 && !Send(batch.ToArray()))
            {
                // Never replay Tab-down. Windows may already have changed applications.
                ReleaseOwned();
                return false;
            }
            if (keepHeld) Renew();
            else Finish();
            return true;
        }
    }

    private bool ForegroundMatches(nint? expected)
    {
        nint actual = keyboard.Foreground;
        return actual != 0 && (!expected.HasValue || expected.Value == actual);
    }

    // Reject physical keys, including the other side of our own modifier. If Windows or
    // the user released our key, never send a bare Tab or press the modifier again.
    private bool KeyboardReady() =>
        keyboard.OnInputDesktop && !keyboard.IsDown(Tab) &&
        !keyboard.IsDown(0x10) && !keyboard.IsDown(0xA0) && !keyboard.IsDown(0xA1) &&
        !keyboard.IsDown(0x5B) && !keyboard.IsDown(0x5C) &&
        !keyboard.IsDown(0xA3) && !keyboard.IsDown(0xA5) &&
        (modifier == GestureModifier.Ctrl || !keyboard.IsDown(0x11)) &&
        (modifier == GestureModifier.Alt || !keyboard.IsDown(0x12)) &&
        keyboard.IsDown(LeftCtrl) == (modifier == GestureModifier.Ctrl) &&
        keyboard.IsDown(LeftAlt) == (modifier == GestureModifier.Alt);

    private bool Send(Key[] keys)
    {
        int accepted = keyboard.Send(keys);
        foreach (var stroke in keys.AsSpan(0, accepted))
        {
            if (stroke.Key == Tab) tabDown = !stroke.Up;
            else modifier = stroke.Up ? GestureModifier.None :
                stroke.Key == LeftAlt ? GestureModifier.Alt : GestureModifier.Ctrl;
        }
        return accepted == keys.Length;
    }

    internal void Refresh()
    {
        lock (PageKeys.KeyboardGate)
        {
            if (owner != this || releasing) return;
            if (Elapsed >= MaxGap || !KeyboardReady()) ReleaseOwned();
            else Renew();
        }
    }

    private TimeSpan Elapsed => time.GetElapsedTime(heartbeat);

    private void Renew()
    {
        heartbeat = time.GetTimestamp();
        Schedule(MaxGap);
    }

    private void Schedule(TimeSpan delay)
    {
        owner = this;
        watchdog ??= time.CreateTimer(Watch, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        watchdog.Change(delay, Timeout.InfiniteTimeSpan);
    }

    private void Watch(object? state)
    {
        lock (PageKeys.KeyboardGate)
        {
            if (owner != this) return;
            // A queued callback may belong to an earlier heartbeat or even an earlier hold.
            var remaining = MaxGap - Elapsed;
            if (!releasing && remaining > TimeSpan.Zero) Schedule(TimeSpan.FromMilliseconds(Math.Ceiling(remaining.TotalMilliseconds)));
            else ReleaseOwned();
        }
    }

    internal void Release()
    {
        lock (PageKeys.KeyboardGate) ReleaseOwned();
    }

    private void ReleaseOwned()
    {
        if (!tabDown && modifier == GestureModifier.None) return;
        if (keyboard.OnInputDesktop)
        {
            // A delayed recovery may find that Windows has already cleared the key.
            if (releasing)
            {
                if (tabDown && !keyboard.IsDown(Tab)) tabDown = false;
                if (modifier != GestureModifier.None && !keyboard.IsDown(modifier == GestureModifier.Alt ? LeftAlt : LeftCtrl))
                    modifier = GestureModifier.None;
            }
            for (int attempt = 0; attempt < 3 && (tabDown || modifier != GestureModifier.None); attempt++)
            {
                List<Key> up = new(2);
                if (tabDown) up.Add(new(Tab, true));
                if (modifier != GestureModifier.None) up.Add(new(modifier == GestureModifier.Alt ? LeftAlt : LeftCtrl, true));
                Send(up.ToArray());
            }
        }
        if (!tabDown && modifier == GestureModifier.None) Finish();
        else
        {
            // Do not enter a secure desktop or let another gesture borrow a stuck key.
            // Retry only releases, even if the camera, settings window or owner has closed.
            releasing = true;
            Schedule(RetryDelay);
        }
    }

    private void Finish()
    {
        releasing = false;
        owner = null;
        watchdog?.Dispose();
        watchdog = null;
    }

    public void Dispose()
    {
        lock (PageKeys.KeyboardGate)
        {
            disposed = true;
            ReleaseOwned();
        }
    }
}

internal sealed partial class WindowGestureActions
{
    internal static IGestureTabKeyboard TabKeyboard { get; } = new NativeTabKeyboard();

    // Share Alt+F4's full native INPUT layout and checked SendInput call.
    private sealed class NativeTabKeyboard : IGestureTabKeyboard
    {
        public nint Foreground
        {
            get
            {
                nint handle = GetForegroundWindow();
                return IsWindowVisible(handle) ? handle : 0;
            }
        }

        public bool IsDown(ushort key) => (GetAsyncKeyState(key) & 0x8000) != 0;
        public int Send(Key[] keys) => (int)SendCloseKeys(keys, out _);

        public bool OnInputDesktop
        {
            get
            {
                const uint ReadObjects = 1;
                nint input = OpenInputDesktop(0, false, ReadObjects);
                if (input == 0) return false;
                try { return IsDefault(input) && IsDefault(GetThreadDesktop(GetCurrentThreadId())); }
                finally { CloseDesktop(input); }
            }
        }

        private static bool IsDefault(nint desktop)
        {
            const int ObjectName = 2;
            var name = new StringBuilder(32);
            return desktop != 0 && GetUserObjectInformationW(desktop, ObjectName, name, name.Capacity * sizeof(char), out _) &&
                string.Equals(name.ToString(), "Default", StringComparison.OrdinalIgnoreCase);
        }

        [DllImport("user32.dll")] private static extern nint OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport("user32.dll")] private static extern bool CloseDesktop(nint desktop);
        [DllImport("user32.dll")] private static extern nint GetThreadDesktop(uint threadId);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern bool GetUserObjectInformationW(nint handle, int index, StringBuilder name, int bytes, out int needed);
    }
}
