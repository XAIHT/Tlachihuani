// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (per-frame window movement; the coordinator logs action boundaries)
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using HandGI.Core.Vision;

namespace HandGI.App;

internal sealed record WindowTarget(nint Handle, int ProcessId, long ProcessStartUtcTicks, string Title, string ProcessName, string WindowClass)
{
    public override string ToString() => $"{Title} — {ProcessName}";
}
internal sealed record WindowActionResult(bool Success, string Message, WindowTarget? Target = null, bool IsMoving = false);

/// <summary>Closed, typed Windows operations. Recognition and practice never invoke this implicitly.</summary>
internal sealed partial class WindowGestureActions
{
    private const uint ProcessQueryLimitedInformation = 0x1000, TokenQuery = 0x0008;
    private const int TokenElevation = 20;
    private readonly HashSet<Guid> _usedTokens = [];
    private readonly Queue<Guid> _tokenOrder = [];
    private readonly int _ownProcessId = Environment.ProcessId;
    private readonly int _sessionId = Process.GetCurrentProcess().SessionId;
    private readonly HashSet<nint>? _ownedTestWindows;
    private readonly WindowTarget? _verifiedExternalTestWindow;
    private Move? _move;
    internal WindowActionResult LastResult { get; private set; } = new(true, "The active window receives the completed gesture.");
    internal string? LastTargetDiagnostic { get; private set; }
    internal bool IsMoving => _move is not null || _grab is not null || _corners is not null;

    internal WindowGestureActions() : this(TabKeyboard) { }
    private WindowGestureActions(HashSet<nint> ownedTestWindows) : this()
    {
        _ownedTestWindows = ownedTestWindows;
    }
    private WindowGestureActions(WindowTarget verifiedExternalTestWindow) : this()
    {
        _verifiedExternalTestWindow = verifiedExternalTestWindow;
    }

    // Native checks are confined to exact verified handles owned by the test process.
    internal static WindowGestureActions CreateForOwnedTestWindow(nint handle)
        => CreateForOwnedTestWindows(handle);

    internal static WindowGestureActions CreateForOwnedTestWindows(params nint[] handles)
    {
        ArgumentNullException.ThrowIfNull(handles);
        if (handles.Length == 0) throw new ArgumentException("Native checks need an owned test window.", nameof(handles));
        var owned = new HashSet<nint>();
        foreach (nint handle in handles)
        {
            GetWindowThreadProcessId(handle, out uint processId);
            if (!IsWindow(handle) || processId != Environment.ProcessId)
                throw new ArgumentException("Native checks may control only their own test windows.", nameof(handles));
            owned.Add(handle);
        }
        return new WindowGestureActions(owned);
    }

    // A disposable external-app check keeps all production eligibility checks. Its extra
    // exact-identity restriction prevents a foreground change from touching another app.
    internal static WindowGestureActions CreateForVerifiedExternalTestWindow(WindowTarget exactTarget)
    {
        ArgumentNullException.ThrowIfNull(exactTarget);
        GetWindowThreadProcessId(exactTarget.Handle, out uint processId);
        if (!IsWindow(exactTarget.Handle) || processId != exactTarget.ProcessId || processId == Environment.ProcessId)
            throw new ArgumentException("External checks need the verified window of their disposable external process.", nameof(exactTarget));
        using var process = Process.GetProcessById(exactTarget.ProcessId);
        var windowClass = new StringBuilder(256);
        if (process.StartTime.ToUniversalTime().Ticks != exactTarget.ProcessStartUtcTicks ||
            GetClassNameW(exactTarget.Handle, windowClass, windowClass.Capacity) == 0 || windowClass.ToString() != exactTarget.WindowClass)
            throw new ArgumentException("The disposable external window identity changed.", nameof(exactTarget));
        return new WindowGestureActions(exactTarget);
    }

    internal WindowActionResult Execute(GestureCompletion completion, GestureFrame frame, bool actionsAllowed, nint? expectedForeground = null,
        GestureDispatchGuard guard = default)
    {
        ArgumentNullException.ThrowIfNull(completion);
        ArgumentNullException.ThrowIfNull(frame);
        LastTargetDiagnostic = null;
        if (!actionsAllowed) return Cancel("Practice — no Windows action was performed.");
        if (!guard.AllowsInput) return LastResult = new(false, "Hand control changed or the gesture became too old to act. Repeat the gesture.");
        if (!RememberToken(completion.Token)) return LastResult = new(false, "This gesture was already handled.");
        if (!GestureMotion.StillFinishes(completion, frame) || frame.Sequence < 0 || frame.TimestampMilliseconds < 0)
            return LastResult = Cancel("The final hand conditions no longer match. Start the gesture again.") with { Success = false };
        if (completion.Action == GestureDesktopAction.None)
            return LastResult = new(true, "Gesture detected. No action is assigned.");
        // A classified finish can wait briefly for the UI thread. Compare its observed
        // foreground with the window that would receive input, including for modal dialogs.
        bool tab = GestureLibrary.ModifierFor(completion.Action) != GestureModifier.None;
        nint foreground = tab ? tabKeyboard.Foreground : GetForegroundWindow();
        if (expectedForeground.HasValue && (foreground == 0 || foreground != expectedForeground.Value))
            return LastResult = new(false, "The active window changed before the gesture could act. Repeat the gesture.");
        if (tab) return LastResult = ExecuteTab(completion, frame, guard, foreground);
        if (GestureTabKeys.Busy || completion.HasModifier)
            return LastResult = new(false, "Release the held key before another action.");
        if (completion.Action == GestureDesktopAction.OpenStart)
        {
            StopMoving();
            if (_ownedTestWindows is not null || _verifiedExternalTestWindow is not null)
                return LastResult = new(false, "Window-scoped checks cannot send Windows Start input.");
            return LastResult = OpenStart();
        }
        if (completion.Action is GestureDesktopAction.PageUp or GestureDesktopAction.PageDown)
        {
            StopMoving();
            if (_ownedTestWindows is not null || _verifiedExternalTestWindow is not null)
                return LastResult = new(false, "Window-scoped checks cannot send Page Up or Page Down.");
            // The key goes to the active window, which was checked against the gesture just above.
            return LastResult = PressPage(completion.Action == GestureDesktopAction.PageUp);
        }
        StopMoving();
        // Resolve the foreground only now, when the complete gesture is ready to act.
        // No remembered selection or earlier stage can redirect it to another window.
        if (completion.Action == GestureDesktopAction.CloseWindow)
            return LastResult = CloseForeground(foreground, guard);
        // The active dialog itself can be moved or resized. Never redirect the hold to its owner.
        bool allowDialogs = completion.Holds && completion.Action is GestureDesktopAction.MoveWindow or GestureDesktopAction.ResizeWindow;
        if (!TryReadTarget(foreground, out var target, out var problem, allowDialogs))
            return LastResult = new(false, problem);
        if (!Validate(target!, out problem, allowDialogs)) return LastResult = new(false, problem, target);
        if (!FocusMatches(target!)) return LastResult = new(false, "The active app changed before the action. Repeat the gesture.", target);
        if (!guard.AllowsInput) return LastResult = new(false, "Hand control changed or the gesture became too old to act. Repeat the gesture.", target);
        bool accepted;
        string message;
        switch (completion.Action)
        {
            case GestureDesktopAction.ResizeWindow:
                // Two locked hand frames hold it by two opposite corners: both hands then move and resize it.
                return LastResult = CornerGrip.Fits(completion) ? BeginCorners(target!, completion, frame, guard)
                    : new(false, "Resize window needs two locked Hand Frames on opposite corners.", target!);
            case GestureDesktopAction.MoveWindow:
                // A gesture that also finishes with one hand keeps Move window; its two-frame finish still holds two corners.
                if (CornerGrip.Fits(completion)) return LastResult = BeginCorners(target!, completion, frame, guard);
                // A locked finish sign grabs the window: it follows the hand until that sign is released.
                if (completion.Holds) return LastResult = BeginGrab(target!, completion, frame, guard);
                if (!GestureMotion.TryCenter(frame, completion.LeftSign, completion.RightSign, out var initialCenter))
                    return LastResult = new(false, "Move window needs a recognized hand sign in its final stage.", target!);
                bool restoring = IsIconic(target!.Handle) || IsZoomed(target!.Handle);
                if (restoring && !ShowWindowAsync(target!.Handle, 9))
                    return LastResult = new(false, "Windows could not restore this window for moving.", target!);
                if (!GetWindowRect(target!.Handle, out var rectangle))
                    return LastResult = new(false, "Windows could not read this window's position.", target!);
                _move = new Move(target!, completion, frame, rectangle, restoring, initialCenter);
                return LastResult = new(true, "Move the hand or hands assigned a sign to move the window. Change a required condition to release it.", target!, true);
            case GestureDesktopAction.MinimizeWindow:
                accepted = ShowWindowAsync(target!.Handle, 6);
                message = "Minimize requested.";
                break;
            case GestureDesktopAction.MaximizeWindow:
                accepted = ShowWindowAsync(target!.Handle, 3);
                message = "Maximize requested.";
                break;
            case GestureDesktopAction.RestoreWindow:
                accepted = ShowWindowAsync(target!.Handle, 9);
                message = "Restore requested.";
                break;
            default: return LastResult = new(false, "This action is not supported.", target!);
        }
        return LastResult = new(accepted, accepted ? message : "Windows did not accept the action. Check the active app and its permissions.", target!);
    }

    private WindowActionResult CloseForeground(nint handle, GestureDispatchGuard guard)
    {
        LastTargetDiagnostic = $"HWND=0x{handle.ToInt64():X}";
        if (handle == 0 || !IsWindow(handle) || !IsWindowVisible(handle))
            return new(false, "There is no active visible window to close. Focus the window and repeat the gesture.");

        // Only active + visible determine production Close eligibility. Metadata helps
        // explain the result; missing metadata must never prevent the close request.
        var target = DescribeCloseTarget(handle);
        if (_ownedTestWindows is not null && (!_ownedTestWindows.Contains(handle) || target.ProcessId != _ownProcessId))
            return new(false, "The active window is outside this check's owned test windows. No action was performed.", target);
        if (_verifiedExternalTestWindow is { } expected &&
            (handle != expected.Handle || target.ProcessId != expected.ProcessId ||
             target.ProcessStartUtcTicks != expected.ProcessStartUtcTicks || target.WindowClass != expected.WindowClass))
            return new(false, "The active window is outside this check's verified disposable window. No action was performed.", target);

        var heldKeys = CloseModifierKeys.Where(key => (GetAsyncKeyState(key) & 0x8000) != 0).ToHashSet();
        var keys = BuildCloseShortcut(heldKeys);
        // SendInput targets the foreground input queue. Recheck immediately before
        // sending the whole chord; never focus a remembered target or its owner.
        if (GetForegroundWindow() != handle || !IsWindow(handle) || !IsWindowVisible(handle))
            return new(false, "The active window changed or became hidden before Close. Repeat the gesture.", target);
        if (!guard.AllowsInput) return new(false, "Hand control changed or the gesture became too old to close this window.", target);
        uint sent = SendCloseKeys(keys, out int closeError);
        LastTargetDiagnostic += $"; input=Alt+F4; keyboardSent={sent}/{keys.Length}; inputError={closeError}";
        if (sent == keys.Length)
            return new(true, "Close requested with Alt+F4. The app may ask you to save your work.", target);

        // A partial SendInput may have pressed Alt or F4. Repair only the key state:
        // never repeat F4-down, which could close a newly active window a second time.
        var delivered = keys.Take((int)Math.Min(sent, (uint)keys.Length)).ToList();
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var recovery = BuildCloseRecovery(heldKeys, delivered);
            if (recovery.Length == 0) break;
            uint recovered = SendCloseKeys(recovery, out int recoveryError);
            LastTargetDiagnostic += $"; keyRecovery{attempt + 1}={recovered}/{recovery.Length}; recoveryError={recoveryError}";
            delivered.AddRange(recovery.Take((int)Math.Min(recovered, (uint)recovery.Length)));
        }
        bool recoveredKeys = BuildCloseRecovery(heldKeys, delivered).Length == 0;
        string problem = sent == 0 ? "Windows did not accept Alt+F4."
            : $"Windows accepted only {sent} of {keys.Length} keyboard events for Alt+F4.";
        problem += closeError == 0 ? " Keyboard input may be blocked by Windows or the active app."
            : $" Windows error {closeError}: {new System.ComponentModel.Win32Exception(closeError).Message}";
        if (!recoveredKeys) problem += " Keyboard-state recovery was also blocked; press and release Alt and F4.";
        return new(false, problem, target);
    }

    private static readonly ushort[] CloseInterferingModifiers = [0xA0, 0xA1, 0xA2, 0xA3, 0x5B, 0x5C];
    private static readonly ushort[] CloseModifierKeys = [.. CloseInterferingModifiers, 0xA4, 0xA5];
    internal readonly record struct CloseKey(ushort Key, bool Up);

    // Keep the user's held Alt in place. Other held modifiers must not transform
    // Alt+F4 into Ctrl+Alt+F4 or Win+Alt+F4; restore them in the same serial batch.
    internal static CloseKey[] BuildCloseShortcut(IReadOnlySet<ushort> held)
    {
        var keys = new List<CloseKey>();
        foreach (ushort key in CloseInterferingModifiers)
            if (held.Contains(key)) keys.Add(new(key, true));
        bool addAlt = !held.Contains(0xA4) && !held.Contains(0xA5);
        if (addAlt) keys.Add(new(0xA4, false));
        keys.Add(new(0x73, false));
        keys.Add(new(0x73, true));
        if (addAlt) keys.Add(new(0xA4, true));
        foreach (ushort key in CloseInterferingModifiers)
            if (held.Contains(key)) keys.Add(new(key, false));
        return keys.ToArray();
    }

    internal static CloseKey[] BuildCloseRecovery(IReadOnlySet<ushort> held, IReadOnlyList<CloseKey> delivered)
    {
        var current = held.ToHashSet();
        bool pressedF4 = false;
        foreach (var key in delivered)
        {
            if (key.Up) current.Remove(key.Key); else current.Add(key.Key);
            pressedF4 |= key.Key == 0x73 && !key.Up;
        }
        var recovery = new List<CloseKey>();
        if (pressedF4 && current.Contains(0x73)) recovery.Add(new(0x73, true));
        foreach (ushort key in CloseModifierKeys)
            if (current.Contains(key) && !held.Contains(key)) recovery.Add(new(key, true));
        foreach (ushort key in CloseModifierKeys)
            if (held.Contains(key) && !current.Contains(key)) recovery.Add(new(key, false));
        return recovery.ToArray();
    }

    private static uint SendCloseKeys(CloseKey[] keys, out int error)
    {
        // Same checked SendInput/full INPUT contract as Tlamatini's Keyboarder.
        // One batch keeps Alt-down, F4-down/up and Alt-up serialized together.
        var inputs = keys.Select(key => new Input
        {
            Type = 1,
            Data = new InputUnion { Keyboard = new KeyboardInput
            {
                VirtualKey = key.Key,
                Flags = (key.Up ? 2u : 0u) | (key.Key is 0xA3 or 0xA5 or 0x5B or 0x5C ? 1u : 0u)
            } }
        }).ToArray();
        Marshal.SetLastPInvokeError(0);
        uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        error = sent == inputs.Length ? 0 : Marshal.GetLastWin32Error();
        return sent;
    }

    private WindowTarget DescribeCloseTarget(nint handle)
    {
        int processId = 0;
        long processStart = 0;
        string title = "Untitled window", processName = string.Empty, windowClass = string.Empty;
        try
        {
            GetWindowThreadProcessId(handle, out uint nativeProcessId);
            processId = checked((int)nativeProcessId);
            var classText = new StringBuilder(256);
            GetClassNameW(handle, classText, classText.Capacity);
            windowClass = classText.ToString();
            var titleText = new StringBuilder(1024);
            if (GetWindowTextW(handle, titleText, titleText.Capacity) > 0) title = titleText.ToString();
            using var process = Process.GetProcessById(processId);
            processStart = process.StartTime.ToUniversalTime().Ticks;
            processName = process.ProcessName;
        }
        catch (Exception error)
        {
            // Identity/title access is best effort for production Close. Test-only exact
            // identity gates below still refuse an unverified disposable fixture.
            LastTargetDiagnostic += $"; metadata={error.GetType().Name}";
        }
        LastTargetDiagnostic += $"; PID={processId}; startUtcTicks={processStart}; class={windowClass}; titleLength={(title == "Untitled window" ? 0 : title.Length)}";
        return new(handle, processId, processStart, title, processName, windowClass);
    }

    internal void ObserveGrip(GestureFrame frame, GestureDispatchGuard guard)
    {
        if (_corners is CornerGrab corners) UpdateCorners(corners, frame, true, guard, draw: false);
        else if (_grab is Grab grab) UpdateGrab(grab, frame, true, guard, draw: false);
    }

    internal WindowActionResult UpdateMove(GestureFrame frame, bool actionsAllowed, GestureDispatchGuard guard = default)
    {
        if (_corners is CornerGrab corners) return UpdateCorners(corners, frame, actionsAllowed, guard);
        if (_grab is Grab grab) return UpdateGrab(grab, frame, actionsAllowed, guard);
        if (_move is not Move move) return LastResult;
        if (!actionsAllowed) return Cancel("Window movement paused.");
        if (frame.Mirror != move.Mirror) return Cancel("Window placed — camera orientation changed.");
        if (frame.Sequence <= move.LastSequence || frame.TimestampMilliseconds <= move.LastTimestamp ||
            frame.TimestampMilliseconds - move.LastTimestamp > GestureRuntime.MaximumFrameGapMilliseconds)
            return Cancel("Window placed — camera tracking paused.");
        if (frame.TimestampMilliseconds - move.StartedAt > 30_000) return Cancel("Window placed. Repeat the gesture to move again.");
        if (!MatchesCompletion(move.Completion, frame)) return Cancel("Window placed — final signs released.");
        if (!GestureMotion.TryCenter(frame, move.Completion.LeftSign, move.Completion.RightSign, out var center))
            return Cancel("Window placed — the moving hand is no longer tracked.");
        if (!Validate(move.Target, out var problem)) return Cancel(problem);
        if (!FocusMatches(move.Target)) return Cancel("Window placed — the active app changed.");
        move.LastSequence = frame.Sequence;
        move.LastTimestamp = frame.TimestampMilliseconds;
        if (move.Restoring)
        {
            if (IsIconic(move.Target.Handle) || IsZoomed(move.Target.Handle))
                return frame.TimestampMilliseconds - move.StartedAt > 1000 ? Cancel("Windows did not restore the window for moving.") : LastResult;
            if (!GetWindowRect(move.Target.Handle, out var normal)) return Cancel("The window position is unavailable.");
            move.InitialRectangle = normal;
            move.StartCenter = center;
            move.Restoring = false;
        }
        var work = Screen.FromHandle(move.Target.Handle).WorkingArea;
        int width = move.InitialRectangle.Right - move.InitialRectangle.Left;
        int height = move.InitialRectangle.Bottom - move.InitialRectangle.Top;
        int x = move.InitialRectangle.Left + (int)Math.Round((center.X - move.StartCenter.X) * work.Width);
        int y = move.InitialRectangle.Top + (int)Math.Round((center.Y - move.StartCenter.Y) * work.Height);
        // Keep the whole normal window on screen where possible; retain its title bar otherwise.
        x = Math.Clamp(x, width <= work.Width ? work.Left : work.Left - width + 96, Math.Max(work.Left, work.Right - Math.Min(width, 96)));
        if (width <= work.Width) x = Math.Min(x, work.Right - width);
        y = Math.Clamp(y, work.Top, Math.Max(work.Top, work.Bottom - Math.Min(height, height <= work.Height ? height : 48)));
        if (!guard.AllowsInput) return Cancel("Window placed — hand control changed or tracking paused.");
        bool accepted = SetWindowPos(move.Target.Handle, 0, x, y, 0, 0, 0x0001 | 0x0004 | 0x0010 | 0x4000);
        return accepted ? LastResult = new(true, "Moving window. Change a required hand condition to release it.", move.Target, true)
            : Cancel("Windows did not accept the new window position.");
    }

    internal WindowActionResult Expire(long nowMilliseconds)
    {
        long? last = _corners?.LastTimestamp ?? _grab?.LastTimestamp ?? _move?.LastTimestamp;
        return last is long seen && nowMilliseconds >= seen && nowMilliseconds - seen > GestureRuntime.MaximumFrameGapMilliseconds
            ? Cancel("Window placed — camera frames stopped.") : LastResult;
    }

    internal WindowActionResult Cancel(string reason = "Gesture actions paused.")
    {
        ReleaseModifier();
        if (_corners is not null) return EndCorners(reason);
        if (_grab is not null) return EndGrab(reason);
        var target = _move?.Target;
        _move = null;
        return LastResult = new(true, reason, target);
    }

    private void StopMoving()
    {
        _move = null;
        if (_corners is not null) EndCorners("Window placed.");
        if (_grab is not null) EndGrab("Window placed.");
    }

    private bool Validate(WindowTarget target, out string problem, bool dialogs = false)
    {
        if (!TryReadTarget(target.Handle, out var current, out problem, dialogs)) return false;
        if (current!.ProcessId == target.ProcessId && current.ProcessStartUtcTicks == target.ProcessStartUtcTicks && current.WindowClass == target.WindowClass) return true;
        problem = "The active window was replaced. Repeat the gesture.";
        return false;
    }

    private bool TryReadTarget(nint handle, out WindowTarget? target, out string problem, bool dialogs = false)
    {
        target = null;
        problem = "There is no active window. Focus the app, then repeat the gesture.";
        LastTargetDiagnostic = $"HWND=0x{handle.ToInt64():X}";
        if (handle == 0) return false;
        if (!IsWindow(handle)) { problem = "The active window no longer exists. Repeat the gesture on an open app."; return false; }
        bool visible = IsWindowVisible(handle);
        nint root = GetAncestor(handle, 2), owner = GetWindow(handle, 4);
        GetWindowThreadProcessId(handle, out uint processId);
        var className = new StringBuilder(256);
        int classLength = GetClassNameW(handle, className, className.Capacity);
        string windowClass = className.ToString();
        long extended = GetWindowLongPtrW(handle, -20).ToInt64();
        var title = new StringBuilder(1024);
        int titleLength = GetWindowTextW(handle, title, title.Capacity);
        // Keep native rejection evidence in the application log without recording window contents.
        LastTargetDiagnostic = $"HWND=0x{handle.ToInt64():X}; PID={processId}; visible={visible}; root=0x{root.ToInt64():X}; owner=0x{owner.ToInt64():X}; exstyle=0x{extended:X}; class={windowClass}; titleLength={titleLength}";
        if (!visible) { problem = "The active window is hidden. Focus a visible app, then repeat the gesture."; return false; }
        if (root != handle) { problem = "The active surface is not a top-level app window. Focus the app window and repeat the gesture."; return false; }
        if (_verifiedExternalTestWindow is { } expected && (handle != expected.Handle || processId != expected.ProcessId))
        {
            problem = "The active window is outside this check's verified disposable window. No action was performed.";
            return false;
        }
        if (_ownedTestWindows is not null && (!_ownedTestWindows.Contains(handle) || processId != _ownProcessId))
        {
            problem = "The active window is outside this check's owned test windows. No action was performed.";
            return false;
        }
        if (classLength == 0) { problem = "Windows could not identify the active window's class. Repeat the gesture."; return false; }
        if (windowClass is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
        { problem = "The desktop and taskbar cannot receive window gestures. Focus an app and repeat the gesture."; return false; }
        if (owner != 0 && !dialogs) { problem = "The active window is an owned dialog, which this window-action filter does not support."; return false; }
        if ((extended & 0x80) != 0) { problem = "The active surface is a tool window. Focus the main app window and repeat the gesture."; return false; }
        if ((extended & 0x08000000) != 0) { problem = "The active surface does not accept activation. Focus an app window and repeat the gesture."; return false; }
        if (titleLength == 0) { problem = "The active window has no readable title. Focus a named app window and repeat the gesture."; return false; }
        try
        {
            using var process = Process.GetProcessById(checked((int)processId));
            if (process.SessionId != _sessionId) { problem = "Choose a window in your signed-in Windows session."; return false; }
            if (_ownedTestWindows is null && !IsKnownUnelevated(processId))
            {
                problem = "This app requires administrator access or cannot be verified. Choose an ordinary app window.";
                return false;
            }
            long processStart = process.StartTime.ToUniversalTime().Ticks;
            if (_verifiedExternalTestWindow is { } external &&
                (processStart != external.ProcessStartUtcTicks || windowClass != external.WindowClass))
            {
                problem = "The disposable external window identity changed. No action was performed.";
                return false;
            }
            target = new WindowTarget(handle, process.Id, processStart,
                titleLength > 0 ? title.ToString() : "Untitled window", process.ProcessName, windowClass);
            return true;
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or OverflowException)
        { problem = "The active app closed or its identity could not be verified. Repeat the gesture."; return false; }
    }

    private static bool IsKnownUnelevated(uint processId)
    {
        nint process = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (process == 0) return false;
        try
        {
            if (!OpenProcessToken(process, TokenQuery, out nint token)) return false;
            try { return GetTokenInformation(token, TokenElevation, out int elevated, sizeof(int), out _) && elevated == 0; }
            finally { CloseHandle(token); }
        }
        finally { CloseHandle(process); }
    }
    private static bool FocusMatches(WindowTarget target) => GetForegroundWindow() == target.Handle;
    private static bool MatchesCompletion(GestureCompletion completion, GestureFrame frame)
        => GestureMotion.MatchesCompletion(completion, frame);
    private bool RememberToken(Guid token)
    {
        if (token == Guid.Empty || !_usedTokens.Add(token)) return false;
        _tokenOrder.Enqueue(token);
        while (_tokenOrder.Count > 2048) _usedTokens.Remove(_tokenOrder.Dequeue());
        return true;
    }
    private static WindowActionResult OpenStart()
    {
        if (new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(key => (GetAsyncKeyState(key) & 0x8000) != 0))
            return new(false, "Release the keyboard modifier keys and repeat the gesture.");
        Input[] inputs = [new() { Type = 1, Data = new InputUnion { Keyboard = new KeyboardInput { VirtualKey = 0x5B } } },
            new() { Type = 1, Data = new InputUnion { Keyboard = new KeyboardInput { VirtualKey = 0x5B, Flags = 2 } } }];
        uint count = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        if (count == 1) SendInput(1, [inputs[1]], Marshal.SizeOf<Input>());
        return new(count == inputs.Length, count == inputs.Length ? "Windows Start requested." : "Windows did not accept the Start request.");
    }

    // One Page Up (Re Pág) or Page Down (Av Pág) press for the active window. Never with a
    // modifier held, so it cannot turn into a shortcut such as Ctrl+Page Down.
    private static WindowActionResult PressPage(bool up)
    {
        string key = up ? "Page Up" : "Page Down";
        if (new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(k => (GetAsyncKeyState(k) & 0x8000) != 0))
            return new(false, "Release the keyboard modifier keys and repeat the gesture.");
        ushort virtualKey = (ushort)(up ? 0x21 : 0x22);
        ushort scan = (ushort)MapVirtualKeyW(virtualKey, 0);
        // Flag 1 marks the navigation-key block's Page Up/Down, not the numeric keypad's; 2 releases it.
        Input[] inputs = [new() { Type = 1, Data = new InputUnion { Keyboard = new KeyboardInput { VirtualKey = virtualKey, Scan = scan, Flags = 1 } } },
            new() { Type = 1, Data = new InputUnion { Keyboard = new KeyboardInput { VirtualKey = virtualKey, Scan = scan, Flags = 1 | 2 } } }];
        uint count = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        if (count == 1) SendInput(1, [inputs[1]], Marshal.SizeOf<Input>());
        return new(count == inputs.Length, count == inputs.Length ? $"{key} pressed." : $"Windows did not accept {key}.");
    }

    private sealed class Move(WindowTarget target, GestureCompletion completion, GestureFrame frame, Rectangle rectangle, bool restoring,
        (float X, float Y) center)
    {
        internal WindowTarget Target { get; } = target;
        internal GestureCompletion Completion { get; } = completion;
        internal long StartedAt { get; } = frame.TimestampMilliseconds;
        internal long LastSequence = frame.Sequence, LastTimestamp = frame.TimestampMilliseconds;
        internal Rectangle InitialRectangle = rectangle;
        internal (float X, float Y) StartCenter = center;
        internal bool Restoring = restoring;
        internal bool Mirror { get; } = frame.Mirror;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle { internal int Left, Top, Right, Bottom; }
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
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint handle, out uint processId);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindow(nint handle);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowVisible(nint handle);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsIconic(nint handle);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsZoomed(nint handle);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint handle, uint flags);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint handle, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(nint handle, StringBuilder name, int maximum);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(nint handle, StringBuilder text, int maximum);
    [DllImport("user32.dll")] private static extern nint GetWindowLongPtrW(nint handle, int index);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetWindowRect(nint handle, out Rectangle rectangle);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ShowWindowAsync(nint handle, int command);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowPos(nint handle, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint MapVirtualKeyW(uint code, uint mapType);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);
    [DllImport("kernel32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(nint handle);
    [DllImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool OpenProcessToken(nint process, uint access, out nint token);
    [DllImport("advapi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetTokenInformation(nint token, int informationClass, out int information, int length, out int returnLength);
}
