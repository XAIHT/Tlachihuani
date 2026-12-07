// Tlachihuani — Angela López Mendoza · XAIHT
// Runs a real visible preview process in isolated product storage. No camera-start request is sent.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using HandGI.App;
using Tlachihuani.Windows;

internal static class PreviewLifecycleChecks
{
    internal static async Task<int> Run(string destination, string? packagedExecutable = null)
    {
        string output = Path.GetFullPath(destination);
        string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (output.Equals(profile, StringComparison.OrdinalIgnoreCase) || output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep preview verification outside Windows user profiles.");
        Directory.CreateDirectory(output);
        string isolated = Path.Combine(output, "preview-user-data-" + Guid.NewGuid().ToString("N"));
        string? priorRoot = Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        string executable = Path.GetFullPath(packagedExecutable ?? Path.Combine(AppContext.BaseDirectory, HandGIEndpoint.ExecutableName));
        if (!Path.GetFileName(executable).Equals(HandGIEndpoint.ExecutableName, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose the HandGI executable from the checked preview package.", nameof(packagedExecutable));
        if (!File.Exists(executable)) throw new FileNotFoundException("Build the HandGI checks with its referenced application first.", executable);
        Process? process = null;
        ProcessIdentity? owned = null;
        string? recordPath = null;
        int checks = 0;
        try
        {
            Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", isolated);
            recordPath = HandGIEndpoint.RecordPath;
            Directory.CreateDirectory(HandGIEndpoint.Folder);
            File.WriteAllText(Path.Combine(HandGIEndpoint.Folder, "settings.json"), "{\"StartArmed\":true}");
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, CreateNoWindow = false, WindowStyle = ProcessWindowStyle.Normal,
                WorkingDirectory = Path.GetDirectoryName(executable)!,
            };
            start.Environment["TLACHIHUANI_USER_DIR"] = isolated;
            foreach (string argument in new[] { "--preview", "--camera-off", "--show", "signs" }) start.ArgumentList.Add(argument);
            process = Process.Start(start) ?? throw new InvalidOperationException("Windows did not start the visible preview.");
            owned = ProcessIdentity.Open(process.Id, terminate: true);
            Check(UserProcessRecord.SamePath(owned.ImagePath, executable), "Owned process runs the checked HandGI executable");
            Console.WriteLine($"Visible preview PID {owned.Id}; isolated settings {isolated}");
            await WaitUntil(() =>
            {
                if (owned.HasExited) throw new InvalidOperationException("Preview exited before its settings window appeared.");
                process.Refresh();
                return UserProcessRecord.Read(recordPath) is not null && process.MainWindowHandle != 0 && IsWindowVisible(process.MainWindowHandle);
            }, TimeSpan.FromSeconds(25), "Waiting for the visible preview and its owned process record");
            var record = UserProcessRecord.Read(recordPath)!;
            using (var verified = record.OpenVerified(HandGIEndpoint.ExecutableName))
                Check(verified is not null && verified.Id == owned.Id && verified.CreationTime == owned.CreationTime &&
                    UserProcessRecord.SamePath(verified.ImagePath, owned.ImagePath), "Service record matches the launched PID, creation time and executable");
            GetWindowThreadProcessId(process.MainWindowHandle, out uint windowPid);
            Check(windowPid == (uint)owned.Id && IsWindowVisible(process.MainWindowHandle), "The owned main window is visibly rendered");
            if (packagedExecutable is not null)
                Check(process.MainWindowTitle.Contains(AppController.Version, StringComparison.Ordinal), "Packaged preview title identifies the checked build version");
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var status = await HandGIEndpoint.CallAsync("status", deadline.Token);
            File.WriteAllText(Path.Combine(output, "preview-status.json"), status.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            Check((bool?)status["ok"] == true && (string?)status["state"] == "camera_off" && (string?)status["hand_control"] == "paused",
                "Real preview reports camera off and hand control paused even with a saved StartArmed preference");
            string? version = (string?)status["version"];
            Check(!string.IsNullOrWhiteSpace(version) && version == AppController.Version, "Real preview reports the checked build version");
            Check((int?)status["gestures_enabled"] == 0 && (int?)status["own_signs"] == 0,
                "Isolated preview has no enabled dynamic gestures or taught signs");
            Check(!Directory.EnumerateFiles(HandGIEndpoint.Folder, "gestures.library.json*", SearchOption.TopDirectoryOnly).Any(),
                "Opening a fresh preview does not create a gesture library");
            // Recheck the live record immediately before asking the exact owned GUI to close.
            var current = UserProcessRecord.Read(recordPath);
            Check(current?.Pid == owned.Id && current.Created == owned.CreationTime && !owned.HasExited,
                "Close targets only the still-owned preview identity");
            process.Refresh();
            Check(process.CloseMainWindow(), "Native close request is accepted by the preview window");
            await WaitUntil(() => owned.HasExited, TimeSpan.FromSeconds(15), "Waiting for preview Close to end its owned process");
            Check(!File.Exists(recordPath), "Closing preview clears its service record");
            Check(process.ExitCode == 0, "Preview exits successfully after closing the main window");
            File.WriteAllText(Path.Combine(output, "preview-lifecycle-result.txt"), $"PASS: {checks} real preview lifecycle checks. Camera stayed off; verified owned process exited; isolated service record cleared.\n");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            File.WriteAllText(Path.Combine(output, "preview-lifecycle-result.txt"), "FAIL: " + error);
            return 1;
        }
        finally
        {
            // A failed assertion must not leave a test preview masquerading as a normal service.
            // This handle was acquired from Process.Start; no image-name or stale-PID kill is used.
            if (owned is not null && !owned.HasExited)
            {
                process!.Refresh(); process.CloseMainWindow();
                var until = Stopwatch.StartNew();
                while (!owned.HasExited && until.Elapsed < TimeSpan.FromSeconds(5)) await Task.Delay(100);
                if (!owned.HasExited) owned.Terminate(1);
                owned.WaitForExit(TimeSpan.FromSeconds(3));
            }
            if (recordPath is not null && owned is not null && owned.HasExited && UserProcessRecord.Read(recordPath) is { } record &&
                record.Pid == owned.Id && record.Created == owned.CreationTime)
            {
                File.Copy(recordPath, Path.Combine(output, "service-record-after-failure.json"), overwrite: true);
                UserProcessRecord.Clear(recordPath, owned.Id);
            }
            owned?.Dispose(); process?.Dispose();
            Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", priorRoot);
        }

        void Check(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
            checks++; Console.WriteLine("PASS " + description);
            File.AppendAllText(Path.Combine(output, "preview-lifecycle-checks.txt"), "PASS " + description + Environment.NewLine);
        }
    }

    private static async Task WaitUntil(Func<bool> condition, TimeSpan timeout, string message)
    {
        var elapsed = Stopwatch.StartNew(); long heartbeat = -1;
        while (!condition())
        {
            if (elapsed.Elapsed >= timeout) throw new TimeoutException(message);
            long interval = elapsed.ElapsedMilliseconds / 5000;
            if (interval != heartbeat) { Console.WriteLine(message + "…"); heartbeat = interval; }
            await Task.Delay(100);
        }
    }
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
}
