// Tlachihuani — Angela López Mendoza · XAIHT
// Native editor checks run visibly; the host never creates a camera engine.
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text.Json;
using HandGI.App;
using HandGI.Core.Util;
using Tlachihuani.Windows;

internal static class GestureStateMachineUiChecks
{
    private static string output = "";
    private static int checks;
    internal static int Run(string destination, string mode)
    {
        output = Path.GetFullPath(destination);
        string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (output.Equals(profile, StringComparison.OrdinalIgnoreCase) || output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep verification evidence outside Windows user profiles.");
        if (mode is not ("desktop" or "96dpi")) throw new ArgumentException("Choose desktop or 96dpi.");
        Directory.CreateDirectory(output);
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", Path.Combine(output, "user-data"));
        Exception? failure = null;
        var thread = new Thread(() => { try { Exercise(mode); } catch (Exception error) { failure = error; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (failure is not null) { Console.Error.WriteLine(failure); return 1; }
        return File.ReadAllText(Path.Combine(output, "render-result.txt")).StartsWith("PASS:", StringComparison.Ordinal) ? 0 : 1;
    }

    private static void Exercise(string mode)
    {
        checks = 0;
        Application.SetHighDpiMode(mode == "96dpi" ? HighDpiMode.DpiUnaware : HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        LogPaths.UseUserLog("handgi-state-editor-preview");
        var app = new AppController(new HandGiLog(null));
        try
        {
            using var window = new SettingsForm(new CameraOffHost(app));
            using var begin = new System.Windows.Forms.Timer { Interval = 700 };
            begin.Tick += (_, _) =>
            {
                begin.Stop();
                try
                {
                    Require(GestureStateMachineChecks.Run(output) == 0, "Editor document regression suite");
                    Control name = Button(window, "New gesture");
                    Size? usualDialogSize = null;
                    Open(name, form =>
                    {
                        Require(form.Document.States.Count == 0, "New two-hand diagram is blank");
                        Require(!Button(form, "Accept").Enabled, "Empty diagram cannot be accepted");
                        foreach (var field in new[] { "New stage left hand sign", "New stage right hand sign", "Left hand sign", "Right hand sign" })
                            Require(Choice(form, field).Items.Cast<string>().SequenceEqual(GestureStateMachine.ConditionsFor(field.Contains("right", StringComparison.OrdinalIgnoreCase))) &&
                                Choice(form, field).Items.Count == 16,
                                field + " offers thirteen signs including its own two frames, two tilts and side hand, plus Present, Not present and Indifferent");
                        Require(All(form).OfType<Label>().Any(label => label.Text.Equals("Left hand", StringComparison.OrdinalIgnoreCase)) &&
                            All(form).OfType<Label>().Any(label => label.Text.Equals("Right hand", StringComparison.OrdinalIgnoreCase)), "Both hand columns are labeled");
                        Capture(form, "blank-editor.png");
                        AddPair(form, "Thumb up", "Not present");
                        var leftHold = Hold(form, false); var rightHold = Hold(form, true);
                        Require(leftHold.Minimum == 1 && rightHold.Minimum == 1 && leftHold.Maximum == 10000 && rightHold.Maximum == 10000 &&
                            leftHold.Value == 200 && rightHold.Value == 200 && leftHold.Enabled && rightHold.Enabled,
                            "Every hand condition starts with an independent 200 ms hold and supports 1 through 10000 ms, including Not present");
                        leftHold.Value = 1; rightHold.Value = 10000;
                        Require(form.Document.States[0].LeftHoldMilliseconds == 1 && form.Document.States[0].RightHoldMilliseconds == 10000,
                            "Both hold-time range endpoints can be edited in the stage controls");
                        leftHold.Value = 180; rightHold.Value = 80;
                        AddPair(form, "Thumb down", "Indifferent");
                        Require(leftHold.Enabled && !rightHold.Enabled && leftHold.Value == 200 && rightHold.Value == 200,
                            "A new stage gets its own default holds and Indifferent disables only that hand's hold control");
                        Require(form.Document.States.Count == 2 && form.Document.Validate() is null,
                            "New-stage selectors create an absent-hand start and indifferent-hand finish");
                        Choice(form, "Left hand sign").SelectedItem = "Not present";
                        Choice(form, "Right hand sign").SelectedItem = "Thumb down";
                        Require(form.Document.States[^1].LeftSign == "Not present" && form.Document.States[^1].RightSign == "Thumb down",
                            "Selected-stage left selector can require absence independently of the right sign");
                        Require(leftHold.Enabled && rightHold.Enabled, "Not present has an editable hold for stable absence");
                        Choice(form, "Left hand sign").SelectedItem = "Indifferent";
                        Require(form.Document.States[^1].LeftSign == "Indifferent" && form.Document.Validate() is null,
                            "Selected-stage left selector can ignore that hand independently");
                        Require(!leftHold.Enabled && rightHold.Enabled, "Ignoring the left hand disables its hold without disabling the right hold");
                        int stageCount = form.Document.States.Count;
                        form.AddStage("Not present", "Thumb down");
                        Require(form.Document.States.Count == stageCount,
                            "Rejecting an overlapping optional-hand transition leaves the diagram unchanged");
                        form.Canvas.Fit(); CheckPairs(form); CheckEditorBounds(form);
                        Capture(form, "optional-hand-conditions-editor.png");
                        Button(form, "Cancel").PerformClick();
                    }, DialogResult.Cancel);
                    int beforeAbsentStart = app.GestureLibrary.Items.Count;
                    Open(name, form =>
                    {
                        All(form).OfType<TextBox>().Single(box => box.AccessibleName == "Gesture name").Text = "Close";
                        Choice(form, "Gesture action").SelectedItem = GestureLibrary.Describe(GestureDesktopAction.CloseWindow);
                        All(form).OfType<NumericUpDown>().Single(input => input.AccessibleName == "Total gesture time limit in seconds").Value = 1;
                        All(form).OfType<NumericUpDown>().Single(input => input.AccessibleName == "Minimum sign confidence percent").Value = 80;
                        AddPair(form, "Not present", "Not present");
                        Require(!Button(form, "Accept").Enabled,
                            "An empty-scene-only gesture cannot be accepted as a Close action");
                        AddPair(form, "Indifferent", "Open hand");
                        AddPair(form, "Indifferent", "Closed fist");
                        Require(form.Document.States.Count == 3 && form.Document.Transitions.Count == 2 &&
                            form.Document.StartStateId == form.Document.States[0].Id && form.Document.States[^1].IsFinish &&
                            form.Document.States[0].LeftSign == "Not present" && form.Document.States[0].RightSign == "Not present" &&
                            form.Document.States[1].LeftSign == "Indifferent" && form.Document.States[1].RightSign == "Open hand" &&
                            form.Document.States[2].LeftSign == "Indifferent" && form.Document.States[2].RightSign == "Closed fist" &&
                            form.Document.TimeWindowSeconds == 1,
                            "The screenshot's absent/open/fist Close gesture is reproduced exactly through the editor controls");
                        Require(form.Document.Validate() is null && Button(form, "Accept").Enabled,
                            "Accept enables for the screenshot's Close gesture with a passive start and actual sign sequence");
                        var time = All(form).OfType<NumericUpDown>().Single(input => input.AccessibleName == "Total gesture time limit in seconds");
                        time.Value = .4m;
                        // Holding a sign never uses the timer, so a short time limit needs no warning.
                        Require(Button(form, "Accept").Enabled &&
                            !All(form).OfType<Label>().Any(label => label.Text.Contains("Allow at least", StringComparison.Ordinal)) &&
                            All(form).OfType<Label>().Any(label => label.Text.Contains("seconds on the timer · lock ", StringComparison.Ordinal)),
                            "A short time limit is valid because holds never use the timer, and the lock time is shown");
                        time.Value = .5m;
                        Require(Button(form, "Accept").Enabled, "Accept stays enabled at any valid time limit");
                        time.Value = 1;
                        Require(app.Engine is null, "Absent-start editor check keeps the camera engine absent");
                        SystemCommand(form, 0xF030);
                        form.Canvas.Fit(); CheckPairs(form); CheckEditorBounds(form);
                        Capture(form, "absent-start-close-editor.png");
                        Button(form, "Cancel").PerformClick();
                    }, DialogResult.Cancel);
                    Require(app.GestureLibrary.Items.Count == beforeAbsentStart,
                        "Cancelling the screenshot reproduction leaves the isolated gesture library unchanged");
                    SystemCommand(window, 0xF030);
                    Require(window.WindowState == FormWindowState.Maximized && IsZoomed(window.Handle), "Settings owner is maximized before opening the editor");
                    Open(name, form =>
                    {
                        All(form).OfType<TextBox>().Single(box => box.AccessibleName == "Gesture name").Text = "Move window";
                        Choice(form, "Gesture action").SelectedItem = GestureLibrary.Describe(GestureDesktopAction.MoveWindow);
                        AddPair(form, "Open hand", "Closed fist");
                        AddPair(form, "Open hand", "Thumb up");
                        AddPair(form, "Peace and love", "Open hand");
                        Require(form.Document.States.Count == 3 && form.Document.Transitions.Count == 2,
                            "Adding paired stages creates one shared transition per step");
                        Require(form.Document.Validate() is null, "One hand can hold its sign while the other changes");
                        CheckPairs(form);
                        form.Canvas.SelectState(form.Document.States[0].Id, reveal: true);
                        var first = form.Document.States[0];
                        Choice(form, "Right hand sign").SelectedItem = "Thumb down";
                        Require(first.LeftSign == "Open hand" && first.RightSign == "Thumb down", "Right-hand edit leaves left hand unchanged");
                        Choice(form, "Right hand sign").SelectedItem = "Closed fist";
                        Choice(form, "Left hand sign").SelectedItem = "Peace and love";
                        Require(first.LeftSign == "Peace and love" && first.RightSign == "Closed fist", "Left-hand edit leaves right hand unchanged");
                        Choice(form, "Left hand sign").SelectedItem = "Open hand";
                        var time = All(form).OfType<NumericUpDown>().Single(input => input.AccessibleName == "Total gesture time limit in seconds"); time.Value = 8;
                        Require(time.Minimum == .1m && time.Increment == .1m, "The total time limit supports 0.1-second steps");
                        var confidence = All(form).OfType<NumericUpDown>().Single(input => input.AccessibleName == "Minimum sign confidence percent");
                        Require(confidence.Minimum == 25 && confidence.Maximum == 99 && confidence.Value == 55, "Per-gesture sign confidence supports 25 through 99 percent and preserves the 55 percent default");
                        confidence.Value = 25;
                        Require(form.Document.TimeWindowSeconds == 8, "Time limit applies to the shared gesture");
                        form.Canvas.SelectState(form.Document.States[0].Id);
                        Hold(form, false).Value = 80; Hold(form, true).Value = 150;
                        Require(form.Document.States[0].LeftHoldMilliseconds == 80 && form.Document.States[0].RightHoldMilliseconds == 150 &&
                            form.Document.States[1].LeftHoldMilliseconds == 200 && form.Document.States[1].RightHoldMilliseconds == 200,
                            "Each hand's hold edit changes only that stage and that hand");
                        Button(form, "Undo").PerformClick();
                        Require(Hold(form, false).Value == 80 && Hold(form, true).Value == 200,
                            "Undo restores the selected right-hand hold and preserves the left-hand hold");
                        Button(form, "Redo").PerformClick();
                        Require(Hold(form, false).Value == 80 && Hold(form, true).Value == 150,
                            "Redo restores the selected right-hand hold");
                        form.Canvas.SelectState(form.Document.States[1].Id);
                        Hold(form, false).Value = 350; Hold(form, true).Value = 90;
                        Require(form.Document.States[0].LeftSign == form.Document.States[1].LeftSign &&
                            form.Document.States[0].LeftHoldMilliseconds == 80 && form.Document.States[1].LeftHoldMilliseconds == 350,
                            "The same sign in different stages can have different required hold times");
                        form.Canvas.SelectState(form.Document.States[^1].Id);
                        Hold(form, false).Value = 220; Hold(form, true).Value = 480;
                        var lastStage = form.Document.States[^1];
                        float lastY = lastStage.Y;
                        lastStage.Y = GestureStateMachine.CoordinateLimit;
                        form.AddStage("Thumb down", "Thumb up");
                        Require(form.Document.States.Count == 3, "Adding beyond the canvas limit is handled without changing the diagram");
                        lastStage.Y = lastY;
                        var finish = All(form).OfType<CheckBox>().Single(box => box.AccessibleName == "Selected stage completes the gesture");
                        finish.Checked = false;
                        Require(!Button(form, "Accept").Enabled, "Missing shared finish prevents accepting");
                        finish.Checked = true;
                        form.AddStage("Thumb down", "Open hand");
                        Button(form, "Undo").PerformClick();
                        Require(form.Document.States.Count == 3, "Undo removes both signs of the added stage");
                        Button(form, "Redo").PerformClick();
                        Require(form.Document.States.Count == 4, "Redo restores both signs of the stage");
                        Button(form, "Undo").PerformClick();
                        form.Canvas.Fit();
                        first = form.Document.States[0];
                        var leftBefore = form.Canvas.ScreenBounds(first);
                        var rightBefore = form.Canvas.ScreenBounds(first, true);
                        var origin = Center(leftBefore);
                        float initialY = first.Y;
                        Mouse(form.Canvas, 0x0201, origin, 1);
                        Mouse(form.Canvas, 0x0200, new Point(origin.X + 18, origin.Y + 24), 1);
                        Mouse(form.Canvas, 0x0202, new Point(origin.X + 18, origin.Y + 24), 0);
                        var leftAfter = form.Canvas.ScreenBounds(first);
                        var rightAfter = form.Canvas.ScreenBounds(first, true);
                        Require(first.Y > initialY && Math.Abs(leftAfter.Y - rightAfter.Y) < .1f,
                            "Native drag moves the synchronized pair together");
                        Require(Math.Abs(leftAfter.X - leftBefore.X) < .1f && Math.Abs(rightAfter.X - rightBefore.X) < .1f,
                            "Dragging preserves left/right column positions");
                        Button(form, "Undo").PerformClick();
                        Require(Math.Abs(form.Document.States[0].Y - initialY) < .01, "Paired drag is undoable");
                        float zoom = form.Canvas.Zoom;
                        form.Canvas.ZoomBy(1.2f);
                        Require(form.Canvas.Zoom > zoom, "Zoom enlarges both hand lanes together");
                        var beforePan = form.Canvas.ScreenBounds(form.Document.States[0]);
                        var blank = new Point(5, Math.Max(20, form.Canvas.Height - 20));
                        Mouse(form.Canvas, 0x0201, blank, 1);
                        Mouse(form.Canvas, 0x0200, new Point(blank.X, blank.Y - 12), 1);
                        Mouse(form.Canvas, 0x0202, new Point(blank.X, blank.Y - 12), 0);
                        Require(Math.Abs(form.Canvas.ScreenBounds(form.Document.States[0]).Y - beforePan.Y) > 1,
                            "Dragging background pans both lanes together");
                        form.Canvas.Fit();
                        form.Canvas.SelectState(form.Document.States[0].Id);
                        Button(form, "Connect").PerformClick();
                        var list = All(form).OfType<ListBox>().Single(); list.SelectedIndex = 2;
                        Require(form.Document.Transitions.Count == 3, "Connecting through the stage list creates one shared link");
                        Button(form, "Undo").PerformClick();
                        form.Canvas.SelectState(form.Document.States[2].Id);
                        All(form).OfType<Button>().Single(button => button.AccessibleName == "Delete selection").PerformClick();
                        Require(form.Document.States.Count == 2 && form.Document.Transitions.Count == 1, "Delete removes the paired stage and its shared link");
                        Button(form, "Undo").PerformClick();
                        Require(form.Document.Validate() is null, "Undo restores the complete two-hand diagram");
                        form.Canvas.SelectState(form.Document.States[1].Id);
                        form.Canvas.Fit();
                        Capture(form, "example-editor.png");
                        CheckWindowCommands(form);
                        var size = form.Size;
                        form.Size = form.MinimumSize;
                        form.Canvas.Fit(); Application.DoEvents();
                        CheckEditorBounds(form);
                        var lockTime = All(form).OfType<NumericUpDown>().Single(input => input.AccessibleName == "Lock time in milliseconds");
                        Require(lockTime.Value == GestureStateMachine.DefaultLockMilliseconds && lockTime.Visible &&
                            lockTime.Maximum == GestureStateMachine.MaximumLockMilliseconds && lockTime.Minimum == 0,
                            "The lock time is visible at minimum size, starts at its default and covers 0 to 5,000 ms");
                        lockTime.Value = 10;
                        Button(form, "Undo").PerformClick();
                        Require(lockTime.Value == GestureStateMachine.DefaultLockMilliseconds &&
                            form.Document.LockMilliseconds == GestureStateMachine.DefaultLockMilliseconds, "Undo restores the previous lock time");
                        Button(form, "Redo").PerformClick();
                        Require(lockTime.Value == 10 && form.Document.LockMilliseconds == 10, "Redo restores the chosen lock time");
                        Capture(form, "minimum-editor.png");
                        form.Size = size; form.Canvas.Fit();
                        Button(form, "Accept").PerformClick();
                    }, DialogResult.OK);
                    SystemCommand(window, 0xF120);
                    Require(window.WindowState == FormWindowState.Normal, "Settings owner returns to normal after the editor closes");
                    var savedDefinition = app.GestureLibrary.Items.Single();
                    var libraryPath = app.GestureLibrary.BasePath;
                    var reloadedDefinition = new GestureLibrary(libraryPath).Get(savedDefinition.Id)!;
                    var saved = reloadedDefinition.Sequence;
                    Require(!savedDefinition.Enabled && savedDefinition.Action == GestureDesktopAction.MoveWindow && savedDefinition.Name == "Move window",
                        "New named gesture saves its action and remains off");
                    Require(Math.Abs(savedDefinition.MinimumConfidence - .25f) < .0001f && Math.Abs(reloadedDefinition.MinimumConfidence - .25f) < .0001f,
                        "The 25 percent confidence selection survives Accept and library reload");
                    name = Button(window, "Edit");
                    Require(saved.States.Count == 3 && saved.TimeWindowSeconds == 8 && saved.LockMilliseconds == 10 &&
                        saved.States[0].LeftSign == "Open hand" && saved.States[0].RightSign == "Closed fist" &&
                        saved.States[1].LeftSign == "Open hand" && saved.States[1].RightSign == "Thumb up" &&
                        saved.States[2].LeftSign == "Peace and love" && saved.States[2].RightSign == "Open hand",
                        "Accept persists each hand independently in all three stages");
                    Require(saved.States.Select(state => (state.LeftHoldMilliseconds, state.RightHoldMilliseconds)).SequenceEqual(new[] { (80, 150), (350, 90), (220, 480) }),
                        "Accept and library reload preserve all six per-hand, per-stage hold durations");
                    Open(name, form =>
                    {
                        Require(form.Document.States.Count == 3, "Reopen restores the accepted paired stages");
                        Require(All(form).OfType<NumericUpDown>().Single(input => input.AccessibleName == "Lock time in milliseconds").Value == 10,
                            "Reopen restores the saved lock time");
                        var confidence = All(form).OfType<NumericUpDown>().Single(input => input.AccessibleName == "Minimum sign confidence percent");
                        Require(confidence.Value == 25, "Reopening the editor restores the saved 25 percent confidence without clamping");
                        confidence.Value = 99;
                        form.Canvas.SelectState(form.Document.States[0].Id);
                        Require(Hold(form, false).Value == 80 && Hold(form, true).Value == 150,
                            "Reopened controls restore the independently saved left and right hold durations");
                        Hold(form, false).Value = 999;
                        form.Canvas.SelectState(form.Document.States[^1].Id);
                        while (form.Document.States.Count < 100)
                            form.AddStage("Open hand", form.Document.States[^1].RightSign == "Thumb up" ? "Thumb down" : "Thumb up");
                        Require(form.Document.States.Count == 100 && form.Document.Validate() is null, "100-stage synchronized diagram is valid");
                        Require(!Button(form, "Add stage").Enabled, "Add stage disables at 100 stages");
                        form.Canvas.Fit();
                        Require(form.Document.States.All(state => form.Canvas.ClientRectangle.Contains(Rectangle.Ceiling(form.Canvas.ScreenBounds(state))) &&
                            form.Canvas.ClientRectangle.Contains(Rectangle.Ceiling(form.Canvas.ScreenBounds(state, true)))),
                            "Fit includes all 200 sign nodes in 100 paired stages");
                        CheckPairs(form);
                        Capture(form, "100-states-editor.png");
                        CheckLargeDiagramResizing(form);
                        Choice(form, "Right hand sign").SelectedItem = "Peace and love";
                        Button(form, "Cancel").PerformClick();
                    }, DialogResult.Cancel);
                    var afterCancelDefinition = new GestureLibrary(libraryPath).Get(savedDefinition.Id)!;
                    var afterCancel = afterCancelDefinition.Sequence;
                    Require(afterCancel.States.Count == 3 && afterCancel.States[^1].RightSign == "Open hand",
                        "Cancel leaves saved stages and hand choices unchanged");
                    Require(Math.Abs(afterCancelDefinition.MinimumConfidence - .25f) < .0001f,
                        "Cancel discards a 99 percent edit and preserves the saved 25 percent confidence");
                    Require(afterCancel.States.Select(state => (state.LeftHoldMilliseconds, state.RightHoldMilliseconds)).SequenceEqual(new[] { (80, 150), (350, 90), (220, 480) }),
                        "Cancel discards hold edits and preserves every saved per-stage duration");
                    Open(name, form =>
                    {
                        Require(app.Engine is null, "Camera engine was never created");
                        form.Canvas.SelectState(form.Document.States[1].Id);
                        SystemCommand(form, 0xF030);
                        Require(form.WindowState == FormWindowState.Maximized && IsZoomed(form.Handle), "Final example is visibly maximized");
                        form.Canvas.Fit();
                        CheckEditorBounds(form);
                        CheckPairs(form);
                        Capture(form, "move-window-state-editor.png");
                        string disposition = mode == "96dpi" ? "96 DPI maximized example closes after capture" : "Desktop example left open maximized";
                        File.WriteAllText(Path.Combine(output, "render-result.txt"), $"PASS: {checks} two-hand UI/document checks plus model regression suite. Real owned modal dialog; {form.DeviceDpi} DPI; camera engine absent. {disposition}; isolated product settings.");
                        if (mode == "96dpi") Button(form, "Cancel").PerformClick();
                        else
                        {
                            var close = new System.Windows.Forms.Timer { Interval = 500 };
                            close.Tick += (_, _) =>
                            {
                                if (!File.Exists(Path.Combine(output, "close-preview"))) return;
                                close.Stop(); close.Dispose(); form.Close();
                            };
                            form.FormClosed += (_, _) => close.Dispose(); close.Start();
                        }
                    }, mode == "96dpi" ? DialogResult.Cancel : null);
                    window.Close();

                    void Open(Control target, Action<MoveWindowForm> inspect, DialogResult? expected)
                    {
                        MoveWindowForm? seen = null; Exception? failure = null;
                        using var timer = new System.Windows.Forms.Timer { Interval = 350 };
                        timer.Tick += (_, _) =>
                        {
                            seen = Application.OpenForms.OfType<MoveWindowForm>().SingleOrDefault();
                            if (seen is null) return;
                            timer.Stop();
                            try
                            {
                                Require(seen.Modal && seen.Owner == window, "Editor remains an owned modal dialog");
                                Require(seen.WindowState == FormWindowState.Normal, "New editor opens in its usual normal state");
                                Require(seen.MinimizeBox && seen.MaximizeBox && seen.ShowInTaskbar && seen.FormBorderStyle == FormBorderStyle.Sizable,
                                    "Editor exposes minimize, maximize, taskbar restore and resize controls");
                                if (usualDialogSize is null) usualDialogSize = seen.ClientSize;
                                Require(seen.ClientSize == usualDialogSize.Value, "Usual editor size is independent of the owner window state");
                                inspect(seen);
                            }
                            catch (Exception error) { failure = error; seen.Close(); }
                        };
                        timer.Start();
                        if (target is Button command) command.PerformClick(); else DoubleClick(target);
                        timer.Stop();
                        if (failure is not null) throw failure;
                        if (seen is null) Capture(window, "input-failure.png");
                        Require(seen is not null,"Library command opens editor");
                        if (expected.HasValue) Require(seen!.DialogResult == expected.Value,"Dialog returns correct result");
                    }
                }
                catch (Exception error)
                {
                    File.WriteAllText(Path.Combine(output,"render-result.txt"),"FAIL: "+error);
                    window.Close();
                }
            };
            window.Shown += (_, _) => begin.Start();
            Application.Run(window);
        }
        finally { app.Shutdown(); }
    }
    /// <summary>
    /// A visible look at the claw signs in the real editor: a Move window gesture
    /// Indifferent / Claw open → Indifferent / Claw closed, Lock ticked on the right hand's finish sign,
    /// and the right hand's sign list open on its pictures. It stays on screen until "close-preview"
    /// appears in the output folder, or for two minutes.
    /// </summary>
    internal static int RunClawPreview(string destination)
    {
        output = Path.GetFullPath(destination);
        string profile = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (output.Equals(profile, StringComparison.OrdinalIgnoreCase) || output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep verification evidence outside Windows user profiles.");
        Directory.CreateDirectory(output);
        foreach (var name in new[] { "ready.txt", "close-preview", "render-result.txt", "ui-checks.txt" })
            File.Delete(Path.Combine(output, name));
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", Path.Combine(output, "user-data"));
        Exception? failure = null;
        var thread = new Thread(() => { try { ClawPreview(); } catch (Exception error) { failure = error; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join();
        if (failure is not null) { Console.Error.WriteLine(failure); return 1; }
        string resultPath = Path.Combine(output, "render-result.txt");
        string result = File.Exists(resultPath) ? File.ReadAllText(resultPath) : "FAIL: the editor preview wrote no result.";
        Console.WriteLine(result);
        return result.StartsWith("PASS:", StringComparison.Ordinal) ? 0 : 1;
    }

    private static void ClawPreview()
    {
        checks = 0;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        LogPaths.UseUserLog("handgi-claw-editor-preview");
        var app = new AppController(new HandGiLog(null));
        try
        {
            using var window = new SettingsForm(new CameraOffHost(app));
            using var begin = new System.Windows.Forms.Timer { Interval = 700 };
            begin.Tick += (_, _) =>
            {
                begin.Stop();
                MoveWindowForm? editor = null;
                Exception? problem = null;
                using var find = new System.Windows.Forms.Timer { Interval = 350 };
                find.Tick += (_, _) =>
                {
                    editor = Application.OpenForms.OfType<MoveWindowForm>().SingleOrDefault();
                    if (editor is null) return;
                    find.Stop();
                    try { ShowClawGesture(editor); }
                    catch (Exception error) { problem = error; editor.Close(); }
                };
                find.Start();
                try
                {
                    Button(window, "New gesture").PerformClick();
                    find.Stop();
                    if (problem is not null) throw problem;
                    Require(editor is not null, "New gesture opens the editor");
                }
                catch (Exception error) { File.WriteAllText(Path.Combine(output, "render-result.txt"), "FAIL: " + error); }
                window.Close();
            };
            window.Shown += (_, _) => begin.Start();
            Application.Run(window);
        }
        finally { app.Shutdown(); }
    }

    private static void ShowClawGesture(MoveWindowForm form)
    {
        All(form).OfType<TextBox>().Single(box => box.AccessibleName == "Gesture name").Text = "Move with the claw";
        Choice(form, "Gesture action").SelectedItem = GestureLibrary.Describe(GestureDesktopAction.MoveWindow);
        foreach (var field in new[] { "New stage left hand sign", "New stage right hand sign", "Left hand sign", "Right hand sign" })
        {
            var choice = Choice(form, field);
            Require(choice.Items.Contains(GestureHandCondition.ClawOpen) && choice.Items.Contains(GestureHandCondition.ClawClosed),
                field + " offers Claw open and Claw closed");
            Require(choice.DrawMode == DrawMode.OwnerDrawVariable, field + " draws a picture beside every sign");
        }
        AddPair(form, "Indifferent", GestureHandCondition.ClawOpen);
        AddPair(form, "Indifferent", GestureHandCondition.ClawClosed);
        var leftLock = All(form).OfType<CheckBox>().Single(box => box.AccessibleName == "Lock the left hand sign");
        var rightLock = All(form).OfType<CheckBox>().Single(box => box.AccessibleName == "Lock the right hand sign");
        form.Canvas.SelectState(form.Document.States[0].Id);
        Application.DoEvents();
        Require(!leftLock.Enabled && !rightLock.Enabled, "Lock is offered only in a finish stage");
        form.Canvas.SelectState(form.Document.States[1].Id);
        Application.DoEvents();
        Require(rightLock.Enabled && !leftLock.Enabled, "The finish stage offers Lock for its sign, never for an Indifferent hand");
        rightLock.Checked = true;
        Application.DoEvents();
        Require(form.Document.States[1].RightLock && !form.Document.States[1].LeftLock, "Ticking Lock locks the right hand's Claw closed");
        Require(form.Document.Validate() is null && Button(form, "Accept").Enabled,
            "A Claw open → Claw closed Move window gesture with Lock can be accepted");
        SystemCommand(form, 0xF030);
        form.Canvas.Fit();
        Capture(form, "claw-editor.png");
        var right = Choice(form, "Right hand sign");
        right.Focus();
        right.DroppedDown = true;
        Pump(400);
        File.WriteAllText(Path.Combine(output, "ready.txt"), "The editor shows the Claw gesture with Lock ticked and the right hand's sign list open.");
        File.WriteAllText(Path.Combine(output, "render-result.txt"),
            $"PASS: {checks} claw editor checks. Lock ticked on the right hand's Claw closed; {form.DeviceDpi} DPI; camera engine absent.");
        var close = new System.Windows.Forms.Timer { Interval = 300 };
        long started = Environment.TickCount64;
        close.Tick += (_, _) =>
        {
            if (!File.Exists(Path.Combine(output, "close-preview")) && Environment.TickCount64 - started < 120_000) return;
            close.Stop(); close.Dispose();
            right.DroppedDown = false;
            Button(form, "Cancel").PerformClick();
        };
        close.Start();
    }

    private static void CheckWindowCommands(MoveWindowForm form)
    {
        var normalBounds = form.Bounds;
        var normalCanvas = form.Canvas.ClientSize;
        float normalZoom = form.Canvas.Zoom;
        string draft = JsonSerializer.Serialize(form.Document);
        var selected = form.Canvas.SelectedId;
        Require(form.WindowState == FormWindowState.Normal, "Window-control check starts at the usual dialog size");
        SystemCommand(form, 0xF030);
        Require(form.WindowState == FormWindowState.Maximized && IsZoomed(form.Handle), "Native maximize command expands the editor");
        Require(Math.Abs(form.Canvas.Zoom - normalZoom) < .0001f, "Maximize preserves explicit zoom until Fit is requested");
        CheckClientWorkingArea(form);
        Require(form.Canvas.Width >= normalCanvas.Width && form.Canvas.Height >= normalCanvas.Height &&
            (form.Canvas.Width > normalCanvas.Width || form.Canvas.Height > normalCanvas.Height), "Maximize gives the diagram more room");
        form.Canvas.Fit();
        CheckEditorBounds(form);
        CheckPairs(form);
        Require(AllNodesVisible(form), "Fit keeps both hands visible when maximized");
        float maximizedZoom = form.Canvas.Zoom;
        form.Canvas.ZoomBy(.8f);
        Require(form.Canvas.Zoom < maximizedZoom, "Zoom works in the maximized editor");
        form.Canvas.Fit();
        Capture(form, "maximized-editor.png");
        Require(JsonSerializer.Serialize(form.Document) == draft && form.Canvas.SelectedId == selected,
            "Maximizing and fitting preserves the unsaved signs, time, links and selection");
        float restoreZoom = form.Canvas.Zoom;
        SystemCommand(form, 0xF120);
        Require(Math.Abs(form.Canvas.Zoom - restoreZoom) < .0001f, "Restore preserves explicit zoom until Fit is requested");
        Require(form.WindowState == FormWindowState.Normal && !IsZoomed(form.Handle) && BoundsMatch(form.Bounds, normalBounds),
            "Native restore returns to the previous normal bounds");
        form.Canvas.Fit(); CheckEditorBounds(form); CheckPairs(form);
        Require(AllNodesVisible(form), "Fit works after restoring the normal editor");
        SystemCommand(form, 0xF020);
        Require(form.WindowState == FormWindowState.Minimized && IsIconic(form.Handle), "Native minimize command minimizes the editor");
        Require(JsonSerializer.Serialize(form.Document) == draft && form.Canvas.SelectedId == selected,
            "Minimizing preserves the unsaved diagram and selection");
        SystemCommand(form, 0xF120);
        Require(form.WindowState == FormWindowState.Normal && !IsIconic(form.Handle) && BoundsMatch(form.Bounds, normalBounds),
            "Native restore from minimized returns to the same normal bounds");
        SystemCommand(form, 0xF030);
        Require(form.WindowState == FormWindowState.Maximized && IsZoomed(form.Handle), "Maximize still works after a minimize/restore cycle");
        var maximizedBounds = form.Bounds;
        SystemCommand(form, 0xF020);
        Require(form.WindowState == FormWindowState.Minimized && IsIconic(form.Handle), "A maximized editor can be minimized natively");
        ShowWindow(form.Handle, 9); // SW_RESTORE uses the native last maximized-state placement.
        Pump(240);
        File.AppendAllText(Path.Combine(output, "window-state-checks.txt"),
            $"Restore after max/min: {form.WindowState}; iconic={IsIconic(form.Handle)}; zoomed={IsZoomed(form.Handle)}; bounds={form.Bounds}; previous={maximizedBounds}\n");
        Require(form.WindowState == FormWindowState.Maximized && !IsIconic(form.Handle) && IsZoomed(form.Handle) && BoundsMatch(form.Bounds, maximizedBounds),
            "Native unminimize recovers the previous maximized state");
        DesktopChecks.TakeForeground(form); CheckClientWorkingArea(form);
        SystemCommand(form, 0xF120);
        Require(form.WindowState == FormWindowState.Normal && BoundsMatch(form.Bounds, normalBounds), "Repeated maximize/restore retains normal bounds");
        Require(JsonSerializer.Serialize(form.Document) == draft && form.Canvas.SelectedId == selected,
            "All window-state changes leave the unsaved two-hand design unchanged");
        form.Canvas.Fit();
    }

    private static void CheckLargeDiagramResizing(MoveWindowForm form)
    {
        var normalBounds = form.Bounds;
        string draft = JsonSerializer.Serialize(form.Document);
        var selected = form.Canvas.SelectedId;
        SystemCommand(form, 0xF030);
        Require(form.WindowState == FormWindowState.Maximized && IsZoomed(form.Handle), "100-stage editor maximizes natively");
        CheckClientWorkingArea(form);
        form.Canvas.Fit(); CheckPairs(form); CheckEditorBounds(form);
        Require(AllNodesVisible(form), "Maximized Fit contains all 200 sign nodes");
        Capture(form, "100-states-maximized-editor.png");
        SystemCommand(form, 0xF120);
        Require(form.WindowState == FormWindowState.Normal && BoundsMatch(form.Bounds, normalBounds), "100-stage editor restores to its usual size");
        form.Canvas.Fit();
        Require(AllNodesVisible(form), "Restored Fit contains all 200 sign nodes");
        Require(JsonSerializer.Serialize(form.Document) == draft && form.Canvas.SelectedId == selected,
            "Resizing a 100-stage diagram preserves every sign, link and selected stage");
    }

    private static bool AllNodesVisible(MoveWindowForm form) => form.Document.States.All(state =>
        form.Canvas.ClientRectangle.Contains(Rectangle.Ceiling(form.Canvas.ScreenBounds(state))) &&
        form.Canvas.ClientRectangle.Contains(Rectangle.Ceiling(form.Canvas.ScreenBounds(state, true))));

    private static void CheckClientWorkingArea(Form form)
    {
        var workingArea = Screen.FromControl(form).WorkingArea;
        workingArea.Inflate(3, 3);
        Require(workingArea.Contains(form.RectangleToScreen(form.ClientRectangle)),
            "Maximized client area stays within the monitor working area");
    }

    private static bool BoundsMatch(Rectangle actual, Rectangle expected)
        => Math.Abs(actual.X - expected.X) <= 2 && Math.Abs(actual.Y - expected.Y) <= 2 &&
            Math.Abs(actual.Width - expected.Width) <= 2 && Math.Abs(actual.Height - expected.Height) <= 2;

    private static void SystemCommand(Form form, nint command)
    {
        // Send native caption-menu commands to this check's own form. Do not set
        // WindowState directly: the native minimize/maximize/restore path is under test.
        if (form.WindowState != FormWindowState.Minimized) DesktopChecks.TakeForeground(form);
        SendMessage(form.Handle, 0x0112, command, 0);
        Pump(180);
        if (command != 0xF020) DesktopChecks.TakeForeground(form);
        Pump(60);
    }

    private static ComboBox Choice(Control parent, string name)
        => All(parent).OfType<ComboBox>().Single(choice => choice.AccessibleName == name);

    private static NumericUpDown Hold(Control parent, bool right)
        => All(parent).OfType<NumericUpDown>().Single(input => input.AccessibleName == (right ? "Right hand hold time in milliseconds" : "Left hand hold time in milliseconds"));

    private static void AddPair(MoveWindowForm form, string left, string right)
    {
        Choice(form, "New stage left hand sign").SelectedItem = left;
        Choice(form, "New stage right hand sign").SelectedItem = right;
        Button(form, "Add stage").PerformClick();
    }

    private static Point Center(RectangleF bounds)
        => new((int)(bounds.Left + bounds.Width / 2), (int)(bounds.Top + bounds.Height / 2));

    private static void CheckPairs(MoveWindowForm form)
    {
        Require(form.Document.States.All(state =>
        {
            var left = form.Canvas.ScreenBounds(state);
            var right = form.Canvas.ScreenBounds(state, true);
            return Math.Abs(left.Y - right.Y) < .1f && Math.Abs(left.Height - right.Height) < .1f &&
                left.Right < right.Left && left.Left < form.Canvas.Width / 2f && right.Right > form.Canvas.Width / 2f;
        }), "Every stage keeps its two signs aligned in separate hand columns");
        Require(form.Document.States.Zip(form.Document.States.Skip(1), (a, b) => a.Y < b.Y).All(inOrder => inOrder),
            "New stages progress vertically from top to bottom");
    }

    private static void CheckEditorBounds(MoveWindowForm form)
    {
        var controls = new Control[]
        {
            Button(form, "Accept"), Button(form, "Cancel"), Button(form, "Add stage"),
            Choice(form, "New stage left hand sign"), Choice(form, "New stage right hand sign"),
            Choice(form, "Left hand sign"), Choice(form, "Right hand sign"), Hold(form, false), Hold(form, true)
        };
        Require(controls.All(control => control.Visible && control.Parent is not null &&
            control.Parent.ClientRectangle.Contains(control.Bounds)), "Both hand fields and action buttons fit at the current window size");
        var left = Choice(form, "Left hand sign");
        var right = Choice(form, "Right hand sign");
        var leftBox = form.RectangleToClient(left.RectangleToScreen(left.ClientRectangle));
        var rightBox = form.RectangleToClient(right.RectangleToScreen(right.ClientRectangle));
        Require(!leftBox.IntersectsWith(rightBox), "Selected left/right hand fields do not overlap");
        int longest = GestureStateMachine.Signs.Max(name => TextRenderer.MeasureText(name, left.Font).Width);
        Require(left.Width >= longest + SystemInformation.VerticalScrollBarWidth && right.Width >= longest + SystemInformation.VerticalScrollBarWidth,
            "Each hand field has room for the longest sign name");
        foreach (bool rightHand in new[] { false, true })
        {
            var hold = Hold(form, rightHand);
            var holdBox = form.RectangleToClient(hold.RectangleToScreen(hold.ClientRectangle));
            Require(!holdBox.IntersectsWith(leftBox) && !holdBox.IntersectsWith(rightBox) &&
                hold.Width >= TextRenderer.MeasureText("10000", hold.Font).Width + SystemInformation.VerticalScrollBarWidth,
                "Each hold field fits its full millisecond range beside the sign without overlap");
        }
        Require(All(form).OfType<Label>().Where(label => label.Text is "Left hold (ms)" or "Right hold (ms)").All(label =>
            TextRenderer.MeasureText(label.Text, label.Font).Width <= label.ClientSize.Width),
            "Both hold-time labels fit at the current window size");
    }

    private static void Capture(Form form,string file)
    {
        Application.DoEvents();
        using var bitmap = new Bitmap(form.Width,form.Height);
        form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));
        bitmap.Save(Path.Combine(output,file),ImageFormat.Png);
    }
    private static void Require(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        checks++; File.AppendAllText(Path.Combine(output,"ui-checks.txt"),"PASS: "+message+Environment.NewLine);
    }
    private static Button Button(Control root,string name) => All(root).OfType<Button>().Single(b=>b.Text==name);
    private static void Mouse(Control control,uint message,Point point,nint flags)
    {
        DesktopChecks.TakeForeground(control.FindForm()!); Cursor.Position=control.PointToScreen(point); Application.DoEvents();
        SendMessage(control.Handle,message,flags,(point.Y<<16)|(point.X&0xffff));
    }
    private static void DoubleClick(Control control)
    {
        var owner = control.FindForm()!;
        DesktopChecks.TakeForeground(owner);
        var point = control.PointToScreen(new Point(control.Width / 2, control.Height / 2));
        // A DPI-unaware 96-DPI test can run on a scaled or mixed-DPI desktop.
        // Send real clicks at the physical point rather than mixing virtualized
        // Cursor.Position with synthetic window messages.
        var logical = point;
        LogicalToPhysicalPointForPerMonitorDPI(control.Handle, ref point);
        var logicalHit = WindowFromPhysicalPoint(logical);
        var convertedHit = WindowFromPhysicalPoint(point);
        bool IsTarget(nint handle) => handle == control.Handle || handle == control.Parent!.Handle;
        if (!IsTarget(convertedHit) && IsTarget(logicalHit)) point = logical;
        SetPhysicalCursorPos(point.X, point.Y);
        Pump(80);
        var hit = WindowFromPhysicalPoint(point);
        File.AppendAllText(Path.Combine(output, "input-checks.txt"),
            $"Target {control.Handle}; parent {control.Parent!.Handle}; hit {hit} ({Control.FromHandle(hit)?.GetType().Name} {Control.FromHandle(hit)?.Text}); original {logical} hit {logicalHit}; converted hit {convertedHit}; root {GetAncestor(hit, 2)}; owner {owner.Handle}; foreground {GetForegroundWindow()}; point {point}\n");
        if (GetForegroundWindow() != owner.Handle || GetAncestor(hit, 2) != owner.Handle || !IsTarget(hit))
        {
            Capture(owner, "input-failure.png");
            throw new InvalidOperationException("The owned gesture row must be visible and foreground before clicking it.");
        }
        mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0);
        Pump(60);
        mouse_event(0x0002, 0, 0, 0, 0); mouse_event(0x0004, 0, 0, 0, 0);
        Pump(120);
    }
    private static void Pump(int milliseconds)
    {
        var stop = Environment.TickCount64 + milliseconds;
        do { Application.DoEvents(); Thread.Sleep(5); } while (Environment.TickCount64 < stop);
    }
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint window);
    [DllImport("user32.dll")] private static extern bool LogicalToPhysicalPointForPerMonitorDPI(nint window, ref Point point);
    [DllImport("user32.dll")] private static extern bool SetPhysicalCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern nint WindowFromPhysicalPoint(Point point);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint window, uint flags);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, nuint extra);
    [DllImport("user32.dll")] private static extern nint SendMessage(nint window,uint message,nint wParam,nint lParam);
    private static IEnumerable<Control> All(Control parent)
    {
        foreach(Control child in parent.Controls){ yield return child; foreach(var c in All(child))yield return c; }
    }
    private sealed class CameraOffHost(AppController app):IHandGIHost
    {
        public AppController App=>app;
        public bool HandControlOn=>false;
        public bool Starting=>false;
        public string ProblemText=>"";
        public void SetHandControl(bool on,string source){}
        public Task StartCameraAsync()=>Task.CompletedTask;
        public Task StopCameraAsync()=>Task.CompletedTask;
        public void ShowExpert(){}
    }
}
