using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MircroServer;

/// <summary>The source list stores these values in TStringList.Objects[].</summary>
public enum SharedResourceKind : byte
{
    Omitted = 0,
    Wzl = 1,
    Wav = 2,
    Map = 3,
    Other = 255
}

/// <summary>A path plus its original ShareUtils category code.</summary>
public sealed record SharedResourceFile(string FileName, byte KindCode);

/// <summary>Values displayed in the Pak tab's four columns.</summary>
public sealed record PakPasswordRow(
    string FileName,
    string CipherPassword,
    string PlainPassword,
    bool PasswordValid);

internal sealed record PakGridItem(int SourceIndex, int Ordinal, PakPasswordRow Value);
internal readonly record struct FileGridSelection(int SourceIndex, int ColumnIndex);

public sealed record PakPasswordImportResult(bool Changed, IReadOnlyList<PakPasswordRow> Rows);

/// <summary>
/// Host boundary for the shared file index and Pak password persistence. The host owns
/// populating both snapshots. Import must retain the source's basename matching and
/// password validation; save owns the legacy encryption and pak.txt formatting helpers.
/// </summary>
public interface IFileListHost
{
    IReadOnlyList<SharedResourceFile> GetSharedFiles();
    IReadOnlyList<PakPasswordRow> GetPakPasswordRows();
    PakPasswordImportResult ImportPakPasswords(string fileName, IReadOnlyList<PakPasswordRow> currentRows);
    void SavePakPasswords(IReadOnlyList<PakPasswordRow> rows);
}

public sealed record FileListRow(int Ordinal, string FileName, int SourceIndex);

public sealed record GenericFileFilterResult(SharedResourceKind TargetKind, IReadOnlyList<FileListRow> Rows);

/// <summary>Pure list categorization/filtering helpers, including the legacy DFM Tag wiring.</summary>
public static class FileListRules
{
    public static SharedResourceKind? KindForCode(byte code) => code switch
    {
        0 => null,
        1 => SharedResourceKind.Wzl,
        2 => SharedResourceKind.Wav,
        3 => SharedResourceKind.Map,
        _ => SharedResourceKind.Other
    };

    public static IReadOnlyList<FileListRow> BuildRows(IReadOnlyList<SharedResourceFile> files, SharedResourceKind kind)
    {
        ArgumentNullException.ThrowIfNull(files);
        var rows = new List<FileListRow>();
        for (int i = 0; i < files.Count; i++)
        {
            if (KindForCode(files[i].KindCode) == kind)
                rows.Add(new FileListRow(rows.Count + 1, files[i].FileName, i));
        }
        return rows;
    }

    /// <summary>
    /// Common Delphi edtWzlFilterChange handler uses tags 0..3 for Wzl/Map/Wav/Other.
    /// The DFM assigns Wzl=0, Map=2, Wav=3, Other=4, so Map filters Wav, Wav filters
    /// Other, and Other's tag falls through without filtering. Keep this until the
    /// deployed Delphi DFM is intentionally corrected.
    /// </summary>
    public static SharedResourceKind? GenericFilterTarget(int componentTag) => componentTag switch
    {
        0 => SharedResourceKind.Wzl,
        1 => SharedResourceKind.Map,
        2 => SharedResourceKind.Wav,
        3 => SharedResourceKind.Other,
        _ => null
    };

    public static IReadOnlyList<FileListRow> FilterRows(
        IReadOnlyList<SharedResourceFile> files,
        SharedResourceKind kind,
        string? filterText,
        bool fileNameOnly)
    {
        IReadOnlyList<FileListRow> rows = BuildRows(files, kind);
        string filter = (filterText ?? string.Empty).ToLower(CultureInfo.CurrentCulture);
        if (filter.Length == 0) return rows;

        return rows.Where(row =>
        {
            string name = fileNameOnly ? GetFileName(row.FileName) : row.FileName;
            return name.ToLower(CultureInfo.CurrentCulture).Contains(filter, StringComparison.Ordinal);
        }).ToArray();
    }

    public static string GetFileName(string path)
    {
        int separator = Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\'));
        return separator < 0 ? path : path[(separator + 1)..];
    }

    public static IReadOnlyList<PakPasswordRow> SortPakRows(IEnumerable<PakPasswordRow> rows) =>
        rows.OrderBy(row => row.FileName, StringComparer.CurrentCultureIgnoreCase).ToArray();

    public static bool MatchesPakFilter(PakPasswordRow row, string? filterText, bool fileNameOnly)
    {
        string filter = (filterText ?? string.Empty).ToLower(CultureInfo.CurrentCulture);
        if (filter.Length == 0) return true;
        string value = fileNameOnly ? GetFileName(row.FileName) : row.FileName;
        return value.ToLower(CultureInfo.CurrentCulture).Contains(filter, StringComparison.Ordinal);
    }

    public static bool MatchesPakIncrementalSearch(string fileName, string searchText)
    {
        string baseName = GetFileName(fileName);
        string noExtension = Path.GetFileNameWithoutExtension(baseName).ToLower(CultureInfo.CurrentCulture);
        return noExtension.Contains(searchText, StringComparison.Ordinal);
    }
}

/// <summary>
/// WinForms projection of the recovered uFrmFileList form. The first four tabs show
/// categorized shared resources; Pak shows the cached password records and filename filter.
/// </summary>
public sealed class TFrmFileList : Form
{
    private readonly IFileListHost _host;
    private readonly TabControl _pages;
    private readonly Dictionary<SharedResourceKind, DataGridView> _fileGrids = new();
    private readonly Dictionary<SharedResourceKind, TextBox> _fileFilters = new();
    private readonly Dictionary<SharedResourceKind, CheckBox> _fileNameOnly = new();
    private readonly Dictionary<SharedResourceKind, Label> _countLabels = new();
    private readonly Dictionary<SharedResourceKind, FileGridSelection?> _fileSelections = new();
    private DataGridView _pakGrid = null!;
    private TextBox _pakFilter = null!;
    private CheckBox _pakFileNameOnly = null!;
    private Button _savePak = null!;
    private Button _loadPakPasswords = null!;
    private Label _pakCount = null!;
    private readonly IReadOnlyList<SharedResourceFile> _files;
    private List<PakPasswordRow> _pakRows;
    private bool _pakSortDescending;
    private int _pakSortColumn = 1;
    private string? _selectedPakFileName;
    private int _selectedPakColumn;
    private bool _loadingFileRows;
    private bool _loadingPak;

    public TFrmFileList(IFileListHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _files = host.GetSharedFiles().ToArray();
        _pakRows = FileListRules.SortPakRows(host.GetPakPasswordRows()).ToList();

        Text = "文件列表";
        ClientSize = new Size(724, 466);
        MinimumSize = new Size(740, 505);
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        StartPosition = FormStartPosition.CenterParent;

        _pages = new TabControl { Name = "pgMain", Dock = DockStyle.Fill };
        Controls.Add(_pages);

        AddFilePage(SharedResourceKind.Wzl, "Wzl", 0, 0);
        AddPakPage();
        AddFilePage(SharedResourceKind.Map, "Map", 2, 1);
        AddFilePage(SharedResourceKind.Wav, "Wav", 3, 2);
        AddFilePage(SharedResourceKind.Other, "其它", 4, 3);

        var bottom = new Panel { Name = "pnlBottom", Dock = DockStyle.Bottom, Height = 29 };
        Controls.Add(bottom);
        bottom.BringToFront();
        bottom.Controls.Add(new Label
        {
            Text = "修改Pak密码时，若不修改则保持原状。保存后使用动态加密，变化随机。",
            ForeColor = Color.Blue,
            Location = new Point(1, 9),
            Size = new Size(432, 13),
            AutoEllipsis = true
        });
        var close = new Button
        {
            Name = "btnClose",
            Text = "关闭",
            DialogResult = DialogResult.OK,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(636, 3),
            Size = new Size(75, 25)
        };
        bottom.Controls.Add(close);
        _savePak = new Button
        {
            Name = "btnSave",
            Text = "保存",
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(555, 2),
            Size = new Size(75, 25),
            Enabled = false,
            Visible = false
        };
        _savePak.Click += SavePakOnClick;
        bottom.Controls.Add(_savePak);
        _loadPakPasswords = new Button
        {
            Name = "btnLoadPassword",
            Text = "载入pak密码",
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(480, 3),
            Size = new Size(89, 25),
            Visible = false
        };
        _loadPakPasswords.Click += LoadPakPasswordsOnClick;
        bottom.Controls.Add(_loadPakPasswords);

        _pages.SelectedIndexChanged += (_, _) => UpdatePakActionsVisibility();
        // Source FormCreate overrides the DFM's ActivePage=Pak to Wzl.
        _pages.SelectedIndex = 0;
        UpdatePakActionsVisibility();
        AcceptButton = close;
    }

    public static DialogResult Show(IWin32Window? owner, IFileListHost host)
    {
        using var form = new TFrmFileList(host);
        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }

    public DataGridView GetFileGrid(SharedResourceKind kind) => _fileGrids[kind];
    public TextBox GetFilterBox(SharedResourceKind kind) => _fileFilters[kind];
    public CheckBox GetFileNameOnlyCheckBox(SharedResourceKind kind) => _fileNameOnly[kind];
    public DataGridView PakGrid => _pakGrid;
    public TextBox PakFilter => _pakFilter;
    public CheckBox PakFileNameOnly => _pakFileNameOnly;
    public Button SavePakButton => _savePak;
    public Button LoadPakPasswordsButton => _loadPakPasswords;
    public TabControl Pages => _pages;
    public int PakSortColumn => _pakSortColumn;
    public bool PakSortDescending => _pakSortDescending;

    private void AddFilePage(SharedResourceKind kind, string caption, int filterTag, int fileNameTag)
    {
        var page = new TabPage(caption) { Name = $"ts{kind}", Padding = new Padding(4) };
        var grid = CreateGrid($"vst{kind}", pak: false);
        grid.Columns.Add("ordinal", "序号");
        grid.Columns[0].Width = 60;
        grid.Columns.Add("fileName", "文件名");
        grid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        grid.DataSource = null;
        _fileGrids[kind] = grid;
        IReadOnlyList<FileListRow> rows = FileListRules.BuildRows(_files, kind);
        _fileSelections[kind] = null;
        grid.SelectionChanged += (_, _) => TrackFileGridSelection(kind, grid);
        grid.CurrentCellChanged += (_, _) => TrackFileGridSelection(kind, grid);
        SetFileGridRows(grid, rows);

        var search = new Panel { Name = $"pnl{kind}Search", Dock = DockStyle.Bottom, Height = 30 };
        var count = new Label { Name = $"lbl{kind}Count", Text = $"文件数量: {rows.Count}", Location = new Point(0, 11), AutoSize = true };
        search.Controls.Add(count);
        _countLabels[kind] = count;
        search.Controls.Add(new Label { Text = "搜索文件名", Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(324, 11), AutoSize = true });
        var filter = new TextBox
        {
            Name = $"edt{kind}Filter",
            Tag = filterTag,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(380, 7),
            Size = new Size(222, 21)
        };
        filter.TextChanged += GenericFilterOnTextChanged;
        filter.KeyDown += GenericFilterOnKeyDown;
        search.Controls.Add(filter);
        _fileFilters[kind] = filter;

        var fileNameOnly = new CheckBox
        {
            Name = $"chk{kind}FileNameOnly",
            Text = "只匹配文件名",
            Checked = true,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Location = new Point(614, 9),
            Size = new Size(90, 17),
            AutoSize = false
        };
        // Checkboxes do not have OnClick handlers in the recovered DFM. They only
        // influence the next TextChanged event, so preserve that interaction.
        search.Controls.Add(fileNameOnly);
        _fileNameOnly[kind] = fileNameOnly;

        page.Controls.Add(grid);
        page.Controls.Add(search);
        _pages.TabPages.Add(page);
    }

    private void AddPakPage()
    {
        var page = new TabPage("Pak") { Name = "tsPak", Padding = new Padding(4) };
        _pakGrid = CreateGrid("vstPak", pak: true);
        _pakGrid.Columns.Add("ordinal", "序号");
        _pakGrid.Columns[0].Width = 60;
        _pakGrid.Columns.Add("fileName", "文件名");
        _pakGrid.Columns[1].Width = 324;
        _pakGrid.Columns.Add("cipherPassword", "加密密码");
        _pakGrid.Columns[2].Width = 200;
        _pakGrid.Columns.Add("plainPassword", "明文密码");
        _pakGrid.Columns[3].Width = 120;
        _pakGrid.Columns[3].ReadOnly = false;
        _pakGrid.EditMode = DataGridViewEditMode.EditOnEnter;
        _pakGrid.ColumnHeaderMouseClick += PakGridOnColumnHeaderMouseClick;
        _pakGrid.SelectionChanged += (_, _) => TrackPakGridSelection();
        _pakGrid.CurrentCellChanged += (_, _) => TrackPakGridSelection();
        _pakGrid.CellValueChanged += (_, e) =>
        {
            if (!_loadingPak && e.RowIndex >= 0 && e.ColumnIndex == 3)
            {
                UpdatePakRowFromGrid(e.RowIndex);
                _savePak.Enabled = true;
            }
        };
        _pakGrid.CellEndEdit += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == 3)
            {
                UpdatePakRowFromGrid(e.RowIndex);
                _savePak.Enabled = true;
            }
        };

        var search = new Panel { Name = "pnlPakSearch", Dock = DockStyle.Bottom, Height = 30 };
        search.Controls.Add(new Label { Text = "搜索文件名", Anchor = AnchorStyles.Top | AnchorStyles.Right, Location = new Point(324, 11), AutoSize = true });
        _pakFilter = new TextBox { Name = "edtPakFilter", Location = new Point(380, 7), Size = new Size(222, 21), Anchor = AnchorStyles.Top | AnchorStyles.Right };
        _pakFilter.TextChanged += (_, _) => ApplyPakFilter();
        _pakFilter.KeyDown += GenericFilterOnKeyDown;
        search.Controls.Add(_pakFilter);
        _pakFileNameOnly = new CheckBox
        {
            Name = "chkPakFileNameOnly",
            Text = "只匹配文件名",
            Checked = true,
            Location = new Point(614, 9),
            Size = new Size(90, 17),
            AutoSize = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        search.Controls.Add(_pakFileNameOnly);
        _pakCount = new Label { Name = "lblPakCount", Text = $"文件数量: {_pakRows.Count}", Location = new Point(0, 11), AutoSize = true };
        search.Controls.Add(_pakCount);

        page.Controls.Add(_pakGrid);
        page.Controls.Add(search);
        _pages.TabPages.Insert(1, page);
        SetPakRows(_pakRows);
    }

    private static DataGridView CreateGrid(string name, bool pak)
    {
        var grid = new DataGridView
        {
            Name = name,
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle,
            ColumnHeadersHeight = 24,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            RowHeadersVisible = false,
            ReadOnly = !pak,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            GridColor = Color.FromArgb(159, 158, 243),
            RowTemplate = { Height = 22 }
        };
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 250, 250);
        return grid;
    }

    private void SetFileGridRows(DataGridView grid, IReadOnlyList<FileListRow> rows)
    {
        SharedResourceKind kind = _fileGrids.First(pair => ReferenceEquals(pair.Value, grid)).Key;
        FileGridSelection? selection = _fileSelections[kind];
        _loadingFileRows = true;
        grid.SuspendLayout();
        try
        {
            grid.Rows.Clear();
            grid.ClearSelection();
            grid.CurrentCell = null;
            foreach (FileListRow row in rows)
            {
                int index = grid.Rows.Add(row.Ordinal.ToString(CultureInfo.CurrentCulture), row.FileName);
                grid.Rows[index].Tag = row;
                if (selection is { } selected && row.SourceIndex == selected.SourceIndex)
                {
                    DataGridViewRow gridRow = grid.Rows[index];
                    gridRow.Selected = true;
                    grid.CurrentCell = gridRow.Cells[Math.Clamp(selected.ColumnIndex, 0, grid.Columns.Count - 1)];
                }
            }
        }
        finally
        {
            grid.ResumeLayout();
            _loadingFileRows = false;
        }
    }

    private void TrackFileGridSelection(SharedResourceKind kind, DataGridView grid)
    {
        if (_loadingFileRows) return;
        DataGridViewRow? selected = grid.CurrentRow is { Selected: true } current
            ? current
            : grid.SelectedRows.Count > 0 ? grid.SelectedRows[0] : null;
        _fileSelections[kind] = selected?.Tag is FileListRow row
            ? new FileGridSelection(row.SourceIndex, grid.CurrentCell?.ColumnIndex ?? 0)
            : null;
    }

    private void SetPakRows(IReadOnlyList<PakPasswordRow> rows)
    {
        _loadingPak = true;
        _pakGrid.SuspendLayout();
        try
        {
            _pakGrid.Rows.Clear();
            _pakGrid.ClearSelection();
            _pakGrid.CurrentCell = null;
            for (int sourceIndex = 0; sourceIndex < rows.Count; sourceIndex++)
            {
                PakPasswordRow row = rows[sourceIndex];
                int index = _pakGrid.Rows.Add("", row.FileName, row.CipherPassword, row.PlainPassword);
                DataGridViewRow gridRow = _pakGrid.Rows[index];
                gridRow.Tag = new PakGridItem(sourceIndex, sourceIndex + 1, row);
                gridRow.Cells[0].Value = (index + 1).ToString(CultureInfo.CurrentCulture);
                if (!row.PasswordValid) gridRow.DefaultCellStyle.ForeColor = Color.Red;
                if (string.Equals(row.FileName, _selectedPakFileName, StringComparison.Ordinal))
                {
                    gridRow.Selected = true;
                    _pakGrid.CurrentCell = gridRow.Cells[Math.Clamp(_selectedPakColumn, 0, _pakGrid.Columns.Count - 1)];
                }
            }
        }
        finally
        {
            _pakGrid.ResumeLayout();
            _loadingPak = false;
        }
        UpdatePakCount();
    }

    private void TrackPakGridSelection()
    {
        if (_loadingPak) return;
        DataGridViewRow? selected = _pakGrid.CurrentRow is { Selected: true } current
            ? current
            : _pakGrid.SelectedRows.Count > 0 ? _pakGrid.SelectedRows[0] : null;
        if (selected?.Tag is PakGridItem item)
        {
            _selectedPakFileName = item.Value.FileName;
            _selectedPakColumn = _pakGrid.CurrentCell?.ColumnIndex ?? 0;
        }
        else if (_selectedPakFileName is not null &&
                 _pakGrid.Rows.Cast<DataGridViewRow>().Any(row =>
                     row.Tag is PakGridItem item && string.Equals(item.Value.FileName, _selectedPakFileName, StringComparison.Ordinal)))
        {
            _selectedPakFileName = null;
            _selectedPakColumn = 0;
        }
    }

    private void GenericFilterOnTextChanged(object? sender, EventArgs e)
    {
        if (sender is not TextBox edit || edit.Tag is not int tag) return;
        SharedResourceKind? target = FileListRules.GenericFilterTarget(tag);
        if (target is null) return;

        bool fileNameOnly = _fileNameOnly[target.Value].Checked;
        IReadOnlyList<FileListRow> rows = FileListRules.FilterRows(_files, target.Value, edit.Text, fileNameOnly);
        SetFileGridRows(_fileGrids[target.Value], rows);
    }

    private void ApplyPakFilter()
    {
        // Filter visibility only; the underlying VirtualStringTree retains hidden nodes.
        TrackPakGridSelection();
        _loadingPak = true;
        _pakGrid.SuspendLayout();
        try
        {
            _pakGrid.Rows.Clear();
            _pakGrid.ClearSelection();
            _pakGrid.CurrentCell = null;
            for (int sourceIndex = 0; sourceIndex < _pakRows.Count; sourceIndex++)
            {
                PakPasswordRow row = _pakRows[sourceIndex];
                if (!FileListRules.MatchesPakFilter(row, _pakFilter.Text, _pakFileNameOnly.Checked)) continue;
                int index = _pakGrid.Rows.Add("", row.FileName, row.CipherPassword, row.PlainPassword);
                DataGridViewRow gridRow = _pakGrid.Rows[index];
                gridRow.Tag = new PakGridItem(sourceIndex, sourceIndex + 1, row);
                gridRow.Cells[0].Value = (sourceIndex + 1).ToString(CultureInfo.CurrentCulture);
                if (!row.PasswordValid) gridRow.DefaultCellStyle.ForeColor = Color.Red;
                if (string.Equals(row.FileName, _selectedPakFileName, StringComparison.Ordinal))
                {
                    gridRow.Selected = true;
                    _pakGrid.CurrentCell = gridRow.Cells[Math.Clamp(_selectedPakColumn, 0, _pakGrid.Columns.Count - 1)];
                }
            }
        }
        finally
        {
            _pakGrid.ResumeLayout();
            _loadingPak = false;
        }
        UpdatePakCount();
    }

    private void GenericFilterOnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode != Keys.Escape || sender is not TextBox edit) return;
        edit.Clear();
        e.SuppressKeyPress = true;
    }

    private void UpdatePakActionsVisibility()
    {
        bool pak = _pages.SelectedTab?.Name == "tsPak";
        _savePak.Visible = pak;
        _loadPakPasswords.Visible = pak;
    }

    private void UpdatePakCount()
    {
        if (_pakCount is not null) _pakCount.Text = $"文件数量: {_pakRows.Count}";
    }

    private void SavePakOnClick(object? sender, EventArgs e)
        => SavePakChanges();

    /// <summary>Apply the Pak password edits and update the shared password store.</summary>
    public void SavePakChanges()
    {
        _pakGrid.EndEdit();
        foreach (DataGridViewRow row in _pakGrid.Rows)
            if (row.Tag is PakGridItem item) UpdatePakRowFromGrid(row.Index);
        _host.SavePakPasswords(_pakRows);
        _savePak.Enabled = false;
        // Delphi updates the existing virtual tree in place. The grid already
        // contains the edited values, so preserve its filter and selection.
        _pakGrid.Invalidate();
    }

    private void LoadPakPasswordsOnClick(object? sender, EventArgs e)
    {
        if (_pakGrid.Rows.Count == 0) return;
        using var dialog = new OpenFileDialog
        {
            Title = "选择登录器配置器下的 【pak.txt】 文件",
            Filter = "文本文件(*.txt)|*.txt"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        PakPasswordImportResult result = _host.ImportPakPasswords(dialog.FileName, _pakRows);
        SetPakRows(FileListRules.SortPakRows(result.Rows));
        if (result.Changed) _savePak.Enabled = true;
    }

    private void UpdatePakRowFromGrid(int gridRowIndex)
    {
        if (gridRowIndex < 0 || gridRowIndex >= _pakGrid.Rows.Count ||
            _pakGrid.Rows[gridRowIndex].Tag is not PakGridItem item ||
            item.SourceIndex < 0 || item.SourceIndex >= _pakRows.Count) return;
        DataGridViewRow gridRow = _pakGrid.Rows[gridRowIndex];
        PakPasswordRow old = _pakRows[item.SourceIndex];
        _pakRows[item.SourceIndex] = old with
        {
            CipherPassword = Convert.ToString(gridRow.Cells[2].Value) ?? string.Empty,
            PlainPassword = Convert.ToString(gridRow.Cells[3].Value) ?? string.Empty
        };
        gridRow.Tag = item with { Value = _pakRows[item.SourceIndex] };
    }

    private void PakGridOnColumnHeaderMouseClick(object? sender, DataGridViewCellMouseEventArgs e)
    {
        ApplyPakHeaderClick(e.ColumnIndex, e.Button, ModifierKeys);
    }

    /// <summary>Reproduces the Delphi header state transition; only column 1 has a comparator.</summary>
    public void ApplyPakHeaderClick(int columnIndex, MouseButtons button, Keys modifiers)
    {
        if (button != MouseButtons.Left) return;
        if (modifiers != Keys.Shift)
        {
            // The source clears its sort column unless Shift alone was held; existing
            // order stays in place when sorting is disabled.
            _pakSortColumn = -1;
            return;
        }

        if (_pakSortColumn == -1 || _pakSortColumn != columnIndex)
        {
            _pakSortColumn = columnIndex;
            _pakSortDescending = false;
        }
        else
        {
            _pakSortDescending = !_pakSortDescending;
        }

        // Delphi's compare callback only assigns Result for column 1. Other
        // columns still update the header state but leave row order untouched.
        if (_pakSortColumn == 1)
            _pakRows = _pakSortDescending
                ? _pakRows.OrderByDescending(row => row.FileName, StringComparer.CurrentCultureIgnoreCase).ToList()
                : _pakRows.OrderBy(row => row.FileName, StringComparer.CurrentCultureIgnoreCase).ToList();
        ApplyPakFilter();
    }
}
