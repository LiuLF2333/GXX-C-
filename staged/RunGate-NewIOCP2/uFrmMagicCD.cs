using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>One skill row read from the Paradox Magic.DB table.</summary>
public sealed record MagicDatabaseRow(int MagicId, string Description, string Name);

/// <summary>One skill cooldown shown by the editor. Cooldown values are milliseconds.</summary>
public sealed record MagicCooldownRow(ushort MagicId, string Name, uint CooldownMilliseconds);

/// <summary>The message settings edited above the cooldown table.</summary>
public sealed record MagicCooldownSettings(
    int MessageType,
    string MessageText,
    int ForegroundColor,
    int BackgroundColor,
    int ShowX,
    int ShowY)
{
    public static MagicCooldownSettings Default { get; } =
        new(0, "技能尚未冷确，请等待%time秒", 255, 0x38, 30, 40);
}

/// <summary>
/// Host boundary for GateShare globals, ParadoxDataSet, and INI persistence.
/// ReplaceCooldowns must replace the shared list under its lock, then persist it
/// in the same way as TMagicIntervalList.SaveToFile.
/// </summary>
public interface IMagicCooldownHost
{
    string ExecutablePath { get; }
    bool FileExists(string path);
    MagicCooldownSettings ReadSettings();
    IReadOnlyList<MagicDatabaseRow> ReadMagicDatabase(string path);
    IReadOnlyList<MagicCooldownRow> ReadCooldowns();
    void SaveSettings(MagicCooldownSettings settings);
    void ReplaceCooldowns(IReadOnlyList<MagicCooldownRow> cooldowns);
    string? ChooseMagicDatabase(string initialFileName, string title, string filter);
    void ShowInformation(string message, string title);
}

/// <summary>Behavioral rules ported from uFrmMagicCD.pas and independent of WinForms.</summary>
public static class MagicCooldownRules
{
    private static readonly HashSet<string> ExcludedDescriptions = new(StringComparer.OrdinalIgnoreCase)
    {
        "英雄", "静之", "怒之"
    };

    public static IReadOnlyList<MagicCooldownRow> BuildRows(
        IEnumerable<MagicDatabaseRow> databaseRows,
        IEnumerable<MagicCooldownRow> cooldowns)
    {
        ArgumentNullException.ThrowIfNull(databaseRows);
        ArgumentNullException.ThrowIfNull(cooldowns);

        var cooldownById = new Dictionary<ushort, uint>();
        foreach (MagicCooldownRow cooldown in cooldowns)
            cooldownById.TryAdd(cooldown.MagicId, cooldown.CooldownMilliseconds);

        var seen = new HashSet<int>();
        var result = new List<MagicCooldownRow>();
        foreach (MagicDatabaseRow row in databaseRows)
        {
            if (row.MagicId <= 0 || ExcludedDescriptions.Contains(row.Description))
                continue;

            // TMagicData stores a Word; Delphi's unchecked assignment narrows the DB integer.
            if (!seen.Add(row.MagicId))
                continue;

            ushort id = unchecked((ushort)row.MagicId);

            result.Add(new MagicCooldownRow(id, row.Name,
                cooldownById.TryGetValue(id, out uint interval) ? interval : 0));
        }
        return result;
    }

    public static IReadOnlyList<MagicCooldownRow> ForSave(IEnumerable<MagicCooldownRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows.OrderBy(row => row.MagicId).ToArray();
    }

    /// <summary>Search from row zero, matching Delphi Pos (case-sensitive substring).</summary>
    public static int FindFirst(IReadOnlyList<MagicCooldownRow> rows, string searchText)
    {
        ArgumentNullException.ThrowIfNull(rows);
        for (int i = 0; i < rows.Count; i++)
            if (rows[i].Name.Contains(searchText, StringComparison.Ordinal)) return i;
        return -1;
    }

    /// <summary>Search strictly after the focused row; the source does not wrap at the end.</summary>
    public static int FindNext(IReadOnlyList<MagicCooldownRow> rows, string searchText, int focusedIndex)
    {
        ArgumentNullException.ThrowIfNull(rows);
        int start = focusedIndex < 0 ? 0 : focusedIndex + 1;
        for (int i = start; i < rows.Count; i++)
            if (rows[i].Name.Contains(searchText, StringComparison.Ordinal)) return i;
        return -1;
    }
}

/// <summary>
/// WinForms migration of uFrmMagicCD.pas. Only the cooldown column is editable;
/// edits accept unsigned millisecond values and Enter commits the focused row.
/// </summary>
public sealed class TFrmMagicCD : Form
{
    private readonly IMagicCooldownHost _host;
    private readonly DataGridView _grid;
    private readonly TextBox _messageText;
    private readonly ComboBox _messageType;
    private readonly NumericUpDown _foregroundColor;
    private readonly NumericUpDown _backgroundColor;
    private readonly NumericUpDown _showX;
    private readonly NumericUpDown _showY;
    private readonly TextBox _searchText;

    private TFrmMagicCD(IMagicCooldownHost host, MagicCooldownSettings settings,
        IReadOnlyList<MagicCooldownRow> rows)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "技能CD设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(369, 429);
        Font = new Font("SimSun", 9f, FontStyle.Regular, GraphicsUnit.Point);

        var group = new GroupBox
        {
            Text = "技能冷确时间未到提示", Location = new Point(8, 5), Size = new Size(353, 68)
        };
        group.Controls.Add(new Label { Text = "位置：", Location = new Point(8, 20), AutoSize = true });
        _messageType = new ComboBox
        {
            Location = new Point(40, 16), Size = new Size(58, 21), DropDownStyle = ComboBoxStyle.DropDownList
        };
        _messageType.Items.AddRange(new object[] { "聊天框", "屏幕", "无提示" });
        _messageType.SelectedIndex = settings.MessageType is >= 0 and < 3 ? settings.MessageType : -1;
        group.Controls.Add(_messageType);
        group.Controls.Add(new Label { Text = "内容：", Location = new Point(105, 20), AutoSize = true });
        _messageText = new TextBox { Location = new Point(138, 16), Size = new Size(208, 20), Text = settings.MessageText };
        group.Controls.Add(_messageText);
        group.Controls.Add(new Label { Text = "背景：", Location = new Point(8, 45), AutoSize = true });
        _backgroundColor = MakeNumber(settings.BackgroundColor, 40, 40, 58, 0, 255);
        _backgroundColor.Maximum = 255;
        group.Controls.Add(_backgroundColor);
        group.Controls.Add(new Label { Text = "文字：", Location = new Point(105, 45), AutoSize = true });
        _foregroundColor = MakeNumber(settings.ForegroundColor, 138, 41, 58, 0, 255);
        _foregroundColor.Maximum = 255;
        group.Controls.Add(_foregroundColor);
        group.Controls.Add(new Label { Text = "X：", Location = new Point(205, 45), AutoSize = true });
        _showX = MakeNumber(settings.ShowX, 219, 40, 52, int.MinValue, int.MaxValue);
        group.Controls.Add(_showX);
        group.Controls.Add(new Label { Text = "Y：", Location = new Point(280, 45), AutoSize = true });
        _showY = MakeNumber(settings.ShowY, 294, 40, 52, int.MinValue, int.MaxValue);
        group.Controls.Add(_showY);
        Controls.Add(group);

        _grid = new DataGridView
        {
            Location = new Point(8, 78), Size = new Size(353, 312),
            AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, ReadOnly = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false, AutoGenerateColumns = false,
            BackgroundColor = SystemColors.Window, GridColor = Color.FromArgb(187, 187, 187),
            Font = Font, ColumnHeadersHeight = 24, RowTemplate = { Height = 22 },
            EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
        };
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "MagicId", HeaderText = "技能ID", Width = 60, ReadOnly = true,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "MagicName", HeaderText = "技能名称", Width = 140, ReadOnly = true,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Cooldown", HeaderText = "冷确时间 [毫秒]", Width = 149,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
        foreach (MagicCooldownRow row in rows)
            _grid.Rows.Add(row.MagicId.ToString(CultureInfo.InvariantCulture), row.Name,
                row.CooldownMilliseconds.ToString(CultureInfo.InvariantCulture));
        _grid.CellValidating += GridCellValidating;
        _grid.CellClick += (_, e) => { if (e.ColumnIndex == 2 && e.RowIndex >= 0) _grid.BeginEdit(true); };
        _grid.KeyDown += GridKeyDown;
        _grid.CellPainting += GridCellPainting;
        Controls.Add(_grid);

        Controls.Add(new Label { Text = "技能：", Location = new Point(8, 405), AutoSize = true });
        _searchText = new TextBox { Location = new Point(40, 401), Size = new Size(113, 20) };
        _searchText.KeyDown += SearchKeyDown;
        Controls.Add(_searchText);
        var find = new Button { Text = "查找", Location = new Point(155, 399), Size = new Size(41, 24) };
        find.Click += (_, _) => Search(false);
        Controls.Add(find);
        var findNext = new Button { Text = "下一个", Location = new Point(199, 399), Size = new Size(48, 24) };
        findNext.Click += (_, _) => Search(true);
        Controls.Add(findNext);
        var ok = new Button { Text = "确定", Location = new Point(286, 398), Size = new Size(75, 25) };
        ok.Click += SaveAndClose;
        Controls.Add(ok);
        AcceptButton = ok;
    }

    /// <summary>
    /// Opens the editor. The default database path mirrors the Delphi parent-of-executable
    /// directory plus Mud2\DB\Magic.DB; canceling the file dialog returns false.
    /// </summary>
    public static bool ShowFrmMaigcCD(IMagicCooldownHost host, IWin32Window? owner = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        string executableDirectory = Path.GetDirectoryName(Path.GetFullPath(host.ExecutablePath))!;
        string? parent = Directory.GetParent(executableDirectory)?.FullName;
        string databasePath = Path.Combine(parent ?? executableDirectory, "Mud2", "DB", "Magic.DB");
        if (!host.FileExists(databasePath))
        {
            string? selectedPath = host.ChooseMagicDatabase("Magic.DB", "指定技能数据库", "技能数据库(Magic.DB)|*.DB");
            if (string.IsNullOrEmpty(selectedPath)) return false;
            databasePath = selectedPath;
        }

        MagicCooldownSettings settings = host.ReadSettings();
        IReadOnlyList<MagicCooldownRow> rows = MagicCooldownRules.BuildRows(
            host.ReadMagicDatabase(databasePath), host.ReadCooldowns());
        using var form = new TFrmMagicCD(host, settings, rows);
        return form.ShowDialog(owner) == DialogResult.OK;
    }

    private static NumericUpDown MakeNumber(int value, int x, int y, int width, int min, int max)
    {
        decimal minimum = min;
        decimal maximum = max;
        return new NumericUpDown
        {
            Location = new Point(x, y), Size = new Size(width, 21), Minimum = minimum,
            Maximum = maximum, Value = Math.Clamp((decimal)value, minimum, maximum),
            TextAlign = HorizontalAlignment.Left, ThousandsSeparator = false
        };
    }

    private void GridCellValidating(object? sender, DataGridViewCellValidatingEventArgs e)
    {
        if (e.ColumnIndex != 2) return;
        string value = Convert.ToString(e.FormattedValue, CultureInfo.InvariantCulture)?.Trim() ?? string.Empty;
        // The Delphi editor is a TSpinEditEx whose MaxValue is High(Integer).
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) || parsed < 0)
        {
            e.Cancel = true;
            _host.ShowInformation("冷确时间必须是 0 到 2147483647 的整数", "信息");
        }
    }

    private void GridKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && !_grid.IsCurrentCellInEditMode && _grid.CurrentRow is not null)
        {
            _grid.CurrentCell = _grid.Rows[_grid.CurrentRow.Index].Cells[2];
            _grid.BeginEdit(true);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private void GridCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex >= 0 && e.RowIndex % 2 != 0 && e.CellStyle is { } style)
            style.BackColor = Color.FromArgb(0xF9, 0xF9, 0xF9);
    }

    private void SearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && _searchText.Text.Trim().Length > 0)
        {
            Search(false);
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private void Search(bool next)
    {
        string needle = _searchText.Text.Trim();
        if (needle.Length == 0)
        {
            _host.ShowInformation("搜索内容不能为空", "信息");
            _searchText.Focus();
            return;
        }

        IReadOnlyList<MagicCooldownRow> rows = ReadRows();
        int index = next
            ? MagicCooldownRules.FindNext(rows, needle, _grid.CurrentRow?.Index ?? -1)
            : MagicCooldownRules.FindFirst(rows, needle);
        if (index < 0) return;
        _grid.ClearSelection();
        _grid.CurrentCell = _grid.Rows[index].Cells[1];
        _grid.Rows[index].Selected = true;
        _grid.Focus();
    }

    private void SaveAndClose(object? sender, EventArgs e)
    {
        if (!_grid.EndEdit()) return;
        var settings = new MagicCooldownSettings(
            Math.Max(_messageType.SelectedIndex, 0), _messageText.Text,
            decimal.ToInt32(_foregroundColor.Value), decimal.ToInt32(_backgroundColor.Value),
            decimal.ToInt32(_showX.Value), decimal.ToInt32(_showY.Value));
        _host.SaveSettings(settings);
        _host.ReplaceCooldowns(MagicCooldownRules.ForSave(ReadRows()));
        DialogResult = DialogResult.OK;
        Close();
    }

    private IReadOnlyList<MagicCooldownRow> ReadRows()
    {
        var result = new List<MagicCooldownRow>(_grid.Rows.Count);
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (!ushort.TryParse(Convert.ToString(row.Cells[0].Value, CultureInfo.InvariantCulture), out ushort id)) continue;
            if (!uint.TryParse(Convert.ToString(row.Cells[2].Value, CultureInfo.InvariantCulture), NumberStyles.None,
                    CultureInfo.InvariantCulture, out uint interval)) interval = 0;
            result.Add(new MagicCooldownRow(id,
                Convert.ToString(row.Cells[1].Value, CultureInfo.InvariantCulture) ?? string.Empty, interval));
        }
        return result;
    }
}
