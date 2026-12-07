// Tlachihuani — Angela López Mendoza · XAIHT
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Util;

internal static class GestureDeliveryChecks
{
    internal static int Run()
    {
        var thread = new Thread(RunChecks);
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return failure is null ? 0 : 1;
    }

    private static Exception? failure;
    private static void RunChecks()
    {
        try
        {
            var output = Path.GetFullPath(Path.Combine("artifacts", "verification", "gesture-delivery-" + Guid.NewGuid().ToString("N")));
            string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            if (output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Use a checkout outside the user profile.");
            Directory.CreateDirectory(output);
            Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", output);
            using var owned = new System.Windows.Forms.Form();
            var app = new AppController(new HandGiLog(null), WindowGestureActions.CreateForOwnedTestWindow(owned.Handle));
            try
            {
                var definition = GestureRuntimeChecks.Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
                definition.Action = GestureDesktopAction.CloseWindow;
                definition.Sequence.TimeWindowSeconds = 1;
                app.GestureLibrary.Upsert(definition);
                long origin = QpcClock.Now100ns();
                int sequence = 0;
                GestureObservation At(int ms, string? sign, int foreground = 101) =>
                    new(++sequence, origin + ms * 10_000L, default, new(true, 2, sign, .95f, .5f, .5f, false),
                        true, false, false, 20, foreground);
                var delivered = new GestureObservation[GestureObservationBuffer.Capacity];
                var queue = new GestureObservationBuffer();
                void Deliver(int now, params GestureObservation[] observations)
                {
                    foreach (var observation in observations) queue.Publish(observation);
                    int count = queue.Drain(delivered, out bool interrupted, out _);
                    app.ConsumeGestureObservations(delivered.AsSpan(0, count), interrupted, true, origin + now * 10_000L);
                }
                int notifications = 0;
                var notices = new List<GestureNotification>();
                app.GestureNotificationReady += notice => { notifications++; notices.Add(notice); };
                Deliver(212, At(0, "Open hand"), At(100, "Open hand"), At(200, "Open hand"));
                Check(app.GestureFeedback.MatchCount == 1, "A burst collapsed the opening hold to its latest observation.");
                Deliver(482, At(250, "Closed fist"), At(350, "Closed fist"), At(450, "Closed fist"), At(475, "Closed fist"));
                Check(notifications == 1 && app.GestureFeedback.Completion?.GestureId == definition.Id,
                    "A held finish in buffered observations must be confirmed exactly once by the newest observation.");
                Deliver(550, At(550, "Closed fist"));
                Check(notifications == 1, "A held finish was delivered twice.");
                Console.WriteLine("PASS several classified frames per tick retain both holds and complete exactly once");

                void Restart() { app.GestureLibrary.Upsert(definition); origin += 2 * 10_000_000; }
                Restart();
                Deliver(210, At(0, "Open hand"), At(200, "Open hand"));
                Deliver(410, At(400, null)); Deliver(610, At(600, null)); Deliver(805, At(790, "Closed fist"));
                app.PollGestureClock(origin + 1001 * 10_000L);
                Deliver(1010, At(990, "Closed fist"));
                Check(notifications == 2, "An idle UI tick expired a final observation captured inside its authored window.");
                Restart();
                Deliver(210, At(0, "Open hand"), At(200, "Open hand"));
                Deliver(410, At(400, null)); Deliver(610, At(600, null)); Deliver(805, At(790, "Closed fist"));
                app.PollGestureClock(origin + 1001 * 10_000L);
                Deliver(1020, At(1005, "Closed fist"));
                Check(notifications == 2 && app.GestureFeedback.Status == GestureRuntimeStatus.Cancelled,
                    "A frame captured outside the authored window completed.");
                Console.WriteLine("PASS a late delivery honors its capture deadline; genuinely late evidence still expires");

                Restart();
                Deliver(210, At(0, "Open hand"), At(200, "Open hand"));
                Deliver(500, At(250, "Closed fist"), At(450, "Closed fist"), At(490, "Closed fist", 202));
                Check(notifications == 3 && notices[^1].Kind == GestureNotificationKind.Failure &&
                    notices[^1].Message.Contains("active window changed", StringComparison.Ordinal) && app.GestureFeedback.Completion is null,
                    "A changed foreground must withhold the gesture and explain it once.");
                Restart();
                Deliver(210, At(0, "Open hand"), At(200, "Open hand"));
                Deliver(500, At(250, "Closed fist"), At(450, "Closed fist"), At(490, "Open hand"));
                Check(notifications == 4 && notices[^1].Kind == GestureNotificationKind.Failure &&
                    notices[^1].Message.Contains("finishing hand pose changed", StringComparison.Ordinal) && app.GestureFeedback.Completion is null,
                    "A changed finish must withhold the gesture and explain it once.");
                Restart();
                Deliver(210, At(0, "Open hand"), At(200, "Open hand"));
                for (int i = 0; i <= GestureObservationBuffer.Capacity; ++i) queue.Publish(At(220+i, "Closed fist"));
                Deliver(310); Deliver(515, At(510, "Closed fist"));
                Check(notifications == 4 && notices.Select(n => n.Token).Distinct().Count() == notifications && app.GestureFeedback.MatchCount == 0,
                    "Overflow retained a partial gesture from before the lost history.");
                Console.WriteLine("PASS changed foreground, changed finish and bounded history overflow suppress stale actions");
                app.GestureLibrary.SetEnabled(definition.Id, false);
                var single = GestureRuntimeChecks.Definition(("Indifferent", "Closed fist"));
                single.Name = "Single fist";
                single.Action = GestureDesktopAction.CloseWindow;
                app.GestureLibrary.Upsert(single);
                origin += 2 * 10_000_000;
                Deliver(210, At(0, "Closed fist"), At(200, "Closed fist"));
                Check(notifications == 5, "The single-stage fist did not complete.");
                for (int i = 0; i <= GestureObservationBuffer.Capacity; ++i) queue.Publish(At(220+i, "Closed fist"));
                Deliver(270); Deliver(520, At(510, "Closed fist"));
                Deliver(1000, At(550, "Closed fist")); // Expired report, separated from the overflow.
                Deliver(1020, At(1010, "Closed fist")); Deliver(1230, At(1220, "Closed fist"));
                Check(notifications == 5, "A continuously held single-stage fist triggered again across lost frames.");
                Deliver(1310, At(1300, null)); Deliver(1580, At(1570, null));
                Deliver(1610, At(1600, "Closed fist")); Deliver(1810, At(1800, "Closed fist"));
                Check(notifications == 6, "A real release could not rearm a held single-stage gesture.");
                Console.WriteLine("PASS a one-stage finish stays latched across overflow and stale capture until a real release");
                CheckDeliveryEpochs(app);
                Check(app.Engine is null, "The camera engine was unexpectedly opened.");
            }
            finally { app.Shutdown(); }
        }
        catch (Exception error) { failure = error; Console.Error.WriteLine(error); }
    }

    private static void CheckDeliveryEpochs(AppController app)
    {
        // Publish classified reports through the normal producer, without creating a camera or loading ONNX.
        var engine = new GestureEngine([], [], null!, app.Volume, app.Log);
        try
        {
            var batch = new GestureObservation[GestureEngine.GestureObservationCapacity];
            int sequence = 0;
            foreach (Action boundary in new Action[] { () => engine.Armed = true, () => engine.Armed = false,
                () => engine.SuppressActions = true, () => engine.SuppressActions = false, engine.ResetGestureDelivery,
                () => engine.BeginRecording(0), () => { engine.EndRecording(); }, () => engine.SetMirror(false) })
            {
                long before = QpcClock.Now100ns() - 1;
                void Publish(long at) => engine.PublishReport(new FrameReport { Sequence = ++sequence, Timestamp100ns = at });
                Publish(before);                    // Already queued before changing mode.
                boundary();
                Publish(before);                    // In inference when the mode changed.
                Publish(QpcClock.Now100ns());       // The first newly captured frame.
                int count = engine.DrainGestureObservations(batch, out bool interrupted, out bool newControlSession, out _);
                Check(count == 1 && batch[0].Sequence == sequence && interrupted && newControlSession,
                    "A control, editing or tracking boundary reused an observation from the prior epoch.");
                var latest = new FrameReport();
                long lastRead = 0;
                Check(engine.TryGetReport(latest, ref lastRead) && lastRead == sequence,
                    "Draining gesture observations consumed the latest full UI report.");
            }
            Console.WriteLine("PASS engine discards queued and in-flight reports across control, teaching and coordinate changes; latest UI report stays available");
            engine.Armed = true;
            engine.DrainGestureObservations(batch, out _, out _, out long armedGeneration);
            var beforePause = new GestureDispatchGuard(engine, armedGeneration, QpcClock.Now100ns());
            Check(beforePause.AllowsInput, "A fresh armed generation was denied.");
            engine.Armed = false;
            Check(!beforePause.AllowsInput, "A drained action remained eligible after pausing.");
            engine.Armed = true;
            Check(!beforePause.AllowsInput, "A rapid disarm and rearm revived an old dispatch.");
            engine.DrainGestureObservations(batch, out _, out _, out long newGeneration);
            Check(!new GestureDispatchGuard(engine, newGeneration, QpcClock.Now100ns() - 4_000_000).AllowsInput,
                "An aged dispatch bypassed freshness at the native input boundary.");
            Console.WriteLine("PASS dispatch rechecks the producing control generation and finish age immediately before input");
        }
        finally { engine.DisposeAsync().AsTask().GetAwaiter().GetResult(); }
    }

    private static void Check(bool valid, string problem)
    {
        if (!valid) throw new InvalidOperationException(problem);
    }
}
