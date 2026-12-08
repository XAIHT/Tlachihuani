// Tlachihuani — Angela López Mendoza · XAIHT
using HandGI.App;

internal static class GestureExampleChecks
{
    internal static int Run(string source, string output)
    {
        Directory.CreateDirectory(output);
        var library = new GestureLibrary(Path.Combine(output, "examples.library.json"));
        var files = Directory.GetFiles(source, "*.handgi.json");
        if (files.Length != 6) throw new InvalidOperationException("Ship one example for each of the six desktop actions.");
        foreach (string file in files)
        {
            Guid id = library.Import(file);
            var imported = library.Get(id)!;
            if (imported.Enabled) throw new InvalidOperationException("Import enabled an example.");
            library.SetEnabled(id, true); // Isolated matcher test; no desktop executor or camera exists here.
        }
        var definitions = library.Items;
        if (definitions.Select(item => item.Action).Distinct().Count() != 6) throw new InvalidOperationException("Example actions are duplicated.");
        var matcher = new GestureRuntime();
        matcher.Configure(definitions);
        long sequence = 0, time = 0;
        GestureRuntimeResult Frame(string? left, string? right)
        {
            var result = matcher.Process(new GestureFrame(++sequence, time,
                new GestureHandSample(true, 1, left, left is null ? 0 : .95f, .3f, .5f),
                new GestureHandSample(true, 2, right, right is null ? 0 : .95f, .7f, .5f)));
            time += 100;
            return result;
        }
        foreach (var definition in definitions)
        {
            var start = definition.Sequence.States.Single(state => state.Id == definition.Sequence.StartStateId);
            var end = definition.Sequence.States.Single(state => state.IsFinish);
            // Each stage needs at least the lock time plus its hold; frames arrive every 100 ms.
            int Frames(GestureState state) =>
                (definition.Sequence.LockMilliseconds + Math.Max(state.LeftHoldMilliseconds, state.RightHoldMilliseconds) + 99) / 100 + 1;
            for (int i = 0; i < Frames(start); i++) Frame(start.LeftSign, start.RightSign);
            GestureRuntimeResult? result = null;
            for (int i = 0; i < Frames(end) && result?.Completion is null; i++) result = Frame(end.LeftSign, end.RightSign);
            if (result?.Completion?.GestureId != definition.Id || result.Completion.Action != definition.Action)
                throw new InvalidOperationException(definition.Name + " did not uniquely complete when all examples were enabled.");
            Frame(null, null); Frame(null, null); Frame(null, null); Frame(null, null);
            Console.WriteLine("PASS imported example recognizes uniquely: " + definition.Name);
        }
        Console.WriteLine("PASS six shipped examples: import Off, validate, independent unique recognition; camera and desktop executor absent.");
        CheckRightHandClose(output);
        return 0;
    }

    private static void CheckRightHandClose(string output)
    {
        var library = new GestureLibrary(Path.Combine(output, "right-hand-close.library.json"));
        var id = library.Import(GestureLibraryView.RightHandClosePresetPath);
        var preset = library.Get(id)!;
        var states = preset.Sequence.States;
        if (preset.Name != "Close with right hand" || preset.Enabled || preset.Action != GestureDesktopAction.CloseWindow ||
            preset.MinimumConfidence != .51f || preset.Sequence.TimeWindowSeconds != 1.5 || !preset.Sequence.WaitWhileOpeningPoseHeld || states.Count != 2 ||
            states.Any(s => s.LeftSign != GestureHandCondition.Indifferent || s.RightHoldMilliseconds != 200) ||
            states[0].RightSign != "Open hand" || states[1].RightSign != "Closed fist")
            throw new InvalidOperationException("The shipped right-hand Close preset has unexpected settings.");

        library.SetEnabled(id, true);
        var matcher = new GestureRuntime();
        matcher.Configure([library.Get(id)!]);
        var absent = new GestureHandSample(false, 0, null, 0, 0, 0);
        var completionTimes = new List<int>();
        for (int ms = 0; ms <= 3000; ms += 50)
        {
            var right = new GestureHandSample(true, 1, ms < 2200 ? "Open hand" : "Closed fist", .8f, .7f, .5f);
            var result = matcher.Process(new GestureFrame(ms / 50 + 1, ms, absent, right));
            if (result.Completion?.GestureId == id) completionTimes.Add(ms);
        }
        // The fist starts at 2.2 s and needs at least the preset's lock time plus its 200 ms hold.
        int expected = 2200 + (preset.Sequence.LockMilliseconds + 200 + 49) / 50 * 50;
        if (completionTimes.Count != 1 || completionTimes[0] != expected)
            throw new InvalidOperationException("Right-hand Close must accept a held opening pose and close only once.");
        Console.WriteLine("PASS installed-path right-hand preset imports Off and closes once after a 2.2 s opening pose.");
    }
}
