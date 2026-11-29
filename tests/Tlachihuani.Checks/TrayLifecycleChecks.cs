// Tlachihuani — Angela López Mendoza · XAIHT
using System.Collections.Concurrent;
using System.Diagnostics;
using Tlachihuani.Contracts;
using Tlachihuani.Tray;
using static DesktopChecks;

internal static class TrayLifecycleChecks
{
    private static void Require(bool value, string message)
    { if (!value) throw new InvalidOperationException(message); }

    internal static async Task StartAll()
    {
        // Each possible failing component, including a synchronous throw, must leave all five
        // attempts intact. Nothing in this test calls SCM or starts an installed application.
        for (int fail = -1; fail < 5; fail++)
        {
            var seen = new ConcurrentBag<int>();
            Func<CancellationToken, Task> Action(int index) => _ =>
            {
                seen.Add(index);
                if (index == fail) throw new IOException("unavailable component " + index);
                return Task.CompletedTask;
            };
            var actions = new TrayStartActions(Action(0), Action(1), Action(2), Action(3), Action(4));
            AggregateException? failure = null;
            try { await actions.StartAsync(default); }
            catch (AggregateException ex) { failure = ex; }
            Require(seen.Order().SequenceEqual([0, 1, 2, 3, 4]), "An earlier failure skipped a component.");
            Require((failure is null) == (fail == -1), "Incorrect startup result.");
            if (failure is not null) Require(failure.InnerExceptions.Count == 1 && failure.Message.Contains("unavailable component " + fail), "Failure lost its component or cause.");
        }
        var entered = new ConcurrentBag<int>();
        Task Fail(CancellationToken _) => Task.FromException(new IOException("unavailable"));
        try
        {
            await new TrayStartActions(Fail, Fail, Fail, Fail, Fail).StartAsync(default);
            throw new InvalidOperationException("All-failed startup succeeded.");
        }
        catch (AggregateException ex)
        {
            Require(ex.InnerExceptions.Count == 5, "Startup did not retain every failure.");
            foreach (string component in new[] { "Tlachihuani", "Tlachihuani.Jobs / Torrenter", "Remote-Controller", "HandGI", "Flow Pills" })
                Require(ex.InnerExceptions.Any(e => e.Message.StartsWith(component + ":", StringComparison.Ordinal)), "Missing failure: " + component);
        }
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<CancellationToken, Task> Delayed(int index) => async token => { entered.Add(index); await release.Task.WaitAsync(token); };
        var parallel = new TrayStartActions(Delayed(0), Delayed(1), Delayed(2), Delayed(3), Delayed(4));
        using var cancellation = new CancellationTokenSource();
        var running = parallel.StartAsync(cancellation.Token);
        var clock = Stopwatch.StartNew();
        while (entered.Count != 5 && clock.Elapsed < TimeSpan.FromSeconds(5)) await Task.Delay(10);
        Require(entered.Count == 5, "One blocked component prevents other attempts.");
        cancellation.Cancel();
        try { await running; throw new InvalidOperationException("Canceled startup succeeded."); }
        catch (OperationCanceledException) { }
        Console.WriteLine("PASS Start Services: all five components, each individual failure, parallel progress and cancellation.");
    }

    internal static int Visual(string directory, string mode)
    {
        foreach (bool failureScenario in new[] { false, true })
        {
            int result = VisualScenario(directory, mode, failureScenario);
            if (result != 0) return result;
        }
        return 0;
    }

    private static int VisualScenario(string directory, string mode, bool failureScenario)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            // WinForms' default ThreadException dialog is itself modal and otherwise hides the
            // exception from the checker. Record the original error and release our owned forms.
            ThreadExceptionEventHandler unhandled = (_, e) =>
            {
                failure ??= e.Exception;
                Console.Error.WriteLine("FAIL WinForms UI callback: " + e.Exception);
                foreach (var form in Application.OpenForms.Cast<Form>().ToArray().Reverse())
                {
                    try { form.Close(); }
                    catch (Exception closeError) { Console.Error.WriteLine("UI cleanup: " + closeError); }
                }
            };
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException, threadScope: true);
            Application.ThreadException += unhandled;
            try { Exercise(directory, mode, failureScenario); }
            catch (Exception ex) { failure ??= ex; }
            finally { Application.ThreadException -= unhandled; }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        // The checker is a separate process. A broken modal callback must report failure rather
        // than keep that process alive forever after its normal test deadline.
        if (!thread.Join(TimeSpan.FromSeconds(90)))
        {
            Console.Error.WriteLine("FAIL visible tray checks exceeded their 90-second watchdog.");
            return 1;
        }
        if (failure is null) return 0;
        Console.Error.WriteLine(failure); return 1;
    }

    private static void Exercise(string directory, string mode, bool failureScenario)
    {
        Application.SetHighDpiMode(mode == "96dpi" ? HighDpiMode.DpiUnaware : HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Directory.CreateDirectory(directory);
        void Until(Func<bool> done, string message)
        {
            var clock = Stopwatch.StartNew();
            while (!done() && clock.Elapsed < TimeSpan.FromSeconds(12)) Pump(40);
            Require(done(), message);
        }
        void Choose(TrayContext context, string button, string evidence)
        {
            bool clicked = false;
            Exception? error = null;
            var clock = Stopwatch.StartNew();
            using var watchdog = new System.Windows.Forms.Timer { Interval = 250 };
            watchdog.Tick += (_, _) =>
            {
                if (clock.Elapsed < TimeSpan.FromSeconds(12)) return;
                watchdog.Stop();
                error ??= new TimeoutException($"Exit dialog exceeded its 12-second watchdog: {evidence}; forms {OpenFormNames()}");
                // This timer also runs inside ShowDialog/DoEvents. Never throw out of a timer
                // callback: close the check's modal windows, then propagate failure below.
                foreach (var modal in Application.OpenForms.Cast<Form>()
                    .Where(f => f is ExitTrayForm or ServiceErrorForm).ToArray().Reverse())
                {
                    try { modal.Close(); }
                    catch (Exception ex) { error ??= ex; }
                }
            };
            using var timer = new System.Windows.Forms.Timer { Interval = 500 };
            timer.Tick += (_, _) =>
            {
                ExitTrayForm? dialog = null;
                try
                {
                    dialog = Application.OpenForms.OfType<ExitTrayForm>().FirstOrDefault();
                    if (dialog is null) return;
                    timer.Stop(); // Pump below may enter another modal message loop.
                    dialog.TopMost = true; // Test-only placement; production windows keep their normal z-order.
                    var focusClock = Stopwatch.StartNew();
                    do
                    {
                        TakeForeground(dialog);
                        Pump(100);
                    }
                    while (!dialog.IsDisposed && dialog.Visible && GetForegroundWindow() != dialog.Handle &&
                        focusClock.Elapsed < TimeSpan.FromSeconds(5));
                    if (evidence == "hide") { dialog.Size = dialog.MinimumSize; Pump(100); }
                    Require(!dialog.IsDisposed && dialog.Visible && GetForegroundWindow() == dialog.Handle,
                        $"Exit dialog is not visibly foreground: visible={dialog.Visible}, disposed={dialog.IsDisposed}, " +
                        $"handle=0x{(dialog.IsHandleCreated ? dialog.Handle.ToInt64() : 0):X}, foreground=0x{GetForegroundWindow().ToInt64():X}.");
                    Audit(dialog, "exit-tray");
                    Require(Screen.FromControl(dialog).WorkingArea.Contains(dialog.Bounds), "Exit dialog exceeds the desktop.");
                    Photo($"tray-exit-{evidence}-{mode}");
                    All(dialog).OfType<Button>().Single(b => b.Text == button).PerformClick();
                    clicked = true;
                }
                catch (Exception ex)
                {
                    timer.Stop(); error ??= ex;
                    try { dialog?.Close(); }
                    catch (Exception closeError) { error ??= closeError; }
                }
            };
            watchdog.Start(); timer.Start(); context.RequestExit();
            watchdog.Stop(); timer.Stop();
            if (error is not null) throw error;
            Require(clicked, "Exit dialog action did not execute.");
        }

        void RunScenario(TrayContext context, Action checks)
        {
            bool completed = false, exited = false;
            Exception? error = null;
            context.ThreadExit += (_, _) => exited = true;
            using var kickoff = new System.Windows.Forms.Timer { Interval = 100 };
            kickoff.Tick += (_, _) =>
            {
                kickoff.Stop(); // Exactly one assertion sequence in the real UI message loop.
                try { checks(); completed = true; }
                catch (Exception ex) { error = ex; }
                finally
                {
                    // Failure must also release Application.Run; successful scenarios exit
                    // through the real tray action and must not issue a second exit request.
                    if (!exited)
                    {
                        try { context.ExitThread(); }
                        catch (Exception ex) { error ??= ex; }
                    }
                }
            };
            kickoff.Start();
            Application.Run(context);
            kickoff.Stop();
            if (error is not null) throw error;
            Require(completed, "The tray message loop ended before its assertion sequence completed.");
        }

        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset);
        var services = new TestServices();
        int ticks = 0, stops = 0;
        async Task Resident(CancellationToken token)
        {
            try { while (true) { Interlocked.Increment(ref ticks); await Task.Delay(50, token); } }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { Interlocked.Increment(ref stops); }
        }
        // Each TrayContext lifetime gets its own STA thread. ExitThread closes WinForms' thread
        // context; constructing another tray on that already-ended message loop is not a valid
        // simulation of restarting XT and can lose timers/continuations in subsequent dialogs.
        if (!failureScenario)
        {
            using var context = new TrayContext(true, signal, services, [Resident]);
            RunScenario(context, () =>
            {
                bool exited = false; context.ThreadExit += (_, _) => exited = true;
                Pump(600);
                Choose(context, "Cancel", "cancel");
                Require(context.IconVisible && !exited && services.Ends == 0, "Cancel changed resident state.");
                Choose(context, "Hide XT and keep running", "hide");
                int before = ticks; Pump(500);
                Require(!context.IconVisible && !exited && services.Ends == 0 && ticks > before && stops == 0, "Hide stopped resident work.");
                signal.Set(); Until(() => context.IconVisible, "Shortcut activation did not restore the icon.");
                Console.WriteLine("PASS visible Cancel, Hide, continuing background heartbeat and shortcut restoration.");

                services.HoldStart = true;
                var starting = context.RunAsync("start-services");
                Until(() => services.Starting, "Startup did not begin.");
                Choose(context, "End everything and exit", "end-during-start");
                Until(() => exited, "End everything did not exit.");
                Require(starting.IsCompleted && services.StartCanceled && services.Ends == 1 && !services.Overlapped
                    && stops == 1 && !context.IconVisible, "Exit raced startup or left a resident task running.");
                Console.WriteLine("PASS visible End everything cancels and joins startup, then stops services and background work before exit.");
            });
        }
        else
        {
            services = new TestServices { FailEnd = true };
            using var context = new TrayContext(true, signal, services, []);
            RunScenario(context, () =>
            {
                bool exited = false; context.ThreadExit += (_, _) => exited = true;
                // Close the visible report from its real button, inside its modal message loop.
                // Install the observer BEFORE Choose: its Pump can dispatch the asynchronous failure
                // continuation and enter ServiceErrorForm.ShowDialog before Choose returns.
                bool reported = false;
                Exception? reportError = null;
                using var dismiss = new System.Windows.Forms.Timer { Interval = 300 };
                dismiss.Tick += (_, _) =>
                {
                    ServiceErrorForm? report = null;
                    try
                    {
                        report = Application.OpenForms.OfType<ServiceErrorForm>().FirstOrDefault();
                        if (report is null) return;
                        dismiss.Stop(); // No reentry while TakeForeground/Pump process UI messages.
                        TakeForeground(report); Pump(500);
                        Require(report.Visible && !report.IsDisposed, "Failure report closed before it was checked.");
                        Require(GetForegroundWindow() == report.Handle, "Failure report is not visibly foreground.");
                        Photo($"tray-failure-report-{mode}");
                        All(report).OfType<Button>().Single(b => b.Text == "Close").PerformClick();
                        reported = true;
                    }
                    catch (Exception ex)
                    {
                        dismiss.Stop(); reportError ??= ex;
                        try { report?.Close(); }
                        catch (Exception closeError) { reportError ??= closeError; }
                    }
                };
                dismiss.Start();
                Choose(context, "End everything and exit", "failure-choice");
                Until(() => reported || reportError is not null, "Failed shutdown was not reported.");
                if (reportError is not null) throw reportError;
                Require(context.IconVisible && !exited, "A failed shutdown silently exited XT.");
                services.FailEnd = false;
                Choose(context, "End everything and exit", "retry");
                Until(() => exited, "Retry after a partial failure did not exit.");
                Console.WriteLine("PASS failed shutdown retains XT, shows its report and permits a successful retry.");
            });
        }
    }

    private static string OpenFormNames() => string.Join(", ", Application.OpenForms.Cast<Form>()
        .Select(form => $"{form.GetType().FullName} (visible={form.Visible}, disposed={form.IsDisposed})"));

    private sealed class TestServices : ITrayServices
    {
        internal bool HoldStart, Starting, StartCanceled, Overlapped, FailEnd;
        internal int Ends;
        public Task<ServiceSnapshot> ObserveAsync(CancellationToken token) => Task.FromResult(new ServiceSnapshot(
            new(1, Guid.NewGuid(), true, "status", "succeeded", DateTimeOffset.UtcNow, "test", null,
                new("Tlachihuani", "stopped", "unknown", null, null, null, null, null), new(true, true, true, false, null), null),
            new("stopped"), new("stopped")));
        public async Task<ServiceSnapshot> StartAsync(CancellationToken token)
        {
            Starting = true;
            try { if (HoldStart) await Task.Delay(Timeout.Infinite, token); }
            catch (OperationCanceledException) { StartCanceled = true; throw; }
            finally { Starting = false; }
            return await ObserveAsync(token);
        }
        public Task StopAsync(CancellationToken token) => Task.CompletedTask;
        public async Task EndAllAsync(CancellationToken token)
        {
            Ends++; Overlapped |= Starting;
            await Task.Delay(250, token);
            if (FailEnd) throw new IOException("Regression test: one service refused shutdown.");
        }
    }
}
