// Tlachihuani — Angela López Mendoza · XAIHT
// Exercises the same frame seam as the UI pump, with native dispatch denied and no camera engine.
using HandGI.App;
using HandGI.Core.Util;

internal static class GestureCoordinatorChecks
{
    internal static int Run()
    {
        string folder = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "artifacts", "verification", "gesture-coordinator-" + Guid.NewGuid().ToString("N")));
        string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (folder.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Gesture checks require a working directory outside Windows user profiles.");
        Directory.CreateDirectory(folder);
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", folder);
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            AppController? app = null;
            try
            {
                using var target = new System.Windows.Forms.Form();
                app = new AppController(new HandGiLog(null), WindowGestureActions.CreateForOwnedTestWindow(target.Handle));
                Require(app.Engine is null, "Constructing the app started a camera engine.");
                var definition = GestureRuntimeChecks.Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
                definition.Name = "Coordinator replay";
                app.GestureLibrary.Upsert(definition);
                int events = 0;
                app.GestureFeedbackChanged += () => events++;

                Feed(app, 1, 1000, "Open hand", "Closed fist");
                Feed(app, 2, 1200, "Open hand", "Closed fist");
                Require(app.GestureFeedback.MatchCount == 1, "UI coordinator did not accept the first observed stage.");
                Feed(app, 3, 1201, "Thumb up", "Closed fist");
                Feed(app, 4, 1401, "Thumb up", "Closed fist");
                Require(app.GestureFeedback.Completion?.GestureId == definition.Id, "UI coordinator did not complete the sequence.");
                Require(app.GestureStatus.StartsWith("Paused", StringComparison.Ordinal) && !app.WindowActions.IsMoving,
                    "Paused recognition was presented as live desktop control.");
                Require(events == 4, "Fresh frame feedback events were lost.");
                Console.WriteLine("PASS real coordinator frame path recognizes while native dispatch stays denied");

                app.SetGestureArmed(true); app.SetGestureArmed(false);
                Feed(app, 5, 1500, "Open hand", "Closed fist");
                Feed(app, 6, 1700, "Open hand", "Closed fist");
                app.SetGestureArmed(true); // The same gate PumpGestures uses; execution remains denied below.
                Feed(app, 7, 1701, "Thumb up", "Closed fist");
                Feed(app, 8, 1901, "Thumb up", "Closed fist");
                Require(app.GestureFeedback.Completion is null && app.GestureFeedback.MatchCount == 0,
                    "Arming reused a partial sequence accumulated while paused.");
                app.SetGestureArmed(false);
                Console.WriteLine("PASS enabling control discards the previously observed partial sequence");

                Feed(app, 9, 2000, "Open hand", "Closed fist");
                Feed(app, 10, 2200, "Open hand", "Closed fist");
                definition.Name = "Changed sequence";
                app.GestureLibrary.Upsert(definition);
                Feed(app, 11, 2201, "Thumb up", "Closed fist");
                Feed(app, 12, 2401, "Thumb up", "Closed fist");
                Require(app.GestureFeedback.Completion is null && app.GestureFeedback.MatchCount == 0,
                    "Editing the library left an old partial sequence active.");
                Console.WriteLine("PASS published library changes reset coordinator recognition");

                Feed(app, 13, 2500, "Open hand", "Closed fist");
                Feed(app, 14, 2700, "Open hand", "Closed fist");
                var late = GestureRuntimeChecks.Frame(15, 2701, "Thumb up", "Closed fist");
                app.ProcessGestureFrame(late, late.TimestampMilliseconds + 351, armed: false);
                Require(app.GestureFeedback.Status == GestureRuntimeStatus.Cancelled && app.GestureStatus.Contains("old", StringComparison.Ordinal),
                    "A delayed camera report was accepted or its reason was hidden.");
                Feed(app, 16, 2901, "Thumb up", "Closed fist");
                Feed(app, 17, 3101, "Thumb up", "Closed fist");
                Require(app.GestureFeedback.Completion is null, "Stale report retained its earlier start.");
                Console.WriteLine("PASS old camera reports cancel progress before recognition or dispatch");

                app.GestureLibrary.SetEnabled(definition.Id, false);
                app.BeginGesturePractice(definition.Id);
                Feed(app, 18, 3200, "Open hand", "Closed fist");
                Feed(app, 19, 3400, "Open hand", "Closed fist");
                Feed(app, 20, 3401, "Thumb up", "Closed fist");
                Feed(app, 21, 3601, "Thumb up", "Closed fist");
                Require(app.PracticeFeedback.Completion?.GestureId == definition.Id && app.GestureFeedback.Completion is null,
                    "Practice did not isolate the selected disabled gesture.");
                Require(app.GestureLibrary.Get(definition.Id)?.Enabled == false, "Practice switched the saved gesture on.");
                app.EndGesturePractice();
                Require(app.PracticeFeedback.Completion is null, "Practice retained completion after closing.");
                Console.WriteLine("PASS practice recognizes a disabled gesture without enabling it or dispatching actions");

                using (app.SuspendGestureActions())
                {
                    using (app.SuspendGestureActions()) { Require(app.Engine is null, "Nested suspension created a camera engine."); }
                }
                app.PumpGestures();
                Require(app.Engine is null && app.LatestGestureFrame is null && app.GestureStatus == "Camera off.",
                    "Camera-off pumping retained old hand data or started capture.");
                Console.WriteLine("PASS nested editing suspension and camera-off pumping keep hardware off");

                var optional = GestureRuntimeChecks.Definition(("Thumb up", "Not present"), ("Thumb down", "Indifferent"));
                optional.Name = "Reserved one-hand thumbs";
                app.GestureLibrary.Upsert(optional);
                Require(app.HasSequenceVolumeReservations && app.Engine is null,
                    "An enabled optional-hand thumb sequence did not reserve its static signs without creating an engine.");
                app.GestureLibrary.SetEnabled(optional.Id, false);
                Require(!app.HasSequenceVolumeReservations, "Disabling the optional sequence retained volume reservations.");
                app.GestureLibrary.SetEnabled(optional.Id, true);
                Require(app.HasSequenceVolumeReservations, "Re-enabling the optional sequence did not restore reservations.");
                app.GestureLibrary.Remove(optional.Id);
                Require(!app.HasSequenceVolumeReservations && app.Engine is null, "Removing the optional sequence kept static signs reserved or started capture.");
                Console.WriteLine("PASS enabled library sequences reserve their thumb signs; disabling/removing restores static control without starting the camera");

                var closeBranch = GestureRuntimeChecks.Definition(("Indifferent", "Open hand"), ("Indifferent", "Closed fist"));
                closeBranch.Name = "Close branch"; closeBranch.Action = GestureDesktopAction.CloseWindow;
                var peaceBranch = GestureRuntimeChecks.Definition(("Indifferent", "Open hand"), ("Indifferent", "Peace and love"), ("Indifferent", "Thumb up"));
                peaceBranch.Name = "Peace branch";
                app.GestureLibrary.Upsert(closeBranch); app.GestureLibrary.Upsert(peaceBranch);
                Feed(app, 30, 5000, "Thumb down", "Open hand");
                Feed(app, 31, 5200, "Thumb down", "Open hand");
                var obscured = GestureRuntimeChecks.Frame(32, 5250) with
                {
                    Left = new GestureHandSample(false, 0, null, 0, 0, 0),
                    Right = new GestureHandSample(false, 0, null, 0, 0, 0), HandPresenceUncertain = true
                };
                app.ProcessGestureFrame(obscured, 5250, armed: false);
                Require(app.GestureFeedback.MatchCount == 1 && app.GestureFeedback.Status == GestureRuntimeStatus.Progress,
                    "The real coordinator discarded a confirmed stage during an uncertain transition frame.");
                Feed(app, 33, 5300, "Closed fist", "Peace and love");
                Feed(app, 34, 5500, "Closed fist", "Peace and love");
                Require(app.GestureFeedback.GestureId == peaceBranch.Id && app.GestureFeedback.MatchCount == 2,
                    "The shared opening did not narrow to the confirmed Peace branch.");
                Feed(app, 35, 5550, "Open hand", "Closed fist");
                Feed(app, 36, 5750, "Open hand", "Closed fist");
                Require(app.GestureFeedback.Completion is null && app.GestureFeedback.GestureId == peaceBranch.Id,
                    "A discarded Close branch executed later in the same attempt.");
                Feed(app, 37, 5800, "Thumb down", "Thumb up");
                Feed(app, 38, 6000, "Thumb down", "Thumb up");
                Require(app.GestureFeedback.Completion?.GestureId == peaceBranch.Id && app.Engine is null &&
                    app.GestureStatus.StartsWith("Paused", StringComparison.Ordinal),
                    "The selected path did not finish through the coordinator while native dispatch remained denied.");
                app.GestureLibrary.Remove(closeBranch.Id); app.GestureLibrary.Remove(peaceBranch.Id);
                Console.WriteLine("PASS coordinator keeps stage locks through tracking noise and excludes the rejected shared-prefix action");

                var deferred = GestureRuntimeChecks.Definition(("Open hand", "Closed fist"), ("Thumb up", "Closed fist"));
                deferred.Name = "Target only on completion";
                app.GestureLibrary.Upsert(deferred);
                app.SetGestureArmed(true);
                var beforeFirstStage = app.WindowActions.LastResult;
                const long origin100ns = 10_000 * 10_000L + 9_000;
                var preciseFirst = GestureRuntimeChecks.Frame(100, 10_000) with { PreciseTimestamp100ns = origin100ns };
                app.ProcessGestureFrame(preciseFirst, 10_000, armed: true, preciseNow100ns: origin100ns);
                var justEarly = GestureRuntimeChecks.Frame(101, 10_200) with { PreciseTimestamp100ns = origin100ns + 200 * 10_000L - 1 };
                app.ProcessGestureFrame(justEarly, 10_200, armed: true, preciseNow100ns: justEarly.Timestamp100ns);
                Require(app.GestureFeedback.MatchCount == 0, "The coordinator rounded fractional milliseconds into an early hold confirmation.");
                var preciseConfirmed = justEarly with { Sequence = 102, PreciseTimestamp100ns = justEarly.Timestamp100ns + 1 };
                app.ProcessGestureFrame(preciseConfirmed, 10_200, armed: true, preciseNow100ns: preciseConfirmed.Timestamp100ns);
                Require(app.GestureFeedback.MatchCount == 1 && app.GestureFeedback.Completion is null &&
                    ReferenceEquals(beforeFirstStage, app.WindowActions.LastResult),
                    "The coordinator resolved or captured a window before the gesture completed.");
                app.SetGestureArmed(false); // No completed frame is ever allowed native dispatch here.
                Require(app.Engine is null, "Target deferral created a camera engine.");
                Console.WriteLine("PASS accepting the first sign does not inspect or capture an active window");
                Console.WriteLine("PASS coordinator preserves precise frame timestamps through hold boundaries without counting UI ticks");

                var diagnostic = new List<string>();
                app.Log.Message += (_, message) =>
                {
                    if (message.StartsWith("Gesture attempt ended:", StringComparison.Ordinal)) diagnostic.Add(message);
                };
                deferred.Sequence.TimeWindowSeconds = 1;
                app.GestureLibrary.Upsert(deferred);
                app.SetGestureArmed(true);
                // Holding the first stage (0-200 ms) never uses the timer, so its 1 s runs out at 1200 ms.
                foreach (int elapsed in new[] { 0, 150, 200, 400, 600, 800, 1000, 1200, 1250 })
                {
                    var observed = GestureRuntimeChecks.Frame(200 + elapsed, 20_000 + elapsed,
                        elapsed <= 200 ? "Open hand" : "Closed fist", "Closed fist");
                    app.ProcessGestureFrame(observed, observed.TimestampMilliseconds, armed: true);
                }
                Require(diagnostic.Count == 1 && diagnostic[0].Contains("locked 1/2") &&
                    diagnostic[0].Contains("expected L=Thumb up, R=Closed fist") &&
                    diagnostic[0].Contains("Time ran out") && diagnostic[0].Contains("Closed fist@"),
                    "The resident log did not explain the missed stage and the hand classifications exactly once.");
                Require(app.WindowActions.LastResult.Target is null && app.WindowActions.LastResult.Message.Contains("Time ran out"),
                    "A timeout did not cancel the pending action.");
                Console.WriteLine("PASS missed live gesture logs the locked stage, expected signs and observed confidence once, with no action");
            }
            catch (Exception error) { failure = error; }
            finally { app?.Shutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start(); thread.Join();
        if (failure is not null) { Console.WriteLine("FAIL coordinator checks: " + failure); return 1; }
        Console.WriteLine("Coordinator checks passed. Camera engine never created; completed gestures never granted native dispatch. Evidence: " + folder);
        return 0;
    }

    private static void Feed(AppController app, long sequence, long time, string left, string right)
        => app.ProcessGestureFrame(GestureRuntimeChecks.Frame(sequence, time, left, right), time, armed: false);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
