// Tlachihuani — Angela López Mendoza · XAIHT
// In-memory replay at the classifier and tracking boundaries. No hardware or desktop actions.
using System.Text.Json;
using HandGI.App;
using HandGI.Core.Audio;
using HandGI.Core.Gestures;
using HandGI.Core.Input;
using static HandGI.App.GestureHandCondition;
using static GestureRuntimeChecks;

internal static class SignTuningChecks
{
    private static readonly GestureHandSample Absent = new(false, 0, null, 0, 0, 0);

    internal static void Run()
    {
        Catalog();
        Actions();
        DynamicPersistence();
        Noise();
        IsolatedMiss();
        UnclearRelease();
        SharedClawOpening();
        RearmEvidence();
        IndependentRelease();
        MotionFilter();
        StaticProfiles();
        StaticCompetition();
        StaticActions();
        Console.WriteLine("PASS HandGI per-sign settings, inheritance, snapshots, denoising and action decisions.");
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private static GestureRuntime Runtime(GestureDefinition definition)
    {
        var runtime = new GestureRuntime();
        runtime.Configure([definition]);
        return runtime;
    }

    internal static GestureHandSample Pose(string sign, bool right, float score = .95f) =>
        new(true, right ? 2 : 1, IsJointSign(sign) ? null : sign, score, .5f, .5f)
        {
            Corner = Corner(sign), CornerHeld = Corner(sign),
            ClawOpen = sign == ClawOpen, ClawOpenHeld = sign == ClawOpen,
            ClawClosed = sign == ClawClosed, ClawClosedHeld = sign == ClawClosed,
            PinchRatio = sign == ClawOpen ? .6f : .1f
        };

    private static void Catalog()
    {
        foreach (bool right in new[] { false, true })
        foreach (string sign in GestureStateMachine.Signs.Where(s => Suits(s, right)))
        {
            string label = $"{sign}, {(right ? "right" : "left")}";
            var def = Definition(right ? (Indifferent, sign) : (sign, Indifferent));
            def.Action = GestureDesktopAction.MoveWindow;
            def.MinimumConfidence = .95f;
            var stage = def.Sequence.States.Single();
            stage.LeftLock = !right;
            stage.RightLock = right;
            stage.LeftHoldMilliseconds = stage.RightHoldMilliseconds = 20;
            var settings = GestureMotionSettings.Default with
            {
                LockMilliseconds = 20, ConfirmationFrames = 3, ConfidencePercent = 40, KeepConfidencePercent = 25
            };
            if (right) stage.RightMotion = settings;
            else stage.LeftMotion = settings;
            var strong = Pose(sign, right, IsExclusivePose(sign) ? 1f : .4f);
            var weak = strong with
            {
                Sign = null, Confidence = 0, NamedSign = sign, NamedScore = .15f,
                Corner = default, ClawOpen = false, ClawClosed = false
            };
            GestureFrame At(int ms, GestureHandSample hand) =>
                new(ms + 1, ms, right ? Absent : hand, right ? hand : Absent);
            var runtime = Runtime(def);
            var weakOnly = Runtime(def);
            foreach (int ms in new[] { 0, 20, 40, 60 })
                Require(weakOnly.Process(At(ms, weak)).Completion is null, $"Weak evidence acquired {label}.");
            Require(runtime.Process(At(0, strong)).Completion is null &&
                runtime.Process(At(20, strong)).Completion is null, $"Early lock for {label}.");
            var lockFrame = At(40, strong);
            var completion = runtime.Process(lockFrame).Completion ?? throw new InvalidOperationException($"No lock for {label}.");
            var tracker = new GrabTracker(completion, lockFrame);
            // Edge-on and horizontal hands require the current measurement, even with a high named score.
            if (IsExclusivePose(sign))
            {
                Require(!Sustains(weak with { NamedScore = 1 }, sign, .4f, .25f), $"Named evidence alone sustained {label}.");
                Require(!Matches(strong with { PalmFacing = true }, sign) &&
                    !Matches(strong with { BackFacing = true }, sign) &&
                    !Matches(strong with { Upright = IsPalmDirection(sign) }, sign), $"A conflicting hand orientation matched {label}.");
            }
            var retained = IsExclusivePose(sign) ? strong : weak;
            Require(tracker.Anchored && tracker.Motion == settings && tracker.Update(At(60, retained)) == GrabHold.Held,
                $"Handoff dropped the sign or its retention settings for {label}.");
            Require(tracker.Update(At(80, retained with { TrackId = 3 })) != GrabHold.Held, $"Track substitution for {label}.");
        }
    }

    private static void Actions()
    {
        foreach (var action in Enum.GetValues<GestureDesktopAction>())
        {
            if (action is GestureDesktopAction.None or GestureDesktopAction.ResizeWindow) continue;
            var def = Definition((Indifferent, "Open hand"), (Indifferent, "Closed fist"));
            def.Action = action;
            var first = def.Sequence.States[0];
            var last = def.Sequence.States[1];
            first.RightHoldMilliseconds = last.RightHoldMilliseconds = 20;
            first.RightMotion = new() { ConfidencePercent = 40 };
            last.RightMotion = new() { ConfidencePercent = 90, ConfirmationFrames = 3 };
            var runtime = Runtime(def);
            for (int ms = 0; ms <= 120; ms += 20)
            {
                var hand = ms < 40 ? Pose("Open hand", true, .4f) : Pose("Closed fist", true, ms == 40 ? .89f : .9f);
                var completion = runtime.Process(new(ms + 1, ms, Absent, hand)).Completion;
                Require(ms == 100 ? completion?.Action == action && completion.RightMotion == last.RightMotion : completion is null,
                    $"{action} did not respect the independent thresholds and confirmation counts at {ms} ms.");
            }
        }
    }

    private static void DynamicPersistence()
    {
        var def = Definition((FrontLeftFrame, BackRightFrame));
        def.Action = GestureDesktopAction.ResizeWindow;
        var stage = def.Sequence.States.Single();
        stage.LeftLock = stage.RightLock = true;
        var legacy = JsonSerializer.SerializeToElement(stage);
        Require(!legacy.TryGetProperty("LeftMotion", out _) && !legacy.TryGetProperty("RightMotion", out _),
            "Default motion changed the existing saved stage format.");
        var left = new GestureMotionSettings { LockMilliseconds = 30, ConfirmationFrames = 2, JitterBand = .015 };
        var right = new GestureMotionSettings { LockMilliseconds = 10, ConfirmationFrames = 4, InertiaMilliseconds = 80 };
        stage.LeftMotion = left;
        stage.RightMotion = right;
        stage.LeftHoldMilliseconds = stage.RightHoldMilliseconds = 20;
        using var envelope = JsonDocument.Parse(GestureLibrary.SnapshotBytes([def.Clone()], 1));
        using var payload = JsonDocument.Parse(envelope.RootElement.GetProperty("Payload").GetString()!);
        var restored = payload.RootElement.GetProperty("Gestures")[0].Deserialize<GestureDefinition>()!;
        var runtime = Runtime(restored);
        restored.Sequence.States.Single().LeftMotion = GestureMotionSettings.Default;
        for (int ms = 0; ms <= 50; ms += 10)
        {
            var completion = runtime.Process(new(ms + 1, ms, Pose(FrontLeftFrame, false), Pose(BackRightFrame, true))).Completion;
            Require(ms < 50 ? completion is null : completion is { LeftLock: true, RightLock: true } &&
                completion.Action == GestureDesktopAction.ResizeWindow && completion.LeftMotion == left && completion.RightMotion == right,
                $"Independent resize settings were lost in the snapshot or handoff at {ms} ms.");
        }
        stage.LeftMotion = left with { ConfirmationFrames = 1.5 };
        Require(GestureLibrary.ValidateDefinition(def) is not null, "Fractional confirmation count passed validation.");
        stage.LeftMotion = GestureMotionSettings.Default;
        stage.RightMotion = right with { ConfidencePercent = 24 };
        Require(GestureLibrary.ValidateDefinition(def) is not null, "Invalid right confidence passed validation.");
    }

    private static void Noise()
    {
        var hand = Pose("Thumb up", true, .8f);
        var unclear = hand with { Sign = null, Confidence = 0 };
        var def = Definition((Indifferent, "Thumb up"));
        def.Sequence.LockMilliseconds = GestureStateMachine.DefaultLockMilliseconds;
        var original = Runtime(def);
        foreach (int ms in new[] { 0, 100, 349, 350, 370 })
            Require((original.Process(new(ms + 1, ms, Absent, hand)).Completion != null) == (ms == 350),
                $"Default lock plus hold or one-shot behavior changed at {ms} ms.");

        bool Finishes(GestureMotionSettings rules, GestureHandSample second, GestureHandSample third)
        {
            var stage = def.Sequence.States.Single();
            stage.RightHoldMilliseconds = 20;
            stage.RightMotion = rules;
            var runtime = Runtime(def);
            int ms = 0;
            foreach (var sample in new[] { hand, second, third, hand })
            {
                if (runtime.Process(new(ms + 1, ms, Absent, sample)).Completion != null)
                {
                    Require(ms == 60, $"Noise shortened a hold to {ms} ms.");
                    return true;
                }
                ms += 20;
            }
            return false;
        }

        var entry = new GestureMotionSettings { LockMilliseconds = 40, ConfirmationFrames = 3,
            ConfidencePercent = 80, RequiredEvidencePercent = 75, PrelockGapMilliseconds = 21 };
        Require(Finishes(entry, unclear, hand), "One unclear sample in four should satisfy 75% evidence.");
        Require(!Finishes(entry with { RequiredEvidencePercent = 76 }, unclear, hand), "Evidence threshold ignored.");
        Require(!Finishes(entry with { PrelockGapMilliseconds = 20 }, unclear, hand), "Pre-lock gap exceeded deadline.");
        Require(!Finishes(entry, Pose("Thumb down", true), hand), "An opposing sign bridged confirmation.");
        Require(!Finishes(entry, unclear with { TrackId = 3 }, hand), "A different hand bridged confirmation.");
        var held = entry with { ConfirmationFrames = 2, MissingToleranceMilliseconds = 21 };
        Require(Finishes(held, hand, unclear) && !Finishes(held with { MissingToleranceMilliseconds = 20 }, hand, unclear),
            "Post-lock dropout tolerance did not observe the exact deadline.");
        var weak = unclear with { NamedSign = "Thumb up", NamedScore = .26f };
        held = held with { MissingToleranceMilliseconds = 0 };
        Require(Finishes(held with { KeepConfidencePercent = 25 }, hand, weak) && !Finishes(held, hand, weak),
            "Hysteresis must use the sign's own entry confidence and retention percentage.");
    }

    private static void IsolatedMiss()
    {
        var good = Pose(LeftPalmDown, false);
        var unclear = good with { Sign = null, Confidence = 0, Unclear = true };
        // 50 ms of support, one uncertain observation and another 75 ms of support.
        // A fresh run after the gap cannot finish at this deadline.
        bool Recovered(GestureHandSample gap, GestureMotionSettings? motion = null,
            int firstGap = 50, int secondGap = 50, bool doubleMiss = false, bool weakReturn = false)
        {
            var gesture = Definition((LeftPalmDown, Indifferent));
            gesture.Sequence.LockMilliseconds = 25;
            var state = gesture.Sequence.States.Single();
            state.LeftMotion = motion ?? GestureMotionSettings.Default;
            state.LeftHoldMilliseconds = 100;
            var run = Runtime(gesture);
            bool At(int ms, GestureHandSample sample) =>
                run.Process(new(ms + 1, ms, sample, Absent)).Completion is not null;
            int resume = 50 + firstGap + secondGap;
            Require(!At(0, good) && !At(50, good) && !At(50 + firstGap, gap), "Early palm activation.");
            if (doubleMiss) Require(!At(resume - 10, unclear), "Repeated noise activated a palm.");
            Require(!At(resume, weakReturn ? good with { Confidence = .4f } : good) &&
                !At(resume + 74, good), "An uncertain interval contributed to dwell.");
            return At(resume + 75, good);
        }

        Require(Recovered(unclear) && Recovered(unclear, firstGap: 79, secondGap: 79),
            "One uncertain reading erased a confirmed short lock.");
        Require(!Recovered(unclear, firstGap: 80) && !Recovered(unclear, secondGap: 80) &&
            !Recovered(unclear, doubleMiss: true) && !Recovered(unclear, weakReturn: true),
            "Long, repeated or unconfirmed noise kept a short lock.");
        foreach (var invalid in new[] { Absent, unclear with { TrackId = 5 }, unclear with { FistShape = true },
            unclear with { CenterX = float.NaN }, Pose(LeftPalmUp, false), Pose(ClawClosed, false) })
            Require(!Recovered(invalid), "Conflicting evidence was treated as a single unclear picture.");
        foreach (var strict in new GestureMotionSettings[] { new() { RequiredEvidencePercent = 100 },
            new() { MissingToleranceMilliseconds = 0 }, new() { MissingToleranceMilliseconds = 25 },
            new() { LockMilliseconds = 0 } })
            Require(!Recovered(unclear, strict), "Short lock recovery overrode an explicit limit.");
    }

    private static void UnclearRelease()
    {
        var palm = Pose(LeftPalmDown, false);
        var blur = palm with { Sign = null, Confidence = 0, Unclear = true };
        var other = Pose("Closed fist", true);
        foreach (bool paired in new[] { false, true })
        {
            var gesture = Definition((LeftPalmDown, paired ? "Closed fist" : Indifferent));
            gesture.Sequence.LockMilliseconds = 25;
            var state = gesture.Sequence.States.Single();
            state.LeftHoldMilliseconds = state.RightHoldMilliseconds = 100;
            var run = Runtime(gesture);
            int hits = 0, time = 0;
            void Show(GestureHandSample left, GestureHandSample right, int count)
            {
                for (int i = 0; i < count; ++i, time += 50)
                    if (run.Process(new(time + 1, time, left, right)).Completion is not null) hits++;
            }

            Show(palm, other, 6);
            Require(hits == 1, "The first held palm did not fire exactly once.");
            Show(blur, other, 9);
            Show(palm, other, 7);
            Require(hits == 1, "Visible uncertainty rearmed a held palm.");
            Show(Absent, other, 4);
            Show(blur, other, 1);
            Show(Absent, other, 4);
            Show(palm, other, 7);
            Require(hits == 1, "Uncertainty joined two short releases.");
            Show(blur, Absent, 8);
            Show(palm, other, 7);
            Require(hits == (paired ? 2 : 1), "The other hand released the wrong pair.");
            Show(blur with { TrackId = 9 }, other, 8);
            Show(palm, other, 7);
            Require(hits == (paired ? 3 : 2), "A different track inherited the previous palm.");
            Show(Absent, Absent, 8);
            Show(palm, other, 7);
            Require(hits == (paired ? 4 : 3), "Real absence did not rearm the palm.");
        }
    }

    private static void SharedClawOpening()
    {
        // During a page turn, the thumb gap can be clear just before the fingers
        // point up. A confirmed claw must still work if the turn never follows.
        foreach (bool right in new[] { false, true })
        {
            (string, string) Pair(string sign) => right ? (Indifferent, sign) : (sign, Indifferent);
            var grip = Definition(Pair(ClawOpen), Pair(ClawClosed));
            var page = Definition(Pair(BackOfHand), Pair("Open hand"));
            page.Sequence.TimeWindowSeconds = .2;
            var opening = Pose(ClawOpen, right) with { BackFacing = true, OpenShape = true, Upright = false };
            var turned = opening with { Sign = BackOfHand, Upright = true };
            var finish = Pose("Open hand", right);
            Guid? Replay(GestureHandSample start, GestureHandSample next, int gap = 50, bool closeGrip = false)
            {
                var runtime = new GestureRuntime();
                runtime.Configure([grip, page]);
                GestureRuntimeResult At(int ms, GestureHandSample h) =>
                    runtime.Process(new(ms + 1, ms, right ? Absent : h, right ? h : Absent));
                At(0, start);
                Require(At(200, start).StartedGestureIds?.SequenceEqual([grip.Id]) == true,
                    "The claw opening did not lock on its own.");
                int first = 200 + gap;
                At(first, next);
                if (closeGrip)
                {
                    var closed = Pose(ClawClosed, right);
                    At(first + 50, closed);
                    return At(first + 250, closed).Completion?.GestureId;
                }
                Require(At(first + 150, turned).StartedGestureIds?.Count is not > 0,
                    "A delayed opening borrowed the claw's hold.");
                At(first + 200, turned);
                At(first + 250, finish);
                return At(first + 450, finish).Completion?.GestureId;
            }
            Require(Replay(opening, turned) == page.Id && Replay(opening, turned, 79) == page.Id,
                "The overlapping thumb gap blocked a confirmed page turn.");
            Require(Replay(opening, turned, 80) is null &&
                Replay(opening, turned with { TrackId = 9 }) is null &&
                Replay(opening, turned with { Confidence = .4f }) is null &&
                Replay(opening, turned with { ClawOpen = false }) is null &&
                Replay(opening with { BackFacing = false, PalmFacing = true }, turned) is null &&
                Replay(opening, opening) is null, "An unrelated opening survived pruning.");
            Require(Replay(opening, opening, closeGrip: true) == grip.Id,
                "Waiting for the hand to turn broke the original grip.");
        }
    }

    private static void RearmEvidence()
    {
        var up = Pose("Thumb up", true);
        var down = Pose("Thumb down", true);
        var gap = up with { Sign = null, Confidence = 0 };
        var one = Definition((Indifferent, "Thumb up"));
        var two = Definition((Indifferent, "Thumb down"));
        one.Sequence.States[0].RightHoldMilliseconds = 1;
        two.Sequence.States[0].RightHoldMilliseconds = 1;
        two.Sequence.States[0].RightMotion = new() { ConfirmationFrames = 4 };
        var runtime = new GestureRuntime();
        runtime.Configure([one, two]);
        GestureRuntimeResult At(int ms, GestureHandSample hand) => runtime.Process(new(ms + 1, ms, Absent, hand));
        At(0, up);
        Require(At(50, up).Completion?.GestureId == one.Id, "First sign did not fire.");
        Require(At(100, down).Completion is null && At(230, down).Completion is null &&
            At(350, down).Completion is null && At(390, down).Completion?.GestureId == two.Id,
            "A single frame counted twice at the neutral rearm boundary.");
        one.Sequence.States[0].RightMotion = new()
        {
            ConfirmationFrames = 2, LockMilliseconds = 59, PrelockGapMilliseconds = 100,
            MissingToleranceMilliseconds = 180, RequiredEvidencePercent = 100
        };
        runtime.Configure([one]);
        foreach (int time in new[] { 0, 20, 40, 60, 80, 100, 120, 140, 160 })
            Require((At(time, time is 20 or 80 ? gap : up).Completion is not null) == (time == 160),
                $"A missing frame either passed strict evidence or blocked clean reacquisition at {time} ms.");
    }

    internal static void Shipped(string path)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(path));
        var configured = file.RootElement.GetProperty("HandGI").GetProperty("Gestures")
            .Deserialize<GestureDefinition[]>() ?? throw new InvalidDataException("Missing gesture library.");
        foreach (var item in configured) GestureLibrary.Upgrade(item);
        var active = configured.Where(d => d.Enabled).ToArray();
        Require(active.Length > 0, "No enabled gestures were found.");
        GestureTabSessionChecks.AlongsideDefaults(configured);
        // Run every enabled definition alongside all its real competitors.
        foreach (var item in active)
        {
            foreach (int fps in new[] { 15, 24, 30, 60 })
            {
                var runtime = new GestureRuntime();
                runtime.Configure(configured);
                int frames = 0;
                var completed = new List<GestureCompletion>();
                var step = item.Sequence.States.Single(s => s.Id == item.Sequence.StartStateId);
                for (int depth = 0; depth < item.Sequence.States.Count; depth++)
                {
                    GestureHandSample Input(string? sign, bool right) => sign switch
                    {
                        Indifferent or NotPresent => Absent,
                        Present => Pose("Open hand", right) with { Sign = null, Confidence = 0 },
                        _ => Pose(sign!, right)
                    };
                    // Short clean holds, with unchanged release confidence, stage timing and sign settings.
                    var a = Input(step.LeftSign, false);
                    var b = Input(step.RightSign, true);
                    int samples = Math.Max(3, (int)Math.Ceiling(fps * .32));
                    for (int i = 0; i < samples; i++)
                    {
                        long t = frames * 10_000_000L / fps;
                        var result = runtime.Process(new(++frames, t / 10_000, a, b, PreciseTimestamp100ns: t));
                        if (result.Completion is { } match) completed.Add(match);
                    }
                    if (step.IsFinish) break;
                    var edge = item.Sequence.Transitions.First(e => e.From == step.Id);
                    step = item.Sequence.States.Single(s => s.Id == edge.To);
                }
                Require(completed.Count == 1 && completed[0].GestureId == item.Id && completed[0].Action == item.Action,
                    $"Expected only {item.Name} at {fps} Hz. Saw [{string.Join(", ", completed.Select(c => c.Name))}].");
            }
            Console.WriteLine($"PASS {item.Name} with all {active.Length} definitions enabled at 15, 24, 30 and 60 Hz.");
        }
    }

    private static void IndependentRelease()
    {
        var def = Definition(("Open hand", "Closed fist"));
        def.Action = GestureDesktopAction.MoveWindow;
        var stage = def.Sequence.States.Single();
        stage.LeftLock = stage.RightLock = true;
        stage.LeftMotion = new() { ReleaseFrames = 2, ReleaseMilliseconds = 20, ConfidencePercent = 45 };
        stage.RightMotion = new() { ReleaseFrames = 4, ReleaseMilliseconds = 20, ConfidencePercent = 85 };
        var left = Pose("Open hand", false, .45f);
        var right = Pose("Closed fist", true, .85f);
        var runtime = Runtime(def);
        runtime.Process(new(1, 0, left, right with { Confidence = .84f }));
        runtime.Process(new(2, 20, left, right));
        Require(runtime.Process(new(3, 200, left, right)).Completion is null, "A lane inherited the other hand's looser threshold.");
        var locked = new GestureFrame(4, 220, left, right);
        var ready = runtime.Process(locked).Completion ?? throw new InvalidOperationException("Two independent Move locks could not acquire.");
        foreach (bool releaseLeft in new[] { false, true })
        {
            var tracker = new GrabTracker(ready, locked);
            int samples = releaseLeft ? 2 : 4;
            for (int i = 1; i <= samples; i++)
            {
                var result = tracker.Update(new(4 + i, 220 + i * 20,
                    releaseLeft ? Pose("Closed fist", false) : left, releaseLeft ? right : Pose("Open hand", true)));
                Require(result == (i == samples ? GrabHold.Released : GrabHold.Slipping),
                    $"The {(releaseLeft ? "left" : "right")} release rule was lost on sample {i}.");
            }
        }
    }

    private static void MotionFilter()
    {
        var defaults = GestureMotionSettings.Default;
        var filter = new OneEuroFilter(defaults);
        filter.Reset(0, .5, .5);
        Require(filter.Filter(.033, .9, .5).X == .5 && filter.Filter(.066, .5, .5).X == .5,
            "An isolated spike moved the lock.");
        Require(filter.Filter(.099, .9, .5).X == .5 && filter.Filter(.132, .9, .5).X > .5,
            "A real fast movement was suppressed indefinitely.");
        filter = new(defaults with { SpikeThreshold = 0, InertiaMilliseconds = 120 });
        filter.Reset(0, .5, .5);
        Require(filter.Filter(.033, .9, .5).X is > .5 and < .7 && filter.Filter(.066, 0, 1) == (0d, 1d),
            "Per-sign inertia or the direct endpoint response was lost.");
        static double Reverse(GestureMotionSettings rules)
        {
            var f = new OneEuroFilter(rules);
            f.Reset(0, .5, .5);
            f.Filter(.033, .506, .5);
            return f.Filter(.066, .488, .5).X;
        }
        var jitter = defaults with { JitterBand = .01, NoiseMemoryMilliseconds = 10, JitterMultiplier = 2 };
        Require(Reverse(jitter) == .5 && Reverse(jitter with { JitterMultiplier = 0 }) < .5 &&
            Reverse(jitter with { NoiseMemoryMilliseconds = 1500 }) < .5, "Adaptive jitter controls have no effect.");
    }

    private static void StaticProfiles()
    {
        var profile = GestureProfile.CreateDefault();
        int taught = profile.AddMine("Taught", GestureAction.None);
        profile.Weights = new ClassifierWeights { ClassCount = 2 };
        Require(profile.Classes.All(c => !JsonSerializer.SerializeToElement(c).TryGetProperty("Decision", out _)),
            "Untuned signs should omit their overrides.");
        var rules = new DecisionSettings { Smoothing = .5f, EnterThreshold = .4f, ExitThreshold = .2f,
            EnterFrames = 2, CooldownMs = 40 };
        for (int i = 0; i <= taught; i++)
        {
            var sign = profile.Classes[i];
            sign.Enabled = true;
            sign.Decision = rules.Clone();
            var decider = new GestureDecider(profile, new Sink(), () => false);
            var probabilities = new float[profile.Classes.Count];
            var shape = new HandShapeSignals(sign.Ready?.Source == ReadySignSource.BackOfHand, false, false,
                Upright: sign.Ready?.Label == ReadyGestures.OpenPalmLabel,
                TiltedSign: sign.Ready?.Source == ReadySignSource.Tilt ? sign.Name : null,
                SideSign: sign.Ready?.Source == ReadySignSource.SideHand ? sign.Name : null,
                PalmDirectionSign: sign.Ready?.Source == ReadySignSource.PalmDirection ? sign.Name : null);
            int At(int ms, float score)
            {
                probabilities[i] = score;
                return decider.Update(true, probabilities, .5f, ms, 0, [], shape).ActiveClass;
            }
            Require(At(0, .8f) < 0 && At(20, .8f) == i && At(40, 0) == i && At(60, 0) < 0 &&
                At(80, .8f) < 0 && At(100, .8f) < 0 && At(120, .8f) == i,
                $"Wrong smoothing, entry, exit or cooldown for {sign.Name}.");
            sign.Locked = true;
            Require(At(140, 1) < 0, $"Reserved static sign {sign.Name} kept acting.");
            sign.Locked = false;
            sign.Decision = null;
        }
        profile.Classes[0].Decision = rules.Clone();
        profile.Classes[taught].Decision = new() { EnterFrames = 7 };
        var restored = GestureProfile.FromJson(JsonSerializer.Serialize(profile));
        var snapshot = restored.RuntimeCopy();
        restored.Classes[0].Decision!.EnterFrames = 5;
        Require(snapshot.Classes[0].Decision?.EnterFrames == 2 && snapshot.Classes[1].Decision is null &&
            snapshot.Classes[taught].Decision?.EnterFrames == 7, "Static override was dropped, shared or propagated.");
        int replacement = restored.ReplaceWithMine(0);
        restored.Classes[0].Decision!.EnterFrames = 0;
        Require(restored.Classes[replacement].Decision?.EnterFrames == 5, "Replacement did not inherit an independent override.");
        try { GestureProfile.FromJson(JsonSerializer.Serialize(restored)); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException("Invalid static override passed validation.");
    }

    private static void StaticCompetition()
    {
        var profile = GestureProfile.CreateDefault();
        profile.Decision = new() { Smoothing = 1, EnterThreshold = .9f, EnterFrames = 1 };
        var local = profile.Classes[1];
        local.Enabled = profile.Classes[0].Enabled = true;
        local.Decision = new() { Smoothing = 1, EnterThreshold = .3f, ExitThreshold = .15f, EnterFrames = 1 };
        var probabilities = new float[profile.Classes.Count];
        probabilities[0] = .6f;
        probabilities[1] = .35f;
        int Winner() => new GestureDecider(profile, new Sink(), () => false).Update(true, probabilities, .5f, 0, 0, []).ActiveClass;
        Require(Winner() == 1, "A higher, ineligible score masked the qualifying static sign.");
        local.Decision = null;
        Require(Winner() < 0, "Reset did not restore the profile threshold.");
        profile.Decision.EnterThreshold = .55f;
        Require(Winner() == 0, "Inherited threshold did not follow the profile.");
    }

    private static void StaticActions()
    {
        foreach (var action in Enum.GetValues<GestureAction>())
        {
            var profile = GestureProfile.CreateDefault();
            var sign = profile.Classes[0];
            sign.Enabled = true;
            sign.Action = action;
            sign.Decision = new() { Smoothing = 1, EnterFrames = 1, RepeatMs = 50, AccelerateAfterMs = 100,
                Step = .05f, AcceleratedStep = .1f, LeverGain = .5f, MaxVolume = .68f };
            var sink = new Sink();
            var decider = new GestureDecider(profile, sink, () => true, sink);
            var probabilities = new float[profile.Classes.Count];
            probabilities[0] = 1;
            foreach (int ms in new[] { 0, 49, 50, 99, 100 })
                decider.Update(true, probabilities, ms == 0 ? .5f : .3f, ms, 0, []);
            float expected = action switch
            {
                GestureAction.VolumeUp => .68f, GestureAction.VolumeDown => .3f,
                GestureAction.VolumeLever => .6f, _ => .5f
            };
            Require(Math.Abs(sink.Level - expected) < 1e-5f && sink.Muted == (action == GestureAction.MuteToggle) &&
                sink.Keys.Count == (action switch
                {
                    GestureAction.PageUp or GestureAction.PageDown => 2,
                    GestureAction.AltTab or GestureAction.CtrlTab => 1,
                    _ => 0
                }) &&
                sink.Keys.All(k => k == action), $"Static action parameters ignored for {action}.");
        }
    }

    private sealed class Sink : IVolumeSink, IKeySink
    {
        public float Level { get; private set; } = .5f;
        public bool Muted { get; private set; }
        public event Action<float, bool>? Changed;
        public void SetLevel(float value) { Level = value; Changed?.Invoke(Level, Muted); }
        public void ToggleMute() { Muted = !Muted; Changed?.Invoke(Level, Muted); }
        internal List<GestureAction> Keys { get; } = [];
        public string? Press(GestureAction action) { Keys.Add(action); return null; }
    }
}
