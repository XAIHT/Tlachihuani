// Tlachihuani — Angela López Mendoza · XAIHT
using System.Globalization;
using System.Text.Json.Nodes;
using HandGI.Core.Capture;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Gpu;
using Tlachihuani.Contracts;
using Tlachihuani.Windows;

namespace HandGI.App;

// What Tlamatini's agent Tlachihuani-Controller can do in HandGI (docs/controller-door.md). It uses the
// same library, profile and settings as HandGI's windows, so an open window shows every change at
// once, and HandGI's own rules have the last word. A gesture is always saved switched off. While a
// HandGI window waits for the person (editing, practice, a question), changes answer "busy".
internal sealed class HandGIAbilities(IHandGIHost host, Action<Guid> practice, Func<IReadOnlyList<HandGIAbilities.Seen>> lastSigns)
{
    internal sealed record Seen(DateTime At, string Hand, string Shows);
    private readonly AppController app = host.App;
    private GestureLibrary Library => app.GestureLibrary;

    internal Task<AbilityStep> PrepareAsync(AbilityCall call)
    {
        if (AbilityList.Protection(call.Ability) != "R" && WindowWaiting() is { } window)
            throw new AbilityException("busy", $"HandGI is waiting in its window \"{window}\". Nothing was changed.", "Finish or close that window, then ask again.");
        AbilityStep step = call.Ability switch
        {
            "handgi.signs.list" => AbilityStep.Now(ListSigns),
            "handgi.sign.set" => SetSign(call),
            "handgi.sign.switch" => SwitchSign(call),
            "handgi.sign.tune" => TuneSign(call),
            "handgi.gestures.list" => AbilityStep.Now(ListGestures),
            "handgi.gesture.read" => ReadGesture(call),
            "handgi.gesture.save" => SaveGesture(call),
            "handgi.gesture.switch" => SwitchGesture(call),
            "handgi.gesture.change" => ChangeGesture(call),
            "handgi.gesture.motion" => TuneMotion(call),
            "handgi.gesture.rename" => RenameGesture(call),
            "handgi.gesture.duplicate" => DuplicateGesture(call),
            "handgi.gesture.preset" => AddPreset(call),
            "handgi.gesture.import" => ImportGesture(call),
            "handgi.gesture.export" => ExportGesture(call),
            "handgi.gesture.delete" => DeleteGesture(call),
            "handgi.practice" => Practice(call),
            "handgi.last_signs" => AbilityStep.Now(LastSigns),
            "handgi.settings.list" => new(ListSettingsAsync),
            "handgi.setting.set" => SetSetting(call),
            _ => throw new AbilityException("refused", $"HandGI does not do \"{call.Ability}\".")
        };
        return Task.FromResult(step);
    }

    // The window HandGI is waiting in: a gesture being edited or practiced, a sign being taught, a question.
    private static string? WindowWaiting()
    {
        var modal = Application.OpenForms.Cast<Form>().LastOrDefault(form => form is { Modal: true, Visible: true });
        return modal is null ? null : modal.Text;
    }

    private static AbilityException Refused(string message, string next = "") => new("refused", message, next);

    // ---- signs (Statics) --------------------------------------------------------------------

    // A built-in sign that the person replaced with their own is off and works only through theirs.
    private GestureClass[] Signs() => [.. app.Profile.Classes.Where(sign => !sign.IsReadyMade
        || !app.Profile.Classes.Any(own => !own.IsReadyMade && own.ReadyMadeId == sign.ReadyMadeId))];

    private GestureClass Sign(AbilityCall call) => AbilityList.Pick(Signs(), call.Word("sign"), sign => sign.Name, "sign", "Say: list signs");

    // Works with HandGI's own id, the name in the ability list or the words of HandGI's window.
    private static T Action<T>(string wanted, IReadOnlyList<T> choices, Func<T, string> describe, string listed) where T : struct, Enum
    {
        string fold = AbilityList.Fold(wanted);
        var names = (AbilityList.Copy()[listed] as JsonArray ?? []).OfType<JsonObject>().ToDictionary(item => (string)item["id"]!, item => (string)item["label"]!);
        foreach (var choice in choices)
            if (fold == AbilityList.Fold(choice.ToString()) || fold == AbilityList.Fold(describe(choice)) || names.TryGetValue(choice.ToString(), out var label) && fold == AbilityList.Fold(label))
                return choice;
        throw Refused($"\"{wanted}\" is not something HandGI can do here. Choose one of: {string.Join(", ", choices.Select(describe))}.", "Say: list actions");
    }

    private static string About(GestureClass sign) => $"{sign.Name}: {SettingsForm.Describe(sign.Action)} · {(sign.Locked ? "locked by " + sign.LockedBy : sign.Enabled ? "on" : "off")}"
        + (sign.Decision is null ? "" : " · its own settings") + (sign.IsReadyMade ? "" : " · taught by you");

    private AbilityOutcome ListSigns()
    {
        var signs = Signs();
        return AbilityOutcome.Of($"HandGI has {signs.Length} signs; {signs.Count(sign => sign.Enabled && !sign.Locked && sign.Action != GestureAction.None)} work now.",
            detail: AbilityOutcome.Lines(signs.Select(About)), nextStep: app.Profile.NeedsTraining ? "Your own signs still need to be learned: in HandGI press Learn." : "",
            more: [("taught", new JsonArray([.. signs.Where(sign => !sign.IsReadyMade).Select(sign => (JsonNode?)sign.Name)]))]);
    }

    // Changes one sign and saves it. If the file cannot be written, the sign goes back to what it was.
    private AbilityOutcome ChangeSign(GestureClass sign, Action change)
    {
        if (!app.Profile.Classes.Contains(sign)) throw Refused("The sign list changed meanwhile. Nothing was changed.", "Say: list signs");
        var (action, enabled, decision) = (sign.Action, sign.Enabled, sign.Decision);
        change();
        try { app.ProfileEdited(); app.SaveProfile(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            (sign.Action, sign.Enabled, sign.Decision) = (action, enabled, decision);
            app.ProfileEdited();
            throw new AbilityException("failed", "HandGI could not save the signs, so nothing was changed: " + ex.Message);
        }
        TraceLog.I($"HandGI sign, asked by Tlamatini: {About(sign)}");
        string next = sign.Locked ? $"An enabled gesture uses this sign ({sign.LockedBy}), so here it does nothing until that gesture is off."
            : sign.Enabled && sign.Action != GestureAction.None && !host.HandControlOn ? "Hand control is paused. Say: turn hand control on" : "";
        return AbilityOutcome.Of($"{About(sign)}.", changed: true, state: sign.Locked ? "locked" : sign.Enabled ? "on" : "off", nextStep: next);
    }

    private AbilityStep SetSign(AbilityCall call)
    {
        var sign = Sign(call);
        var action = Action(call.Word("action"), SettingsForm.Choices, SettingsForm.Describe, "static_actions");
        return AbilityStep.Now(() => ChangeSign(sign, () => { sign.Action = action; sign.Enabled = action != GestureAction.None || sign.Enabled; }));
    }

    private AbilityStep SwitchSign(AbilityCall call)
    {
        var sign = Sign(call);
        bool on = call.Switch("on");
        if (on && sign.Action == GestureAction.None) throw Refused($"{sign.Name} has no action yet.", $"Say what it does, for example: set sign {sign.Name} to Mute");
        return AbilityStep.Now(() => ChangeSign(sign, () => sign.Enabled = on));
    }

    private AbilityStep TuneSign(AbilityCall call)
    {
        var sign = Sign(call);
        var fields = StaticSignFields.For(sign.Action).ToArray();
        string wanted = call.Word("setting");
        // The held step of a volume sign and the repeat of a page key start with the same setting.
        if (StaticSignFields.IsVolumeStep(sign.Action) && AbilityList.Fold(wanted) == "first repeat delay") wanted = "Held step delay";
        var field = fields.FirstOrDefault(item => AbilityList.Fold(item.Title) == AbilityList.Fold(wanted))
            ?? throw Refused($"{sign.Name} has no setting \"{wanted}\" while it is: {SettingsForm.Describe(sign.Action)}. It has: {string.Join(", ", fields.Select(item => item.Title))}.");
        double number = call.Number("value");
        if (number < (double)field.Minimum || number > (double)field.Maximum) throw Refused($"{field.Title} goes from {Text(field.Minimum)} to {Text(field.Maximum)} {field.Unit}.");
        var draft = (sign.Decision ?? app.Profile.Decision).Clone();
        field.Write(draft, Math.Round((decimal)number, field.Precision));
        if (!draft.IsValid()) throw Refused(StaticSignFields.Invalid);
        return AbilityStep.Now(() =>
        {
            var done = ChangeSign(sign, () => sign.Decision = draft);
            done.Result["message"] = $"{sign.Name}: {field.Title} is now {Text(field.Read(sign.Decision!))} {field.Unit}.";
            done.Result["value"] = Text(field.Read(sign.Decision!));
            return done;
        });
    }

    private static string Text(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string Text(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    // ---- gestures (Dynamics) ----------------------------------------------------------------

    private GestureDefinition Gesture(AbilityCall call) => AbilityList.Pick(Library.Items, call.Word("gesture"), item => item.Name, "gesture", "Say: list gestures");

    private GestureDefinition Now(Guid id) => Library.Get(id) ?? throw Refused("That gesture no longer exists. Nothing was changed.", "Say: list gestures");

    private AbilityOutcome ListGestures()
    {
        var items = Library.Summaries;
        return AbilityOutcome.Of(items.Count == 0 ? "There are no gestures yet." : $"There are {items.Count} gestures; {items.Count(item => item.Enabled)} are on.",
            detail: AbilityOutcome.Lines(items.Select(item => $"{item.Name}: {GestureLibrary.Describe(item.Action)} · {(item.Enabled ? "on" : "off")} · {item.StageCount} stage{(item.StageCount == 1 ? "" : "s")}")),
            nextStep: Library.LastLoadProblem ?? "");
    }

    // The stages from the start, in the order the gesture is made; the rest, if any, at the end.
    private static List<GestureState> Ordered(GestureStateMachine sequence)
    {
        var order = new List<GestureState>();
        var pending = new Queue<Guid>();
        if (sequence.StartStateId is { } start) pending.Enqueue(start);
        while (pending.TryDequeue(out var id))
        {
            if (sequence.States.FirstOrDefault(state => state.Id == id) is not { } state || order.Contains(state)) continue;
            order.Add(state);
            foreach (var edge in sequence.Transitions.Where(edge => edge.From == id)) pending.Enqueue(edge.To);
        }
        order.AddRange(sequence.States.Where(state => !order.Contains(state)));
        return order;
    }

    // In the words Tlachihuani-Controller reads, so a gesture can be read, changed and saved again.
    internal static string Describe(GestureStateMachine sequence)
    {
        var order = Ordered(sequence);
        var lines = new List<string>();
        for (int i = 0; i < order.Count; i++)
        {
            var state = order[i];
            var before = sequence.Transitions.Where(edge => edge.To == state.Id).Select(edge => order.FindIndex(other => other.Id == edge.From) + 1).Order().ToArray();
            var parts = new List<string>
            {
                $"left {state.LeftSign ?? GestureHandCondition.Indifferent} {state.LeftHoldMilliseconds} ms", $"right {state.RightSign ?? GestureHandCondition.Indifferent} {state.RightHoldMilliseconds} ms"
            };
            if (state.LeftLock) parts.Add("left lock");
            if (state.RightLock) parts.Add("right lock");
            if (state.LeftModifier != GestureModifier.None) parts.Add("left " + state.LeftModifier);
            if (state.RightModifier != GestureModifier.None) parts.Add("right " + state.RightModifier);
            if (state.IsFinish) parts.Add("finish");
            lines.Add($"stage {i + 1}{(before.Length == 0 ? "" : " after " + string.Join(" and ", before))}: {string.Join(", ", parts)}");
            foreach (var (hand, motion) in new[] { ("left", state.LeftMotion), ("right", state.RightMotion) })
                foreach (var field in GestureMotionSettings.Fields.Where(field => field.Read(motion) != field.Read(GestureMotionSettings.Default)))
                    lines.Add($"    {hand} hand · {field.Group}: {field.Label} = {Text(field.Read(motion))} {field.Unit}".TrimEnd());
        }
        return AbilityOutcome.Lines(lines);
    }

    private AbilityOutcome Shown(GestureDefinition item, string message, bool changed, string next = "") => AbilityOutcome.Of(message, changed,
        detail: $"{item.Name}\naction: {GestureLibrary.Describe(item.Action)}\nswitched {(item.Enabled ? "on" : "off")}\nconfidence: {Text(Math.Round(item.MinimumConfidence * 100, 1))}%\n"
            + $"time limit: {Text(item.Sequence.TimeWindowSeconds)} s\nlock time: {item.Sequence.LockMilliseconds} ms\n{Describe(item.Sequence)}",
        state: item.Enabled ? "on" : "off", nextStep: next, more: [("gesture_id", item.Id.ToString()), ("gesture_name", item.Name)]);

    private AbilityStep ReadGesture(AbilityCall call)
    {
        var item = Gesture(call);
        return AbilityStep.Now(() => Shown(item, $"{item.Name}: {GestureLibrary.Describe(item.Action)}, {(item.Enabled ? "on" : "off")}.", false));
    }

    // Saves one change through HandGI's library, which keeps the old file when it cannot write, and reads it back.
    private AbilityOutcome Accept(GestureDefinition item, Func<GestureDefinition, string> message, string next = "")
    {
        Library.Upsert(item);
        var saved = Now(item.Id);
        TraceLog.I($"HandGI gesture, asked by Tlamatini: {message(saved)}");
        return Shown(saved, message(saved), true, next);
    }

    private const string TryIt = "Say: practice it. When it works, say: turn it on";

    private AbilityStep SaveGesture(AbilityCall call)
    {
        string name = string.Join(' ', call.Word("name").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var same = Library.Items.FirstOrDefault(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (same is not null && !call.Switch("replace")) throw Refused($"There is already a gesture called \"{same.Name}\".", "Choose another name, or say that you want to replace it.");
        var action = Action(call.Word("action"), GestureLibrary.Actions, GestureLibrary.Describe, "gesture_actions");
        if (action == GestureDesktopAction.None) throw Refused("Choose what the gesture does, for example Close window.");
        var item = new GestureDefinition
        {
            Name = name, Action = action, Enabled = false, MinimumConfidence = (float)(call.Number("confidence", 55) / 100),
            Sequence = Build((JsonArray)call.Args["stages"]!, call.Number("time_seconds", 5), (int)call.Number("lock_ms", GestureStateMachine.DefaultLockMilliseconds))
        };
        if (same is not null)
        {
            item.Id = same.Id;
            // The movement settings stay with each hand that keeps its sign in the same stage.
            var (before, after) = (Ordered(same.Sequence), Ordered(item.Sequence));
            for (int i = 0; i < Math.Min(before.Count, after.Count); i++)
            {
                if (before[i].LeftSign == after[i].LeftSign) after[i].LeftMotion = before[i].LeftMotion;
                if (before[i].RightSign == after[i].RightSign) after[i].RightMotion = before[i].RightMotion;
            }
        }
        if ((GestureLibrary.ValidateDefinition(item) ?? item.Sequence.Validate() ?? GestureLibrary.ActionProblem(item.Sequence, action)) is { } problem) throw Refused(problem);
        if (same is null && Library.Summaries.Count >= GestureLibrary.MaximumGestures) throw Refused("The library can hold up to 1,000 gestures.");
        return AbilityStep.Now(() => Accept(item, saved => $"\"{saved.Name}\" is saved, switched off.", TryIt))
            with { Checked = AbilityOutcome.Of($"\"{name}\" follows HandGI's rules. It was not saved.", detail: Describe(item.Sequence)) };
    }

    // The stages of a request, as the diagram HandGI's editor would draw.
    private static GestureStateMachine Build(JsonArray stages, double seconds, int lockMilliseconds)
    {
        if (stages.Count > GestureStateMachine.MaxStates) throw Refused("A gesture can contain up to 100 stages.");
        var sequence = new GestureStateMachine { TimeWindowSeconds = seconds, LockMilliseconds = lockMilliseconds };
        var made = new Dictionary<int, GestureState>();
        var after = new Dictionary<int, int[]>();
        var rows = new Dictionary<int, int>();
        int previous = 0;
        foreach (var node in stages)
        {
            if (node is not JsonObject stage) throw Refused("One of the stages cannot be read.");
            int number = Whole(stage["number"], made.Count + 1, 1, 100_000, "The number of a stage");
            var before = stage["after"] is JsonArray { Count: > 0 } list ? list.Select(item => Whole(item, 0, 1, 100_000, "The number after \"after\"")).ToArray() : made.Count == 0 ? [] : new[] { previous };
            int depth = before.Length == 0 ? 0 : 1 + before.Min(item => made.TryGetValue(item, out var from) ? (int)Math.Round((from.Y - 80) / 112) : 0);
            int column = rows.GetValueOrDefault(depth);
            rows[depth] = column + 1;
            GestureState state;
            try { state = sequence.AddState(Condition(stage, "left"), Condition(stage, "right"), 80 + column * 320, 80 + depth * 112); }
            catch (ArgumentException ex) { throw Refused($"Stage {number}: {ex.Message.Split(" (Parameter")[0]}"); }
            if (!made.TryAdd(number, state)) throw Refused($"There are two stages with the number {number}.");
            after[number] = before;
            previous = number;
            state.LeftHoldMilliseconds = Whole(stage["left_hold_ms"], GestureRuntime.DwellMilliseconds, 1, 10_000, $"Stage {number}: the left hold in ms");
            state.RightHoldMilliseconds = Whole(stage["right_hold_ms"], GestureRuntime.DwellMilliseconds, 1, 10_000, $"Stage {number}: the right hold in ms");
            state.LeftLock = Yes(stage["left_lock"]);
            state.RightLock = Yes(stage["right_lock"]);
            state.LeftModifier = Key(stage["left_key"]);
            state.RightModifier = Key(stage["right_key"]);
            state.IsFinish = Yes(stage["finish"]);
        }
        if (made.Count > 0 && !made.Values.Any(state => state.IsFinish)) made[previous].IsFinish = true;
        foreach (var (number, before) in after)
            foreach (int from in before)
            {
                if (!made.TryGetValue(from, out var source)) throw Refused($"Stage {number} comes after stage {from}, which does not exist.");
                try { sequence.Connect(source.Id, made[number].Id); }
                catch (InvalidOperationException ex) { throw Refused($"Stage {from} to stage {number}: {ex.Message}"); }
            }
        return sequence;
    }

    private static bool Yes(JsonNode? node) => node is JsonValue value && value.GetValueKind() == System.Text.Json.JsonValueKind.True;

    private static int Whole(JsonNode? node, int otherwise, int low, int high, string what)
    {
        if (node is null) return otherwise;
        if (AbilityList.Number(node) is not { } number || number != Math.Truncate(number) || number < low || number > high) throw Refused($"{what} must be {low} to {high}.");
        return (int)number;
    }

    private static GestureModifier Key(JsonNode? node) => AbilityList.Fold(node?.ToString()) switch
    {
        "" => GestureModifier.None, "alt" => GestureModifier.Alt, "ctrl" => GestureModifier.Ctrl, _ => throw Refused("A hand can hold Alt or Ctrl.")
    };

    private static string Condition(JsonObject stage, string hand)
    {
        string wanted = stage[hand]?.ToString() ?? "";
        return wanted.Length == 0 ? GestureHandCondition.Indifferent
            : AbilityList.Pick(GestureStateMachine.ConditionsFor(rightHand: hand == "right"), wanted, name => name, $"sign for the {hand} hand", "Say: list signs");
    }

    private AbilityStep SwitchGesture(AbilityCall call)
    {
        var found = Gesture(call);
        bool on = call.Switch("on");
        var draft = found.Clone();
        draft.Enabled = on;
        if (GestureLibrary.ValidateDefinition(draft) is { } problem) throw Refused(problem);
        return AbilityStep.Now(() =>
        {
            var item = Now(found.Id);
            item.Enabled = on;
            return Accept(item, saved => $"\"{saved.Name}\" is {(saved.Enabled ? "on" : "off")}.",
                on && !host.HandControlOn ? "Hand control is paused. Say: turn hand control on" : "");
        });
    }

    private AbilityStep ChangeGesture(AbilityCall call)
    {
        var found = Gesture(call);
        string setting = call.Word("setting").ToLowerInvariant(), text = call.Word("value");
        Action<GestureDefinition> change;
        if (setting == "action")
        {
            var action = Action(text, GestureLibrary.Actions, GestureLibrary.Describe, "gesture_actions");
            change = item => { item.Action = action; if (action == GestureDesktopAction.None) item.Enabled = false; };
        }
        else
        {
            double number = AbilityList.Number(text.Split(' ')[0]) ?? throw Refused($"Write the new {setting} as a number.");
            change = setting switch
            {
                "confidence" => item => item.MinimumConfidence = (float)(number / 100),
                "time limit" => item => item.Sequence.TimeWindowSeconds = number,
                _ when number != Math.Truncate(number) || Math.Abs(number) > 1_000_000 => throw Refused("The lock time is a whole number of milliseconds."),
                _ => item => item.Sequence.LockMilliseconds = (int)number
            };
        }
        var draft = found.Clone();
        change(draft);
        if ((GestureLibrary.ValidateDefinition(draft) ?? GestureLibrary.ActionProblem(draft.Sequence, draft.Action)) is { } problem) throw Refused(problem);
        return AbilityStep.Now(() =>
        {
            var item = Now(found.Id);
            change(item);
            return Accept(item, saved => $"\"{saved.Name}\": the {setting} was changed.");
        });
    }

    // "Inertia", or "Metric: Stride" when two groups have a setting with the same name.
    internal static GestureMotionField MotionField(string wanted)
    {
        string fold = AbilityList.Fold(wanted);
        var found = GestureMotionSettings.Fields.Where(field => fold == AbilityList.Fold(field.Label) || fold == AbilityList.Fold(field.Group + " " + field.Label)).ToArray();
        if (found.Length == 1) return found[0];
        if (found.Length > 1) throw Refused($"There are {found.Length} settings called {found[0].Label}. Say which one: {string.Join(" or ", found.Select(field => $"{field.Group}: {field.Label}"))}.");
        throw Refused($"There is no movement setting called \"{wanted}\". They are: {string.Join(", ", GestureMotionSettings.Fields.Select(field => field.Label).Distinct())}.");
    }

    private AbilityStep TuneMotion(AbilityCall call)
    {
        var found = Gesture(call);
        var field = MotionField(call.Word("setting"));
        int stage = (int)call.Number("stage");
        bool left = call.Word("hand").Equals("left", StringComparison.OrdinalIgnoreCase);
        double number = call.Number("value");
        void Change(GestureDefinition item)
        {
            var order = Ordered(item.Sequence);
            if (stage < 1 || stage > order.Count) throw Refused($"\"{item.Name}\" has {order.Count} stages.");
            var state = order[stage - 1];
            var motion = field.Write(left ? state.LeftMotion : state.RightMotion, number);
            if (motion.Validate() is { } problem) throw Refused(problem);
            if (left) state.LeftMotion = motion; else state.RightMotion = motion;
        }
        Change(found.Clone());
        return AbilityStep.Now(() =>
        {
            var item = Now(found.Id);
            Change(item);
            return Accept(item, saved => $"\"{saved.Name}\", stage {stage}, {(left ? "left" : "right")} hand: {field.Label} is now "
                + $"{Text(field.Read(left ? Ordered(saved.Sequence)[stage - 1].LeftMotion : Ordered(saved.Sequence)[stage - 1].RightMotion))} {field.Unit}.".Replace(" .", "."));
        });
    }

    private AbilityStep RenameGesture(AbilityCall call)
    {
        var found = Gesture(call);
        string name = string.Join(' ', call.Word("new_name").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (Library.ContainsName(name, found.Id)) throw Refused("Another gesture already has that name. Choose a different name.");
        return AbilityStep.Now(() =>
        {
            var item = Now(found.Id);
            item.Name = name;
            return Accept(item, saved => $"\"{found.Name}\" is now called \"{saved.Name}\".");
        });
    }

    private AbilityStep DuplicateGesture(AbilityCall call)
    {
        var found = Gesture(call);
        return AbilityStep.Now(() => Shown(Now(Library.Duplicate(found.Id).Id), $"\"{found.Name}\" was copied. The copy is switched off.", true, TryIt));
    }

    private AbilityStep AddPreset(AbilityCall call)
    {
        string path = call.Word("preset") == "resize" ? GestureLibraryView.BothHandsPresetPath : GestureLibraryView.RightHandClosePresetPath;
        return AbilityStep.Now(() => Added(Library.Import(path)));
    }

    private AbilityOutcome Added(Guid id)
    {
        var item = Now(id);
        TraceLog.I($"HandGI gesture, asked by Tlamatini: \"{item.Name}\" was added, switched off");
        return Shown(item, $"\"{item.Name}\" was added, switched off.", true, TryIt);
    }

    private const string GestureFile = ".handgi.json";

    // A file on this computer, by its full path. A network place is never opened from a request.
    private static string LocalFile(string path)
    {
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
            throw Refused("Write the whole path of a file on this computer, for example C:\\Users\\me\\Documents\\gesture.handgi.json.");
        path = Path.GetFullPath(path);
        if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || path.IndexOf(':', 2) >= 0) throw Refused($"A HandGI gesture file ends in {GestureFile}.");
        return path;
    }

    private AbilityStep ImportGesture(AbilityCall call)
    {
        string path = LocalFile(call.Word("path"));
        if (!File.Exists(path)) throw Refused("That file does not exist.");
        return AbilityStep.Now(() => Added(Library.Import(path)));
    }

    private AbilityStep ExportGesture(AbilityCall call)
    {
        var item = Gesture(call);
        string path = LocalFile(call.Word("path"));
        if (!path.EndsWith(GestureFile, StringComparison.OrdinalIgnoreCase)) throw Refused($"The file name must end in {GestureFile}.");
        if (Path.Exists(path)) throw Refused("There is already a file with that name. It was not replaced.", "Choose another name.");
        if (!Directory.Exists(Path.GetDirectoryName(path))) throw Refused("That folder does not exist.");
        return AbilityStep.Now(() =>
        {
            Library.Export(item.Id, path);
            return AbilityOutcome.Of($"\"{item.Name}\" was copied to {path}.", changed: true, value: path, more: [("gesture_name", item.Name)]);
        });
    }

    private AbilityStep DeleteGesture(AbilityCall call)
    {
        var item = Gesture(call);
        return AbilityStep.Now(() =>
        {
            Now(item.Id);
            Library.Remove(item.Id);
            if (Library.Get(item.Id) is not null) throw new AbilityException("failed", "HandGI did not delete the gesture.");
            TraceLog.I($"HandGI gesture deleted, asked by Tlamatini and approved by the person: \"{item.Name}\"");
            return AbilityOutcome.Of($"\"{item.Name}\" was deleted.", changed: true, more: [("gesture_name", item.Name)]);
        })
        with { Names = new Dictionary<string, string> { ["gesture"] = item.Name }, Detail = $"{GestureLibrary.Describe(item.Action)} · {(item.Enabled ? "on" : "off")}" };
    }

    private AbilityStep Practice(AbilityCall call)
    {
        var item = Gesture(call);
        if (item.Sequence.Validate() is { } problem) throw Refused($"\"{item.Name}\" is not complete: {problem}");
        return AbilityStep.Now(() =>
        {
            practice(item.Id);
            bool camera = app.Engine?.IsRunning == true || host.Starting;
            return AbilityOutcome.Of($"The practice window of \"{item.Name}\" is open. Practicing does not touch your windows.", state: "practice",
                nextStep: camera ? "Make the gesture in front of the camera, then close the practice window." : "The camera is off. Turn it on in HandGI → Camera.",
                more: [("gesture_id", item.Id.ToString()), ("gesture_name", item.Name)]);
        });
    }

    private AbilityOutcome LastSigns()
    {
        var seen = lastSigns();
        bool camera = app.Engine?.IsRunning == true;
        return AbilityOutcome.Of(seen.Count == 0 ? camera ? "The camera has not seen a hand yet." : "The camera is off, so HandGI sees no hands."
                : $"{seen[^1].Hand}: {seen[^1].Shows}.",
            detail: AbilityOutcome.Lines(seen.Select(item => $"{item.At:HH:mm:ss} {item.Hand}: {item.Shows}")),
            state: camera ? "watching" : "camera_off", nextStep: camera ? "" : "Turn the camera on in HandGI → Camera.");
    }

    // ---- settings ---------------------------------------------------------------------------

    private sealed record Switchable(string Name, Func<AppSettings, bool> Read, Action<AppController, bool> Write, bool Restart = false);

    private static readonly Switchable[] switches =
    [
        new("Mirror", s => s.Mirror, (app, on) => { app.Settings.Mirror = on; app.Engine?.SetMirror(on); }),
        new("Preview", s => s.Preview, (app, on) => app.Settings.Preview = on, Restart: true),
        new("Volume display", s => s.ShowOsd, (app, on) => app.Settings.ShowOsd = on),
        new("Gesture banner", s => s.ShowGestureBanner, (app, on) => app.SetGestureBannerVisible(on)),
        new("Start with hand control on", s => s.StartArmed, (app, on) => app.Settings.StartArmed = on),
        new("Share the camera", s => s.SharedCamera, (app, on) => app.Settings.SharedCamera = on, Restart: true),
    ];
    internal static IReadOnlyList<string> SettingNames { get; } = [.. switches.Select(item => item.Name), "Camera", "Camera format", "Device"];

    private string DeviceName() => app.Settings.Adapter switch
    {
        AppSettings.AutoAdapter => "Automatic", OrtFactory.CpuAdapter => "Processor",
        int index => app.Gpus.FirstOrDefault(gpu => gpu.DxgiIndex == index)?.Name ?? app.Settings.AdapterName ?? $"Graphics {index}"
    };

    private async Task<AbilityOutcome> ListSettingsAsync()
    {
        if (app.Cameras.Count == 0) await app.RefreshCamerasAsync();
        if (app.Gpus.Count == 0) app.RefreshGpus();
        var camera = app.SavedCamera();
        var formats = camera is null ? [] : await FormatsAsync(camera);
        var lines = switches.Select(item => $"{item.Name}: {(item.Read(app.Settings) ? "on" : "off")}").ToList();
        lines.Add($"Camera: {camera?.DisplayName ?? "no camera found"}" + (app.Cameras.Count > 1 ? $" (also: {string.Join(", ", app.Cameras.Where(item => item != camera).Select(item => item.DisplayName))})" : ""));
        lines.Add($"Camera format: {formats.FirstOrDefault(item => item.Key == app.Settings.CameraFormatKey)?.ToString() ?? "Automatic"}" + (formats.Count > 0 ? $" ({formats.Count} to choose from: {string.Join(" | ", formats.Take(12))})" : ""));
        lines.Add($"Device: {DeviceName()} (also: Automatic, Processor{string.Concat(app.Gpus.Select(gpu => ", " + gpu.Name))})");
        return AbilityOutcome.Of("These are HandGI's settings.", detail: AbilityOutcome.Lines(lines));
    }

    private static async Task<IReadOnlyList<CameraFormat>> FormatsAsync(CameraInfo camera)
    {
        try { return [.. await CameraCatalog.ListFormatsAsync(camera).WaitAsync(TimeSpan.FromSeconds(10))]; }
        catch (Exception ex) when (ex is not OutOfMemoryException) { TraceLog.W($"HandGI could not list the modes of {camera.DisplayName}: {ex.Message}"); return []; }
    }

    private AbilityStep SetSetting(AbilityCall call)
    {
        string name = AbilityList.Pick(SettingNames, call.Word("setting"), item => item, "setting in HandGI", "Say: list handgi settings"), value = call.Word("value");
        if (switches.FirstOrDefault(item => item.Name == name) is not { } option)
            return new(() => name == "Device" ? SetDeviceAsync(value) : SetCameraAsync(name, value));
        bool on = AbilityList.Fold(value) switch
        {
            "on" or "yes" or "true" or "1" or "si" or "encendido" or "activado" => true,
            "off" or "no" or "false" or "0" or "apagado" or "desactivado" => false,
            _ => throw Refused($"{name} can be on or off.")
        };
        return new(() =>
        {
            bool different = option.Read(app.Settings) != on;
            option.Write(app, on);
            Remember();
            return AppliedAsync(name, on ? "on" : "off", option.Restart && different, null, null);
        });
    }

    private void Remember()
    {
        app.Settings.Save(app.Log);
        if (app.Settings.SaveFailed) throw new AbilityException("failed", "The change works now, but HandGI could not save its settings.");
    }

    private async Task<AbilityOutcome> SetDeviceAsync(string value)
    {
        app.RefreshGpus();
        var devices = new List<(int Index, string Name)> { (AppSettings.AutoAdapter, "Automatic"), (OrtFactory.CpuAdapter, "Processor") };
        devices.AddRange(app.Gpus.Select(gpu => (gpu.DxgiIndex, gpu.Name)));
        var chosen = AbilityList.Pick(devices, value, item => item.Name, "device", "Say: list handgi settings");
        bool different = app.Settings.Adapter != chosen.Index;
        app.Settings.Adapter = chosen.Index;
        app.Settings.AdapterName = chosen.Name;
        Remember();
        return await AppliedAsync("Device", chosen.Name, different, null, null);
    }

    private async Task<AbilityOutcome> SetCameraAsync(string name, string value)
    {
        await app.RefreshCamerasAsync();
        if (app.Cameras.Count == 0) throw Refused("No camera was found.", "Connect a camera. Windows must allow desktop apps to use it.");
        CameraFormat? format = null;
        CameraInfo camera;
        if (name == "Camera") camera = AbilityList.Pick(app.Cameras, value, item => item.DisplayName, "camera", "Say: list handgi settings");
        else
        {
            camera = app.SavedCamera()!;
            if (AbilityList.Fold(value) is not ("automatic" or "automatico" or "auto"))
                format = AbilityList.Pick(await FormatsAsync(camera), value, item => item.ToString(), "camera format", "Say: list handgi settings");
        }
        app.Settings.CameraGroupId = camera.GroupId;
        app.Settings.CameraSourceId = camera.SourceId;
        app.Settings.CameraFormatKey = format?.Key;
        Remember();
        return await AppliedAsync(name, name == "Camera" ? camera.DisplayName : format?.ToString() ?? "Automatic", true, camera, format);
    }

    // The camera is opened again only if it was on; a setting never turns it on.
    private async Task<AbilityOutcome> AppliedAsync(string name, string value, bool restart, CameraInfo? camera, CameraFormat? format)
    {
        TraceLog.I($"HandGI setting, asked by Tlamatini: {name} = {value}");
        string next = "";
        if (restart && (app.Engine?.IsRunning == true || host.Starting) && (camera ?? app.SavedCamera()) is { } use)
        {
            var modes = camera is null ? await FormatsAsync(use) : [];
            await host.ChangeCameraAsync(use, camera is null ? modes.FirstOrDefault(item => item.Key == app.Settings.CameraFormatKey) : format);
            if (host.ProblemText.Length > 0) next = host.ProblemText;
        }
        return AbilityOutcome.Of($"{name} is now {value}.", changed: true, value: value, nextStep: next);
    }
}
