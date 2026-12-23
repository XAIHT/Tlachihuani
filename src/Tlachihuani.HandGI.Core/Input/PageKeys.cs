// HandGI engine (Angela López Mendoza · XAIHT), part of Tlachihuani. tlachihuani:trace-off (called from the camera-frame thread; its own messages reach Tlachihuani.log through the HandGI log bridge)
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using HandGI.Core.Gestures;
using HandGI.Core.Util;

namespace HandGI.Core.Input;

/// <summary>Where the decision layer sends a key that a sign presses. Calls never block the real-time thread.</summary>
public interface IKeySink
{
    /// <summary>Asks for one press of the key of <paramref name="action"/>. Returns null when the press is on its way, else why it is not.</summary>
    string? Press(GestureAction action);
}

/// <summary>
/// Page Up (Re Pág), Page Down (Av Pág) and static shortcuts for the window that has the keyboard focus.
/// SendInput runs on one worker thread of its own (like the volume), so a busy input queue never holds a
/// camera frame back. A held Shift, Ctrl, Alt or Windows key stops the press: Ctrl+Page Down changes tabs
/// and Shift+Page Down selects text, which the sign never asked for.
/// </summary>
public sealed class PageKeys(ILog log, Func<GestureAction, nint, Func<bool>, bool>? shortcut = null,
    Func<(long Generation, long Captured100ns)>? source = null, Func<long, long, bool>? allowed = null) : IKeySink
{
    public static object KeyboardGate { get; } = new();
    private const long MaximumAge100ns = 350 * 10_000L;
    private const ushort PageUpKey = 0x21, PageDownKey = 0x22;
    private const uint ExtendedKey = 0x0001, KeyUp = 0x0002;
    private static readonly int[] Modifiers = [0x10, 0x11, 0x12, 0x5B, 0x5C];
    // One worker for the whole process: engines come and go, the keyboard stays the same.
    private sealed record Request(PageKeys Sink, GestureAction Action, ushort Key, long Generation, nint Foreground, long Captured100ns)
    {
        internal bool AllowsInput() => Sink.IsCurrent(Generation, Captured100ns);
    }
    private static readonly BlockingCollection<Request> Pending = new(boundedCapacity: 8);
    private static int started;

    // Queueing must never restart the age of a camera frame. The optional source
    // is evaluated only by the producing thread, before the request is published.
    internal bool IsCurrent(long generation, long captured100ns) =>
        QpcClock.Now100ns() - captured100ns is >= 0 and <= MaximumAge100ns &&
        (allowed?.Invoke(generation, captured100ns) ?? true);

    public string? Press(GestureAction action)
    {
        ushort key = action switch { GestureAction.PageUp => PageUpKey, GestureAction.PageDown => PageDownKey, _ => (ushort)0 };
        if (key == 0 && (action is not (GestureAction.AltTab or GestureAction.CtrlTab) || shortcut is null)) return "This action presses no key.";
        var (generation, captured100ns) = source?.Invoke() ?? (0L, QpcClock.Now100ns());
        if (!IsCurrent(generation, captured100ns)) return "Hand control changed or the gesture is too old.";
        nint foreground = GetForegroundWindow();
        if (foreground == 0) return "There is no active window.";
        foreach (int modifier in Modifiers)
            if ((GetAsyncKeyState(modifier) & 0x8000) != 0) return "Release Shift, Ctrl, Alt and the Windows key first.";
        if (Interlocked.Exchange(ref started, 1) == 0)
            new Thread(Run) { IsBackground = true, Name = "HandGI.Keys" }.Start();
        return Pending.TryAdd(new(this, action, key, generation, foreground, captured100ns)) ? null : "Too many key presses are still waiting.";
    }

    private static void Run()
    {
        foreach (var request in Pending.GetConsumingEnumerable())
            lock (KeyboardGate) request.Sink.Deliver(request);
    }

    private void Deliver(Request request)
    {
        ushort key = request.Key;
        string name = GestureProfile.ActionText(request.Action);
        try
        {
            if (request.Foreground != GetForegroundWindow() || !request.AllowsInput() ||
                Modifiers.Any(modifier => (GetAsyncKeyState(modifier) & 0x8000) != 0))
            {
                log.Warn($"Skipped {name}. Hand control, the keyboard or the active window changed.");
                return;
            }
            if (key == 0)
            {
                if (shortcut?.Invoke(request.Action, request.Foreground, request.AllowsInput) != true)
                    log.Warn($"Windows could not accept {name}.");
                return;
            }
            ushort scan = (ushort)MapVirtualKeyW(key, 0);
            Input[] inputs = [Key(key, scan, 0), Key(key, scan, KeyUp)];
            Marshal.SetLastPInvokeError(0);
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
            int error = Marshal.GetLastWin32Error();
            // Never leave the key down when Windows took only the first half.
            if (sent == 1) SendInput(1, [inputs[1]], Marshal.SizeOf<Input>());
            if (sent != inputs.Length)
                log.Warn($"Windows did not accept the {name} key (error {error}).");
        }
        catch (Exception ex)
        {
            log.Warn($"The {name} key could not be sent. {ex.Message}");
        }
    }

    // Page Up and Page Down are extended keys; without the flag Windows reads them as the number pad's 9 and 3.
    private static Input Key(ushort key, ushort scan, uint flags) => new()
    {
        Type = 1,
        Data = new InputUnion { Keyboard = new KeyboardInput { VirtualKey = key, Scan = scan, Flags = flags | ExtendedKey } },
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct Input { internal uint Type; internal InputUnion Data; }
    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] internal KeyboardInput Keyboard;
        [FieldOffset(0)] internal MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput { internal ushort VirtualKey, Scan; internal uint Flags, Time; internal nuint ExtraInfo; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput { internal int X, Y; internal uint MouseData, Flags, Time; internal nuint ExtraInfo; }

    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint MapVirtualKeyW(uint code, uint mapType);
}
