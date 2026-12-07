// Tlachihuani — Angela López Mendoza · XAIHT
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Tlachihuani.Contracts;
using Tlachihuani.Windows;

// Runs with the real configured trace writer and the normally woven Windows DLL.
// No camera, installed service, process termination or installed record mutation.
internal static class TraceNativeErrorChecks
{
    internal static int Run(string output)
    {
        output = Path.GetFullPath(output);
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string profiles = Path.GetDirectoryName(profile) ?? profile;
        if (output.Equals(profiles, StringComparison.OrdinalIgnoreCase)
            || output.StartsWith(profiles.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Test output must stay outside Windows user profiles.", nameof(output));
        Directory.CreateDirectory(output);
        var failures = new List<string>();
        int passed = 0;

        void Check(string name, Action body)
        {
            try { body(); passed++; Console.WriteLine("PASS " + name); }
            catch (Exception ex) { failures.Add(name + ": " + ex.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        static void Preserves(int error, Action operation)
        {
            Marshal.SetLastPInvokeError(error);
            operation();
            int after = Marshal.GetLastPInvokeError();
            Require(after == error, $"Native error {error} changed to {after}.");
        }

        // This dedicated command is a fresh process, before any logger configuration.
        // Keep the first call out of the caller's JIT body so initialization occurs
        // after Preserves has supplied the native error, not while preparing this test.
        Check("First logger use preserves the caller's native error", () => Preserves(87, FirstLoggerUse));
        TraceLog.Level = TraceLevel.Trace;
        Check("Configuring the real writer preserves the caller's native error", () =>
            Preserves(87, () => TraceLog.Configure("trace-native-errors", [Path.Combine(output, "trace.log")])));
        Check("The real trace sink is configured", () => Require(TraceLog.FilePath is not null, "No trace sink opened."));
        Check("First-chance exception formatting preserves the interrupted caller's error", () =>
        {
            var error = new NativeMessageException();
            Preserves(87, () => { try { throw error; } catch (NativeMessageException) { } });
        });

        foreach (int error in new[] { 0, 5, 87, 122, 997 })
        {
            Check($"Injected statement tracing preserves {error}", () =>
                Preserves(error, () => TraceLog.Step("if (nativeHandle.IsInvalid)")));
            Check($"Injected method entry and formatting preserve {error}", () =>
                Preserves(error, () => { using var scope = TraceLog.Enter("native-error fixture", "value", new NativeCallingValue()); }));
            Check($"Injected method exit preserves {error}", () =>
            {
                var scope = TraceLog.Enter("scope-exit fixture", "");
                Preserves(error, scope.Dispose);
            });
            Check($"Messages and blocks preserve {error}", () =>
            {
                Preserves(error, () => TraceLog.I("native error fixture"));
                Preserves(error, () => TraceLog.Block(TraceLevel.Debug, "fixture", "body"));
                Preserves(error, () => TraceLog.E("exception fixture", new NativeCallingException()));
                Preserves(error, () => TraceLog.Raw("raw fixture"));
            });
            Check($"Pass startup and real pass flush preserve {error}", () =>
            {
                TraceLog.PassScope pass = default;
                Preserves(error, () => pass = TraceLog.Pass("native-error-" + error, acrossRuns: true));
                TraceLog.Step("a unique native-error fixture statement");
                Preserves(error, pass.Dispose);
            });
            Check($"Repeating framework messages preserve {error}", () =>
                Preserves(error, () => TraceLog.WriteRepeating(TraceLevel.Info, "framework native-error fixture", "test")));
        }

        foreach (int missingPid in new[] { 0, int.MaxValue })
        foreach (bool terminate in new[] { false, true })
        {
            Check($"Real OpenProcess failure retains error 87 (PID {missingPid}, terminate={terminate})", () =>
            {
                int? nativeError = null;
                try { using var absent = ProcessIdentity.Open(missingPid, terminate); }
                catch (Win32Exception ex) { nativeError = ex.NativeErrorCode; }
                Require(nativeError == 87, $"Expected ERROR_INVALID_PARAMETER (87), received {nativeError?.ToString() ?? "a handle"}.");
            });
        }
        foreach (bool terminate in new[] { false, true })
        {
            Check($"A stale user-process record means absent (terminate={terminate})", () =>
            {
                var stale = new UserProcessRecord(int.MaxValue, 1,
                    Path.Combine(output, HandGIEndpoint.ExecutableName), DateTimeOffset.UtcNow);
                using var process = stale.OpenVerified(HandGIEndpoint.ExecutableName, terminate, reportAccessDenied: true);
                Require(process is null, "A nonexistent recorded process was treated as running.");
            });
        }
        Check("A live process still opens with its real identity", () =>
        {
            using var self = ProcessIdentity.Open(Environment.ProcessId);
            Require(self.Id == Environment.ProcessId && self.CreationTime > 0 && !self.HasExited
                && UserProcessRecord.SamePath(self.ImagePath, Environment.ProcessPath!), "Live process identity changed.");
        });
        Check("Flushing the writer preserves the caller's error", () =>
            Preserves(87, () => TraceLog.Flush(TimeSpan.FromSeconds(5))));
        Check("Disabled tracing preserves the caller's error", () =>
        {
            TraceLog.Level = TraceLevel.Off;
            try
            {
                Preserves(5, () => TraceLog.Step("disabled fixture"));
                Preserves(87, () => { using var scope = TraceLog.Enter("disabled fixture", ""); });
            }
            finally { TraceLog.Level = TraceLevel.Trace; }
        });

        string summary = $"Trace/native error checks: {passed} passed, {failures.Count} failed. Camera and installed services untouched.";
        Console.WriteLine(summary);
        File.WriteAllLines(Path.Combine(output, "trace-native-errors.txt"), [summary, .. failures]);
        return failures.Count == 0 ? 0 : 1;
    }

    // Formatting an argument/exception can call arbitrary code. Make that effect
    // deterministic as well as exercising the real writer's event and file APIs.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FirstLoggerUse() => TraceLog.Step("first logger use before configuration");

    private sealed class NativeCallingValue
    {
        public override string ToString() { Marshal.SetLastPInvokeError(0); return "native-calling value"; }
    }
    private sealed class NativeCallingException : Exception
    {
        public override string ToString() { Marshal.SetLastPInvokeError(0); return "native-calling exception"; }
    }
    private sealed class NativeMessageException : Exception
    {
        public override string Message { get { Marshal.SetLastPInvokeError(0); return "native-calling message"; } }
    }
}
