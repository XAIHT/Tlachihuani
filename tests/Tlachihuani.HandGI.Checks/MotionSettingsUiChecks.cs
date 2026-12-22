// Tlachihuani — Angela López Mendoza · XAIHT
// Visible controls and an isolated gesture library. No engine, camera or desktop action.
using System.Drawing.Imaging;
using HandGI.App;
using HandGI.Core.Util;
using Tlachihuani.Windows;

internal static class MotionSettingsUiChecks
{
    internal static int Run(string output, string mode)
    {
        if (mode is not ("desktop" or "96dpi")) throw new ArgumentException("Choose desktop or 96dpi.");
        output = Path.GetFullPath(output);
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (output.Equals(profile, StringComparison.OrdinalIgnoreCase) ||
            output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep verification evidence outside Windows user profiles.");
        Directory.CreateDirectory(output);
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", Path.Combine(output, "user-data"));
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                Application.SetHighDpiMode(mode == "96dpi" ? HighDpiMode.DpiUnaware : HighDpiMode.PerMonitorV2);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                LogPaths.UseUserLog("motion-settings-ui");
                Exercise(output);
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null) { Console.Error.WriteLine(failure); return 1; }
        return 0;
    }

    private static void Exercise(string output)
    {
        var definition = GestureRuntimeChecks.Definition(("Open hand", GestureHandCondition.Indifferent),
            (GestureHandCondition.FrontLeftFrame, GestureHandCondition.BackRightFrame));
        definition.Action = GestureDesktopAction.ResizeWindow;
        var stages = definition.Sequence.States;
        stages[1].LeftLock = stages[1].RightLock = true;
        string path = Path.Combine(output, $"motion-{definition.Id:N}.json");
        var library = new GestureLibrary(path);
        using var editor = new MoveWindowForm(library, definition);
        editor.Show();
        Application.DoEvents();
        editor.Canvas.SelectState(stages[0].Id);
        Require(!Motion(editor, true).Enabled, "An ignored hand offered motion settings.");
        Open(editor, false, panel =>
        {
            Capture(panel, output, "recognition");
            var confidence = Field(panel, "Classifier confidence");
            confidence.UpButton();
            Require(confidence.Value == 25, "Confidence did not jump over the invalid range.");
            confidence.DownButton();
            Require(confidence.Value == 0, "Confidence did not return to inheritance.");
            confidence.Value = 10;
            Require(!Button(panel, "Accept").Enabled, "Invalid sign confidence could be saved.");
            confidence.Value = 68;
        }, save: false);
        Require(editor.Document.States[0].LeftMotion == GestureMotionSettings.Default, "Cancel changed a sign.");
        Open(editor, false, panel => Field(panel, "Confirm sign").Value = 5, save: true);
        Require(editor.Document.States[0].LeftMotion.ConfirmationFrames == 5, "Nonfinish sign did not retain its own recognition values.");
        editor.Canvas.SelectState(stages[1].Id);
        Capture(editor, output, "stage");
        Open(editor, true, panel =>
        {
            var groups = All(panel).OfType<ListBox>().Single();
            var viewport = All(panel).OfType<Panel>().Single(p => p.AccessibleName == "Sign parameters");
            groups.SelectedItem = "Resize";
            Application.DoEvents();
            Capture(panel, output, "resize");
            groups.SelectedItem = "Metric";
            Field(panel, "Speed limit").Value = 250;
            Require(!Button(panel, "Accept").Enabled, "Uncalibrated physical speed could be saved.");
            Field(panel, "Active screen width").Value = 550;
            Require(!Button(panel, "Accept").Enabled, "Partial physical calibration could be saved.");
            Field(panel, "Active screen height").Value = 344;
            Require(Button(panel, "Accept").Enabled, "Both display dimensions did not enable physical speed.");
            Capture(panel, output, "metric");
            Button(panel, "Reset group").PerformClick();
            panel.Size = panel.MinimumSize;
            Application.DoEvents();
            Require(!All(panel).OfType<NumericUpDown>().Any(n => n.AccessibleName == "Out of view"),
                "Resize must use its own tracking gap, not the single-hand edge timeout.");
            int changed = 0;
            foreach (var group in GestureMotionSettings.Fields
                .Where(f => f.Label is not ("Classifier confidence" or "Keep confidence" or "Release samples" or "Release time" or "Lost in view" or "Out of view")).GroupBy(f => f.Group))
            {
                groups.SelectedItem = group.Key;
                Application.DoEvents();
                foreach (var field in group)
                {
                    var input = Field(panel, field.Label);
                    Require(input.Visible && input.Enabled, $"Cannot edit {field.Label}.");
                    input.Focus();
                    Application.DoEvents();
                    Require(input.ContainsFocus, $"Keyboard cannot reach {field.Label}.");
                    var bounds = viewport.RectangleToScreen(viewport.ClientRectangle);
                    Require(bounds.Contains(input.RectangleToScreen(input.ClientRectangle)), $"Clipped {field.Label} at {panel.DeviceDpi} DPI.");
                    Require(input.Minimum == (decimal)field.Minimum && input.Maximum == (decimal)field.Maximum &&
                        input.Increment == (decimal)field.Step && input.Value == (decimal)field.Read(GestureMotionSettings.Default),
                        $"Range or default differs for {field.Label}.");
                    input.Value = input.Value == input.Minimum ? input.Maximum : input.Minimum;
                    Require((decimal)field.Read(panel.Value) == input.Value, $"No update for {field.Label}.");
                    changed++;
                }
                Require(Button(panel, "Reset group").Enabled, $"Cannot restore {group.Key}.");
            }
            Capture(panel, output, "compact");
            Button(panel, "Reset group").PerformClick();
            Require(!Button(panel, "Reset group").Enabled && Button(panel, "Reset all").Enabled, "Group reset affected another group.");
            Button(panel, "Reset all").PerformClick();
            Require(panel.Value == GestureMotionSettings.Default, "Reset all left changes behind.");
            groups.SelectedItem = "Resize";
            Field(panel, "Minimum width").Value = 123;
            Console.WriteLine($"PASS {changed} sign controls, grouping, ranges, scrolling and resets at {panel.DeviceDpi} DPI.");
        }, save: true);
        editor.Undo();
        Require(editor.Document.States[1].RightMotion == GestureMotionSettings.Default, "Undo missed the motion edit.");
        editor.Redo();
        Require(editor.Document.States[1].RightMotion.MinimumWidth == 123, "Redo missed the motion edit.");
        Require(stages.All(s => s.LeftMotion == GestureMotionSettings.Default && s.RightMotion == GestureMotionSettings.Default),
            "The editor mutated the caller's original definition.");
        Button(editor, "Accept").PerformClick();
        var saved = new GestureLibrary(path).Get(definition.Id) ?? throw new InvalidOperationException("Editor did not save.");
        Require(saved.Sequence.States[0].LeftMotion.ConfirmationFrames == 5 &&
            saved.Sequence.States[1].RightMotion.MinimumWidth == 123 &&
            saved.Sequence.States[0].RightMotion == GestureMotionSettings.Default &&
            saved.Sequence.States[1].LeftMotion == GestureMotionSettings.Default, "Settings leaked between hands or stages.");
        using var reopened = new MoveWindowForm(new GestureLibrary(path), saved);
        reopened.Show();
        Application.DoEvents();
        reopened.Canvas.SelectState(stages[1].Id);
        Open(reopened, false, panel =>
        {
            All(panel).OfType<ListBox>().Single().SelectedItem = "Resize";
            var plot = All(panel).OfType<MotionResponsePlot>().Single();
            Require(plot.Partner.MinimumWidth == 123 && plot.AccessibleDescription?.Contains("Min 123 ×") == true,
                $"Resize simulation lost the opposite hand's minimum: {plot.AccessibleDescription}");
        }, save: false);
        Open(reopened, true, panel =>
        {
            All(panel).OfType<ListBox>().Single().SelectedItem = "Resize";
            Require(Field(panel, "Minimum width").Value == 123, "Reopening lost the saved width.");
            Button(panel, "Reset all").PerformClick();
        }, save: true);
        Button(reopened, "Cancel").PerformClick();
        Require(new GestureLibrary(path).Get(definition.Id)?.Sequence.States[1].RightMotion.MinimumWidth == 123,
            "Cancelling the parent wrote a child edit to disk.");
        Console.WriteLine("PASS motion settings isolated by stage and hand, nested Cancel, Accept, Undo, Redo and reopening. Camera OFF.");
    }

    private static void Open(MoveWindowForm owner, bool right, Action<MotionSettingsForm> inspect, bool save)
    {
        Exception? failure = null;
        bool opened = false;
        using var timer = new System.Windows.Forms.Timer { Interval = 180 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var panel = Application.OpenForms.OfType<MotionSettingsForm>().Single();
            try
            {
                opened = true;
                inspect(panel);
                var button = Button(panel, save ? "Accept" : "Cancel");
                Require(button.Enabled, $"Cannot {button.Text} sign settings.");
                button.PerformClick();
                Require(panel.DialogResult == (save ? DialogResult.OK : DialogResult.Cancel), "Unexpected settings result.");
            }
            catch (Exception error) { failure = error; panel.Close(); }
        };
        timer.Start();
        Motion(owner, right).PerformClick();
        if (failure is not null) throw new InvalidOperationException("Motion panel failed.", failure);
        Require(opened, "Motion settings did not open.");
    }

    private static void Capture(Form window, string output, string name)
    {
        window.Refresh();
        using var picture = new Bitmap(window.Width, window.Height);
        window.DrawToBitmap(picture, new Rectangle(Point.Empty, window.Size));
        picture.Save(Path.Combine(output, $"{name}.png"), ImageFormat.Png);
    }

    private static IEnumerable<Control> All(Control root) =>
        root.Controls.Cast<Control>().SelectMany(child => All(child).Prepend(child));
    private static Button Motion(Form editor, bool right) => All(editor).OfType<Button>()
        .Single(b => b.AccessibleName == (right ? "Right hand motion settings" : "Left hand motion settings"));
    private static Button Button(Form form, string title) => All(form).OfType<Button>().Single(b => b.Text == title);
    private static NumericUpDown Field(Form form, string label) => All(form).OfType<NumericUpDown>().Single(n => n.Visible && n.AccessibleName == label);
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
