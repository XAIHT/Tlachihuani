// Tlachihuani — Angela López Mendoza · XAIHT
// Exercise the actual rows, modal settings and saved profile, without a camera or a real action.
using System.Drawing.Imaging;
using System.Runtime.ExceptionServices;
using HandGI.App;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Util;
using Tlachihuani.Windows;
using static DesktopChecks;

internal static class StaticSignSettingsChecks
{
    internal static void Run(string output)
    {
        output = Path.GetFullPath(output);
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (output.Equals(profile, StringComparison.OrdinalIgnoreCase) ||
            output.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Choose a verification folder outside Windows user profiles.");
        string isolated = Path.Combine(output, $"user-data-{Guid.NewGuid():N}");
        Directory.CreateDirectory(isolated);
        string? previous = Environment.GetEnvironmentVariable("TLACHIHUANI_USER_DIR");
        Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", isolated);
        try
        {
            if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
            {
                Exercise(output, isolated);
                return;
            }
            ExceptionDispatchInfo? failure = null;
            var thread = new Thread(() =>
            {
                try { Exercise(output, isolated); }
                catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            failure?.Throw();
        }
        finally { Environment.SetEnvironmentVariable("TLACHIHUANI_USER_DIR", previous); }
    }

    private static void Exercise(string output, string isolated)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        LogPaths.UseUserLog("static-sign-settings-ui");
        var log = new HandGiLog(null) { MinimumLevel = LogLevel.Debug };
        LogBridge.Attach(log);
        Require(string.Equals(AppPaths.DataRoot, Path.Combine(isolated, "HandGI"), StringComparison.OrdinalIgnoreCase),
            "Profile checks require an isolated settings directory.");
        new AppSettings { LastProfile = Path.Combine(isolated, "missing.handgi.json") }.Save(log);
        var app = new AppController(log);
        try
        {
            Require(app.SettingsWarning is not null, "An unavailable startup profile fell back to defaults silently.");
            var host = new CameraOffHost(app);
            var profile = GestureProfile.CreateDefault();
            string path = Path.Combine(isolated, "static-sign-settings.handgi.json");
            profile.FilePath = path;
            profile.Decision.Step = 0.03f;
            profile.Decision.EnterFrames = 3;
            profile.Decision.RepeatMs = 320;
            var thumb = profile.Classes.First(c => c.Action == GestureAction.VolumeUp);
            var other = profile.Classes.First(c => c.Action == GestureAction.VolumeDown);
            var taught = profile.Classes[profile.AddMine("Open hand twice to skip to the next song", GestureAction.PageDown)];
            app.SetProfile(profile);
            using var settings = new SettingsForm(host)
            {
                StartPosition = FormStartPosition.Manual, Location = Screen.PrimaryScreen!.WorkingArea.Location,
            };
            settings.Show();
            Pump(240);
            int settingsCount = All(settings).OfType<Button>().Count(b => b.AccessibleName?.StartsWith("Settings for ", StringComparison.Ordinal) == true);
            Require(settingsCount == profile.Classes.Count, "Each sign needs its own Settings command.");
            var usual = settings.Size;
            Capture(settings, output, "static-rows");
            settings.Size = settings.MinimumSize;
            Pump(160);
            Capture(settings, output, "static-rows-compact");

            Edit(settings, thumb, save: false, panel =>
            {
                Require(panel.Value is null && Field(panel, "Confirmation").Value == 3, "Profile defaults did not load.");
                Field(panel, "Release confidence").Value = 85;
                Require(!Command(panel, "Accept").Enabled, "Overlapping thresholds allowed Accept.");
                Capture(panel, output, "static-invalid");
                Command(panel, "Reset group").PerformClick();
                Require(Command(panel, "Accept").Enabled && Field(panel, "Release confidence").Value == 40,
                    "Recognition reset did not clear the validation error.");
                Field(panel, "Confirmation").Value = 6;
                Require(panel.Value?.EnterFrames == 6 && thumb.Decision is null, "A pending edit escaped the modal.");
            });
            Require(thumb.Decision is null && !File.Exists(path), "Cancel saved a sign or changed its inheritance.");
            settings.Size = usual;
            Pump(160);
            Edit(settings, thumb, save: true, panel =>
            {
                Field(panel, "New sample weight").Value = 100;
                Field(panel, "Start confidence").Value = 75;
                Field(panel, "Release confidence").Value = 30;
                Field(panel, "Confirmation").Value = 4;
                Field(panel, "Cooldown").Value = 480;
                var chart = All(panel).Single(c => c.AccessibleRole == AccessibleRole.Graphic &&
                    c.AccessibleName == "Simulated confidence over two seconds");
                Require(chart.AccessibleDescription == "Start on frame 4. End on frame 31.", "The preview did not update after editing.");
                Capture(panel, output, "static-recognition");
                Command(panel, "Volume").PerformClick();
                Field(panel, "Volume step").Value = 11;
                Field(panel, "Held step").Value = 14;
                Field(panel, "Repeat interval").Value = 450;
                Command(panel, "Reset group").PerformClick();
                Require(Field(panel, "Volume step").Value == 3 && Field(panel, "Repeat interval").Value == 320 &&
                    panel.Value?.EnterFrames == 4, "Volume reset ignored profile defaults or changed recognition.");
                Field(panel, "Volume step").Value = 8;
                Field(panel, "Held step").Value = 12;
                Field(panel, "Repeat interval").Value = 410;
                Field(panel, "Held step delay").Value = 950;
                Field(panel, "Volume ceiling").Value = 90;
                CheckResponsive(panel, output, "static-volume", "Volume step", "Held step", "Repeat interval", "Held step delay", "Volume ceiling");
                Command(panel, "Recognition").PerformClick();
                CheckResponsive(panel, output, "static-recognition", "New sample weight", "Start confidence", "Release confidence", "Confirmation", "Cooldown");
            });

            GestureClass Saved(GestureClass sign) => GestureProfile.Load(path).Classes.Single(c => c.Name == sign.Name);
            void CheckThumb()
            {
                Require(Saved(thumb).Decision is { Smoothing: 1f, EnterThreshold: .75f, ExitThreshold: .30f,
                    EnterFrames: 4, CooldownMs: 480, Step: .08f, AcceleratedStep: .12f, RepeatMs: 410,
                    AccelerateAfterMs: 950, MaxVolume: .90f }, "Saved thumb settings differ from accepted values.");
                Require(Saved(other).Decision is null && GestureProfile.Load(path).Decision.EnterFrames == 3,
                    "Editing one sign changed the sibling or profile.");
            }
            CheckThumb();
            Require(Saved(taught).Decision is null, "A built-in sign changed the taught sign.");
            Edit(settings, taught, save: true, panel =>
            {
                Require(panel.Value is null && Field(panel, "Confirmation").Value == 3, "Taught sign inherited the thumb settings.");
                Field(panel, "Confirmation").Value = 7;
                Capture(panel, output, "taught-recognition");
                Command(panel, "Page keys").PerformClick();
                Require(!All(panel).OfType<Button>().Any(b => b.Text == "Volume"), "Page key exposed volume controls.");
                Field(panel, "Repeat interval").Value = 200;
                Field(panel, "First repeat delay").Value = 720;
                CheckResponsive(panel, output, "taught-page", "Repeat interval", "First repeat delay");
            });
            Require(Saved(taught).Decision is { EnterFrames: 7, RepeatMs: 200, AccelerateAfterMs: 720 },
                "Taught sign did not persist its own page settings.");
            CheckThumb();
            byte[] beforeCancel = File.ReadAllBytes(path);
            Edit(settings, thumb, save: false, panel =>
            {
                Require(Field(panel, "Confirmation").Value == 4, "Reopening lost a sign override.");
                Command(panel, "Use profile").PerformClick();
                Require(panel.Value is null && Field(panel, "Confirmation").Value == 3, "Use profile did not restore recognition.");
                Command(panel, "Volume").PerformClick();
                Require(Field(panel, "Volume step").Value == 3, "Use profile did not restore the other group.");
                Capture(panel, output, "static-use-profile");
            });
            Require(beforeCancel.SequenceEqual(File.ReadAllBytes(path)) && thumb.Decision?.EnterFrames == 4,
                "Cancel after restoring defaults changed the saved sign.");
            Edit(settings, taught, save: true, panel =>
            {
                Command(panel, "Use profile").PerformClick();
                Require(panel.Value is null, "Use profile left an override on the taught sign.");
                Capture(panel, output, "taught-use-profile");
            });
            Require(taught.Decision is null && Saved(taught).Decision is null, "The taught sign did not resume inheritance.");
            var palms = profile.Classes.Where(c => c.Ready?.Source == ReadySignSource.PalmDirection).ToArray();
            Require(palms.Length == 4, "Expected four separate static palm directions.");
            foreach (var (index, palm) in palms.Index())
            {
                Require(All(settings).Any(c => c.AccessibleRole == AccessibleRole.Graphic && c.AccessibleName == palm.Name) &&
                    All(settings).OfType<CheckBox>().Single(c => c.AccessibleName == $"{palm.Name} on") is { Enabled: true, Checked: false },
                    $"{palm.Name} needs a picture and an unchecked, usable switch.");
                Edit(settings, palm, save: true, panel =>
                {
                    Require(panel.Value is null && Field(panel, "Confirmation").Value == 3, $"{palm.Name} inherited another sign's settings.");
                    Field(panel, "Confirmation").Value = 5 + index;
                });
            }
            foreach (var (index, palm) in palms.Index())
                Require(Saved(palm) is { Enabled: false, Action: GestureAction.None, Decision: { } rules } && rules.EnterFrames == 5 + index,
                    $"Changing {palm.Name} settings lost its independent confirmation count or assigned an action.");
            Capture(settings, output, "static-palm-directions");
            CheckThumb();
            string copy = Path.Combine(isolated, "another.handgi.json");
            using (File.Open(AppPaths.SettingsFile, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                app.SaveProfile(copy);
                settings.RefreshState();
                Require(File.Exists(copy) && AppSettings.Load(log).LastProfile == path && app.SettingsWarning is not null &&
                    All(settings).Any(c => c.Visible && c.Text == app.SettingsWarning),
                    "A profile was saved but its next-start selection failed silently.");
            }
            app.SaveProfile();
            Require(AppSettings.Load(log).LastProfile == copy && app.SettingsWarning is null,
                "Saving again did not repair the profile selection.");
            byte[] saved = File.ReadAllBytes(copy);
            other.Decision = new DecisionSettings { EnterFrames = 0 };
            Edit(settings, thumb, save: true, panel => Field(panel, "Confirmation").Value = 5);
            Require(saved.SequenceEqual(File.ReadAllBytes(copy)) && All(settings).Any(c =>
                c.Visible && c.Text.Contains("could not be saved", StringComparison.OrdinalIgnoreCase)),
                "Invalid profile data overwrote saved settings or failed silently.");
            other.Decision = null;
            Require(app.Engine is null && host.CameraRequests == 0, "The test requested camera access.");
            Console.WriteLine($"PASS static and taught sign editor at {settings.DeviceDpi} DPI, validation, preview, group resets, inheritance, save, reload and Cancel. Camera off.");
            settings.Close();
        }
        finally { app.Shutdown(); }
    }

    private static void CheckResponsive(StaticSignSettingsForm panel, string output, string name, params string[] labels)
    {
        var normal = panel.Size;
        panel.Size = panel.MinimumSize;
        Pump(90);
        var viewport = All(panel).OfType<Panel>().Single(p => p.AccessibleName == "Static sign parameters");
        var inputs = All(panel).OfType<NumericUpDown>().Where(n => n.Visible).OrderBy(n => n.PointToScreen(Point.Empty).Y).ToArray();
        var bounds = viewport.RectangleToScreen(viewport.ClientRectangle);
        if (!inputs.SequenceEqual(labels.Select(label => Field(panel, label))) ||
            viewport.HorizontalScroll.Visible || viewport.VerticalScroll.Visible ||
            inputs.Any(n => !bounds.Contains(n.RectangleToScreen(n.ClientRectangle))) ||
            inputs.Zip(inputs.Skip(1), (a, b) => a.RectangleToScreen(a.ClientRectangle).Bottom > b.PointToScreen(Point.Empty).Y).Any(overlap => overlap))
        {
            string positions = string.Join(", ", inputs.Select(n => $"{n.AccessibleName} {n.RectangleToScreen(n.ClientRectangle)}"));
            Capture(panel, output, name + "-layout");
            throw new InvalidOperationException($"Field layout on {name}: viewport={bounds}, horizontal={viewport.HorizontalScroll.Visible}, vertical={viewport.VerticalScroll.Visible}, {positions}");
        }
        for (int i = 0; i < inputs.Length; i++)
        {
            var input = inputs[i];
            if (i == 0) input.Focus();
            else panel.SelectNextControl(inputs[i - 1], forward: true, tabStopOnly: true, nested: true, wrap: false);
            Pump(45);
            var field = input.RectangleToScreen(input.ClientRectangle);
            var area = viewport.RectangleToScreen(viewport.ClientRectangle);
            if (!input.ContainsFocus || !area.Contains(field))
            {
                string state = $"focus={input.ContainsFocus}, active={panel.ActiveControl?.AccessibleName}, field={field}, viewport={area}, scroll={viewport.AutoScrollPosition}";
                Capture(panel, output, name + "-unreachable");
                throw new InvalidOperationException($"Cannot reach {input.AccessibleName} at minimum size. {state}");
            }
        }
        foreach (string text in new[] { "Accept", "Cancel", "Use profile", "Reset group" })
        {
            var button = Command(panel, text);
            Require(button.Enabled && panel.RectangleToScreen(panel.ClientRectangle).Contains(button.RectangleToScreen(button.ClientRectangle)),
                $"{text} was inaccessible at minimum size.");
        }
        Capture(panel, output, name + "-compact");
        panel.Size = normal;
        Pump(90);
        Capture(panel, output, name + "-restored");
    }

    private static void Edit(SettingsForm settings, GestureClass sign, bool save, Action<StaticSignSettingsForm> inspect)
    {
        var open = All(settings).OfType<Button>().Single(b => b.AccessibleName == $"Settings for {sign.Name}");
        open.Focus();
        Pump(80);
        Require(open.Visible && open.Enabled && open.ContainsFocus, $"Cannot reach Settings for {sign.Name}.");
        bool opened = false;
        ExceptionDispatchInfo? failure = null;
        using var timer = new System.Windows.Forms.Timer { Interval = 150 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            var dialog = Application.OpenForms.OfType<Form>().FirstOrDefault(f => f.Modal && f.Visible);
            try
            {
                var panel = dialog as StaticSignSettingsForm ?? throw new InvalidOperationException("Wrong settings dialog.");
                opened = true;
                inspect(panel);
                var button = Command(panel, save ? "Accept" : "Cancel");
                Require(button.Enabled, $"Could not {button.Text} settings.");
                button.PerformClick();
                Require(panel.DialogResult == (save ? DialogResult.OK : DialogResult.Cancel), "Unexpected modal result.");
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
                if (dialog is not null) dialog.DialogResult = DialogResult.Cancel;
            }
        };
        timer.Start();
        open.PerformClick();
        timer.Stop();
        failure?.Throw();
        Require(opened, $"No settings dialog opened for {sign.Name}.");
        Pump(60);
    }

    private static void Capture(Form window, string output, string name)
    {
        window.Activate();
        TakeForeground(window);
        Pump(80);
        Require(window.Visible && GetForegroundWindow() == window.Handle && Screen.FromControl(window).WorkingArea.Contains(window.Bounds),
            $"{name} is outside the display or covered by a different window.");
        window.Refresh();
        using var bitmap = new Bitmap(window.Width, window.Height);
        window.DrawToBitmap(bitmap, new Rectangle(Point.Empty, window.Size));
        bitmap.Save(Path.Combine(output, name + ".png"), ImageFormat.Png);
    }

    private static Button Command(Form panel, string text) =>
        All(panel).OfType<Button>().Single(b => b.Visible && b.Text == text);

    private static NumericUpDown Field(Form panel, string text) =>
        All(panel).OfType<NumericUpDown>().Single(n => n.Visible && n.AccessibleName?.StartsWith(text + " (", StringComparison.Ordinal) == true);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class CameraOffHost(AppController app) : IHandGIHost
    {
        public AppController App => app;
        public bool HandControlOn => false;
        public bool Starting => false;
        public string ProblemText => "";
        public int CameraRequests { get; private set; }
        public void SetHandControl(bool on, string source) => Require(!on, "Hand control must stay off.");
        public Task StartCameraAsync() { CameraRequests++; return Task.CompletedTask; }
        public Task StopCameraAsync() => Task.CompletedTask;
        public void ShowExpert() => throw new InvalidOperationException("Expert view would start the camera.");
    }
}
