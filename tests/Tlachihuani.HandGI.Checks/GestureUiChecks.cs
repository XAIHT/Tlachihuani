// Tlachihuani — Angela López Mendoza · XAIHT
using System.Diagnostics;
using System.Text.Json.Nodes;
using HandGI.App;
using HandGI.Core.Gestures;
using HandGI.Core.Training;
using HandGI.Core.Util;
using Tlachihuani.Windows;
using static DesktopChecks;

// Visible regressions for teaching startup/cancellation and profile publication. No camera,
// GPU inference or speaker-volume change is made: the host explicitly holds camera startup.
internal static class GestureUiChecks
{
    internal static int Run()
    {
        string folder = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "verification",
            "gesture-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", folder);
        Console.WriteLine("HandGI UI regression evidence: " + folder);
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { Exercise(folder); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is null) return 0;
        Console.Error.WriteLine(failure);
        return 1;
    }

    private static void Exercise(string folder)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        LogPaths.UseUserLog("handgi-ui-checks");
        var log = new HandGiLog(null);
        LogBridge.Attach(log);
        var app = new AppController(log);
        try
        {
            StartupAndCancel(app);
            StartupError(app);
            StartupUnavailable(app);
            Publication(app, folder);
            LegacySettings();
            HandSignListChecks.Run(app);
            app.Shutdown();
            Throws<ObjectDisposedException>(() => app.EnsureEngine(), "Shutdown rejects engine resurrection");
            var restart = app.StartAsync(null!, null);
            Wait(restart);
            Check(restart.Exception?.GetBaseException() is ObjectDisposedException,
                "Shutdown rejects a delayed camera start before touching hardware");
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            var aborted = app.StartAsync(null!, null, cancelled.Token);
            Wait(aborted);
            Check(aborted.IsCanceled, "Cancelled camera start returns before loading models");
        }
        finally { app.Shutdown(); }
    }

    private static void StartupAndCancel(AppController app)
    {
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var host = new Host(app, () => pending.Task);
        int before = app.Profile.MineCount;
        using var form = new TeachForm(host);
        Show(form);
        var first = form.TeachAsync();
        var duplicate = form.TeachAsync();
        Check(host.Starts == 1 && duplicate.IsCompletedSuccessfully && !first.IsCompleted,
            "Repeated Start while camera startup is pending starts exactly once");
        Check(!All(form).OfType<Button>().Single(b => b.Text == "Start").Enabled,
            "Start is disabled before the first camera await");
        Photo("gesture-teach-start-pending");
        form.Close();
        Wait(first);
        Check(first.IsCompletedSuccessfully && !form.Visible,
            "Closing during camera startup completes cancellation and closes the dialog");
        pending.SetResult();
        Pump(100);
        Check(app.Profile.MineCount == before && app.Engine is null,
            "Late camera completion after Cancel adds no sign and creates no engine");
    }

    private static void StartupError(AppController app)
    {
        var host = new Host(app, () => Task.FromException(new InvalidOperationException("Camera startup failed in the regression scenario.")));
        using var form = new TeachForm(host);
        Show(form);
        var task = form.TeachAsync();
        Wait(task);
        Check(task.IsCompletedSuccessfully, "Camera startup exception is handled by the teaching dialog");
        Check(All(form).OfType<Label>().Any(l => l.Visible && l.Text.Contains("Camera startup failed", StringComparison.Ordinal)),
            "Camera startup failure is visible to the user");
        Check(All(form).OfType<Button>().Single(b => b.Text == "Start").Enabled,
            "A failed camera startup releases the Start button for retry");
        Photo("gesture-teach-start-error");
        form.Close();
    }

    private static void StartupUnavailable(AppController app)
    {
        var host = new Host(app, () => Task.CompletedTask);
        using var form = new TeachForm(host);
        Show(form);
        var task = form.TeachAsync();
        Wait(task);
        Check(task.IsCompletedSuccessfully && All(form).OfType<Label>().Any(l => l.Visible && l.Text.Contains("The camera is off.", StringComparison.Ordinal)),
            "Unavailable camera reports its state without starting a recording");
        var retry = form.TeachAsync();
        Wait(retry);
        Check(host.Starts == 2 && retry.IsCompletedSuccessfully, "Camera unavailable permits a new explicit retry");
        Photo("gesture-teach-camera-off");
        form.Close();
    }

    private static void Publication(AppController app, string folder)
    {
        var original = GestureProfile.CreateDefault();
        original.FilePath = Path.Combine(folder, "publication.handgi.json");
        app.SetProfile(original);
        app.SaveProfile();
        string before = File.ReadAllText(original.FilePath);
        var expected = new SignLearning.Snapshot(original);
        var candidate = expected.Copy();
        candidate.AddMine("Uncommitted teaching", GestureAction.VolumeUp);
        candidate.Samples.Add(new float[SampleSet.Dimension], 0);
        Check(original.MineCount == 0 && original.Samples.Count == 0,
            "Teaching works on a detached copy of signs and examples");
        var result = new TrainingResult { Weights = new ClassifierWeights { ClassCount = 2 }, ValidationAccuracy = 1 };
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        Throws<OperationCanceledException>(() => SignLearning.Publish(app, expected, candidate, result, "regression", cancel.Token),
            "Cancellation after training prevents publication");
        Check(ReferenceEquals(app.Profile, original) && File.ReadAllText(original.FilePath) == before,
            "Cancelled training leaves both current signs and saved bytes unchanged");

        original.Classes[0].Enabled = !original.Classes[0].Enabled;
        Throws<InvalidOperationException>(() => SignLearning.Publish(app, expected, candidate, result, "regression", CancellationToken.None),
            "Editing signs during training rejects stale results");
        Check(File.ReadAllText(original.FilePath) == before, "Stale results do not overwrite saved signs");
        app.SetProfile(GestureProfile.CreateDefault());
        Throws<InvalidOperationException>(() => SignLearning.Publish(app, expected, candidate, result, "regression", CancellationToken.None),
            "Switching profiles during training rejects results from the old profile");

        app.SetProfile(original);
        expected = new SignLearning.Snapshot(original);
        candidate = expected.Copy();
        candidate.AddMine("Learned sign", GestureAction.VolumeDown);
        SignLearning.Publish(app, expected, candidate, result, "regression publication only", CancellationToken.None);
        Check(ReferenceEquals(app.Profile, candidate) && GestureProfile.Load(candidate.FilePath!).MineCount == 1,
            "Successful publication saves the learned sign before activating it");

        expected = new SignLearning.Snapshot(candidate);
        var unwritable = expected.Copy();
        using (File.Open(candidate.FilePath!, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            bool refused = false;
            try { SignLearning.Publish(app, expected, unwritable, result, "regression", CancellationToken.None); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { refused = true; }
            Check(refused, "A locked profile reports its save failure");
        }
        Check(ReferenceEquals(app.Profile, candidate), "Save failure does not activate an unsaved profile");
        Check(GestureProfile.Load(candidate.FilePath!).MineCount == 1,
            "Save failure preserves the previously saved signs");
    }

    private static void LegacySettings()
    {
        const string from = @"C:\legacy-handgi";
        const string to = @"C:\application-handgi";
        foreach (string malformed in new[] { "42", "true", "{}", "[]" })
        {
            var settings = JsonNode.Parse("{\"LastProfile\":" + malformed + "}")!.AsObject();
            LegacyImport.RemapLastProfile(settings, from, to);
            Check(!settings.ContainsKey("LastProfile"), "Legacy malformed LastProfile is ignored: " + malformed);
        }
        var valid = new JsonObject { ["LastProfile"] = from + @"\profiles\mine.handgi.json" };
        LegacyImport.RemapLastProfile(valid, from, to);
        Check(valid["LastProfile"]!.GetValue<string>() == to + @"\profiles\mine.handgi.json",
            "Legacy profile inside the migrated folder points to its new copy");
        var outside = new JsonObject { ["LastProfile"] = from + @"\..\elsewhere\mine.handgi.json" };
        LegacyImport.RemapLastProfile(outside, from, to);
        Check(outside["LastProfile"]!.GetValue<string>()!.StartsWith(from, StringComparison.Ordinal),
            "A relative path outside the legacy folder is not incorrectly redirected");
    }

    private static void Show(Form form)
    {
        form.Show();
        TakeForeground(form);
        Pump(150);
        Check(form.Visible && GetForegroundWindow() == form.Handle, "Teaching dialog is visible in the foreground");
    }

    private static void Wait(Task task)
    {
        var clock = Stopwatch.StartNew();
        while (!task.IsCompleted && clock.Elapsed < TimeSpan.FromSeconds(5)) Pump(10);
        if (!task.IsCompleted) throw new TimeoutException("The UI operation did not settle in five seconds.");
    }

    private static void Throws<T>(Action action, string label) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, label); return; }
        throw new InvalidOperationException(label + " did not throw " + typeof(T).Name);
    }

    private static void Check(bool passed, string label)
    {
        if (!passed) throw new InvalidOperationException("FAIL " + label);
        Console.WriteLine("PASS " + label);
    }

    private sealed class Host(AppController app, Func<Task> start) : IHandGIHost
    {
        public AppController App => app;
        public bool HandControlOn => false;
        public bool Starting => false;
        public string ProblemText => "";
        internal int Starts { get; private set; }
        public void SetHandControl(bool on, string source) => throw new InvalidOperationException("No volume actions in this check.");
        public Task StartCameraAsync() { Starts++; return start(); }
        public Task StopCameraAsync() => Task.CompletedTask;
        public void ShowExpert() => throw new InvalidOperationException("No expert camera startup in this check.");
    }
}
