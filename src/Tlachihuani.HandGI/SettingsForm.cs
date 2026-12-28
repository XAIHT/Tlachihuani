// Tlachihuani — Angela López Mendoza · XAIHT
// tlachihuani:trace-off (repaints the camera picture 30 times a second; UiTrace writes every click and choice, and each change is written explicitly)
using HandGI.App.Controls;
using HandGI.Core.Capture;
using HandGI.Core.Engine;
using HandGI.Core.Gestures;
using HandGI.Core.Vision;
using Tlachihuani.Contracts;
using Tlachihuani.Tray;

namespace HandGI.App;

// HandGI's window for everyone: which sign does what, which camera HandGI watches, and a place to
// try the signs. Each static sign can follow the profile or use its own recognition and action settings.
internal sealed class SettingsForm : StudioForm
{
    internal static readonly GestureAction[] Choices =
        [GestureAction.None, GestureAction.VolumeUp, GestureAction.VolumeDown, GestureAction.MuteToggle, GestureAction.VolumeLever,
         GestureAction.PageUp, GestureAction.PageDown, GestureAction.AltTab, GestureAction.CtrlTab];

    internal static string Describe(GestureAction action) => action switch
    {
        GestureAction.VolumeUp => "Turns the volume up",
        GestureAction.VolumeDown => "Turns the volume down",
        GestureAction.MuteToggle => "Mutes or unmutes",
        GestureAction.VolumeLever => "Volume lever",
        GestureAction.PageUp => "Page Up (Re Pág)",
        GestureAction.AltTab => "Alt+Tab",
        GestureAction.CtrlTab => "Ctrl+Tab",
        GestureAction.PageDown => "Page Down (Av Pág)",
        _ => "Does nothing",
    };

    /// <summary>Why a locked sign does nothing here, in the words its row shows.</summary>
    internal static string LockText(GestureClass sign) =>
        $"\U0001F512 Locked: {(sign.LockedBy.Contains(", ") ? "the gestures" : "the gesture")} {sign.LockedBy} in Dynamics {(sign.LockedBy.Contains(", ") ? "use" : "uses")} this sign, so here it does nothing.";

    // One sign per row; the Statics section scrolls when its rows need more room.
    private const int SignRowHeight = 46;

    private readonly IHandGIHost host;
    private readonly AppController app;
    private readonly GestureLibraryView gestureLibrary;
    private TableLayoutPanel? gestureSections, gesturePage;
    private Panel? gesturesScroll;
    private int staticsMinimum;
    private readonly PreviewView preview = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
    private readonly Label seeing = Studio.Label("", Studio.Strong, Studio.Text);
    private string? activePicture;
    private readonly StudioButton signsTab = new("Gestures", ButtonTone.Tab), cameraTab = new("Camera", ButtonTone.Tab), tryTab = new("Try it", ButtonTone.Tab);
    // The signs, one row each, as tall as their rows together; signScroll scrolls them when the window
    // is too small to show them all.
    private readonly TableLayoutPanel signList = new() { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Margin = Padding.Empty };
    private readonly Panel signScroll = new() { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
    private readonly ComboBox cameraChoice = Choice("Camera");
    private readonly CheckBox mirror = Option("Show the picture like a mirror");
    private readonly CheckBox showVolume = Option("Show the volume on the screen when a sign changes it");
    private readonly CheckBox showGestureBanner = Option("Show the gesture and FPS banner");
    private readonly CheckBox startOn = Option("Turn hand control on as soon as HandGI starts");
    // The Last signs list draws each line with HandGI's sign pictures (DrawSeenLine).
    private readonly ListBox recent = new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Studio.Pane, ForeColor = Studio.Body,
        Font = Studio.Regular, IntegralHeight = false, SelectionMode = SelectionMode.None, AccessibleName = "Last signs HandGI saw",
        DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = SeenLineHeight,
    };
    private readonly Label tryHint = Note("");
    private readonly Control signsPage, cameraPage, tryPage;
    private readonly StudioButton teach, handControl, cameraSwitch;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };
    private readonly FrameReport report = new();
    private long reportSeq, previewSeq;
    private int tick;
    private bool busy, loading, selfEdit, camerasAsked, listingCameras, fitQueued;
    // Each sign's name and hint, so FitSigns can give them the lines they need.
    private readonly List<(TableLayoutPanel Row, TableLayoutPanel Names, Label Name, Label Hint, ComboBox Action, CheckBox On, bool Mine)> signText = new();
    private string notice = "";
    private DateTime noticeUntil;
    private (int Sign, string What, DateTime When) lastAction;
    // Each hand's sign, read from the camera frames the gestures read, for the Last signs list.
    private readonly HandSignWatch handSigns = new();
    private const int SeenLineHeight = 28, SeenLines = 14;

    internal SettingsForm(IHandGIHost host)
        : base(null, "HandGI", "HandGI   /   Hand gestures", "Your hand gestures", new Size(1240, 730), new Size(940, 580))
    {
        this.host = host;
        app = host.App;
        app.AttachHost(host);
        gestureLibrary = new GestureLibraryView(app);
        ShowInTaskbar = true;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        UiTrace.Ignore(seeing);
        UiTrace.Ignore(preview);
        HeaderCommands.Controls.Add(Command("Expert view…", host.ShowExpert));

        teach = Command("Teach a new gesture...", OpenTeach, ButtonTone.Primary);
        handControl = Sized(["Turn on hand control", "Pause hand control"], ToggleHandControl);
        cameraSwitch = Sized(["Turn the camera off", "Turn the camera on"], () => _ = SwitchCameraAsync());
        signsPage = BuildSigns();
        cameraPage = BuildCamera();
        tryPage = BuildTry();

        var body = Studio.Grid([-1, 16, 380], [-1]);
        var left = Studio.Grid([-1], [38, 8, -1]);
        var tabs = Studio.Actions(signsTab, cameraTab, tryTab);
        tabs.AccessibleName = "HandGI pages";
        left.Controls.Add(tabs, 0, 0);
        var pages = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        pages.Controls.Add(signsPage);
        pages.Controls.Add(cameraPage);
        pages.Controls.Add(tryPage);
        left.Controls.Add(pages, 0, 2);
        body.Controls.Add(left, 0, 0);
        var picture = Studio.Grid([-1], [-1, 42]);
        var frame = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Color.Black };
        frame.Controls.Add(preview);
        picture.Controls.Add(frame, 0, 0);
        seeing.TextAlign = ContentAlignment.MiddleCenter;
        seeing.Paint += (_, e) =>
        {
            if (activePicture is null) return;
            int size = seeing.LogicalToDeviceUnits(32);
            SignIcons.Draw(e.Graphics, activePicture, new Rectangle(0, (seeing.Height - size) / 2, size, size));
        };
        picture.Controls.Add(seeing, 0, 1);
        body.Controls.Add(Studio.Card(picture, new Padding(8)), 2, 0);
        BodyArea.Controls.Add(body);

        var close = Command("Close", Close);
        Commands.Controls.Add(close);
        Commands.Controls.Add(handControl);
        CancelButton = close;

        var all = new[] { signsTab, cameraTab, tryTab };
        for (int i = 0; i < all.Length; i++)
        {
            int view = i;
            all[i].Click += (_, _) => ShowView(view);
        }
        ShowView(0);

        mirror.CheckedChanged += (_, _) => Option(mirror.Checked, value => { app.Settings.Mirror = value; app.Engine?.SetMirror(value); }, "the mirrored picture");
        showVolume.CheckedChanged += (_, _) => Option(showVolume.Checked, value => app.Settings.ShowOsd = value, "the volume display");
        showGestureBanner.CheckedChanged += (_, _) => app.SetGestureBannerVisible(showGestureBanner.Checked);
        startOn.CheckedChanged += (_, _) => Option(startOn.Checked, value => app.Settings.StartArmed = value, "hand control at start");
        cameraChoice.SelectionChangeCommitted += async (_, _) => await UseCameraAsync();
        signList.ClientSizeChanged += (_, _) => FitSignsLater();

        app.GestureBannerVisibilityChanged += SyncGestureBanner;
        app.ProfileChanged += OnProfileChanged;
        timer.Tick += (_, _) => Tick();
        recent.DrawItem += (_, e) => DrawSeenLine(e);
        // The lines are drawn, so their height follows the screen's scale.
        Load += (_, _) => recent.ItemHeight = recent.LogicalToDeviceUnits(SeenLineHeight);
        recent.DpiChangedAfterParent += (_, _) => recent.ItemHeight = recent.LogicalToDeviceUnits(SeenLineHeight);
        Shown += (_, _) =>
        {
            LoadOptions();
            RebuildSigns();
            RefreshState();
            timer.Start();
        };
        FormClosed += (_, _) =>
        {
            timer.Stop();
            app.GestureBannerVisibilityChanged -= SyncGestureBanner;
            app.ProfileChanged -= OnProfileChanged;
        };
        preview.Placeholder = "Turning the camera on…";
        preview.SetClassNames(app.Profile.Classes.Select(c => c.Name));
    }

    // A drop-down list in Tlachihuani's colors. A flat list that grows keeps its old arrow button where
    // its edge was, because only the strip it gains is repainted; so it is redrawn whole instead.
    internal static ComboBox Choice(string accessibleName, Padding? margin = null)
    {
        var box = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Studio.Pane, ForeColor = Studio.Text,
            Font = Studio.Regular, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = margin ?? new Padding(0, 0, 10, 0),
            AccessibleName = accessibleName,
        };
        box.SizeChanged += (_, _) => box.Invalidate();
        return box;
    }

    private static CheckBox Option(string text) => new()
    {
        Text = text, Dock = DockStyle.Fill, ForeColor = Studio.Body, Font = Studio.Regular, FlatStyle = FlatStyle.Flat,
        Margin = Padding.Empty, UseMnemonic = false,
    };

    private static Label Note(string text)
    {
        var label = Studio.Label(text, Studio.Small, Studio.Muted);
        label.AutoEllipsis = false;
        label.TextAlign = ContentAlignment.TopLeft;
        return label;
    }

    // A button sized for the longest of the texts it can show.
    private StudioButton Sized(string[] texts, Action action)
    {
        var button = Command(texts.OrderByDescending(t => t.Length).First(), action);
        button.Text = texts[0];
        return button;
    }

    private void ShowView(int view)
    {
        signsPage.Visible = view == 0;
        cameraPage.Visible = view == 1;
        tryPage.Visible = view == 2;
        signsTab.SelectTab(view == 0);
        cameraTab.SelectTab(view == 1);
        tryTab.SelectTab(view == 2);
        if (view == 1)
        {
            LoadCameras();
            // HandGI lists the cameras when it turns one on. Started with the camera off, nothing
            // has listed them yet, so this page does it once. Listing never turns a camera on.
            if (!camerasAsked && app.Cameras.Count == 0) _ = ListCamerasAsync();
        }
    }

    internal void ShowPage(string page) => ShowView(page switch { "camera" => 1, "try" => 2, _ => 0 });

    // ------------------------------------------------------------------ signs

    private Control BuildSigns()
    {
        var page = Studio.Grid([-1], [-1, 10, 36, 40]);
        gesturePage = page;
        signScroll.Controls.Add(signList);
        // Statics and Dynamics share the height evenly: one half each, with a 10-unit gap.
        var sections = Studio.Grid([-1], [-1, 10, -1]);
        gestureSections = sections;
        var statics = Studio.Grid([-1], [26, -1]);
        statics.AccessibleName = "Statics";
        statics.Controls.Add(Studio.Label("Statics", Studio.Strong, Studio.Text), 0, 0);
        statics.Controls.Add(signScroll, 0, 1);
        sections.Controls.Add(Studio.Card(statics, new Padding(10, 6, 4, 6)), 0, 0);
        var dynamics = Studio.Grid([-1], [26, -1]);
        dynamics.AccessibleName = "Dynamics";
        dynamics.Controls.Add(Studio.Label("Dynamics", Studio.Strong, Studio.Text), 0, 0);
        dynamics.Controls.Add(gestureLibrary, 0, 1);
        sections.Controls.Add(Studio.Card(dynamics, new Padding(10, 6, 4, 6)), 0, 2);
        page.Controls.Add(sections, 0, 0);
        page.Controls.Add(Studio.Actions(teach), 0, 2);
        page.Controls.Add(Note("The ready-made signs work right away. A sign you teach is learned on this computer; "
            + "HandGI keeps no pictures of you, only where your fingers were."), 0, 3);
        // At the smallest window height, scroll the sections as a whole instead of shrinking
        // the gesture grid to zero rows. At the usual size every section fits without scrolling.
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty,
            AccessibleName = "Gesture sections" };
        gesturesScroll = scroll;
        page.Dock = DockStyle.Top;
        page.Height = 490;
        scroll.Controls.Add(page);
        scroll.SizeChanged += (_, _) => FitGesturePage();
        return scroll;
    }

    private void RebuildSigns()
    {
        if (IsDisposed) return;
        var profile = app.Profile;
        signList.SuspendLayout();
        foreach (var old in signList.Controls.Cast<Control>().ToArray()) old.Dispose();
        signList.Controls.Clear();
        signList.RowStyles.Clear();
        signText.Clear();
        signList.RowCount = profile.Classes.Count;
        // The window scaled itself for its screen when it opened (StudioForm.OnLoad). These rows
        // come later, so each one is scaled here the same way; unscaled, at 150% "On" broke in
        // two and the action names and hints were cut off.
        var scale = new SizeF(DeviceDpi / 96f, DeviceDpi / 96f);
        for (int i = 0; i < profile.Classes.Count; i++)
        {
            signList.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(SignRowHeight)));
            var row = SignRow(i);
            row.Scale(scale);
            signList.Controls.Add(row, 0, i);
        }
        signList.ResumeLayout(true);
        FitSigns();
        teach.Enabled = !busy && profile.MineCount < HandGraphs.MaxOwnGestures;
        preview.SetClassNames(profile.Classes.Select(c => c.Name));
    }

    private Control SignRow(int index)
    {
        var profile = app.Profile;
        var sign = profile.Classes[index];
        bool mine = !sign.IsReadyMade;
        var row = Studio.Grid([42, -1, 196, 56, 92], [-1, 0]);
        // Keep the artwork centred at 32 design pixels even when a long hint makes the row taller.
        string pose = sign.Ready?.Name ?? SignIcons.Taught;
        var icon = new Panel
        {
            Dock = DockStyle.Fill, Margin = new Padding(5, 0, 5, 0), TabStop = false,
            AccessibleName = sign.Name, AccessibleRole = AccessibleRole.Graphic,
        };
        icon.Paint += (_, e) => SignIcons.Draw(e.Graphics, pose, icon.ClientRectangle);
        row.Controls.Add(icon, 0, 0);
        var names = Studio.Grid([-1], [-1, 22, 19, -1]);
        var name = Studio.Label(sign.Name, Studio.Strong, Studio.Text);
        string about = sign.Locked ? LockText(sign)
            : mine ? (profile.IsTrained ? "Taught by you" : "Taught by you · not learned yet") : sign.Ready?.Hint ?? sign.Hint;
        var hint = Studio.Label(about, Studio.Small, Studio.Muted);
        // Never cut short: FitSigns gives them the lines they need.
        name.AutoEllipsis = hint.AutoEllipsis = false;
        names.Controls.Add(name, 0, 1);
        names.Controls.Add(hint, 0, 2);
        row.Controls.Add(names, 1, 0);
        var action = Choice($"What {sign.Name} does");
        foreach (var choice in Choices) action.Items.Add(Describe(choice));
        action.SelectedIndex = Math.Max(0, Array.IndexOf(Choices, sign.Action));
        action.SelectionChangeCommitted += (_, _) => SetAction(index, Choices[action.SelectedIndex]);
        row.Controls.Add(action, 2, 0);
        // A locked sign cannot be switched on here; the user's own choice comes back when the lock goes.
        var on = Option(sign.Locked ? "\U0001F512" : "On");
        on.Checked = sign.Enabled && !sign.Locked;
        on.Enabled = !sign.Locked;
        on.AccessibleName = sign.Locked ? $"{sign.Name} locked by a gesture" : $"{sign.Name} on";
        on.CheckedChanged += (_, _) => SetEnabled(index, on.Checked);
        row.Controls.Add(on, 3, 0);
        signText.Add((row, names, name, hint, action, on, mine));
        var buttons = Studio.Grid([-1], mine ? [-1, 30, 4, 30, -1] : [-1, 32, -1]);
        var settings = new StudioButton("Settings…")
        {
            Dock = DockStyle.Fill, Margin = new Padding(0, 0, 4, 0), AccessibleName = $"Settings for {sign.Name}",
        };
        settings.Click += (_, _) => EditSignSettings(profile, sign);
        buttons.Controls.Add(settings, 0, 1);
        row.Controls.Add(buttons, 4, 0);
        row.SetRowSpan(buttons, 2);
        if (mine)
        {
            var remove = new StudioButton("Remove", ButtonTone.Danger) { AccessibleName = $"Remove {sign.Name}", Dock = DockStyle.Fill, Margin = settings.Margin };
            remove.Click += async (_, _) => await RemoveAsync(index);
            buttons.Controls.Add(remove, 0, 3);
        }
        return row;
    }

    // A sign's name and hint are shown in full. When the list is too narrow for them on one line they
    // wrap and the sign's row grows; the list then scrolls, as it may when the window is small.
    private void FitSigns()
    {
        if (signText.Count == 0 || signText.Count != signList.RowStyles.Count) return;
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak;
        int nameLine = LogicalToDeviceUnits(22), hintLine = LogicalToDeviceUnits(19);
        int rowHeight = LogicalToDeviceUnits(SignRowHeight), spare = rowHeight - nameLine - hintLine;
        // Twice at most: the scroll bar that taller rows bring makes the list narrower.
        for (int pass = 0, width = -1; pass < 3 && signList.ClientSize.Width != width; pass++)
        {
            width = signList.ClientSize.Width;
            signList.PerformLayout();
            using var graphics = signList.CreateGraphics();
            signList.SuspendLayout();
            for (int i = 0; i < signText.Count; i++)
            {
                var (row, names, name, hint, action, on, mine) = signText[i];
                // On narrow displays place the action below the text. Keep both commands available
                // for taught signs even while the list is fitting itself around the scrollbar.
                bool compact = width < LogicalToDeviceUnits(592);
                int controlsHeight = compact ? LogicalToDeviceUnits(34) : 0;
                if (row.RowStyles[1].Height != controlsHeight)
                {
                    row.SuspendLayout();
                    row.RowStyles[1].Height = controlsHeight;
                    row.SetColumnSpan(names, compact ? 3 : 1);
                    row.SetRow(action, compact ? 1 : 0);
                    row.SetRow(on, compact ? 1 : 0);
                    row.ResumeLayout(true);
                }
                int nameHeight = Math.Max(nameLine, TextRenderer.MeasureText(graphics, name.Text, name.Font, new Size(Math.Max(1, name.Width), 10000), flags).Height);
                int hintHeight = Math.Max(hintLine, TextRenderer.MeasureText(graphics, hint.Text, hint.Font, new Size(Math.Max(1, hint.Width), 10000), flags).Height);
                names.RowStyles[1].Height = nameHeight;
                names.RowStyles[2].Height = hintHeight;
                signList.RowStyles[i].Height = Math.Max(mine ? LogicalToDeviceUnits(70) : rowHeight, nameHeight + hintHeight + spare + controlsHeight);
            }
            signList.ResumeLayout(true);
        }
        if (gestureSections is not null)
        {
            // Statics must always show its first two signs in full, even after their hints wrap
            // at a narrow width; the other signs scroll inside it.
            staticsMinimum = LogicalToDeviceUnits(38) + (int)Math.Ceiling(signList.RowStyles.Cast<RowStyle>().Take(2).Sum(style => style.Height));
            FitGesturePage();
        }
    }

    private void FitGesturePage()
    {
        if (gestureSections is null || gesturePage is null || gesturesScroll is null) return;
        // Statics and Dynamics are equal halves, so each half needs the room Statics needs.
        // Below that height the page scrolls as a whole instead of squeezing either half.
        int others = LogicalToDeviceUnits(10 + 10 + 36 + 40), viewport = gesturesScroll.ClientSize.Height;
        int smallest = Math.Max(LogicalToDeviceUnits(490), 2 * staticsMinimum + others);
        // A page that scrolls anyway also leaves each half the room for one gesture in full below its commands.
        int dynamicsMinimum = LogicalToDeviceUnits(38) + gestureLibrary.SmallestHeight;
        gesturePage.Height = viewport >= smallest ? viewport : Math.Max(smallest, 2 * dynamicsMinimum + others);
        // The scroll bar appears while the panel measures itself. A page that grows right then is not measured
        // again by itself, and its last lines could not be scrolled into view.
        if (gesturesScroll.DisplayRectangle.Height < gesturePage.Height) gesturesScroll.PerformLayout();
    }

    // Once Windows has finished resizing the list.
    private void FitSignsLater()
    {
        if (fitQueued || IsDisposed || !IsHandleCreated) return;
        fitQueued = true;
        BeginInvoke(() =>
        {
            fitQueued = false;
            if (!IsDisposed) FitSigns();
        });
    }

    private void EditSignSettings(GestureProfile profile, GestureClass sign)
    {
        if (busy || app.Profile != profile || !profile.Classes.Contains(sign)) return;
        using var paused = app.SuspendGestureActions();
        using var editor = new StaticSignSettingsForm(sign, profile.Decision);
        if (editor.ShowDialog(this) != DialogResult.OK) return;
        if (app.Profile != profile || !profile.Classes.Contains(sign))
        {
            ShowNotice("The sign list changed. Open the sign again to edit its settings.");
            return;
        }
        sign.Decision = editor.Value;
        Save($"Updated settings for {sign.Name}");
    }

    private void SetAction(int index, GestureAction action)
    {
        var sign = app.Profile.Classes[index];
        sign.Action = action;
        Save($"\"{sign.Name}\" now: {Describe(action).ToLowerInvariant()}");
    }

    private void SetEnabled(int index, bool enabled)
    {
        var sign = app.Profile.Classes[index];
        sign.Enabled = enabled;
        Save($"\"{sign.Name}\" switched {(enabled ? "on" : "off")}");
    }

    private void Save(string change)
    {
        selfEdit = true;
        try
        {
            app.ProfileEdited();
            app.SaveProfile();
            TraceLog.I("HandGI sign: " + change);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            TraceLog.E("HandGI could not save the signs", ex);
            ShowNotice("The change works now, but it could not be saved: " + ex.Message);
        }
        finally { selfEdit = false; }
    }

    private async Task RemoveAsync(int index)
    {
        if (busy) return;
        var profile = app.Profile;
        var sign = profile.Classes[index];
        if (!ConfirmForm.Ask(this, $"Remove \"{sign.Name}\"?", "HandGI forgets this sign and how you showed it. You can teach it again later.", "Remove")) return;
        profile.RemoveMine(index);
        Save($"\"{sign.Name}\" removed");
        RebuildSigns();
        if (profile.MineCount > 0) await LearnAgainAsync();
    }

    // Removing a sign means HandGI learns the remaining ones of the user again.
    private async Task LearnAgainAsync()
    {
        busy = true;
        teach.Enabled = false;
        ShowNotice("HandGI is updating your other signs…", 120);
        try
        {
            var outcome = await SignLearning.LearnAsync(app, new Progress<double>(p => ShowNotice($"HandGI is updating your other signs… {p:P0}", 120)));
            ShowNotice(outcome.Message);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            TraceLog.E("HandGI could not update the user's signs", ex);
            ShowNotice("HandGI could not update your signs: " + ex.Message);
        }
        finally
        {
            busy = false;
            RebuildSigns();
        }
    }

    private void OpenTeach()
    {
        if (busy) return;
        if (app.Profile.MineCount >= HandGraphs.MaxOwnGestures)
        {
            ShowNotice($"HandGI learns up to {HandGraphs.MaxOwnGestures} signs of your own. Remove one first.");
            return;
        }
        using (var form = new TeachForm(host)) form.ShowDialog(this);
        RebuildSigns();
        RefreshState();
    }

    private void OnProfileChanged()
    {
        if (selfEdit || IsDisposed || !IsHandleCreated) return;
        BeginInvoke(RebuildSigns);
    }

    // ------------------------------------------------------------------ camera

    private void SyncGestureBanner(bool visible) => showGestureBanner.Checked = visible;

    private Control BuildCamera()
    {
        var page = Studio.Grid([-1], [28, 40, 14, 30, 30, 30, 30, 30, 14, 40, -1]);
        page.Controls.Add(Studio.Label("The camera HandGI watches", Studio.Strong, Studio.Text), 0, 0);
        page.Controls.Add(cameraChoice, 0, 1);
        page.Controls.Add(mirror, 0, 3);
        page.Controls.Add(showVolume, 0, 4);
        page.Controls.Add(showGestureBanner, 0, 5);
        page.Controls.Add(startOn, 0, 6);
        page.Controls.Add(Note("Start Services always includes HandGI. Camera and pause choices are retained."), 0, 7);
        page.Controls.Add(Studio.Actions(cameraSwitch, Command("Look for cameras again", () => _ = RefreshCamerasAsync())), 0, 9);
        page.Controls.Add(Note("HandGI works only on this computer. It never saves or sends pictures of you."), 0, 10);
        return page;
    }

    private void LoadOptions()
    {
        loading = true;
        mirror.Checked = app.Settings.Mirror;
        showVolume.Checked = app.Settings.ShowOsd;
        SyncGestureBanner(app.Settings.ShowGestureBanner);
        startOn.Checked = app.Settings.StartArmed;
        loading = false;
    }

    private void Option(bool value, Action<bool> apply, string what)
    {
        if (loading) return;
        apply(value);
        app.Settings.Save(app.Log);
        TraceLog.I($"HandGI setting: {what} {(value ? "on" : "off")}");
    }

    private sealed record CameraItem(CameraInfo Camera)
    {
        public override string ToString() => Camera.DisplayName;
    }

    private void LoadCameras()
    {
        if (IsDisposed || Disposing) return;
        loading = true;
        cameraChoice.Items.Clear();
        var current = app.SavedCamera();
        foreach (var camera in app.Cameras)
        {
            int at = cameraChoice.Items.Add(new CameraItem(camera));
            if (current is not null && camera.GroupId == current.GroupId && camera.SourceId == current.SourceId) cameraChoice.SelectedIndex = at;
        }
        cameraChoice.Enabled = cameraChoice.Items.Count > 0;
        if (cameraChoice.Items.Count == 0)
        {
            cameraChoice.Items.Add(listingCameras ? "Looking for cameras…" : "No camera found");
            cameraChoice.SelectedIndex = 0;
        }
        loading = false;
    }

    private async Task UseCameraAsync()
    {
        if (loading || busy || cameraChoice.SelectedItem is not CameraItem item) return;
        busy = true;
        ShowNotice($"Switching to {item.Camera.DisplayName}…", 30);
        try
        {
            app.Settings.CameraGroupId = item.Camera.GroupId;
            app.Settings.CameraSourceId = item.Camera.SourceId;
            app.Settings.CameraFormatKey = null;
            app.Settings.Save(app.Log);
            TraceLog.I($"HandGI switches to the camera {item.Camera.DisplayName}");
            await host.ChangeCameraAsync(item.Camera, null);
            var engine = app.Engine;
            ShowNotice(engine?.State switch
            {
                EngineState.Running => $"HandGI now watches {item.Camera.DisplayName}.",
                EngineState.Starting or EngineState.Preparing => string.IsNullOrWhiteSpace(engine.StateMessage)
                    ? "The camera is starting…" : engine.StateMessage,
                _ => host.ProblemText.Length > 0 ? host.ProblemText : "The camera is off. Turn it on to use this camera.",
            });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            TraceLog.E("HandGI could not switch cameras", ex);
            ShowNotice("That camera could not be turned on: " + ex.Message);
        }
        finally
        {
            busy = false;
            RefreshState();
        }
    }

    private async Task SwitchCameraAsync()
    {
        if (busy) return;
        busy = true;
        try
        {
            if (app.Engine?.IsRunning == true) await host.StopCameraAsync();
            else await host.StartCameraAsync();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            if (!app.IsClosed) TraceLog.E("HandGI could not change the camera state", ex);
            ShowNotice("The camera state could not be changed: " + ex.Message);
        }
        finally
        {
            busy = false;
            RefreshState();
        }
    }

    private async Task RefreshCamerasAsync()
    {
        try
        {
            await app.RefreshCamerasAsync();
            LoadCameras();
            ShowNotice(app.Cameras.Count == 1 ? "1 camera found." : $"{app.Cameras.Count} cameras found.");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            ShowNotice("Cameras could not be listed: " + ex.Message);
        }
    }

    private async Task ListCamerasAsync()
    {
        camerasAsked = listingCameras = true;
        LoadCameras();
        try { await app.RefreshCamerasAsync(); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            ShowNotice("Cameras could not be listed: " + ex.Message);
        }
        finally { listingCameras = false; }
        if (!IsDisposed) LoadCameras();
    }

    // ------------------------------------------------------------------ try

    private Control BuildTry()
    {
        var page = Studio.Grid([-1], [28, 46, 10, 24, -1, 10, 56]);
        page.Controls.Add(Studio.Label("Try your signs", Studio.Strong, Studio.Text), 0, 0);
        page.Controls.Add(Note("Show a sign to the camera and hold it a moment. Here HandGI lists what each hand shows "
            + "and what a sound sign did."), 0, 1);
        page.Controls.Add(Studio.Label("Last signs", Studio.Small, Studio.Muted), 0, 3);
        page.Controls.Add(Studio.Card(recent, new Padding(10, 6, 6, 6)), 0, 4);
        page.Controls.Add(tryHint, 0, 6);
        return page;
    }

    internal void OnGesture(GestureEvent gesture)
    {
        if (IsDisposed || gesture.Kind == GestureEventKind.Ended) return;
        var classes = app.Profile.Classes;
        var sign = gesture.ClassIndex >= 0 && gesture.ClassIndex < classes.Count ? classes[gesture.ClassIndex] : null;
        // A built-in sign is already listed under the hand that showed it; only what it did is added here.
        if (gesture.Kind == GestureEventKind.Started && sign?.IsReadyMade == true) return;
        string what = gesture.Kind == GestureEventKind.Started ? "seen"
            : gesture.DryRun ? $"would do: {gesture.Description} (hand control paused)" : gesture.Description;
        if (gesture.Kind == GestureEventKind.Action)
        {
            // Holding a sign repeats its action; list it once.
            if (lastAction.Sign == gesture.ClassIndex && lastAction.What == what && (gesture.When - lastAction.When).TotalSeconds < 2) return;
            lastAction = (gesture.ClassIndex, what, gesture.When);
        }
        string picture = sign is null ? "Open hand" : sign.Ready?.Name ?? SignIcons.Taught;
        AddSeen(new SeenLine(gesture.When, $"{gesture.ClassName}  ·  {what}", [picture], sign?.Emoji ?? "✋"));
    }

    /// <summary>
    /// One line of the Last signs list: what a hand showed, or what a sound sign did. Its text is what a screen
    /// reader reads and what the checks compare; DrawSeenLine draws it with the signs' pictures.
    /// </summary>
    internal sealed record SeenLine(DateTime When, string Text, IReadOnlyList<string> Pictures, string Symbol = "",
        string Hand = "", bool LeftHand = false)
    {
        public override string ToString() =>
            $"{When:HH:mm:ss}    {(Hand.Length > 0 ? Hand + "  ·  " : Symbol.Length > 0 ? Symbol + "  " : "")}{Text}";
    }

    // Each hand's sign, read from the camera frames the gestures read, listed once it has settled (HandSignWatch).
    private void ListHandSigns()
    {
        foreach (var change in handSigns.Observe(app.LatestGestureFrame))
            AddSeen(new SeenLine(DateTime.Now, change.Shows, change.Conditions, Hand: change.Hand, LeftHand: change.LeftHand));
    }

    private void AddSeen(SeenLine line)
    {
        if (IsDisposed) return;
        recent.Items.Insert(0, line);
        while (recent.Items.Count > SeenLines) recent.Items.RemoveAt(recent.Items.Count - 1);
    }

    // A line: the time, each sign's picture as the gesture editor draws it for that hand, the hand in its lane
    // colour, and what it showed. A sound sign's line has no hand.
    private void DrawSeenLine(DrawItemEventArgs e)
    {
        var g = e.Graphics;
        var row = e.Bounds;
        using (var fill = new SolidBrush(Studio.Pane)) g.FillRectangle(fill, row);
        if (e.Index < 0 || e.Index >= recent.Items.Count || recent.Items[e.Index] is not SeenLine line) return;
        const TextFormatFlags Flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        int gap = recent.LogicalToDeviceUnits(10), x = row.Left + recent.LogicalToDeviceUnits(2);
        int Write(string text, Color color, int left)
        {
            TextRenderer.DrawText(g, text, recent.Font, Rectangle.FromLTRB(left, row.Top, row.Right, row.Bottom), color,
                Flags | TextFormatFlags.EndEllipsis);
            return left + TextRenderer.MeasureText(g, text, recent.Font, new Size(int.MaxValue, row.Height), Flags).Width;
        }
        x = Write(line.When.ToString("HH:mm:ss"), Studio.Muted, x) + gap;
        var accent = line.LeftHand ? Studio.AccentHover : GestureGraphCanvas.RightColor;
        int size = Math.Max(8, row.Height - recent.LogicalToDeviceUnits(4));
        foreach (string picture in line.Pictures)
        {
            SignIcons.Draw(g, picture, new Rectangle(x, row.Top + (row.Height - size) / 2, size, size), line.LeftHand);
            x += size + recent.LogicalToDeviceUnits(2);
        }
        if (line.Pictures.Count > 0) x += gap;
        if (line.Hand.Length > 0)
        {
            x = Write(line.Hand, accent, x) + gap;
            x = Write("·", Studio.Muted, x) + gap;
        }
        Write(line.Text, Studio.Body, x);
    }

    // ------------------------------------------------------------------ live state

    internal void OnEngineState(EngineState state, string message) => RefreshState();

    private void Tick()
    {
        var engine = app.Engine;
        if (engine is not null && engine.IsRunning)
        {
            engine.TryCopyPreview(ref previewSeq, preview.UpdateFrame);
            if (engine.TryGetReport(report, ref reportSeq))
            {
                preview.UpdateReport(report);
                ShowActiveSign(report);
            }
        }
        ListHandSigns();
        if (++tick % 15 == 0) RefreshState();
    }

    private void ShowActiveSign(FrameReport? frame)
    {
        var classes = app.Profile.Classes;
        var sign = frame is { HasHand: true, ActiveClass: >= 0 } && frame.ActiveClass < classes.Count
            ? classes[frame.ActiveClass] : null;
        string? picture = sign is null ? null : sign.Ready?.Name ?? SignIcons.Taught;
        if (picture != activePicture)
        {
            activePicture = picture;
            seeing.Padding = picture is null ? Padding.Empty : new Padding(seeing.LogicalToDeviceUnits(36), 0, 0, 0);
            seeing.Invalidate();
        }
        seeing.Text = sign is not null ? $"{sign.Name}  ·  {Describe(sign.Action)}"
            : frame is null ? "" : frame.HasHand ? "I see your hand" : "Show your hand to the camera";
    }

    internal void RefreshState()
    {
        if (IsDisposed) return;
        var engine = app.Engine;
        bool running = engine?.IsRunning == true;
        bool on = host.HandControlOn;
        gestureLibrary.ShowRuntimeStatus(!running ? "Camera off. Practice opens the guide without starting the camera."
            : !on ? "Hand control is off. Turn it on when you are ready."
            : app.GestureStatus, !running || !on);
        handControl.Text = on ? "Pause hand control" : "Turn on hand control";
        handControl.Enabled = engine is not null;
        cameraSwitch.Text = running ? "Turn the camera off" : "Turn the camera on";
        cameraSwitch.Enabled = !busy && !host.Starting;
        string status = host.Starting ? "Turning the camera on…"
            : running ? $"Watching with {engine!.ActiveCameraText()}   ·   hand control {(on ? "on" : "paused")}   ·   Ctrl+Alt+H switches it"
            : host.ProblemText.Length > 0 ? host.ProblemText
            : "The camera is off.";
        FooterNote.Text = notice.Length > 0 && DateTime.UtcNow < noticeUntil ? notice : app.SettingsWarning ?? status;
        tryHint.Text = on
            ? app.HasSignLocks || app.HasSequenceVolumeReservations
                ? "Hand control is on. Signs that an enabled gesture uses are locked (\U0001F512) in Statics: they work only in that gesture and never also change the sound or press a key."
                : "Hand control is on. Enabled static signs control sound or press keys; enabled dynamic gestures act on the active window. Use Practice to try a sequence."
            : "Hand control is paused: HandGI shows what it sees and changes nothing. Turn it on with the button below, or press Ctrl+Alt+H.";
        if (!running)
        {
            preview.Placeholder = host.Starting ? "Turning the camera on…" : host.ProblemText.Length > 0 ? host.ProblemText : "The camera is off.";
            preview.ClearFrame();
            ShowActiveSign(null);
        }
    }

    private void ShowNotice(string text, int seconds = 8)
    {
        notice = text;
        noticeUntil = DateTime.UtcNow.AddSeconds(seconds);
        if (!IsDisposed) FooterNote.Text = text;
    }

    private void ToggleHandControl()
    {
        host.SetHandControl(!host.HandControlOn, "HandGI window");
        RefreshState();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) timer.Dispose();
        base.Dispose(disposing);
    }
}
