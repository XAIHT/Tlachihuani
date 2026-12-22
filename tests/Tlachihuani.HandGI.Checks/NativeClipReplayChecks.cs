// Tlachihuani — Angela López Mendoza · XAIHT
// Play recorded hand observations in real time against one disposable, separately pumped window.
using System.Diagnostics;
using System.Text.Json;
using System.Runtime.InteropServices;
using HandGI.App;
using System.Globalization;
using HandGI.Core.Engine;
using HandGI.Core.Gpu;
using HandGI.Core.Util;
using HandGI.Core.Vision;

internal static class NativeClipReplayChecks
{
    // Use the saved presentation timestamps alone for scheduling. Each pose is inferred
    // once from the very same BGRA pixels the monitor shows. No JSON landmark input.
    internal static int Live(string video, string timestamps, string settings, string output)
    {
        Directory.CreateDirectory(output);
        var (_, mirror, width, height) = ResizeRangeReplayChecks.ReadSetup(timestamps, settings);
        var times = File.ReadLines(timestamps).Select(s => checked((long)decimal.Round(
            decimal.Parse(s, CultureInfo.InvariantCulture) * 10_000_000, 0, MidpointRounding.AwayFromZero))).ToArray();
        if (times.Length == 0 || new FileInfo(video).Length != (long)width * height * 4 * times.Length ||
            times.Zip(times.Skip(1)).Any(t => t.Second <= t.First))
            throw new InvalidDataException("The frames and video presentation timestamps must match.");
        Console.WriteLine($"Camera OFF. Processing {times.Length} video frames directly at {width}x{height}.");
        return AbsoluteWindowLockChecks.RunOwned("HandGI • video tracking",
            "Recorded video  /  Live hand recognition\n\nOnly this window will resize. Keep it in front.",
            async (target, handle) =>
            {
                var runtime = new GestureRuntime();
                using var release = JsonDocument.Parse(File.ReadAllText(settings));
                var definitions = release.RootElement.GetProperty("HandGI").GetProperty("Gestures")
                    .Deserialize<GestureDefinition[]>() ?? throw new InvalidDataException("Missing gestures.");
                foreach (var gesture in definitions) GestureLibrary.Upgrade(gesture);
                runtime.Configure(definitions);
                Console.WriteLine($"Tracking with {definitions.Count(g => g.Enabled)} enabled release gestures.");
                var layout = FrameLayout.Packed(PixelLayoutKind.Bgra8, width, height);
                using var log = new HandGiLog(output, echoConsole: true);
                var gpu = GpuCatalog.PickBest(GpuCatalog.Enumerate());
                Console.WriteLine($"Tracking with {gpu?.Name ?? "CPU"}.");
                using var tracker = new HandTracker(ModelCatalog.LoadVerified(ModelCatalog.Palm),
                    ModelCatalog.LoadVerified(ModelCatalog.Hand), ModelCatalog.LoadGestures(),
                    new HandTrackerOptions { DxgiIndex = gpu?.DxgiIndex ?? OrtFactory.CpuAdapter,
                        AllowCpuFallback = gpu is null }, log);
                tracker.Prepare(layout);
                tracker.SecondHandEvery = 1;
                var primary = new HandObservation();
                var left = new HandObservation();
                var right = new HandObservation();
                var a = new HandFrame();
                var b = new HandFrame();
                var (bytes, pinned) = OrtFactory.PinnedBytes(layout.ByteLength);
                using var tensor = pinned;
                GestureFrame Infer(long index, long t, RecordedResizeMonitor? monitor)
                {
                    monitor!.ReadPicture(index, bytes);
                    tracker.Process(tensor, primary, left, right);
                    a.Set(left, width, height, 0);
                    b.Set(right, width, height, 1);
                    return new GestureFrame(index + 1, t / 10_000,
                        AppController.Sample(GestureObservedHand.From(a)), AppController.Sample(GestureObservedHand.From(b)),
                        mirror, tracker.HasUnassignedHand, t);
                }
                return await Verify(target, handle, times.Select((t, i) => ((long)i, t)).ToArray(), Infer,
                    runtime, Path.Combine(output, "resize-window.csv"), video, new Size(width, height));
            });
    }

    internal static void Run(string frames, string settings, string output, string? video = null)
    {
        Directory.CreateDirectory(output);
        var (resize, mirror, width, height) = ResizeRangeReplayChecks.ReadSetup(frames, settings);
        // Keep JSON and disk latency outside the playback clock. No player, decoder or camera is started.
        var clip = ResizeRangeReplayChecks.ReadFrames(frames, mirror, width, height)
            .Select(item => (item.Index, item.Frame)).ToArray();
        if (clip.Length == 0) throw new InvalidDataException("No frames in the recording.");
        var runtime = new GestureRuntime();
        runtime.Configure([resize]);
        string csv = Path.Combine(output, "resize-window.csv");
        Console.WriteLine($"Camera OFF. Replaying {clip.Length} observations at {width}x{height} with {resize.Name} ({resize.Id}).");
        int next = 0;
        int result = AbsoluteWindowLockChecks.RunOwned("HandGI • recorded resize check",
            "Recorded two-hand gesture\n\nOnly this window will resize. Keep it in front until the replay finishes.",
            (target, handle) => Verify(target, handle, clip.Select(item => (item.Index, item.Frame.Timestamp100ns)).ToArray(),
                (_, _, _) => clip[next++].Frame, runtime, csv, video, new Size(width, height)));
        if (result != 0) throw new InvalidOperationException($"Native resize replay failed. See the verification console and {csv}.");
    }

    private static async Task<int> Verify(Form target, nint handle, (long Index, long Timestamp)[] clip,
        Func<long, long, RecordedResizeMonitor?, GestureFrame> observe,
        GestureRuntime runtime, string output, string? video, Size dimensions)
    {
        using var csv = File.CreateText(output);
        csv.WriteLine("frame,elapsed_100ns,wall_100ns,late_ms,status,stages,lock,event,cycles," +
            "visible_x,visible_y,visible_width,visible_height,wanted_x,wanted_y,wanted_width,wanted_height," +
            "screen_x,screen_y,screen_width,screen_height");
        var policy = new NativeResizeChecks.SmallWindow();
        var actions = WindowGestureActions.CreateForOwnedTestWindow(handle);
        try
        {
            target.Invoke(() =>
            {
                if (target.Handle != handle) throw new InvalidOperationException("The test window changed identity.");
                policy.AssignHandle(handle);
                target.WindowState = FormWindowState.Maximized;
            });
            await Task.Delay(350);
            await AbsoluteWindowLockChecks.FocusOwned(target, handle);
            RequireOwnedForeground();
            if (target.Invoke(() => target.WindowState) != FormWindowState.Maximized)
                throw new InvalidOperationException("Replay must begin maximized.");
            var screen = WindowGestureActions.PhysicalBounds(handle);
            Console.WriteLine($"Maximized test window on {screen}. Recording visible physical bounds in {output}.");

            using var monitor = video is null ? null : new RecordedResizeMonitor(video, dimensions, screen);
            monitor?.Show();
            bool started = false, waitingForFull = false;
            int cycles = 0;
            long start = clip[0].Timestamp;
            var clock = Stopwatch.StartNew();
            foreach (var (index, timestamp) in clip)
            {
                // Deadlines are absolute, so timer jitter and window redraws cannot accumulate as drift.
                long due = timestamp - start;
                if (due <= clock.Elapsed.Ticks) await Task.Yield();
                while (due > clock.Elapsed.Ticks)
                {
                    long remaining = due - clock.Elapsed.Ticks;
                    await Task.Delay((int)Math.Clamp(remaining / TimeSpan.TicksPerMillisecond, 1, 30));
                }
                long wall = clock.Elapsed.Ticks;
                var frame = observe(index, timestamp, monitor);
                var result = runtime.Process(frame);
                string change = "";
                RequireOwnedForeground();
                if (actions.IsHoldingCorners)
                {
                    var update = actions.UpdateMove(frame, true);
                    if (!actions.IsHoldingCorners)
                    {
                        change = "release";
                        Console.WriteLine($"Released on frame {index}: {update.Message}");
                    }
                }
                else if (result.Completion is { } done)
                {
                    if (started) throw new InvalidOperationException($"Unexpected second lock at frame {index}.");
                    if (done.Action != GestureDesktopAction.ResizeWindow || !CornerGrip.Fits(done))
                        throw new InvalidOperationException("Only the configured two-corner resize is permitted.");
                    var action = actions.Execute(done, frame, true, expectedForeground: handle);
                    if (!action.Success || !actions.IsHoldingCorners || action.Target?.Handle != handle)
                        throw new InvalidOperationException($"Cannot lock the owned test window: {action.Message}");
                    started = true;
                    change = "lock";
                    Console.WriteLine($"Locked on frame {index}: {done.LeftSign} / {done.RightSign}.");
                }

                // The actual asynchronous frame may lag CornersWanted. Only measured pixels count.
                RequireOwnedForeground();
                if (!WindowGestureActions.TryVisibleFrame(handle, out var visible, out _, out _))
                    throw new InvalidOperationException($"Cannot measure the visible rectangle at frame {index}.");
                var wanted = actions.CornersWanted;
                if (actions.IsHoldingCorners && wanted.HasValue)
                {
                    if (!waitingForFull && visible.Width == 10 && visible.Height == 10 && screen.Contains(visible))
                    {
                        waitingForFull = true;
                        change = "minimum";
                        Console.WriteLine($"Cycle {cycles + 1} minimum on frame {index}: {visible}.");
                    }
                    else if (waitingForFull && visible == screen)
                    {
                        waitingForFull = false;
                        change = "full";
                        Console.WriteLine($"Cycle {++cycles} full screen on frame {index}: {visible}.");
                    }
                }
                int held = actions.IsHoldingCorners ? 1 : 0;
                monitor?.Present(index, due, held == 1 ? "LOCKED" : started ? "RELEASED" : "WAITING", cycles, visible, wanted, frame);
                csv.WriteLine(FormattableString.Invariant(
                    $"{index},{frame.Timestamp100ns},{wall},{(wall - due) / 10000d:F3},{result.Status},{result.MatchCount},{held},{change},{cycles},{visible.X},{visible.Y},{visible.Width},{visible.Height},{wanted?.Left:F2},{wanted?.Top:F2},{wanted?.Width:F2},{wanted?.Height:F2},{screen.X},{screen.Y},{screen.Width},{screen.Height}"));
                if (started && !actions.IsHoldingCorners && cycles < 4)
                    throw new InvalidOperationException($"Lock ended after {cycles}/4 cycles at frame {index}: {actions.LastResult.Message}");
            }
            if (cycles != 4 || waitingForFull || actions.IsHoldingCorners)
                throw new InvalidOperationException($"Expected four 10x10 to full cycles and release. Saw {cycles}, holding={actions.IsHoldingCorners}.");
            clock.Stop();
            if (monitor is not null) await Task.Delay(2300);
            Console.WriteLine($"PASS {clip.Length} frames in {clock.Elapsed.TotalSeconds:F2}s, one lock, four measured 10x10 to {screen.Width}x{screen.Height} cycles and release.");
            return 0;
        }
        finally
        {
            actions.Cancel();
            actions.CloseIndicator();
            if (!target.IsDisposed && target.IsHandleCreated) target.Invoke(() => policy.ReleaseHandle());
        }

        // Never bring the target back after the initial focus check. Losing focus aborts the run.
        void RequireOwnedForeground()
        {
            if (target.IsDisposed || !target.IsHandleCreated || DesktopChecks.GetForegroundWindow() != handle ||
                GetWindowThreadProcessId(handle, out uint pid) == 0 || pid != Environment.ProcessId || !IsWindowVisible(handle))
                throw new InvalidOperationException("Replay stopped because the owned test window lost focus or visibility.");
        }
    }

    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint handle, out uint processId);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowVisible(nint handle);
}
