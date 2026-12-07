// Tlachihuani — Angela López Mendoza · XAIHT
using System.Text.Json;
using Tlachihuani.Contracts;
using Tlachihuani.FlowPills;
using Tlachihuani.Tray;
using Tlachihuani.Windows;

// Reproduces the installed Start Services / End everything failure without touching SCM,
// any installed process record, the camera, or another process. Production tracing must
// be active: the old logger could turn OpenProcess's native error 87 into error 0.
internal static class TrayStaleRecordChecks
{
    internal static async Task<int> Run(string output)
    {
        output = Path.GetFullPath(output);
        string profiles = Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!;
        if (UserProcessRecord.SamePath(output, profiles) || output.StartsWith(
            profiles.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Regression evidence must stay outside Windows user profiles.");
        Directory.CreateDirectory(output);
        string userData = Path.Combine(output, "isolated-user-" + Guid.NewGuid().ToString("N"));
        string tracePath = Path.Combine(output, "stale-record-trace.log");
        var results = new List<string>();
        string? previousUser = Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        string? previousExecutable = Environment.GetEnvironmentVariable("TLACHIHUANI_HANDGI_EXE");
        var previousLevel = TraceLog.Level;
        try
        {
            Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", userData);
            // ObserveAsync can report not-installed; it must never launch an application here.
            Environment.SetEnvironmentVariable("TLACHIHUANI_HANDGI_EXE", Path.Combine(userData, HandGIEndpoint.ExecutableName));
            TraceLog.Configure("stale-record-checks", [tracePath]);
            TraceLog.Level = TraceLevel.Trace;
            Require(LogPaths.UserFolder == userData && LogPaths.UserScope.Length > 0, "Checks must use an isolated user scope.");

            // Windows process IDs are aligned; this odd maximum is deliberately invalid.
            // A stale record reaches the same OpenProcess failure after its old process exits.
            const int invalidPid = int.MaxValue;
            var handgi = new UserProcessRecord(invalidPid, 1,
                Path.Combine(userData, "HandGI", HandGIEndpoint.ExecutableName), DateTimeOffset.UtcNow);
            var flowPills = new UserProcessRecord(invalidPid, 1,
                Path.Combine(userData, "Tray", FlowPillsSignals.ExecutableName), DateTimeOffset.UtcNow, "0");
            handgi.Publish(HandGIEndpoint.RecordPath);
            flowPills.Publish(FlowPillsPaths.ProcessRecord);
            byte[] handgiBefore = File.ReadAllBytes(HandGIEndpoint.RecordPath);
            byte[] flowPillsBefore = File.ReadAllBytes(FlowPillsPaths.ProcessRecord);
            TraceLog.I("Stale user-process startup and shutdown regression begins with active tracing.");

            Require(!HandGIEndpoint.IsRunning(), "A stale HandGI record must not block the Start Services preflight.");
            Pass("HandGI startup preflight treats a dead process as absent");
            var handgiState = await HandGIControl.ObserveAsync(default);
            Require(!handgiState.Running && !handgiState.Answering, "HandGI status must report absence instead of throwing error zero.");
            Pass("HandGI panel observation survives a stale record");
            await HandGIControl.StopAsync(default);
            Pass("HandGI panel Stop is idempotent with a stale record");
            Require(!FlowPillsLauncher.Observe().Running, "Flow Pills status must report absence instead of throwing error zero.");
            await FlowPillsLauncher.StopAsync(default);
            Pass("Flow Pills observation and Stop survive a stale record");

            // These are the real user-process shutdown operations called by TrayServices.
            // Genuine access-denied outcomes are not swallowed or substituted with success.
            foreach (var (name, path, executable) in new[]
            {
                ("HandGI", HandGIEndpoint.RecordPath, HandGIEndpoint.ExecutableName),
                ("Flow Pills", FlowPillsPaths.ProcessRecord, FlowPillsSignals.ExecutableName)
            })
            {
                var outcome = await ForcedStop.UserProcessAsync(name, path, executable, default);
                Require(outcome is { Down: true, Result: "not_running" }, name + " stale record must not prevent tray shutdown.");
                Pass("End everything sees stale " + name + " as already absent");
            }
            Require(!HandGIEndpoint.IsRunning() && !FlowPillsLauncher.Observe().Running,
                "The final End everything observation must remain stopped.");
            Pass("Final tray-exit user-process verification succeeds");
            Require(File.ReadAllBytes(HandGIEndpoint.RecordPath).SequenceEqual(handgiBefore)
                && File.ReadAllBytes(FlowPillsPaths.ProcessRecord).SequenceEqual(flowPillsBefore),
                "Observing absent processes must not alter their records or any unrelated data.");
            Pass("No process was launched or ended and stale records remain unchanged");
            TraceLog.Flush(TimeSpan.FromSeconds(5));
            Require(File.Exists(tracePath) && new FileInfo(tracePath).Length > 0, "Regression did not exercise an active trace sink.");
            File.WriteAllText(Path.Combine(output, "stale-record-result.json"), JsonSerializer.Serialize(new
            {
                Passed = results.Count, Checks = results, UserData = userData,
                CameraOpened = false, InstalledServicesTouched = false, ProcessesLaunchedOrTerminated = false
            }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"PASS {results.Count} trace-enabled stale-record startup/shutdown checks. Camera and installed services untouched.");
            return 0;
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(output, "stale-record-failure.txt"), ex.ToString());
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            TraceLog.Flush(TimeSpan.FromSeconds(5));
            TraceLog.Level = previousLevel;
            Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", previousUser);
            Environment.SetEnvironmentVariable("TLACHIHUANI_HANDGI_EXE", previousExecutable);
        }

        void Pass(string text) { results.Add(text); Console.WriteLine("PASS " + text); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
