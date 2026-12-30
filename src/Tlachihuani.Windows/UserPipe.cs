// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (a request can carry private text; the program that answers writes what it did)
using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Tlachihuani.Contracts;
using Tlachihuani.Core;

namespace Tlachihuani.Windows;

// A Tlachihuani program in the signed-in user's session that answers a pipe: HandGI, Flow Pills or
// XT. The name of its pipe holds the user, the Windows session and the test folder, if any. The
// caller checks that the program at the other end is the one its record names.
public sealed record UserPipe(string Name, string Part, string RecordPath, string Executable)
{
    public static UserPipe HandGI => new("HandGI", "HandGI", HandGIEndpoint.RecordPath, HandGIEndpoint.ExecutableName);
    public static UserPipe FlowPills => new("Flow Pills", "FlowPills", Path.Combine(LogPaths.UserFolder, "FlowPills", "process.json"), XtProgram.ExecutableName);
    public static UserPipe XT => new("XT", "XT", Path.Combine(LogPaths.UserFolder, "XT", "process.json"), XtProgram.ExecutableName);

    public string PipeName()
    {
        using var user = WindowsIdentity.GetCurrent();
        using var self = Process.GetCurrentProcess();
        string sid = user.User?.Value ?? throw new InvalidOperationException("No Windows identity.");
        return $"XAIHT.Tlachihuani.{Part}.v1{LogPaths.UserScope}.{sid}.{self.SessionId}";
    }

    public ProcessIdentity? OpenRunning() => UserProcessRecord.Read(RecordPath)?.OpenVerified(Executable);

    public bool IsRunning() { using var process = OpenRunning(); return process is not null; }

    // One request and its reply.
    public async Task<JsonObject> SendAsync(JsonObject request, CancellationToken token, bool tracePayload = true)
    {
        var record = UserProcessRecord.Read(RecordPath) ?? throw NotRunning();
        using (var process = record.OpenVerified(Executable)) if (process is null) throw NotRunning();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var pipe = await LocalPipe.ConnectAsync(PipeName(), deadline.Token);
            using var server = LocalPipe.VerifyServer(pipe, record.Pid, record.Image);
            await Protocol.WriteAsync(pipe, request, deadline.Token, tracePayload, compactUtf8: true);
            var reply = await Protocol.ReadAsync<JsonObject>(pipe, deadline.Token, tracePayload);
            await pipe.WriteAsync(new byte[] { 6 }, deadline.Token);
            return reply;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"{Name} did not answer within 5 seconds. If it was open before an update, close it and open it again.");
        }
    }

    private LifecycleException NotRunning() => new("not_running", $"{Name} is not running.");

    // One ability, asked until it is done. While Tlachihuani asks the person, the answer is "pending";
    // when nobody asks any more, its window closes by itself.
    public async Task<AbilityOutcome> DoAsync(AbilityCall call, CancellationToken token)
    {
        var reply = await SendAsync(call.ToRequest(), token, tracePayload: false);
        while ((string?)reply["pending"] is { } id)
        {
            await Task.Delay(300, token);
            reply = await SendAsync(new() { ["op"] = "result", ["request_id"] = id }, token, tracePayload: false);
        }
        if ((bool?)reply["ok"] == true && reply["result"] is JsonObject result)
            return new((JsonObject)result.DeepClone(), (bool?)reply["changed"] == true);
        if (reply["error"] is JsonObject error)
            throw new AbilityException((string?)error["code"] ?? "failed", (string?)error["message"] ?? $"{Name} refused this step.", (string?)error["next_step"] ?? "");
        throw new AbilityException("failed", $"{Name} is an older version that does not know this request.", "Install the latest Tlachihuani, then open it again.");
    }
}

// XT's own program, which is also the Flow Pills window and the Remote-Controller window. It is found
// by this app, never named by a caller.
public static partial class XtProgram
{
    public const string ExecutableName = "Tlachihuani.Tray.exe";

    // Installed: ...\Tlachihuani\Tray\Tlachihuani.Tray.exe, beside the other parts. A development build
    // uses the XT build of the same configuration. TLACHIHUANI_TRAY_EXE names another one, for tests.
    public static string? FindExecutable(string? baseDirectory = null)
    {
        var custom = Environment.GetEnvironmentVariable("TLACHIHUANI_TRAY_EXE");
        if (!string.IsNullOrWhiteSpace(custom))
            return File.Exists(custom) && string.Equals(Path.GetFileName(custom), ExecutableName, StringComparison.OrdinalIgnoreCase) ? Path.GetFullPath(custom) : null;
        string here = Path.GetFullPath(baseDirectory ?? AppContext.BaseDirectory);
        foreach (var installed in new[] { Path.Combine(here, ExecutableName), Path.Combine(here, "..", "Tray", ExecutableName) })
            if (File.Exists(installed)) return Path.GetFullPath(installed);
        var development = DevelopmentLayout().Match(here);
        if (!development.Success) return null;
        string bin = Path.Combine(development.Groups["root"].Value, "src", "Tlachihuani.Tray", "bin", development.Groups["configuration"].Value);
        return !Directory.Exists(bin) ? null : Directory.EnumerateFiles(bin, ExecutableName, SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }

    [GeneratedRegex(@"^(?<root>.+?)\\src\\Tlachihuani\.[A-Za-z.]+\\bin\\(?<configuration>[^\\]+)\\", RegexOptions.IgnoreCase)]
    private static partial Regex DevelopmentLayout();

    // Opens XT (no argument: only its icon) or Flow Pills (--flow-pills) and waits until it is there.
    public static async Task OpenAsync(UserPipe part, string argument, CancellationToken token)
    {
        if (part.IsRunning()) return;
        string executable = FindExecutable() ?? throw new LifecycleException("not_installed", "XT is not installed next to this program.");
        // Through the shell, so the window does not keep the door's own input and output open: the
        // caller would wait for the end of an answer that it already has.
        var start = new ProcessStartInfo(executable) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(executable)! };
        if (argument.Length > 0) start.ArgumentList.Add(argument);
        try { using var launched = Process.Start(start); }
        catch (Win32Exception ex) { throw new LifecycleException("failed", $"Windows could not open {part.Name}: {ex.Message}"); }
        TraceLog.I($"Opened {part.Name} for Tlamatini");
        var clock = Stopwatch.StartNew();
        while (!part.IsRunning())
        {
            if (clock.Elapsed > TimeSpan.FromSeconds(20)) throw new TimeoutException($"{part.Name} did not open within 20 seconds.");
            await Task.Delay(200, token);
        }
    }
}
