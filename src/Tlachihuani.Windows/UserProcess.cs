// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (read on every refresh of the services panel; the callers log what they decide and do)
using System.ComponentModel;
using System.Text.Json;
using Tlachihuani.Contracts;

namespace Tlachihuani.Windows;

// A Tlachihuani service that runs in the signed-in user's session (HandGI, Flow Pills) writes who
// it is into its own folder: its PID, the time Windows created that process and its executable.
// XT acts on the process only while all three still match, so a stale file or a PID that Windows
// has given to another program is never touched.
public sealed record UserProcessRecord(int Pid, long Created, string Image, DateTimeOffset Started, string Detail = "")
{
    private const int MaxBytes = 4096;

    public static UserProcessRecord ForThisProcess(string detail = "")
    {
        using var self = ProcessIdentity.Open(Environment.ProcessId);
        return new(self.Id, self.CreationTime, self.ImagePath, DateTimeOffset.Now, detail);
    }

    // Written beside the old record and then moved over it, so a reader never sees half a record.
    public void Publish(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(this, Protocol.Json);
        string partial = path + "." + Guid.NewGuid().ToString("N") + ".part";
        var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (output) output.Write(json);

            // Windows can briefly refuse a rename while another handle is open. Keep the
            // complete old record visible and retry only the move, for 310 ms of backoff.
            for (int delay = 10; ; delay *= 2)
            {
                try
                {
                    File.Move(partial, path, overwrite: true);
                    return;
                }
                catch (Exception ex) when (delay <= 160 && IsReplaceConflict(ex))
                {
                    Thread.Sleep(delay);
                }
            }
        }
        catch
        {
            // Only this publisher owns the new file. Preserve the original write or move error.
            try { File.Delete(partial); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    private static bool IsReplaceConflict(Exception error) =>
        error is UnauthorizedAccessException ||
        error is IOException { HResult: unchecked((int)0x80070020) or unchecked((int)0x80070021) }; // Sharing or lock violation

    public static UserProcessRecord? Read(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            // Check the size and read from the same file, even if a publisher replaces the path.
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (file.Length is 0 or > MaxBytes) return null;
            using var reader = new StreamReader(file);
            var record = JsonSerializer.Deserialize<UserProcessRecord>(reader.ReadToEnd(), Protocol.Json);
            return record is { Pid: > 0, Created: > 0 } && !string.IsNullOrWhiteSpace(record.Image) ? record : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return null;
        }
    }

    // Removes the record only while it still names the given process.
    public static void Clear(string path, int pid)
    {
        if (Read(path)?.Pid != pid) return;
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // The live process this record names, if it is still that same process (same PID and creation
    // time) and runs an executable with the expected file name. Development and installed builds
    // live in different folders, so the folder is not compared; the creation time already rules
    // out a reused PID. terminate also asks for the right to end it (a user's own processes grant
    // it). Never returns the calling process.
    public ProcessIdentity? OpenVerified(string expectedFileName, bool terminate = false, bool reportAccessDenied = false)
    {
        if (Pid == Environment.ProcessId) return null;
        ProcessIdentity identity;
        try { identity = ProcessIdentity.Open(Pid, terminate); }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 87 || (ex.NativeErrorCode == 5 && !reportAccessDenied)) { return null; }
        bool same = identity.CreationTime == Created && !identity.HasExited
            && SamePath(identity.ImagePath, Image)
            && string.Equals(Path.GetFileName(identity.ImagePath), expectedFileName, StringComparison.OrdinalIgnoreCase);
        if (same) return identity;
        identity.Dispose();
        return null;
    }

    public static bool SamePath(string left, string right)
    {
        try { return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
    }
}
