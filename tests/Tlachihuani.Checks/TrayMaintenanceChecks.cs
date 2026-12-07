// Tlachihuani — Angela López Mendoza · XAIHT
// Exact owned child-process tests for directory release and Restart Manager messages.
// No installed service, camera, Flow Pills run, or production process is started/stopped.
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Tlachihuani.Contracts;
using Tlachihuani.Core;
using Tlachihuani.Tray;
using Tlachihuani.Windows;

internal static class TrayMaintenanceChecks
{
    private const uint QueryEndSession = 0x0011, EndSession = 0x0016, Close = 0x0010, SysCommand = 0x0112;
    private static readonly nint MaintenanceFlags = new(0x40000001); // CLOSEAPP plus CRITICAL: a bit mask.
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    internal static async Task<int> Run(string destination)
    {
        string output = Path.GetFullPath(destination);
        OutsideProfiles(output);
        Directory.CreateDirectory(output);
        var checks = new List<string>();
        try
        {
            foreach (string mode in new[] { "tray", "show", "remote", "flow", "stop-helper" })
            {
                string scenario = Path.Combine(output, mode + "-" + Guid.NewGuid().ToString("N"));
                string inherited = Path.Combine(scenario, "inherited-cwd");
                Directory.CreateDirectory(inherited);
                var start = ChildStart(scenario, mode, inherited);
                using var child = Process.Start(start) ?? throw new InvalidOperationException("The isolated tray child did not start.");
                using var identity = ProcessIdentity.Open(child.Id, terminate: true);
                Require(UserProcessRecord.SamePath(identity.ImagePath, start.FileName), "The launched child has the wrong executable identity.");
                try
                {
                    string readyFile = Path.Combine(scenario, "ready.json");
                    await Until(() => File.Exists(readyFile) || identity.HasExited, "The isolated tray did not publish its hidden HWND.");
                    Require(!identity.HasExited, "The isolated tray exited before becoming ready. " + ReadFailure(scenario));
                    var ready = JsonSerializer.Deserialize<Ready>(File.ReadAllText(readyFile))!;
                    nint window = new(ready.Handle);
                    GetWindowThreadProcessId(window, out uint processId);
                    Require(processId == child.Id && IsWindow(window), "The receipt does not name a window owned by the launched test child.");
                    bool shouldShow = mode == "show";
                    Require(ready.Visible == shouldShow && IsWindowVisible(window) == shouldShow,
                        "The overview visibility did not match the explicit show option.");
                    Require(UserProcessRecord.SamePath(ready.CurrentDirectory, Environment.SystemDirectory), "Startup did not detach its inherited working directory.");
                    if (mode == "flow")
                        Require(ready.Arguments.SequenceEqual(["--flow-pills", Path.Combine(inherited, "relative.flw")]),
                            "Releasing CWD changed relative Flow Pills argument resolution.");
                    else Require(ready.Arguments.SequenceEqual(Arguments(mode)), "Startup changed non-file mode arguments.");
                    Directory.Delete(inherited); // Empty, exact test-owned directory. Must succeed while XT is alive.
                    Require(!Directory.Exists(inherited) && !identity.HasExited, "The live tray child retained its inherited directory handle.");
                    Pass(mode + ": common entry-point setup releases CWD while preserving mode arguments and expected overview visibility");

                    if (!shouldShow)
                    {
                        // Reproduce a direct close before WinForms has ever received SC_CLOSE;
                        // otherwise its cached UserClosing reason masks the original defect.
                        Send(window, Close, 0, 0);
                        await Task.Delay(150);
                        RequireResident(identity, window, "Never-shown overview WM_CLOSE", scenario);
                    }
                    Send(window, SysCommand, new nint(0xF060), 0); // SC_CLOSE: the title-bar X path.
                    await Task.Delay(150);
                    RequireResident(identity, window, "Overview title-bar close", scenario);
                    Require(!IsWindowVisible(window), "The overview title-bar close did not hide the window.");
                    Send(window, Close, 0, 0);
                    await Task.Delay(150);
                    RequireResident(identity, window, "Direct overview WM_CLOSE", scenario);
                    Require(Send(window, QueryEndSession, 0, MaintenanceFlags) == new nint(1), "Restart Manager query was not accepted.");
                    await Task.Delay(150);
                    RequireResident(identity, window, "The shutdown query", scenario);
                    Send(window, EndSession, 0, MaintenanceFlags);
                    await Task.Delay(150);
                    RequireResident(identity, window, "A cancelled maintenance shutdown", scenario);
                    Require(!File.Exists(Path.Combine(scenario, "service-mutation.txt")), "A close/query/cancel touched test service lifecycle operations.");
                    Pass(mode + ": ordinary close, shutdown query and cancelled shutdown leave the resident tray running");

                    var elapsed = Stopwatch.StartNew();
                    Send(window, EndSession, new nint(1), MaintenanceFlags);
                    await Until(() => identity.HasExited, "Confirmed Restart Manager shutdown left the tray process alive.");
                    Require(child.ExitCode == 0, "The tray child failed during maintenance exit. " + ReadFailure(scenario));
                    Require(File.Exists(Path.Combine(scenario, "exited.txt")), "The tray did not leave its real Application.Run message loop cleanly.");
                    Require(!File.Exists(Path.Combine(scenario, "service-mutation.txt")), "Maintenance exit called product-service mutation methods.");
                    Require(!IsWindow(window), "The tray HWND survived its owned process.");
                    Pass(mode + $": confirmed maintenance shutdown exits the actual process in {elapsed.Elapsed.TotalSeconds:0.00}s without service mutations or a 75s guard wait");
                }
                finally
                {
                    // Only the held identity of the child launched above is eligible for cleanup.
                    if (!identity.HasExited)
                    {
                        identity.Terminate(1);
                        await Until(() => identity.HasExited, "The exact isolated child did not terminate during failure cleanup.");
                    }
                }
            }
            File.WriteAllText(Path.Combine(output, "tray-maintenance-result.json"), JsonSerializer.Serialize(new
            { Passed = checks.Count, Checks = checks, CameraOpened = false, InstalledServicesTouched = false }, Json));
            Console.WriteLine($"PASS {checks.Count} tray directory/maintenance checks.");
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(output, "tray-maintenance-failure.txt"), error.ToString());
            Console.Error.WriteLine(error);
            return 1;
        }
        void Pass(string text)
        {
            checks.Add(text);
            File.AppendAllText(Path.Combine(output, "tray-maintenance-progress.txt"), "PASS " + text + Environment.NewLine);
            Console.WriteLine("PASS " + text);
        }
    }

    internal static int Child(string destination, string mode)
    {
        string output = Path.GetFullPath(destination);
        OutsideProfiles(output);
        Directory.CreateDirectory(output);
        Exception? failure = null;
        // Program's common first operation, exercised with every supported mode. The fixture
        // then hosts only the resident TrayContext with fake services, never those mode handlers.
        string[] arguments = Tlachihuani.Tray.Program.PrepareStartup(Arguments(mode));
        var thread = new Thread(() =>
        {
            try
            {
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
                Application.EnableVisualStyles();
                LogPaths.UseUserLog("tray-maintenance-check");
                using var signal = new EventWaitHandle(false, EventResetMode.AutoReset);
                var services = new InertServices(output);
                using var context = new TrayContext(mode == "show", signal, services, []);
                var form = (Form)typeof(TrayContext).GetField("form", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(context)!;
                Require(form.IsHandleCreated, "A tray with no overview has no HWND for Restart Manager.");
                ForcedStop.GuardAgainstRestart("isolated maintenance guard", new InertBackend());
                using var publish = new System.Windows.Forms.Timer { Interval = 50 };
                publish.Tick += (_, _) =>
                {
                    publish.Stop();
                    var ready = new Ready(form.Handle.ToInt64(), form.Visible, Environment.CurrentDirectory, arguments);
                    string pending = Path.Combine(output, "ready.pending");
                    File.WriteAllText(pending, JsonSerializer.Serialize(ready, Json));
                    File.Move(pending, Path.Combine(output, "ready.json"));
                };
                publish.Start();
                Application.Run(context);
                // Match the product Main tail: a confirmed maintenance shutdown must cancel
                // outstanding guards, so this normal 75-second bound completes immediately.
                ForcedStop.FinishGuards(ForcedStop.GuardWindow);
                File.WriteAllText(Path.Combine(output, "exited.txt"), "The resident tray message loop ended; no service lifecycle action was invoked.");
            }
            catch (Exception error) { failure = error; }
        }) { IsBackground = true, Name = "Isolated resident tray maintenance fixture" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(25))) failure = new TimeoutException("The isolated tray exceeded its 25-second watchdog.");
        if (failure is null) return 0;
        File.WriteAllText(Path.Combine(output, "child-failure.txt"), failure.ToString());
        return 1;
    }

    private static ProcessStartInfo ChildStart(string output, string mode, string cwd)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false, CreateNoWindow = false, WorkingDirectory = cwd,
            WindowStyle = ProcessWindowStyle.Hidden
        };
        if (Path.GetFileNameWithoutExtension(start.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            start.ArgumentList.Add(typeof(TrayMaintenanceChecks).Assembly.Location);
        start.ArgumentList.Add("--tray-maintenance-child");
        start.ArgumentList.Add(output);
        start.ArgumentList.Add(mode);
        start.Environment["TLACHIHUANI_USER_DIR"] = Path.Combine(output, "isolated-user");
        string scratch = Path.Combine(output, "scratch");
        Directory.CreateDirectory(scratch);
        start.Environment["TEMP"] = start.Environment["TMP"] = scratch;
        return start;
    }
    private static string[] Arguments(string mode) => mode switch
    {
        "tray" => [], "show" => ["--show"], "remote" => ["--remote-controller"],
        "flow" => ["--flow-pills", "relative.flw"],
        "stop-helper" => ["--rc-stop-console", "main", "123", "456"],
        _ => throw new ArgumentException("Unknown maintenance fixture mode.", nameof(mode))
    };
    private sealed record Ready(long Handle, bool Visible, string CurrentDirectory, string[] Arguments);
    private sealed class InertServices(string output) : ITrayServices
    {
        public Task<ServiceSnapshot> ObserveAsync(CancellationToken token) => Task.FromResult(new ServiceSnapshot(
            new(1, Guid.NewGuid(), true, "status", "succeeded", DateTimeOffset.UtcNow, "test", null,
                new("Tlachihuani", "stopped", "unknown", null, null, null, null, null), new(true, true, true, false, null), null),
            new("stopped"), new("stopped")));
        public Task<ServiceSnapshot> StartAsync(CancellationToken token) { Mutation(); return ObserveAsync(token); }
        public Task StopAsync(CancellationToken token) { Mutation(); return Task.CompletedTask; }
        public Task EndAllAsync(CancellationToken token) { Mutation(); return Task.CompletedTask; }
        private void Mutation() => File.AppendAllText(Path.Combine(output, "service-mutation.txt"), "Unexpected test service lifecycle action.");
    }
    private sealed class InertBackend : IServiceBackend
    {
        public NativeStatus Query() => new("stopped");
        public void Start() => throw new InvalidOperationException("The fixture cannot start a service.");
        public void Stop() => throw new InvalidOperationException("The fixture cannot stop a service.");
    }
    private static nint Send(nint window, uint message, nint wParam, nint lParam)
    {
        Require(SendMessageTimeoutW(window, message, wParam, lParam, 0x0002, 5000, out nint result) != 0,
            $"The owned tray HWND did not respond to message 0x{message:X} (Windows error {Marshal.GetLastWin32Error()}).");
        return result;
    }
    private static async Task Until(Func<bool> predicate, string message)
    {
        var elapsed = Stopwatch.StartNew();
        while (!predicate())
        {
            if (elapsed.Elapsed > TimeSpan.FromSeconds(8)) throw new TimeoutException(message);
            await Task.Delay(40);
        }
    }
    private static string ReadFailure(string output) => File.Exists(Path.Combine(output, "child-failure.txt"))
        ? File.ReadAllText(Path.Combine(output, "child-failure.txt")) : "No child failure report was written.";
    private static void RequireResident(ProcessIdentity identity, nint window, string operation, string output)
    {
        Require(!identity.HasExited, operation + " exited the resident tray process. " + ReadFailure(output));
        Require(IsWindow(window), operation + " destroyed the overview HWND while the resident tray process remained alive.");
    }
    private static void OutsideProfiles(string path)
    {
        string profiles = Directory.GetParent(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!.FullName;
        Require(!UserProcessRecord.SamePath(path, profiles) && !path.StartsWith(
            profiles.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase),
            "Maintenance test data must remain outside Windows user profiles.");
    }
    private static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    [DllImport("user32.dll", SetLastError = true)] private static extern nint SendMessageTimeoutW(nint window, uint message, nint wParam, nint lParam, uint flags, uint timeout, out nint result);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out uint processId);
    [DllImport("user32.dll")] private static extern bool IsWindow(nint window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint window);
}
