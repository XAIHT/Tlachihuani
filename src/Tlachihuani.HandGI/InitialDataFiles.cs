// Tlachihuani — Angela López Mendoza · XAIHT
namespace HandGI.App;

internal static class InitialDataFiles
{
    internal static void PublishMissing(string destination, byte[] bytes)
    {
        if (File.Exists(destination)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        // A process interrupted before the rename leaves a recoverable sibling journal. The
        // destination name is only published after flushing all bytes, and never replaces a user file.
        string journal = destination + ".release-pending";
        using (var stream = new FileStream(journal, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(bytes);
            stream.Flush(flushToDisk: true);
        }
        try { File.Move(journal, destination); }
        catch (IOException) when (File.Exists(destination)) { File.Delete(journal); }
    }
}
