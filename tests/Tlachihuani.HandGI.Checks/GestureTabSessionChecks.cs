// Tlachihuani — Angela López Mendoza · XAIHT
// Camera-off observations travel through the coordinator and saved gestures to a simulated keyboard.
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Util;
using Key = HandGI.App.WindowGestureActions.CloseKey;
using static HandGI.App.GestureHandCondition;

internal static class GestureTabSessionChecks
{
    private const string Palm = "Open hand", Fist = "Closed fist";
    private const ushort Alt = 0xA4, Ctrl = 0xA2, Tab = 0x09;
    private const int Gap = GestureRuntime.MaximumFrameGapMilliseconds;

    internal static int Run(string output)
    {
        var folder = Path.GetFullPath(Path.Combine(output, "tab-session-" + Guid.NewGuid().ToString("N")));
        string profiles = Directory.GetParent(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!.FullName;
        Require(!folder.StartsWith(profiles + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase),
            "Use a checks folder outside Windows user profiles.");
        Directory.CreateDirectory(folder);
        string? previous = Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                ValidateBindings();
                var keyboard = new FakeGestureTabKeyboard();
                var app = new AppController(new HandGiLog(null), new WindowGestureActions(keyboard));
                try
                {
                    Require(app.Engine is null && app.GestureLibrary.Items.Count == 0, "Expected an empty camera-off profile.");
                    var replay = new Replay(app, keyboard);
                    replay.Advance(separate: false);
                    replay.Advance(separate: true);
                    replay.ReversedCtrl();
                    replay.MeasuredHandLocks();
                    replay.NoisyPalmDown();
                    replay.MultipleTriggers();
                    replay.Interruptions();
                    replay.KeySafety();
                    Require(app.Engine is null, "A replay created a camera engine.");
                }
                finally { app.Shutdown(); }
                Require(!GestureTabKeys.Busy && keyboard.Down.Count == 0, "Shutdown left a key down.");
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", folder);
        try { thread.Start(); thread.Join(); }
        finally { Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", previous); }
        if (failure is not null) { Console.Error.WriteLine(failure); return 1; }
        Console.WriteLine("PASS HandGI modifier sessions with camera off and simulated keys. Profile: " + folder);
        return 0;
    }

    private static GestureDefinition Shortcut(string left, string right, GestureModifier leftKey = GestureModifier.None,
        GestureModifier rightKey = GestureModifier.None, GestureDesktopAction action = GestureDesktopAction.AltTab)
    {
        var definition = GestureRuntimeChecks.Definition((left, right));
        definition.Action = action;
        definition.Name = $"{action} {left} / {right}";
        var state = definition.Sequence.States.Single();
        state.LeftModifier = leftKey;
        state.RightModifier = rightKey;
        return definition;
    }

    // Check the user's example with the real first-run gestures competing, without dispatching to Windows.
    internal static void AlongsideDefaults(GestureDefinition[] shipped)
    {
        foreach (bool separate in new[] { false, true })
        {
            var owner = Shortcut(Palm, separate ? Indifferent : RightTiltedPalm, GestureModifier.Alt);
            var trigger = Shortcut(Indifferent, RightTiltedPalm);
            owner.Sequence.LockMilliseconds = trigger.Sequence.LockMilliseconds = 150;
            var runtime = new GestureRuntime();
            runtime.Configure(separate ? [.. shipped, owner, trigger] : [.. shipped, owner]);
            long sequence = 0;
            GestureCompletion? held = null;
            int presses = 0;
            void Hold(string? sign)
            {
                for (int i = 0; i < 15; i++)
                {
                    var frame = GestureRuntimeChecks.Frame(++sequence, sequence * 40, Palm, sign);
                    if (sign is null) frame = frame with { Right = new(false, 0, null, 0, 0, 0) };
                    var result = runtime.Process(frame);
                    if (result.Completion is not { } step) continue;
                    Require(step.GestureId == owner.Id || separate && step.GestureId == trigger.Id, "A default competed with Alt+Tab.");
                    if (!step.ModifierOnly) presses++;
                    if (held is null)
                    {
                        Require(step.GestureId == owner.Id, "Shortcut arrived before the owner.");
                        runtime.FollowModifier(held = step);
                    }
                }
            }
            Hold(null);
            for (int n = 1; n <= 3; n++)
            {
                Hold(RightTiltedPalm);
                Require(presses == n, $"Shipped library, independent hold={separate}: expected {n} Tab, got {presses}. {runtime.LastResult.Message}");
                Hold(null);
            }
        }
        Console.WriteLine("PASS paired and independent Alt+Tab advance alongside the default gestures.");
    }

    private static void ValidateBindings()
    {
        static void Reject(GestureDefinition invalid)
        {
            Require(GestureLibrary.ValidateDefinition(invalid) is not null, $"Invalid binding accepted: {invalid.Name}.");
            try { new GestureRuntime().Configure([invalid]); }
            catch (ArgumentException) { return; }
            throw new InvalidOperationException($"Matcher accepted invalid binding: {invalid.Name}.");
        }

        foreach (var key in new[] { GestureModifier.Alt, GestureModifier.Ctrl })
        foreach (bool right in new[] { false, true })
        foreach (var sign in GestureStateMachine.Signs.Append(Present).Where(sign => Suits(sign, right)))
        {
            var valid = Shortcut(right ? LeftTiltedPalm : sign, right ? sign : RightTiltedPalm,
                right ? GestureModifier.None : key, right ? key : GestureModifier.None,
                key == GestureModifier.Alt ? GestureDesktopAction.AltTab : GestureDesktopAction.CtrlTab);
            Require(GestureLibrary.ValidateDefinition(valid) is null, $"Unable to bind {key} on {sign}.");
            new GestureRuntime().Configure([valid]);
        }
        Reject(Shortcut(Palm, RightTiltedPalm, GestureModifier.Ctrl));
        Reject(Shortcut(Palm, RightTiltedPalm, GestureModifier.Alt, action: GestureDesktopAction.PageUp));
        Reject(Shortcut(Palm, RightTiltedPalm, GestureModifier.Alt, GestureModifier.Alt));
        Reject(Shortcut(Indifferent, RightTiltedPalm, GestureModifier.Alt));
        Reject(Shortcut(Palm, NotPresent, rightKey: GestureModifier.Alt));
        Reject(Shortcut(Palm, RightTiltedPalm, (GestureModifier)77));
        var mixed = Shortcut(Palm, RightTiltedPalm, GestureModifier.Alt);
        mixed.Sequence.States[0].RightLock = true;
        Reject(mixed);
        var early = GestureRuntimeChecks.Definition((Palm, Fist), (Palm, RightTiltedPalm));
        early.Action = GestureDesktopAction.AltTab;
        early.Sequence.States[0].LeftModifier = GestureModifier.Alt;
        Reject(early);
        Console.WriteLine("PASS library and matcher reject conflicting, unknown, absent and unfinished key locks");
    }

    private sealed class Replay(AppController app, FakeGestureTabKeyboard keyboard)
    {
        private long sequence;
        private long now = 10_000_000;

        private void Configure(params GestureDefinition[] definitions)
        {
            app.SetGestureArmed(false);
            foreach (var item in app.GestureLibrary.Items) app.GestureLibrary.Remove(item.Id);
            foreach (var item in definitions) app.GestureLibrary.Upsert(item);
            var saved = new GestureLibrary(app.GestureLibrary.BasePath);
            foreach (var item in definitions)
            {
                var state = saved.Get(item.Id)?.Sequence.States.Last();
                var expected = item.Sequence.States.Last();
                Require(state is not null && state.LeftSign == expected.LeftSign && state.RightSign == expected.RightSign &&
                    state.LeftModifier == expected.LeftModifier && state.RightModifier == expected.RightModifier,
                    $"Key binding did not survive saving {item.Name}.");
            }
            Restart();
        }

        private void Restart()
        {
            app.SetGestureArmed(false);
            Require(!GestureTabKeys.Busy && keyboard.Down.Count == 0, "The previous hold survived disarming.");
            keyboard.Sent.Clear();
            keyboard.Batches.Clear();
            app.SetGestureArmed(true);
        }

        // Twenty observations per second. Five pictures span a 200 ms hold, six a full release.
        private GestureObservation Frame(string? left, string? right)
        {
            static GestureObservedHand Hand(string? sign, long id) => sign is null ? default :
                IsPalmDirection(sign) ? GestureRuntimeChecks.ObservedPalm(sign) :
                new(true, id, sign, IsSideHand(sign) ? 1f : .95f, id == 1 ? .25f : .75f, .5f, !IsSideHand(sign))
                { Upright = !IsTilted(sign), OpenShape = sign == Palm || IsTilted(sign), FistShape = sign == Fist };
            now += 500_000;
            return new(++sequence, now, Hand(left, 1), Hand(right, 2), false, false, false, 20, keyboard.Foreground);
        }

        private void Send(GestureObservation frame, bool armed = true, int delay = 0) =>
            app.ConsumeGestureObservations([frame], false, armed, now + delay * 10_000L);

        private void Show(string? left, string? right, int frames = 5, bool armed = true)
        {
            for (int i = 0; i < frames; i++) Send(Frame(left, right), armed);
        }

        private void Expect(ushort key, int taps, bool released = false)
        {
            List<Key> expected = [new(key, false)];
            for (int i = 0; i < taps; i++) { expected.Add(new(Tab, false)); expected.Add(new(Tab, true)); }
            if (released) expected.Add(new(key, true));
            var held = released ? GestureModifier.None : key == Ctrl ? GestureModifier.Ctrl : GestureModifier.Alt;
            Require(keyboard.Sent.SequenceEqual(expected) && app.WindowActions.HeldModifier == held &&
                GestureTabKeys.Busy == !released && (released ? keyboard.Down.Count == 0 : keyboard.Down.SetEquals([key])),
                $"Frame {sequence}: expected {taps} Tab presses and {held} held. Saw {string.Join(", ", keyboard.Sent)}. {app.GestureFeedback.Message}");
        }

        internal void NoisyPalmDown()
        {
            var shortcut = Shortcut(LeftPalmDown, Indifferent, GestureModifier.Alt);
            shortcut.Sequence.LockMilliseconds = 25;
            shortcut.Sequence.States.Single().LeftHoldMilliseconds = 100;
            Configure(shortcut, Shortcut(Indifferent, RightTiltedPalm));
            Show(LeftPalmDown, null, 2);
            var missed = Frame(LeftPalmDown, null);
            Send(missed with { Left = missed.Left with { Sign = null, Confidence = 0, Unclear = true } });
            Show(LeftPalmDown, null, 2);
            Require(keyboard.Sent.Count == 0, "An unclear picture paid for the palm hold.");
            Show(LeftPalmDown, null, 10);
            Expect(Alt, 0);
            Show(LeftPalmDown, RightTiltedPalm, 12);
            Expect(Alt, 1);
            Show(null, null, 1);
            Expect(Alt, 1, released: true);
            Console.WriteLine("PASS a short left palm-down lock recovers one unclear reading and releases Alt immediately on loss");
        }

        internal void Advance(bool separate)
        {
            var owner = Shortcut(Palm, separate ? Indifferent : RightTiltedPalm, GestureModifier.Alt);
            if (separate) Configure(owner, Shortcut(Indifferent, RightTiltedPalm));
            else Configure(owner);
            Show(Palm, null);
            if (separate) Expect(Alt, 0);
            else Require(keyboard.Sent.Count == 0, "One hand started a paired shortcut.");
            for (int tap = 1; tap <= 4; tap++)
            {
                Show(Palm, RightTiltedPalm, 4);
                Require(keyboard.Sent.Count(k => k.Key == Tab && !k.Up) == tap - 1, "Tilt acted before its dwell.");
                Show(Palm, RightTiltedPalm, 10);
                Expect(Alt, tap);
                Require(app.WindowActions.ModifierOwner?.GestureId == owner.Id, "Tab stole the original key lock.");
                keyboard.Foreground++; // Alt+Tab may change the foreground after each press.
                if (tap == 1)
                {
                    // Below entry confidence, but the same joints and named score still sustain both signs.
                    for (int i = 0; i < 8; i++)
                    {
                        var frame = Frame(Palm, RightTiltedPalm);
                        Send(frame with
                        {
                            Left = frame.Left with { Confidence = .4f },
                            Right = frame.Right with { Confidence = .4f, NamedSign = RightTiltedPalm, NamedScore = .4f }
                        });
                    }
                    Show(Palm, RightTiltedPalm, 8);
                    Expect(Alt, tap);
                }
                Show(Palm, Fist, 1);
                Show(Palm, RightTiltedPalm, 8);
                Expect(Alt, tap); // A single noisy frame must not rearm the tilt.
                if (tap < 4)
                {
                    Show(Palm, tap == 2 ? null : Fist, 7);
                    Expect(Alt, tap);
                }
            }
            Show(Fist, RightTiltedPalm, 10);
            Expect(Alt, 4, released: true);
            if (separate)
            {
                Show(null, null, 7);
                Show(null, RightTiltedPalm, 10);
                Require(keyboard.Batches.Count == 7 && keyboard.Batches.Last().SequenceEqual(
                    [new Key(Alt, false), new(Tab, false), new(Tab, true), new(Alt, true)]) && keyboard.Down.Count == 0,
                    "The independent right-hand gesture did not return to a standalone Alt+Tab.");
            }
            Console.WriteLine($"PASS {(separate ? "independent" : "paired")} gestures advance four times on one Alt hold without repeats");
        }

        internal void MultipleTriggers()
        {
            Configure(Shortcut(Palm, Indifferent, GestureModifier.Alt), Shortcut(Indifferent, RightTiltedPalm),
                Shortcut(Indifferent, RightTiltedBack));
            Show(Palm, null);
            Show(Palm, RightTiltedPalm);
            Expect(Alt, 1);
            Show(Palm, RightTiltedBack, 9);
            Expect(Alt, 2);
            Show(Palm, null, 8);
            Show(Palm, RightTiltedPalm, 4);
            var pending = Frame(Palm, RightTiltedPalm);
            var released = Frame(LeftTiltedPalm, RightTiltedPalm);
            app.ConsumeGestureObservations([pending, released], false, true, now);
            Show(LeftTiltedPalm, RightTiltedPalm, 8);
            Expect(Alt, 2, released: true);
            Console.WriteLine("PASS different signs advance the same Alt hold and a queued Tab expires on release");
        }

        internal void MeasuredHandLocks()
        {
            foreach (var (left, right, turnedLeft, turnedRight) in new[]
            {
                (LeftSideHand, RightSideHand, Palm, Palm),
                (LeftPalmUp, RightPalmDown, LeftPalmDown, RightPalmUp),
                (LeftPalmDown, RightPalmUp, LeftPalmUp, RightPalmDown)
            })
            foreach (var key in new[] { GestureModifier.Alt, GestureModifier.Ctrl })
            foreach (bool holdRight in new[] { false, true })
            {
                var owner = Shortcut(left, right,
                    holdRight ? GestureModifier.None : key, holdRight ? key : GestureModifier.None,
                    key == GestureModifier.Alt ? GestureDesktopAction.AltTab : GestureDesktopAction.CtrlTab);
                owner.Name = $"Switch with {key} on {(holdRight ? right : left)}";
                Configure(owner);
                var reserved = app.Profile.Classes.Where(c => c.Locked).ToArray();
                Require(reserved.Select(c => c.Ready?.Name).ToHashSet().SetEquals([left, right]) &&
                    reserved.All(c => c.LockedBy.Contains(owner.Name)), $"Wrong static reservations for {owner.Name}.");
                ushort code = key == GestureModifier.Alt ? Alt : Ctrl;
                Show(left, right, 10);
                Expect(code, 1);
                Require(app.Log.Tail().Any(line => line.Contains(owner.Name) &&
                    line.Contains($"Finish L={left}, R={right}")), $"Missing hands in the action log for {owner.Name}.");
                Show(holdRight ? turnedLeft : left, holdRight ? right : turnedRight, 8);
                Expect(code, 1);
                Show(left, right, 8);
                Expect(code, 2);
                Show(holdRight ? left : turnedLeft, holdRight ? turnedRight : right, 8);
                Expect(code, 2, released: true);
                using (app.SuspendGestureActions())
                {
                    app.BeginGesturePractice(owner.Id);
                    Show(left, right, 10, armed: false);
                    var match = app.TakePracticeCompletion()?.Completion;
                    Require(match is not null && match.LeftSign == left && match.RightSign == right && app.TakePracticeCompletion() is null,
                        $"Practice failed to recognize {owner.Name} exactly once.");
                    Expect(code, 2, released: true);
                    app.EndGesturePractice();
                }
                app.GestureLibrary.Remove(owner.Id);
                Require(reserved.All(c => !c.Locked), $"Removing {owner.Name} left a static sign reserved.");
            }
            Console.WriteLine("PASS side hands and palm directions hold Alt or Ctrl across two taps, release on turning, log both signs and practice without input");
        }

        internal void ReversedCtrl()
        {
            Configure(Shortcut(LeftTiltedBack, Palm, rightKey: GestureModifier.Ctrl, action: GestureDesktopAction.CtrlTab));
            Show(LeftTiltedBack, Palm, 8);
            Expect(Ctrl, 1);
            Show(null, Palm, 8);
            Show(LeftTiltedBack, Palm, 8);
            Expect(Ctrl, 2);
            keyboard.Foreground++;
            Show(LeftTiltedBack, Palm, 8);
            Expect(Ctrl, 2, released: true);
            Console.WriteLine("PASS right hand holds Ctrl for left-hand taps, then releases when the active app changes");
        }

        internal void Interruptions()
        {
            var owner = Shortcut(Palm, Indifferent, GestureModifier.Alt);
            Configure(owner);
            void Interrupt(Action stop)
            {
                Restart();
                Show(Palm, null);
                Expect(Alt, 0);
                stop();
                Expect(Alt, 0, released: true);
            }

            Interrupt(() => Send(Frame(null, null)));
            Interrupt(() =>
            {
                var frame = Frame(Palm, null);
                Send(frame with { Left = frame.Left with { TrackId = 9 } });
            });
            Interrupt(() =>
            {
                var frame = Frame(Palm, Palm);
                Send(frame with { Right = frame.Right with { TrackId = frame.Left.TrackId } });
            });
            Interrupt(() => Send(Frame(Palm, Palm) with { HandPresenceUncertain = true }));
            Interrupt(() => Send(Frame(Palm, null) with { Mirror = true }));
            Interrupt(() => Send(Frame(Palm, null) with { Recording = true }));
            Interrupt(() => Send(Frame(Palm, null), delay: Gap + 1));
            Interrupt(() => app.ConsumeGestureObservations([], true, true, now));
            Interrupt(() => app.GestureLibrary.Upsert(owner));
            Interrupt(() => app.ProfileEdited());
            Interrupt(() => Show(LeftTiltedPalm, null, 1));
            Interrupt(() => app.SetGestureArmed(false));
            Show(Palm, RightTiltedPalm, 8, armed: false);
            Expect(Alt, 0, released: true);
            Interrupt(() =>
            {
                app.PollGestureClock(now + Gap * 10_000L);
                Expect(Alt, 0);
                app.PollGestureClock(now + (Gap + 1) * 10_000L);
            });
            now += (Gap + 1) * 10_000L;
            Show(Palm, null, 8);
            Expect(Alt, 0, released: true);
            Interrupt(() =>
            {
                using var pause = app.SuspendGestureActions();
                app.BeginGesturePractice(owner.Id);
                Show(Palm, null, armed: false);
                Require(app.TakePracticeCompletion()?.Completion.ModifierOnly == true, "Practice missed the key lock.");
                app.EndGesturePractice();
            });

            var timed = GestureRuntimeChecks.Definition((Indifferent, Fist), (Indifferent, RightTiltedPalm));
            timed.Action = GestureDesktopAction.AltTab;
            timed.Sequence.TimeWindowSeconds = .2;
            Configure(owner, timed);
            Show(Palm, null);
            Show(Palm, Fist);
            Require(app.GestureFeedback.MatchCount == 1, "The free hand did not begin its timed sequence.");
            Expect(Alt, 0);
            Show(Palm, RightTiltedBack, 7);
            Expect(Alt, 0, released: true);
            Console.WriteLine("PASS tracking loss, disarm, timeouts, stale frames, camera stalls, teaching, edits and practice release Alt");
        }

        internal void KeySafety()
        {
            Configure(Shortcut(Palm, Indifferent, GestureModifier.Alt), Shortcut(Indifferent, RightTiltedPalm),
                Shortcut(Indifferent, RightTiltedBack, action: GestureDesktopAction.CtrlTab));
            const ushort shift = 0xA0;
            keyboard.Down.Add(shift);
            Show(Palm, null);
            Require(keyboard.Sent.Count == 0 && keyboard.Down.Remove(shift), "Interfered with a physical Shift press.");
            Restart();
            Show(Palm, null);
            Show(Palm, RightTiltedBack, 10);
            Expect(Alt, 0);
            Show(Palm, RightTiltedPalm, 4);
            keyboard.Down.Add(shift);
            Show(Palm, RightTiltedPalm, 1);
            Require(keyboard.Down.Remove(shift), "Released a physical Shift during a repeat.");
            Expect(Alt, 0, released: true);
            Restart();
            Show(Palm, null);
            keyboard.Limits.Enqueue(1); // Tab-down succeeds, Tab-up must be recovered before Alt-up.
            Show(Palm, RightTiltedPalm, 8);
            Expect(Alt, 1, released: true);
            Restart();
            Show(Palm, null);
            Expect(Alt, 0); // Leave a live hold for AppController.Shutdown.
            Console.WriteLine("PASS foreign keys, conflicting shortcuts and partial Tab delivery cannot leave an unsafe chord");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
