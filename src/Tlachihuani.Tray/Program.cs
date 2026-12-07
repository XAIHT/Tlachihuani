// Tlachihuani — Angela López Mendoza · XAIHT
namespace Tlachihuani.Tray;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        args = PrepareStartup(args);
        Tlachihuani.Windows.LogPaths.UseUserLog(args.FirstOrDefault() switch
        {
            "--rc-stop-console" => "xt-rc-stop", "--remote-controller" => "xt-rc-panel", "--flow-pills" => "xt-flow-pills", _ => "xt"
        });
        if (args is ["--rc-stop-console", var edition, var pid, var created])
        {
            Environment.ExitCode = RcConsoleStop.Run(edition, pid, created);
            return;
        }
        ApplicationConfiguration.Initialize();
        if (args.Length > 0 && args[0] == "--flow-pills")
        {
            Environment.ExitCode = FlowPillsHost.Run(args[1..]);
            return;
        }
        if (args is ["--remote-controller"])
        {
            using var showPanel = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\XAIHT.Tlachihuani.RC.Show.v1" + Tlachihuani.Windows.LogPaths.UserScope);
            using var panelSingleton = new Mutex(true, @"Local\XAIHT.Tlachihuani.RC.Panel.v1" + Tlachihuani.Windows.LogPaths.UserScope, out var firstPanel);
            if (!firstPanel) { showPanel.Set(); return; }
            using var resource = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Tlachihuani.XT.ico")!;
            using var icon = new Icon(resource);
            using var panel = new RemoteControllerForm(icon);
            using var activation = new WindowActivation(panel, showPanel);
            try
            {
                Tlachihuani.Windows.UserProcessRecord.ForThisProcess().Publish(RemoteControllerLauncher.RecordPath);
                Application.Run(panel);
            }
            finally
            {
                Tlachihuani.Windows.UserProcessRecord.Clear(RemoteControllerLauncher.RecordPath, Environment.ProcessId);
                panelSingleton.ReleaseMutex();
            }
            return;
        }
        if (args.Length > 1 || (args.Length == 1 && args[0] != "--show"))
        {
            ServiceDialogs.Notice(null, "Open the XT tray", "Run Tlachihuani.Tray.exe to show the tray icon. Add --show to open the service overview.");
            return;
        }
        using var showTray = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\XAIHT.Tlachihuani.Tray.Show.v1" + Tlachihuani.Windows.LogPaths.UserScope);
        using var singleton = new Mutex(true, @"Local\XAIHT.Tlachihuani.Tray.v1" + Tlachihuani.Windows.LogPaths.UserScope, out var first);
        if (!first) { showTray.Set(); return; }
        using var context = new TrayContext(args.Contains("--show"), showTray);
        Application.Run(context);
        // A service Windows restarted after Stop Services is stopped again even when XT closes now.
        Tlachihuani.Windows.ForcedStop.FinishGuards(Tlachihuani.Windows.ForcedStop.GuardWindow);
        singleton.ReleaseMutex();
    }

    // A shortcut or installer can leave the installed directory as our working directory.
    // Release that directory handle before any resident mode starts. Preserve relative flow
    // file arguments against the caller's directory before changing their resolution base.
    internal static string[] PrepareStartup(string[] args)
    {
        string original = Environment.CurrentDirectory;
        Directory.SetCurrentDirectory(Environment.SystemDirectory);
        if (args.Length == 0 || args[0] != "--flow-pills") return args;
        var normalized = (string[])args.Clone();
        for (int index = 1; index < normalized.Length; index++)
        {
            try { normalized[index] = Path.GetFullPath(normalized[index], original); }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // FlowPillsHost retains its existing validation and diagnostic for bad paths.
            }
        }
        return normalized;
    }
}
