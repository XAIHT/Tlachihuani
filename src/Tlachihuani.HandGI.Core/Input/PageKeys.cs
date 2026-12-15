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
/// Page Up (Re Pág) and Page Down (Av Pág) for the signs, typed into the window that has the keyboard focus.
/// SendInput runs on one worker thread of its own (like the volume), so a busy input queue never holds a
/// camera frame back. A held Shift, Ctrl, Alt or Windows key stops the press: Ctrl+Page Down changes tabs
/// and Shift+Page Down selects text, which the sign never asked for.
/// </summary>
public sealed class PageKeys(ILog log) : IKeySink
{
    private const ushort PageUpKey = 0x21, PageDownKey = 0x22;
    private const uint ExtendedKey = 0x0001, KeyUp = 0x0002;
    private static readonly int[] Modifiers = [0x10, 0x11, 0x12, 0x5B, 0x5C];
    // One worker for the whole process: engines come and go, the keyboard stays the same.
    private static readonly BlockingCollection<(ushort Key, ILog Log)> Pending = new(boundedCapacity: 8);
    private static int started;

    public string? Press(GestureAction action)
    {
        ushort key = action switch { GestureAction.PageUp => PageUpKey, GestureAction.PageDown => PageDownKey, _ => (ushort)0 };
        if (key == 0) return "This action presses no key.";
        foreach (int modifier in Modifiers)
            if ((GetAsyncKeyState(modifier) & 0x8000) != 0) return "Release Shift, Ctrl, Alt and the Windows key first.";
        if (Interlocked.Exchange(ref started, 1) == 0)
            new Thread(Run) { IsBackground = true, Name = "HandGI.Keys" }.Start();
        return Pending.TryAdd((key, log)) ? null : "Too many key presses are still waiting.";
    }

    private static void Run()
    {
        foreach (var (key, owner) in Pending.GetConsumingEnumerable())
        {
            try
            {
                ushort scan = (ushort)MapVirtualKeyW(key, 0);
                Input[] inputs = [Key(key, scan, 0), Key(key, scan, KeyUp)];
                Marshal.SetLastPInvokeError(0);
                uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
                int error = Marshal.GetLastWin32Error();
                // Never leave the key down when Windows took only the first half.
                if (sent == 1) SendInput(1, [inputs[1]], Marshal.SizeOf<Input>());
                if (sent != inputs.Length)
                    owner.Warn($"Windows did not accept the {(key == PageUpKey ? "Page Up" : "Page Down")} key (error {error}).");
            }
            catch (Exception ex)
            {
                owner.Warn($"The {(key == PageUpKey ? "Page Up" : "Page Down")} key could not be sent: {ex.Message}");
            }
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
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint MapVirtualKeyW(uint code, uint mapType);
}
