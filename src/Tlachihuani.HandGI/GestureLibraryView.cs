// Tlachihuani — Angela López Mendoza · XAIHT
using Tlachihuani.Tray;

namespace HandGI.App;

/// <summary>A bounded page of native grid cells, rather than a control tree per saved gesture.</summary>
internal sealed class GestureLibraryView : UserControl
{
    private const int PageSize = 50;
    internal static string RightHandClosePresetPath => Path.Combine(AppContext.BaseDirectory, "examples", "alternatives", "CloseActiveWindowRightHand.handgi.json");
    /// <summary>Both hands hold two opposite corners of the active window: move and resize it (the four Hand Frames).</summary>
    internal static string BothHandsPresetPath => Path.Combine(AppContext.BaseDirectory, "examples", "alternatives", "MoveAndResizeWithBothHands.handgi.json");
    private readonly AppController app;
    private readonly GestureLibrary library;
    private readonly TextBox search = new() { Dock = DockStyle.Fill, PlaceholderText = "Find a gesture…",
        BackColor = Studio.Pane, ForeColor = Studio.Text, Font = Studio.Regular,
        BorderStyle = BorderStyle.FixedSingle, AccessibleName = "Find a dynamic gesture" };
    private readonly DataGridView grid = new()
    {
        Dock = DockStyle.Fill, BackgroundColor = Studio.Pane, BorderStyle = BorderStyle.None,
        GridColor = Studio.Hairline, RowHeadersVisible = false, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, AllowUserToResizeRows = false, AllowUserToOrderColumns = false,
        MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None, EnableHeadersVisualStyles = false,
        EditMode = DataGridViewEditMode.EditOnEnter, AccessibleName = "Dynamic gestures",
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
        Margin = Padding.Empty,
    };
    private readonly StudioButton create = new("New gesture", ButtonTone.Primary), edit = new("Edit"), duplicate = new("Duplicate"),
        remove = new("Delete", ButtonTone.Danger), practice = new("Practice");
    private readonly StudioButton previous = new("‹") { Width = 32, AccessibleName = "Previous gestures page" },
        next = new("›") { Width = 32, AccessibleName = "Next gestures page" },
        more = new("⋯") { Width = 36, AccessibleName = "Gesture presets, import and export" };
    private readonly Label pageNumber = Studio.Label("1 / 1", Studio.Small, Studio.Muted);
    private readonly Label feedback = Studio.Label("", Studio.Small, Studio.Muted);
    private readonly Label empty = Studio.Label("Create your first gesture with New gesture.\nChoose a sign for each hand, connect stages, then practice.", Studio.Regular, Studio.Muted);
    private readonly ContextMenuStrip fileMenu = new();
    private readonly ToolStripMenuItem export = new("Export selected gesture…");
    private bool updating, refreshQueued;
    private int page;
    private Guid? desiredSelection;
    private string runtimeStatus = "Dynamic gestures are off. Practice a gesture, switch it On, then turn on hand control to control the active window.";
    private string summary = "";
    private string? operationProblem;

    internal GestureLibraryView(AppController app)
    {
        this.app = app; library = app.GestureLibrary;
        Dock = DockStyle.Fill; Margin = Padding.Empty; BackColor = Studio.Pane;
        AccessibleName = "Dynamics";
        var layout = Studio.Grid([-1], [36, 34, -1, 54]);
        // The frequently used commands stay visible even at the smallest supported window size.
        foreach (var button in new[] { create, edit, duplicate, remove, practice })
        { button.Height = 30; button.Margin = new Padding(0, 0, 6, 0); }
        create.Width = 104; edit.Width = 58; duplicate.Width = 84; remove.Width = 70; practice.Width = 92;
        practice.AccessibleName = "Practice selected gesture";
        layout.Controls.Add(Studio.Actions(create, edit, duplicate, remove, practice), 0, 0);
        var find = Studio.Grid([-1, 8, 38, 58, 38, 42], [-1]);
        search.Margin = new Padding(0, 0, 0, 6);
        find.Controls.Add(search, 0, 0); find.Controls.Add(previous, 2, 0); find.Controls.Add(pageNumber, 3, 0);
        find.Controls.Add(next, 4, 0); find.Controls.Add(more, 5, 0);
        previous.Height = next.Height = more.Height = 27;
        pageNumber.TextAlign = ContentAlignment.MiddleCenter;
        layout.Controls.Add(find, 0, 1);
        grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = Studio.Pane, ForeColor = Studio.Text,
            SelectionBackColor = Studio.Hover, SelectionForeColor = Studio.Text, Font = Studio.Regular };
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = Studio.Chrome, ForeColor = Studio.Muted,
            Font = Studio.Small, SelectionBackColor = Studio.Chrome, Padding = new Padding(0, 3, 0, 3) };
        grid.RowTemplate.Height = 34;
        grid.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Enabled", HeaderText = "On", Width = 42,
            SortMode = DataGridViewColumnSortMode.NotSortable, FlatStyle = FlatStyle.Flat });
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Gesture", HeaderText = "Gesture", ReadOnly = true,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = 95, SortMode = DataGridViewColumnSortMode.NotSortable });
        var action = new DataGridViewComboBoxColumn { Name = "Action", HeaderText = "Action", Width = 156,
            FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
            SortMode = DataGridViewColumnSortMode.NotSortable };
        foreach (var value in GestureLibrary.Actions) action.Items.Add(GestureLibrary.Describe(value));
        grid.Columns.Add(action);
        grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Stages", HeaderText = "Stages", Width = 52,
            ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        var list = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        list.Controls.Add(grid); list.Controls.Add(empty);
        empty.TextAlign = ContentAlignment.MiddleCenter; empty.AutoEllipsis = false;
        layout.Controls.Add(list, 0, 2);
        feedback.AutoEllipsis = false;
        UiTrace.Ignore(feedback); // Live recognition status is not a settings edit.
        layout.Controls.Add(feedback, 0, 3);
        Controls.Add(layout);
        fileMenu.Items.Add("Add preset · Close with right hand", null, (_, _) => Run(() => Select(library.Import(RightHandClosePresetPath))));
        fileMenu.Items.Add("Add preset · Move and resize with both hands", null, (_, _) => Run(() => Select(library.Import(BothHandsPresetPath))));
        fileMenu.Items.Add(new ToolStripSeparator());
        fileMenu.Items.Add("Import gesture…", null, (_, _) => Import());
        fileMenu.Items.Add(export);
        export.Click += (_, _) => Export();
        more.Click += (_, _) => { export.Enabled = SelectedId is not null; fileMenu.Show(more, new Point(0, more.Height)); };
        search.TextChanged += (_, _) => { page = 0; RefreshRows(); };
        previous.Click += (_, _) => { page--; RefreshRows(); };
        next.Click += (_, _) => { page++; RefreshRows(); };
        create.Click += (_, _) => Create(); edit.Click += (_, _) => Edit();
        duplicate.Click += (_, _) => Run(() => { if (SelectedId is Guid id) Select(library.Duplicate(id).Id); });
        remove.Click += (_, _) => Delete();
        practice.Click += (_, _) => Run(() => { if (SelectedId is Guid id) app.ShowGesturePractice(FindForm() ?? (IWin32Window)this, id); });
        grid.SelectionChanged += (_, _) => UpdateCommands();
        grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex is 1 or 3) Edit(); };
        grid.CurrentCellDirtyStateChanged += (_, _) => { if (!updating && grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        grid.CellValueChanged += (_, e) => SaveCell(e.RowIndex, e.ColumnIndex);
        grid.DataError += (_, e) => { e.ThrowException = false; ShowProblem("Choose an action from the list."); };
        library.Changed += OnLibraryChanged;
        HandleCreated += (_, _) => RefreshRows();
        Load += (_, _) =>
        {
            grid.RowTemplate.Height = LogicalToDeviceUnits(34);
            grid.Columns[0].Width = LogicalToDeviceUnits(42);
            grid.Columns[2].Width = LogicalToDeviceUnits(156);
            grid.Columns[3].Width = LogicalToDeviceUnits(52);
            RefreshRows();
        };
        RefreshRows();
    }

    /// <summary>The height that still shows the commands, the search, one gesture in full and the status lines.</summary>
    internal int SmallestHeight => LogicalToDeviceUnits(36 + 34 + 54) + grid.ColumnHeadersHeight + grid.RowTemplate.Height + 2;

    private Guid? SelectedId => grid.CurrentRow?.Tag is Guid id ? id : null;

    private void OnLibraryChanged()
    {
        if (IsDisposed || !IsHandleCreated || refreshQueued) return;
        refreshQueued = true;
        BeginInvoke(() => { refreshQueued = false; if (!IsDisposed) RefreshRows(); });
    }

    private void RefreshRows()
    {
        if (IsDisposed) return;
        Guid? selected = desiredSelection ?? SelectedId;
        var all = library.Summaries;
        string text = search.Text.Trim();
        var matching = all.Where(item => item.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
            || GestureLibrary.Describe(item.Action).Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        int pages = Math.Max(1, (matching.Length + PageSize - 1) / PageSize);
        if (desiredSelection is Guid desired)
        {
            int selectedIndex = Array.FindIndex(matching, item => item.Id == desired);
            if (selectedIndex >= 0) page = selectedIndex / PageSize;
        }
        page = Math.Clamp(page, 0, pages - 1);
        updating = true;
        grid.SuspendLayout(); grid.Rows.Clear();
        foreach (var item in matching.Skip(page * PageSize).Take(PageSize))
        {
            int index = grid.Rows.Add(item.Enabled, item.Name, GestureLibrary.Describe(item.Action), item.StageCount);
            grid.Rows[index].Tag = item.Id;
            grid.Rows[index].Cells[1].ToolTipText = item.Name;
            grid.Rows[index].Cells[0].ToolTipText = item.Enabled ? "On · This gesture can trigger its action" : "Off · This gesture will not trigger an action";
            grid.Rows[index].Height = LogicalToDeviceUnits(34);
        }
        foreach (DataGridViewRow row in grid.Rows)
            if (row.Tag is Guid id && id == selected) { grid.CurrentCell = row.Cells[1]; break; }
        grid.ResumeLayout(); updating = false; desiredSelection = null;
        pageNumber.Text = $"{page + 1} / {pages}";
        previous.Enabled = page > 0; next.Enabled = page + 1 < pages;
        create.Enabled = all.Count < GestureLibrary.MaximumGestures;
        empty.Visible = matching.Length == 0;
        empty.Text = all.Count == 0 ? "Create your first gesture with New gesture.\nChoose a sign for each hand, connect stages, then practice." : "No gestures match this search.";
        if (empty.Visible) empty.BringToFront();
        operationProblem = null;
        summary = $"{all.Count:N0} / 1,000 gestures · {all.Count(item => item.Enabled):N0} on";
        RenderStatus();
        UpdateCommands();
    }

    private void UpdateCommands()
    {
        bool selected = SelectedId is not null;
        edit.Enabled = remove.Enabled = practice.Enabled = selected;
        duplicate.Enabled = selected && create.Enabled;
    }

    private void Select(Guid id)
    { desiredSelection = id; search.Clear(); RefreshRows(); }

    private void Create()
    {
        Run(() =>
        {
            var item = new GestureDefinition { Name = library.AvailableName("New gesture") };
            using var paused = app.SuspendGestureActions();
            using var dialog = new MoveWindowForm(library, item);
            if (dialog.ShowDialog(FindForm()) == DialogResult.OK) Select(item.Id);
        });
    }

    private void Edit()
    {
        if (SelectedId is not Guid id || library.Get(id) is not { } item) return;
        Run(() =>
        {
            using var paused = app.SuspendGestureActions();
            using var dialog = new MoveWindowForm(library, item);
            if (dialog.ShowDialog(FindForm()) == DialogResult.OK) Select(id);
        });
    }

    private void Delete()
    {
        if (SelectedId is not Guid id || library.Get(id) is not { } item) return;
        using var paused = app.SuspendGestureActions();
        if (MessageBox.Show(FindForm(), $"Delete “{item.Name}” and its sequence?", "Delete gesture",
            MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.OK)
            Run(() => library.Remove(id));
    }

    private void SaveCell(int rowIndex, int columnIndex)
    {
        if (updating || rowIndex < 0 || rowIndex >= grid.Rows.Count || grid.Rows[rowIndex].Tag is not Guid id) return;
        Run(() =>
        {
            if (columnIndex == 0) library.SetEnabled(id, grid.Rows[rowIndex].Cells[0].Value is true);
            else if (columnIndex == 2)
            {
                string? label = grid.Rows[rowIndex].Cells[2].Value as string;
                var action = GestureLibrary.Actions.First(value => GestureLibrary.Describe(value) == label);
                library.SetAction(id, action);
            }
        });
    }

    private void Import()
    {
        using var paused = app.SuspendGestureActions();
        using var dialog = new OpenFileDialog { Title = "Import a HandGI gesture", Filter = "HandGI gesture (*.handgi.json)|*.handgi.json|JSON files (*.json)|*.json", CheckFileExists = true, Multiselect = false };
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK) Run(() => Select(library.Import(dialog.FileName)));
    }

    private void Export()
    {
        if (SelectedId is not Guid id || library.Get(id) is not { } item) return;
        using var paused = app.SuspendGestureActions();
        string name = string.Concat(item.Name.Select(character => Path.GetInvalidFileNameChars().Contains(character) ? '_' : character));
        using var dialog = new SaveFileDialog { Title = "Export HandGI gesture", Filter = "HandGI gesture (*.handgi.json)|*.handgi.json", FileName = name + ".handgi.json", AddExtension = true, DefaultExt = "handgi.json", OverwritePrompt = true };
        if (dialog.ShowDialog(FindForm()) == DialogResult.OK)
            Run(() => { library.Export(id, dialog.FileName); feedback.Text = "Gesture exported. Imported copies always start off."; });
    }

    private void Run(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            // Restoring the row is deferred until a checkbox/drop-down has finished its edit.
            string message = error.Message;
            if (IsHandleCreated) BeginInvoke(() => { if (!IsDisposed) { RefreshRows(); ShowProblem(message); } });
            else ShowProblem(message);
        }
    }

    internal void ShowRuntimeStatus(string status, bool paused)
    {
        string next = (paused ? "Paused · " : "") + status;
        if (runtimeStatus == next) return;
        runtimeStatus = next; RenderStatus();
    }

    private void RenderStatus()
    {
        feedback.ForeColor = operationProblem is null ? Studio.Muted : Studio.Danger;
        feedback.Text = operationProblem ?? library.LastLoadProblem ?? summary + "\n" + runtimeStatus;
    }

    private void ShowProblem(string message) { operationProblem = message; RenderStatus(); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { library.Changed -= OnLibraryChanged; fileMenu.Dispose(); }
        base.Dispose(disposing);
    }
}
