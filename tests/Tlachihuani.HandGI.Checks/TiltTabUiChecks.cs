// Tlachihuani — Angela López Mendoza · XAIHT
// Visible editor and sign controls only. No camera, keyboard input or desktop action.
using System.Drawing.Imaging;
using HandGI.App;
using Tlachihuani.Windows;
using static DesktopChecks;
using static HandGI.App.GestureHandCondition;

internal static class TiltTabUiChecks
{
    internal static int Run(string output, string mode)
    {
        if (mode is not ("desktop" or "96dpi")) throw new ArgumentException("Choose desktop or 96dpi.");
        output = Path.GetFullPath(output);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var profiles = Directory.GetParent(profile)?.FullName ?? profile;
        if (output.Equals(profiles, StringComparison.OrdinalIgnoreCase) ||
            output.StartsWith(profiles + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Keep UI evidence outside Windows user profiles.");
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
                LogPaths.UseUserLog("tilt-tab-ui");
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
        var definition = new GestureDefinition { Name = "Switch windows" };
        string path = Path.Combine(output, $"gestures-{definition.Id:N}.json");
        using var editor = new MoveWindowForm(new GestureLibrary(path), definition);
        Show(editor);
        var action = Choice(editor, "Gesture action");
        var left = Choice(editor, "Left hand sign");
        var right = Choice(editor, "Right hand sign");
        var accept = All(editor).OfType<Button>().Single(button => button.Text == "Accept");
        foreach (var field in new[] { left, right, Choice(editor, "New stage left hand sign"), Choice(editor, "New stage right hand sign") })
        {
            bool isRight = field.AccessibleName!.Contains("right", StringComparison.OrdinalIgnoreCase);
            Require(field.Items.Contains(LeftTiltedPalm) != isRight && field.Items.Contains(LeftTiltedBack) != isRight &&
                field.Items.Contains(RightTiltedPalm) == isRight && field.Items.Contains(RightTiltedBack) == isRight,
                $"Wrong tilt options in {field.AccessibleName}.");
            Require(field.Items.Contains(LeftSideHand) != isRight && field.Items.Contains(RightSideHand) == isRight,
                $"Wrong side-hand options in {field.AccessibleName}.");
            Require(field.Items.Contains(LeftPalmUp) != isRight && field.Items.Contains(LeftPalmDown) != isRight &&
                field.Items.Contains(RightPalmUp) == isRight && field.Items.Contains(RightPalmDown) == isRight,
                $"Wrong palm directions in {field.AccessibleName}.");
        }
        CheckIcons();
        action.SelectedItem = "Alt+Tab";
        editor.AddStage(Present, Present);
        editor.AddStage("Open hand", RightTiltedPalm);
        var leftKey = Box(editor, "Hold Alt with the left hand");
        var rightKey = Box(editor, "Hold Alt with the right hand");
        GestureState Finish() => editor.Document.States[^1];
        Require(accept.Enabled && !Finish().HasModifier && !Finish().HasLock, "The default must be a single Alt+Tab.");
        editor.Canvas.SelectState(editor.Document.States[0].Id);
        Require(!leftKey.Enabled && !rightKey.Enabled, "A nonfinish stage offered a key lock.");
        editor.Canvas.SelectState(Finish().Id);
        Require(right.AccessibleDescription?.Contains("thumb out") == true, "The sign selector lost its accessible pose hint.");
        foreach (var (choice, box) in new[] { (left, leftKey), (right, rightKey) })
        {
            var original = choice.SelectedItem;
            foreach (var sign in choice.Items.Cast<string>())
            {
                choice.SelectedItem = sign;
                bool eligible = sign is not (NotPresent or Indifferent);
                Require(box.Enabled == eligible, $"Wrong key lock availability for {sign}.");
                if (eligible) box.Checked = true;
                Require(box.Checked == eligible && Finish().HasModifier == eligible && !Finish().HasLock,
                    $"Wrong lock value for {sign}.");
            }
            choice.SelectedItem = original;
        }
        leftKey.Checked = true;
        rightKey.Checked = true;
        Require(Finish().RightModifier == GestureModifier.Alt && !leftKey.Checked, "The other hand did not take over.");
        editor.Undo();
        Require(leftKey.Checked && !rightKey.Checked, "Undo did not recover the left lock.");
        editor.Redo();
        Require(rightKey.Checked && !leftKey.Checked, "Redo did not restore the right lock.");
        leftKey.Checked = true;
        Require(accept.Enabled && All(editor).OfType<ListBox>().Single().SelectedItem?.ToString()?.Contains("Left holds Alt") == true,
            "Alt hold is absent from the accessible stage summary.");
        editor.Canvas.Fit();
        Capture(editor, output, "alt-tab");
        right.SelectedItem = Indifferent;
        Require(accept.Enabled && leftKey.Checked && !rightKey.Enabled &&
            All(editor).OfType<Label>().Any(label => label.Text.Contains("another Alt+Tab gesture")),
            "The modifier-only gesture did not explain how to press Tab.");
        editor.Undo();
        action.SelectedItem = "Ctrl+Tab";
        Require(leftKey.Checked && leftKey.Text == "Alt" && !accept.Enabled, "Changing actions silently changed the held key.");
        leftKey.Checked = false;
        left.SelectedItem = LeftTiltedBack;
        right.SelectedItem = Present;
        rightKey.Checked = true;
        Require(accept.Enabled && rightKey.Text == "Ctrl" && Finish().RightModifier == GestureModifier.Ctrl,
            "Present could not hold Ctrl with the right hand.");
        right.SelectedItem = NotPresent;
        Require(!rightKey.Enabled && !Finish().HasModifier, "An absent hand kept its key lock.");
        editor.Undo();
        Require(rightKey.Checked && Finish().RightSign == Present, "Undo did not restore Present and its Ctrl lock.");
        action.SelectedItem = "Move window";
        Require(!accept.Enabled && rightKey.Checked && !Finish().HasLock, "A keyboard lock became a window lock.");
        rightKey.Checked = false;
        Require(!rightKey.Enabled && leftKey.Enabled, "Present could hold a window.");
        leftKey.Checked = true;
        Require(Finish().LeftLock && !Finish().HasModifier, "Window lock changed keyboard state.");
        action.SelectedItem = "Ctrl+Tab";
        Require(!accept.Enabled && leftKey.Checked && !rightKey.Enabled, "A keyboard lock could conflict with a window lock.");
        leftKey.Checked = false;
        rightKey.Checked = true;
        editor.Size = editor.MinimumSize;
        editor.Canvas.Fit();
        Capture(editor, output, "ctrl-tab-compact");
        foreach (var box in new[] { leftKey, rightKey })
            Require(box.Visible && box.Parent!.ClientRectangle.Contains(box.Bounds) &&
                box.GetPreferredSize(Size.Empty).Width <= box.Width, $"Clipped {box.AccessibleName} at {editor.DeviceDpi} DPI.");
        Require(accept.Enabled, "Cannot save Ctrl+Tab.");
        accept.PerformClick();
        var library = new GestureLibrary(path);
        var saved = library.Get(definition.Id) ?? throw new InvalidOperationException("The gesture was not saved.");
        using var reopened = new MoveWindowForm(library, saved);
        Show(reopened);
        reopened.Canvas.SelectState(saved.Sequence.States[^1].Id);
        Require(saved.Action == GestureDesktopAction.CtrlTab && saved.Sequence.States[^1].LeftSign == LeftTiltedBack &&
            Box(reopened, "Hold Ctrl with the right hand").Checked, "Reopening lost the action, tilt or modifier.");
        using var settings = new MotionSettingsForm(2, false, LeftTiltedBack, false, GestureMotionSettings.Default,
            saved.Action, 200, 100, .55f);
        Show(settings);
        Require(!All(settings).OfType<NumericUpDown>().Any(input => input.AccessibleName is "Classifier confidence" or "Keep confidence") &&
            All(settings).OfType<MotionResponsePlot>().Single().AccessibleDescription?.Contains("First match") == true,
            "The tilt must use measured joints in the sign settings and preview.");
        Capture(settings, output, "tilt-settings");
        CheckPair(output, "side-hands", LeftSideHand, RightSideHand, "Edge toward camera", "Edge toward camera");
        CheckPair(output, "palms-up-down", LeftPalmUp, RightPalmDown, "palm facing the ceiling", "palm facing the floor");
        CheckPair(output, "palms-down-up", LeftPalmDown, RightPalmUp, "palm facing the floor", "palm facing the ceiling");
        Console.WriteLine($"PASS {reopened.DeviceDpi} DPI. Tilt, side and palm direction icons, both hands, Tab locks, Undo/Redo, window locks, save/reopen, sign preview. Camera off.");
    }

    private static void CheckPair(string output, string prefix, string leftSign, string rightSign, string leftHint, string rightHint)
    {
        var definition = new GestureDefinition { Name = $"{leftSign} and {rightSign}" };
        string path = Path.Combine(output, $"{prefix}-{definition.Id:N}.json");
        using var editor = new MoveWindowForm(new GestureLibrary(path), definition);
        Show(editor);
        var action = Choice(editor, "Gesture action");
        action.SelectedItem = "Move window";
        editor.AddStage(leftSign, rightSign);
        GestureState Finish() => editor.Document.States[^1];
        var left = Box(editor, "Lock the left hand sign");
        var right = Box(editor, "Lock the right hand sign");
        var accept = All(editor).OfType<Button>().Single(button => button.Text == "Accept");
        Require(left.Enabled && right.Enabled && !Finish().HasLock && !Finish().HasModifier &&
            Choice(editor, "Left hand sign").AccessibleDescription?.Contains(leftHint) == true &&
            Choice(editor, "Right hand sign").AccessibleDescription?.Contains(rightHint) == true,
            $"{definition.Name} need pose hints and optional window locks.");
        left.Checked = true;
        Require(accept.Enabled && Finish().LeftLock && !Finish().HasModifier, $"{leftSign} could not lock a window.");
        left.Checked = false;
        right.Checked = true;
        Require(accept.Enabled && Finish().RightLock && !Finish().HasModifier, $"{rightSign} could not lock a window.");
        editor.Canvas.Fit();
        Capture(editor, output, prefix + "-move");
        right.Checked = false;
        action.SelectedItem = "Ctrl+Tab";
        right.Checked = true;
        Require(accept.Enabled && Finish().RightModifier == GestureModifier.Ctrl && !Finish().HasLock,
            $"{rightSign} could not hold Ctrl.");
        right.Checked = false;
        action.SelectedItem = "Alt+Tab";
        left.Checked = true;
        Require(accept.Enabled && Finish().LeftModifier == GestureModifier.Alt && !Finish().HasLock,
            $"{leftSign} could not hold Alt.");
        Capture(editor, output, prefix + "-alt");
        accept.PerformClick();
        var saved = new GestureLibrary(path).Get(definition.Id) ?? throw new InvalidOperationException($"{definition.Name} was not saved.");
        var stage = saved.Sequence.States[^1];
        Require(saved.Action == GestureDesktopAction.AltTab && stage.LeftSign == leftSign && stage.RightSign == rightSign &&
            stage.LeftModifier == GestureModifier.Alt, $"Reopening lost {definition.Name} or the Alt hold.");
        foreach (var (sign, isRight) in new[] { (leftSign, false), (rightSign, true) })
        {
            using var settings = new MotionSettingsForm(1, isRight, sign, true, GestureMotionSettings.Default,
                GestureDesktopAction.MoveWindow, 200, 100, .55f);
            Show(settings);
            Require(!All(settings).OfType<NumericUpDown>().Any(input => input.AccessibleName is "Classifier confidence" or "Keep confidence") &&
                All(settings).OfType<MotionResponsePlot>().Single().AccessibleDescription?.Contains("First match") == true,
                $"{sign} must use measured joints in the sign settings and preview.");
            Capture(settings, output, sign == RightSideHand ? "side-hand-settings" : prefix + (isRight ? "-right-settings" : "-left-settings"));
        }
    }

    private static void CheckIcons()
    {
        var images = new HashSet<string>();
        foreach (var sign in new[] { LeftTiltedPalm, RightTiltedPalm, LeftTiltedBack, RightTiltedBack, LeftSideHand, RightSideHand,
            LeftPalmUp, LeftPalmDown, RightPalmUp, RightPalmDown, "Open hand", BackOfHand })
        {
            using var icon = SignIcons.Render(sign, 40, false, Color.LightBlue);
            using var encoded = new MemoryStream();
            icon.Save(encoded, ImageFormat.Png);
            Require(images.Add(Convert.ToBase64String(encoded.ToArray())) && icon.GetPixel(20, 20).A > 0, $"Blank or duplicate sign icon for {sign}.");
        }
    }

    private static ComboBox Choice(Control form, string name) => All(form).OfType<ComboBox>().Single(c => c.AccessibleName == name);
    private static CheckBox Box(Control form, string name) => All(form).OfType<CheckBox>().Single(c => c.AccessibleName == name);
    private static void Show(Form form)
    {
        form.Show();
        TakeForeground(form);
        Pump(150);
        Require(form.Visible && GetForegroundWindow() == form.Handle, $"The visible check needs {form.Text} in front.");
    }

    private static void Capture(Form form, string output, string name)
    {
        Pump(180);
        using var image = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
        image.Save(Path.Combine(output, name + ".png"), ImageFormat.Png);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
