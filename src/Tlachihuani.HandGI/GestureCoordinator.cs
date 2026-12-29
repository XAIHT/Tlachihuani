// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (camera-frame polling; recognized desktop actions are explicitly logged)
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Util;

namespace HandGI.App;

// The UI message loop owns this coordinator. Recognition consumes immutable, same-frame pairs;
// only this coordinator grants permission to dispatch desktop actions.
internal sealed partial class AppController
{
    internal GestureLibrary GestureLibrary { get; }
    internal WindowGestureActions WindowActions { get; }
    private readonly GestureRuntime gestureRuntime = new();
    private readonly GestureAttemptTrace attemptTrace = new();
    private readonly GestureObservation[] gestureReports = new GestureObservation[GestureEngine.GestureObservationCapacity];
    private bool pumpingGestures;
    private double gestureFps;
    private long gestureDeliveryEpoch;
    private bool gestureWasArmed;
    private string gestureActionMessage = "";
    private long gestureActionMessageUntil;
    private int gestureSuspensions;
    private IHandGIHost? gestureHost;
    private GesturePracticeForm? gesturePractice;
    private readonly GestureRuntime practiceRuntime = new();
    private Guid? practiceId;
    // A completion belongs to one camera frame, and a window draws less often than the camera delivers
    // frames. Every practiced completion waits here, with its frame, until the practice window shows it.
    private const int PracticeCompletionLimit = 16;
    private readonly Queue<(GestureCompletion Completion, GestureFrame Frame)> practiceCompletions = new();
    internal string GestureStatus { get; private set; } = "Camera off.";
    internal GestureRuntimeResult GestureFeedback { get; private set; } = new(GestureRuntimeStatus.Idle, "Camera off.");
    /// <summary>The newest practice frame's result. Its completion lasts one frame: take it from <see cref="TakePracticeCompletion"/>.</summary>
    internal GestureRuntimeResult PracticeFeedback => practiceRuntime.LastResult;
    internal GestureFrame? LatestGestureFrame { get; private set; }
    internal bool GesturePracticeVisible => gesturePractice is { IsDisposed: false, Visible: true };
    internal event Action? GestureFeedbackChanged;
    internal event Action<GestureNotification>? GestureNotificationReady;
    internal event Action<GestureLiveFeedback>? GestureLiveFeedbackReady;
    internal GestureLiveFeedback? CurrentLiveFeedback { get; private set; }
    private long nextLiveFeedbackAt;
    private int enabledGestureCount;
    private readonly HashSet<Guid> notifiedGestureTokens = [];
    private readonly Queue<Guid> notifiedGestureOrder = [];
    private int staticNotificationClass = -1;
    private bool staticActionNotified;

    internal void AttachHost(IHandGIHost host) => gestureHost = host;

    private void ConfigureGestures()
    {
        ResetGestureDelivery();
        attemptTrace.Clear();
        var definitions = GestureLibrary.Items;
        gestureRuntime.Configure(definitions);
        enabledGestureCount = definitions.Count(item => item.Enabled);
        ConfigureSequenceSignReservations();
        ApplySignLocks();
        WindowActions.Cancel("The gesture library changed. Start again.");
        if (practiceId is Guid id)
        {
            practiceCompletions.Clear();
            var definition = GestureLibrary.Get(id);
            if (definition is not null && definition.Sequence.Validate() is null)
            {
                definition.Enabled = true;
                practiceRuntime.Configure([definition]);
            }
            else practiceRuntime.Configure([]);
        }
    }

    private void ConfigureSequenceSignReservations()
    {
        var stages = GestureLibrary.Items.Where(item => item.Enabled).SelectMany(item => item.Sequence.States).ToArray();
        static bool Volume(string? sign) => sign is "Thumb up" or "Thumb down";
        static bool Reserve(string? sign, string? other) =>
            !GestureHandCondition.IsSign(other) && (Volume(sign) || GestureHandCondition.IsExclusivePose(sign));
        var left = stages.Where(stage => Reserve(stage.LeftSign, stage.RightSign)).Select(stage => stage.LeftSign!).ToArray();
        var right = stages.Where(stage => Reserve(stage.RightSign, stage.LeftSign)).Select(stage => stage.RightSign!).ToArray();
        HasSequenceVolumeReservations = left.Any(Volume) || right.Any(Volume);
        Engine?.ReserveSequenceSigns(left, right);
    }

    internal bool HasSequenceVolumeReservations { get; private set; }

    /// <summary>A sign in the Statics list is locked because an enabled gesture uses it.</summary>
    internal bool HasSignLocks => Profile.Classes.Any(c => c.Locked);

    /// <summary>
    /// The security lock between the two parts of the Gestures page: a sign that an enabled dynamic gesture
    /// uses (either hand, any stage) is locked in the Statics list, so it works only inside that gesture and
    /// never also changes the sound or presses a key. A taught sign that replaces it is locked with it. The
    /// user's own On choice is kept and comes back when no enabled gesture uses the sign any more.
    /// </summary>
    /// <param name="notify">Hand the new locks to the engine and the windows at once (false: the caller does).</param>
    internal void ApplySignLocks(bool notify = true)
    {
        var users = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var item in GestureLibrary.Items.Where(item => item.Enabled))
            foreach (var stage in item.Sequence.States)
                foreach (string? sign in new[] { stage.LeftSign, stage.RightSign })
                {
                    if (!GestureHandCondition.IsSign(sign)) continue;
                    if (!users.TryGetValue(sign!, out var names)) users[sign!] = names = [];
                    if (!names.Contains(item.Name)) names.Add(item.Name);
                }
        bool changed = false;
        foreach (var sign in Profile.Classes)
        {
            string? name = (sign.IsReadyMade ? sign.Ready : ReadyGestures.Find(sign.ReadyMadeId))?.Name;
            string by = name is not null && users.TryGetValue(name, out var names) ? string.Join(", ", names.Select(n => $"\"{n}\"")) : "";
            if (sign.Locked == by.Length > 0 && sign.LockedBy == by) continue;
            sign.Locked = by.Length > 0;
            sign.LockedBy = by;
            changed = true;
        }
        if (!changed || !notify) return;
        Log.Info(HasSignLocks
            ? "Static signs locked by enabled gestures: " + string.Join("; ", Profile.Classes.Where(c => c.Locked).Select(c => $"{c.Name} ({c.LockedBy})"))
            : "No static sign is locked by a gesture.");
        Engine?.SetProfile(Profile);
        ProfileChanged?.Invoke();
    }

    private void ResetGestureDelivery()
    {
        WindowActions.ReleaseModifier();
        gestureDeliveryEpoch++;
        Engine?.ResetGestureDelivery();
    }

    internal IDisposable SuspendGestureActions()
    {
        ResetGestureDelivery();
        attemptTrace.Clear();
        gestureSuspensions++;
        if (Engine is not null) { Engine.SuppressActions = true; Engine.Armed = false; }
        gestureRuntime.Reset("Editing or practice is open. Desktop control is paused.");
        WindowActions.Cancel("Desktop control is paused.");
        gestureWasArmed = false;
        return new GestureSuspension(this);
    }

    private sealed class GestureSuspension(AppController app) : IDisposable
    {
        private AppController? owner = app;
        public void Dispose()
        {
            if (owner is not AppController app) return;
            owner = null;
            app.ResetGestureDelivery();
            app.gestureSuspensions = Math.Max(0, app.gestureSuspensions - 1);
            if (app.Engine is not null) { app.Engine.Armed = false; app.Engine.SuppressActions = app.gestureSuspensions > 0; }
            app.gestureRuntime.Reset("Hand control is paused. Turn it on when ready.");
            app.WindowActions.Cancel("Hand control is paused.");
            app.gestureWasArmed = false;
        }
    }

    internal void PumpGestures()
    {
        // The service, the practice window and a held window all pump. An action can run the message loop
        // for a moment (Windows calls), so a pump never starts inside another one.
        if (IsClosed || pumpingGestures) return;
        pumpingGestures = true;
        try { PumpGestureFrames(); }
        finally { pumpingGestures = false; }
    }

    private void PumpGestureFrames()
    {
        long now100ns = QpcClock.Now100ns();
        long now = now100ns / 10_000;
        bool running = Engine?.State == EngineState.Running;
        bool armed = running && Engine!.ActionsEnabled && gestureSuspensions == 0;
        SetGestureArmed(armed);
        if (!running)
        {
            if (LatestGestureFrame is not null)
            {
                LatestGestureFrame = null;
                gestureRuntime.Reset("Camera off.");
                practiceRuntime.Reset("Camera off. Start the camera when you are ready.");
                practiceCompletions.Clear();
                WindowActions.Cancel("Camera off.");
            }
            gestureFps = 0;
            GestureStatus = "Camera off.";
            GestureFeedback = new(GestureRuntimeStatus.WaitingForHands, GestureStatus);
            PublishLiveFeedback(false, false, now100ns);
            return;
        }
        var source = Engine!;
        gestureRuntime.CountsSlowPictures = practiceRuntime.CountsSlowPictures = source.SavesWork;
        int count = source.DrainGestureObservations(gestureReports, out bool interrupted, out bool newControlSession, out long generation);
        ConsumeGestureObservations(gestureReports.AsSpan(0, count), interrupted, armed, now100ns, source, generation, newControlSession);
        if (count == 0)
        {
            PollGestureClock(now100ns);
            if (armed) attemptTrace.Observe(GestureFeedback, null, now100ns, Log);
            if (WindowActions.IsMoving)
            {
                var expired = WindowActions.Expire(now);
                if (!WindowActions.IsMoving) RememberActionMessage(expired.Message);
            }
            GestureStatus = Environment.TickCount64 < gestureActionMessageUntil ? gestureActionMessage : GestureFeedback.Message;
            PublishLiveFeedback(true, armed, now100ns);
        }
    }

    internal void PollGestureClock(long now100ns)
    {
        // The final on-time frame may still be in inference. Normal deadlines are decided
        // by captured observations; the wall clock only declares a genuine stream stall.
        if (LatestGestureFrame is not { } latest || now100ns - latest.Timestamp100ns <= GestureRuntime.MaximumFrameGapMilliseconds * 10_000L) return;
        WindowActions.ReleaseModifier();
        gestureRuntime.FollowModifier(null);
        GestureFeedback = gestureRuntime.Expire100ns(now100ns);
        practiceRuntime.Expire100ns(now100ns);
    }

    internal void ConsumeGestureObservations(ReadOnlySpan<GestureObservation> reports, bool interrupted, bool armed, long now100ns,
        GestureEngine? source = null, long generation = 0, bool newControlSession = false)
    {
        if (interrupted)
        {
            attemptTrace.Clear();
            LatestGestureFrame = null;
            const string reason = "Camera observation history changed. Start the gesture again.";
            if (newControlSession)
            {
                gestureRuntime.Reset(reason);
                practiceRuntime.Reset(reason);
            }
            else
            {
                gestureRuntime.InterruptObservations(reason);
                practiceRuntime.InterruptObservations(reason);
            }
            GestureFeedback = gestureRuntime.LastResult;
            WindowActions.Cancel("Camera observation history changed.");
        }
        GestureCompletion? pending = null;
        nint pendingWindow = 0;
        List<GestureFrame>? lockFrames = null;
        long pendingCapture = 0;
        Guid? pendingOwner = null;
        long epoch = gestureDeliveryEpoch;
        void WithholdPending(string reason)
        {
            if (pending is null) return;
            var withheld = pending;
            pending = null;
            lockFrames = null;
            string message = $"Gesture recognized. {reason}";
            Log.Info($"Gesture {withheld.Name}: {message}");
            NotifyGestureCompletion(withheld, GestureNotificationKind.Failure, message);
        }
        for (int i = 0; i < reports.Length; i++)
        {
            if (epoch != gestureDeliveryEpoch || IsClosed)
            {
                WithholdPending("Hand control changed before the action.");
                break;
            }
            var report = reports[i];
            gestureFps = report.Fps;
            var frame = new GestureFrame(report.Sequence, report.Timestamp100ns / 10_000, Sample(report.Left),
                Sample(report.Right), report.Mirror, report.HandPresenceUncertain, report.Timestamp100ns);
            bool newest = i == reports.Length - 1;
            if (report.Recording)
            {
                WithholdPending("Teaching started before the action.");
                PauseForTeaching(frame, now100ns);
                continue;
            }
            long received = Engine is null ? now100ns : QpcClock.Now100ns();
            if (pending is not null)
            {
                if (received - pendingCapture > GestureRuntime.MaximumFrameGapMilliseconds * 10_000L)
                    WithholdPending("The camera update arrived too late to act.");
                else if (pendingWindow == 0 || pendingWindow != report.Foreground)
                    WithholdPending("The active window changed before the action.");
                else if ((lockFrames is not null && lockFrames[0].Mirror != frame.Mirror) || !GestureMotion.StillFinishes(pending, frame))
                    WithholdPending("The finishing hand pose changed before the action.");
            }
            lockFrames?.Add(frame);
            var guard = new GestureDispatchGuard(source, generation, pending is null ? report.Timestamp100ns : pendingCapture);
            ProcessGestureFrame(frame, received / 10_000, armed, received, newest, newest ? pending : null, report.Foreground, guard, lockFrames, pendingOwner);
            if (pendingOwner.HasValue && WindowActions.ModifierOwner?.Token != pendingOwner)
                WithholdPending("The key was released before the next Tab.");
            if (pending is not null && (GestureFeedback.Status != GestureRuntimeStatus.Correct || GestureFeedback.GestureId != pending.GestureId))
                WithholdPending("Tracking changed before the action.");
            if (armed && !newest && GestureFeedback.Completion is { } match)
            {
                WithholdPending("A later gesture finished before the action.");
                pending = match;
                pendingWindow = report.Foreground;
                pendingCapture = frame.Timestamp100ns;
                pendingOwner = WindowActions.ModifierOwner?.Token;
                lockFrames = match.Holds ? [frame] : null;
            }
        }
    }

    private void PauseForTeaching(GestureFrame frame, long now100ns)
    {
        attemptTrace.Clear();
        LatestGestureFrame = frame;
        gestureRuntime.Reset("Teaching a sign. Desktop control is paused.");
        practiceRuntime.Reset("Finish teaching the sign before practicing a sequence.");
        WindowActions.Cancel("Teaching a sign.");
        GestureStatus = gestureRuntime.LastResult.Message;
        GestureFeedback = gestureRuntime.LastResult;
        PublishLiveFeedback(true, false, now100ns, "Teaching · actions paused");
    }

    internal void SetGestureArmed(bool armed)
    {
        if (armed != gestureWasArmed)
        {
            attemptTrace.Clear();
            gestureRuntime.Reset(armed ? "Show the gesture from its first stage." : "Hand control is paused.");
            WindowActions.Cancel("Hand control changed. Start again.");
            gestureWasArmed = armed;
        }
    }

    internal void ProcessGestureFrame(GestureFrame frame, long now, bool armed, long? preciseNow100ns = null,
        bool newest = true, GestureCompletion? pending = null, nint? expectedForeground = null, GestureDispatchGuard guard = default,
        IReadOnlyList<GestureFrame>? lockFrames = null, Guid? pendingOwner = null)
    {
        LatestGestureFrame = frame;
        long received100ns = preciseNow100ns ?? (now is >= 0 and <= long.MaxValue / 10_000 ? now * 10_000 : -1);
        long captured100ns;
        try { captured100ns = frame.Timestamp100ns; }
        catch (OverflowException) { captured100ns = -1; }
        if (now < 0 || received100ns < 0 || captured100ns < 0 || frame.TimestampMilliseconds < 0 ||
            (captured100ns > received100ns && captured100ns - received100ns > 50 * 10_000L) ||
            (received100ns >= captured100ns && received100ns - captured100ns > GestureRuntime.MaximumFrameGapMilliseconds * 10_000L))
        {
            gestureRuntime.InterruptObservations("The camera frame is too old. Start again.");
            practiceRuntime.InterruptObservations("The camera frame is too old. Start again.");
            WindowActions.Cancel("Camera frames stopped.");
            GestureFeedback = gestureRuntime.LastResult;
            GestureStatus = GestureFeedback.Message;
            if (armed) attemptTrace.Observe(GestureFeedback, null, received100ns, Log);
            PublishLiveFeedback(true, armed, received100ns);
            return;
        }
        if (armed) WindowActions.ObserveModifier(frame, guard);
        else WindowActions.ReleaseModifier();
        gestureRuntime.FollowModifier(WindowActions.ModifierOwner);
        var practiceResult = practiceId.HasValue ? practiceRuntime.Process(frame) : null;
        GestureFeedback = gestureRuntime.Process(frame);
        var placementFrame = frame;
        // A queued repeat belongs to one continuous hold. If it expired while this batch was
        // in flight, never reinterpret that Tab as a new standalone Alt+Tab or Ctrl+Tab.
        if (armed && newest && pending is not null && (!pendingOwner.HasValue || pendingOwner == WindowActions.ModifierOwner?.Token) &&
            GestureFeedback.Status == GestureRuntimeStatus.Correct &&
            GestureFeedback.GestureId == pending.GestureId && GestureFeedback.Completion is null && GestureMotion.StillFinishes(pending, frame))
        {
            // Recheck the sign on the newest frame, but anchor a lock at the instant it completed.
            if (pending.Holds && lockFrames is { Count: > 0 }) placementFrame = lockFrames[0];
            GestureFeedback = GestureFeedback with { Status = GestureRuntimeStatus.Correct, Completion = pending,
                GestureId = pending.GestureId, GestureName = pending.Name };
        }
        if (armed) attemptTrace.Observe(GestureFeedback, frame, received100ns, Log);
        GestureStatus = GestureFeedback.Message;
        // A held window belongs to its locked sign alone: another attempt that fails or
        // overlaps never drops it. It ends only when that sign is released (or on a stop).
        if (GestureFeedback.Status is GestureRuntimeStatus.Cancelled or GestureRuntimeStatus.Ambiguous && !WindowActions.IsGrabbing)
            WindowActions.Cancel(GestureStatus);
        // Every captured sample contributes to motion and release timing, even when several
        // arrive in a single UI tick. Only the newest one may issue another placement.
        if (armed && !newest && WindowActions.IsGrabbing)
            WindowActions.ObserveGrip(frame, guard);
        if (armed && newest)
        {
            if (WindowActions.IsMoving) RememberActionMessage(WindowActions.UpdateMove(frame, true, guard).Message);
            if (GestureFeedback.Completion is { } held && WindowActions.IsGrabbing)
            {
                // While a window is held, no other gesture acts: let go of the window first.
                Log.Info($"Gesture {held.Name}: recognized while a window is held; no action. Let go of the window first.");
            }
            else if (GestureFeedback.Completion is { } completion)
            {
                var action = WindowActions.Execute(completion, placementFrame, true, expectedForeground, guard);
                if (action.Success && completion.HasModifier) gestureRuntime.FollowModifier(WindowActions.ModifierOwner);
                if (action.Success && completion.Holds && lockFrames is not null && !ReferenceEquals(placementFrame, frame))
                {
                    // The initial request is already sent (or saved for restore). The next display
                    // tick can now follow the latest contact without losing intermediate samples.
                    for (int i = 1; i < lockFrames.Count && WindowActions.IsGrabbing; i++)
                        WindowActions.ObserveGrip(lockFrames[i], guard);
                }
                GestureStatus = action.Message;
                RememberActionMessage(action.Message);
                Log.Info($"Gesture {completion.Name}: {action.Message} Finish L={completion.LeftSign}, R={completion.RightSign}." +
                    (action.Target is { } target ? $" Target: {target.Title}; PID {target.ProcessId}; window 0x{target.Handle:X}." : "") +
                    (!action.Success && WindowActions.LastTargetDiagnostic is { Length: > 0 } diagnostic ? $" Native target: {diagnostic}" : ""));
                NotifyGestureCompletion(completion, action.Success ? GestureNotificationKind.Success : GestureNotificationKind.Failure,
                    action.Message, action.Target?.Handle ?? 0);
            }
        }
        else if (!armed)
        {
            WindowActions.Cancel("Hand control is paused.");
            if (!practiceId.HasValue && GestureFeedback.Completion is { } paused)
                NotifyGestureCompletion(paused, GestureNotificationKind.Paused,
                    "Hand control is paused. No action was performed. Turn on hand control to use this gesture.");
        }
        if (practiceResult?.Completion is { } practiced)
        {
            practiceCompletions.Enqueue((practiced, frame));
            while (practiceCompletions.Count > PracticeCompletionLimit) practiceCompletions.Dequeue();
            NotifyGestureCompletion(practiced, GestureNotificationKind.Practice,
                "Practice only — no real window action. Your gesture was recognized correctly.");
        }
        if (armed && Environment.TickCount64 < gestureActionMessageUntil) GestureStatus = gestureActionMessage;
        else if (!armed && gestureSuspensions == 0) GestureStatus = "Paused · " + GestureStatus;
        if (newest)
        {
            PublishLiveFeedback(true, armed, received100ns);
            GestureFeedbackChanged?.Invoke();
        }
    }

    // The resident service publishes recognition before completion, even when no settings
    // window requests a camera preview. UI delivery is bounded to ten snapshots per second.
    private void PublishLiveFeedback(bool running, bool armed, long now100ns, string? stateOverride = null)
    {
        long tick = Environment.TickCount64;
        if (tick < nextLiveFeedbackAt) return;
        nextLiveFeedbackAt = tick + 100;
        var frame = LatestGestureFrame;
        long? age = null;
        if (frame is not null)
        {
            try { age = Math.Max(0, (now100ns - frame.Timestamp100ns) / 10_000); }
            catch (OverflowException) { age = long.MaxValue; }
        }
        bool fresh = running && frame is not null && age <= GestureRuntime.MaximumFrameGapMilliseconds;
        bool practicing = practiceId.HasValue;
        var feedback = practicing ? practiceRuntime.LastResult : GestureFeedback;
        string state = stateOverride ?? (!running ? Engine?.State switch
        {
            EngineState.Starting or EngineState.Preparing => "Camera starting",
            EngineState.Faulted => "Camera error",
            _ => "Camera off"
        } : !fresh ? "Camera frames stopped" : practicing ? "Practice · actions paused"
            : gestureSuspensions > 0 ? "Editing · actions paused" : armed ? "Live · control on" : "Live · control paused");
        string hands = !running ? "Start the camera when you are ready."
            : !fresh ? frame is null ? "Waiting for the first camera frame." : $"Last camera frame: {age} ms ago."
            : DescribeLiveHand("L", frame!.Left, frame.HandPresenceUncertain) + "   |   " + DescribeLiveHand("R", frame.Right, frame.HandPresenceUncertain) +
                (frame.HandPresenceUncertain ? " · tracking uncertain" : "");
        string progress = feedback.Message;
        if (!running) progress = "No desktop action is running.";
        else if (!fresh) progress = "Recognition is waiting for fresh camera frames.";
        else if (feedback.GestureName is { Length: > 0 } name &&
            feedback.Status is GestureRuntimeStatus.Correct or GestureRuntimeStatus.Cancelled or GestureRuntimeStatus.Ambiguous or GestureRuntimeStatus.Released)
            // A completed pose remains latched until released. Keep that guidance (and
            // cancellation/ambiguity reasons) visible instead of repeating a full stage.
            progress = $"{name} · {feedback.Message}";
        else if (feedback.GestureName is { Length: > 0 } activeName)
        {
            progress = $"{activeName} · stage {feedback.MatchCount}/{feedback.TotalStages}";
            if (feedback.ExpectedLeft is not null || feedback.ExpectedRight is not null)
                progress += $" · next L: {feedback.ExpectedLeft ?? "—"}, R: {feedback.ExpectedRight ?? "—"}";
            if (feedback.RemainingMilliseconds is long remaining) progress += $" · {remaining / 1000d:0.0}s";
            if (feedback.Status is GestureRuntimeStatus.Holding) progress += " · hold steady";
        }
        else if (!practicing && enabledGestureCount == 0)
            progress = "No window gestures are on. Static sound signs remain available.";
        if (armed && WindowActions.HeldModifier is GestureModifier.Alt or GestureModifier.Ctrl)
            progress = $"{WindowActions.HeldModifier} held · Show the other sign again to advance. Relax the holding hand to release.";
        var value = new GestureLiveFeedback(running, armed, practicing, fresh, state, hands, progress,
            feedback.Status, enabledGestureCount, running ? gestureFps : 0, frame, age);
        if (value == CurrentLiveFeedback) return;
        CurrentLiveFeedback = value;
        GestureLiveFeedbackReady?.Invoke(value);
    }

    private static string DescribeLiveHand(string side, GestureHandSample hand, bool uncertain)
    {
        if (!hand.Visible) return side + (uncertain ? ": tracking uncertain" : ": no hand");
        if (hand.TrackId <= 0) return side + ": hand detected · tracking";
        // The claws and the hand frames come from the hand's shape, not from the sign model.
        string claw = hand.Corner != HandGI.Core.Vision.WindowCorner.None ? $" · frame, {GestureHandCondition.CornerName(hand.Corner)}"
            : hand.ClawClosed ? " · claw closed" : hand.ClawOpen ? " · claw open" : "";
        if (string.IsNullOrWhiteSpace(hand.Sign)) return side + (claw.Length > 0 ? ": " + claw[3..] : ": hand detected · unknown sign");
        if (GestureHandCondition.IsExclusivePose(hand.Sign)) return $"{side}: {hand.Sign} (hand shape)";
        float confidence = float.IsFinite(hand.Confidence) ? Math.Clamp(hand.Confidence, 0, 1) : 0;
        return $"{side}: {hand.Sign} {confidence:P0}" + (hand.LandmarkCorroborated ? " (shape + model)" : "") + claw;
    }

    private void NotifyGestureCompletion(GestureCompletion completion, GestureNotificationKind kind, string message, nint target = 0)
    {
        if (!notifiedGestureTokens.Add(completion.Token)) return;
        notifiedGestureOrder.Enqueue(completion.Token);
        while (notifiedGestureOrder.Count > 128) notifiedGestureTokens.Remove(notifiedGestureOrder.Dequeue());
        GestureNotificationReady?.Invoke(new(completion.Token, completion.Name, message, kind, target));
    }

    // Started is already the static recognizer's stable-sign event, not a camera frame.
    // Report one action outcome per held sign; its volume-repeat events keep using the meter.
    internal void NotifyStaticGesture(GestureEvent value)
    {
        if (IsClosed) return;
        if (value.Kind == GestureEventKind.Ended)
        {
            if (staticNotificationClass == value.ClassIndex) staticNotificationClass = -1;
            return;
        }
        // A sequence practice reports its selected gesture, not incidental volume signs
        // inside that sequence. Those signs cannot perform sound actions during practice.
        if (practiceId.HasValue || gestureSuspensions > 0) return;
        if (value.Kind == GestureEventKind.Started)
        {
            staticNotificationClass = value.ClassIndex;
            staticActionNotified = value.DryRun || value.Action == GestureAction.None;
            // Volume steps and mute produce an Action in this same engine update. Use
            // that result once instead of showing both Started and Action notifications.
            if (!value.DryRun && value.Action is not (GestureAction.None or GestureAction.VolumeLever)) return;
            string message = value.DryRun ? PausedText(value.Action)
                : value.Action == GestureAction.None ? "No action is assigned to this gesture."
                : "Move your hand to adjust the sound volume.";
            GestureNotificationReady?.Invoke(new(Guid.NewGuid(), value.ClassName, message,
                value.DryRun ? GestureNotificationKind.Paused : GestureNotificationKind.Success));
        }
        else if (value.Kind == GestureEventKind.Action &&
            (staticNotificationClass != value.ClassIndex || !staticActionNotified))
        {
            staticNotificationClass = value.ClassIndex;
            staticActionNotified = true;
            GestureNotificationReady?.Invoke(new(Guid.NewGuid(), value.ClassName,
                value.DryRun ? PausedText(value.Action)
                    : PressesKey(value.Action) ? value.Description : $"Sound action requested: {value.Description}",
                value.DryRun ? GestureNotificationKind.Paused : GestureNotificationKind.Success));
        }
    }

    /// <summary>Page Up and Page Down press a key instead of changing the sound.</summary>
    internal static bool PressesKey(GestureAction action) => action is GestureAction.PageUp or GestureAction.PageDown
        or GestureAction.AltTab or GestureAction.CtrlTab;

    private static string PausedText(GestureAction action) => PressesKey(action)
        ? "Hand control is paused. No key was pressed."
        : "Hand control is paused. No sound action was performed.";

    private void RememberActionMessage(string message)
    {
        gestureActionMessage = message;
        gestureActionMessageUntil = Environment.TickCount64 + 4000;
    }

    internal static GestureHandSample Sample(GestureObservedHand hand) => new(hand.Visible, hand.TrackId,
        hand.Sign, hand.Confidence, hand.CenterX, hand.CenterY)
    {
        LandmarkCorroborated = hand.LandmarkCorroborated, OpenShape = hand.OpenShape, FistShape = hand.FistShape,
        Upright = hand.Upright, BackFacing = hand.BackFacing, PalmFacing = hand.PalmFacing,
        NamedSign = hand.NamedSign, NamedScore = hand.NamedScore,
        PinchRatio = hand.Visible ? hand.PinchRatio : float.NaN, ClawClosed = hand.ClawClosed, ClawOpen = hand.ClawOpen,
        ClawClosedHeld = hand.ClawClosedHeld, ClawOpenHeld = hand.ClawOpenHeld,
        Corner = hand.Corner, CornerHeld = hand.CornerHeld, Framing = hand.Framing, CornerUnsure = hand.CornerUnsure,
        ClawPoint = hand.Visible ? hand.ClawPoint : null, CornerPoint = hand.Visible ? hand.CornerPoint : null,
        ClawRoom = hand.Visible ? hand.ClawRoom : null, CornerRoom = hand.Visible ? hand.CornerRoom : null,
        HandRoom = hand.Visible ? hand.HandRoom : null,
        Unclear = hand.Unclear,
        PossiblePalmDown = hand.PossiblePalmDown,
    };

    internal void BeginGesturePractice(Guid id)
    {
        var definition = GestureLibrary.Get(id) ?? throw new InvalidOperationException("This gesture no longer exists.");
        var problem = definition.Sequence.Validate();
        if (problem is not null) throw new InvalidOperationException(problem);
        definition.Enabled = true; // Practice a disabled gesture without enabling it in the library.
        ResetGestureDelivery();
        practiceCompletions.Clear();
        practiceRuntime.Configure([definition]);
        practiceId = id;
    }
    internal void ResetGesturePractice() { ResetGestureDelivery(); practiceCompletions.Clear(); practiceRuntime.Reset(); }
    internal void EndGesturePractice() { ResetGestureDelivery(); practiceCompletions.Clear(); practiceId = null; practiceRuntime.Configure([]); }

    /// <summary>
    /// The next practiced gesture the window has not shown yet, with the camera frame that finished it. The
    /// service and the window both consume camera frames, several at a time, so the newest result alone
    /// would miss every gesture that finished just before its last frame.
    /// </summary>
    internal (GestureCompletion Completion, GestureFrame Frame)? TakePracticeCompletion() =>
        practiceCompletions.TryDequeue(out var next) ? next : null;

    internal void ShowGesturePractice(IWin32Window owner, Guid id)
    {
        if (gestureHost is null) throw new InvalidOperationException("Open practice from the HandGI window.");
        if (gesturePractice is { IsDisposed: false }) { gesturePractice.Activate(); return; }
        var definition = GestureLibrary.Get(id) ?? throw new InvalidOperationException("This gesture no longer exists.");
        using var suspend = SuspendGestureActions();
        BeginGesturePractice(id);
        using var form = new GesturePracticeForm(gestureHost, definition);
        gesturePractice = form;
        try { form.ShowDialog(owner); }
        finally { gesturePractice = null; EndGesturePractice(); }
    }

    private void CloseGestureWindows()
    {
        gesturePractice?.Close();
        WindowActions.GrabTick -= OnGrabTick;
        WindowActions.Cancel("HandGI is closing.");
        WindowActions.CloseKeyboard();
        WindowActions.CloseIndicator();
    }

    // While a window is held, the lock shape's display ticks also pump camera frames, so the window
    // follows the newest hand position at the monitor's rate instead of waiting for the 33 ms timer.
    private void OnGrabTick()
    {
        if (!IsClosed) PumpGestures();
    }
}

// A stop/fault or a fast pause-resume can occur after the UI drained an observation.
// Recheck the producing epoch and the original finish age at the native input boundary.
internal readonly record struct GestureDispatchGuard(GestureEngine? Source, long Generation, long Captured100ns)
{
    internal bool AllowsInput => Source is null || Source.AllowsGestureDispatch(Generation) &&
        QpcClock.Now100ns() - Captured100ns <= GestureRuntime.MaximumFrameGapMilliseconds * 10_000L;
}
