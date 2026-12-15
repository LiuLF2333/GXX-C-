using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Managed projection of the GateShare process-name / MD5 entry.</summary>
public sealed record ProcessBlacklistEntry(string ProcessName, string ProcessMD5);

/// <summary>
/// Adapter for the global GateShare list and file/rebuild functions. TryAddProcess
/// must perform the same atomic count/duplicate checks as TProcessBlacklist.Add and
/// return the newly inserted item only when insertion succeeds.
/// </summary>
public interface IProcessBlacklistHost
{
    int MaxCount { get; }
    IReadOnlyList<ProcessBlacklistEntry> Snapshot();
    bool TryAddProcess(string processName, string md5, out ProcessBlacklistEntry? added);
    bool DeleteProcess(ProcessBlacklistEntry entry);
    void SaveProcessBlacklist();
    void RebuildProcessBlacklist();
}

/// <summary>Pure search and validation rules shared with the form and smoke tests.</summary>
public static class ProcessBlacklistRules
{
    public static int FindMatch(IReadOnlyList<ProcessBlacklistEntry> entries, int fieldIndex,
        string? searchText, int startIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(entries);
        string needle = searchText ?? string.Empty;
        for (int i = Math.Max(startIndex, 0); i < entries.Count; i++)
        {
            string haystack = fieldIndex switch
            {
                0 => entries[i].ProcessName,
                1 => entries[i].ProcessMD5,
                _ => string.Empty
            };
            if (fieldIndex is 0 or 1 && haystack.Contains(needle, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    public static string? ValidateAdd(string processName, string? rawMd5, int currentCount, int maxCount)
    {
        if (currentCount >= maxCount) return "已经达到最多数量，无法添加";
        if (processName.Length == 0) return "进程名不能为空";
        string md5 = DelphiTrim(rawMd5 ?? string.Empty);
        if (md5.Length == 0) return "进程MD5不能为空";
        if (md5.Length != 32) return "进程MD5长度不对";
        if (!md5.All(Uri.IsHexDigit)) return "进程MD5包含非法的字符串";
        return null;
    }

    /// <summary>Matches Delphi SysUtils.Trim: strip only UTF-16 code units through U+0020.</summary>
    public static string DelphiTrim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }

    public static int GetNextSearchStart(int selectedIndex, int itemCount)
    {
        int startIndex = selectedIndex + 1;
        if (startIndex < 0) return 0;
        if (startIndex >= itemCount) return 0;
        return startIndex;
    }
}

/// <summary>
/// WinForms port of uFrmProcessBlacklist.pas. Its DFM establishes a 622x441 dialog,
/// report-mode read-only list, search-field index 0 (process), two search buttons,
/// and an enabled Add button subsequently limited by the current list count.
/// </summary>
public sealed class TFrmProcessBlacklist : Form
{
    private readonly IProcessBlacklistHost _host;
    private readonly ListView _list;
    private readonly ComboBox _searchField;
    private readonly TextBox _searchText;
    private readonly Button _addButton;
    private readonly ContextMenuStrip _deleteMenu;
    private readonly ToolStripMenuItem _deleteItem;

    public TFrmProcessBlacklist(IProcessBlacklistHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "进程黑名单";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(622, 441);
        Font = new Font("宋体", 9.75f, FontStyle.Regular, GraphicsUnit.Point, 134);

        Controls.Add(new Label { Text = "搜索字段：", Location = new Point(7, 10), AutoSize = true });
        Controls.Add(new Label { Text = "搜索内容：", Location = new Point(143, 10), AutoSize = true });
        _searchField = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Location = new Point(68, 6),
            Size = new Size(65, 21),
            IntegralHeight = false
        };
        _searchField.Items.AddRange(new object[] { "进程", "MD5" });
        _searchField.SelectedIndex = 0; // DFM ItemIndex=0, Text=进程.
        Controls.Add(_searchField);

        _searchText = new TextBox { Location = new Point(204, 6), Size = new Size(181, 21) };
        _searchText.KeyDown += SearchTextOnKeyDown;
        Controls.Add(_searchText);

        var searchButton = new Button { Text = "搜索", Location = new Point(388, 5), Size = new Size(53, 22) };
        searchButton.Click += (_, _) => SearchFromBeginning();
        Controls.Add(searchButton);
        var nextButton = new Button { Text = "搜索下一个", Location = new Point(446, 5), Size = new Size(71, 22) };
        nextButton.Click += (_, _) => SearchNext();
        Controls.Add(nextButton);
        _addButton = new Button { Text = "添加", Location = new Point(545, 5), Size = new Size(71, 22) };
        _addButton.Click += AddButtonOnClick;
        Controls.Add(_addButton);

        _list = new ListView
        {
            Location = new Point(6, 32),
            Size = new Size(610, 385),
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            HideSelection = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };
        _list.Columns.Add("序号", 60);
        _list.Columns.Add("进程名", 200);
        _list.Columns.Add("MD5", 330);
        Controls.Add(_list);

        Controls.Add(new Label
        {
            Text = "说明：进程列表最多只支持80个",
            Location = new Point(5, 422),
            AutoSize = true
        });

        _deleteMenu = new ContextMenuStrip();
        _deleteItem = new ToolStripMenuItem("删除进程");
        _deleteItem.Click += DeleteItemOnClick;
        _deleteMenu.Items.Add(_deleteItem);
        _deleteMenu.Opening += DeleteMenuOnOpening;
        _list.ContextMenuStrip = _deleteMenu;

        LoadSnapshot();
    }

    public static DialogResult Show(IWin32Window? owner, IProcessBlacklistHost host)
    {
        using var form = new TFrmProcessBlacklist(host);
        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }

    private void LoadSnapshot()
    {
        IReadOnlyList<ProcessBlacklistEntry> snapshot = _host.Snapshot();
        _list.BeginUpdate();
        try
        {
            _list.Items.Clear();
            for (int i = 0; i < snapshot.Count; i++) AddRow(snapshot[i], i + 1);
        }
        finally { _list.EndUpdate(); }
        _addButton.Enabled = snapshot.Count < _host.MaxCount;
    }

    private void AddRow(ProcessBlacklistEntry entry, int ordinal)
    {
        var item = new ListViewItem(ordinal.ToString()) { Tag = entry };
        item.SubItems.Add(entry.ProcessName);
        item.SubItems.Add(entry.ProcessMD5);
        _list.Items.Add(item);
    }

    private void SearchTextOnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Enter && _searchText.Text.Length > 0)
        {
            e.SuppressKeyPress = true;
            SearchFromBeginning();
        }
    }

    private void SearchFromBeginning() => SelectMatchingRow(0);

    private void SearchNext()
    {
        int selectedIndex = _list.SelectedIndices.Count == 0 ? -1 : _list.SelectedIndices[0];
        int startIndex = ProcessBlacklistRules.GetNextSearchStart(selectedIndex, _list.Items.Count);
        // Source searches only from startIndex to end; it resets to zero after a
        // selected last row but does not wrap after a failed mid-list search.
        SelectMatchingRow(startIndex);
    }

    private void SelectMatchingRow(int startIndex)
    {
        ProcessBlacklistEntry[] entries = _list.Items.Cast<ListViewItem>()
            .Select(item => item.Tag as ProcessBlacklistEntry ?? new ProcessBlacklistEntry(
                item.SubItems.Count > 1 ? item.SubItems[1].Text : string.Empty,
                item.SubItems.Count > 2 ? item.SubItems[2].Text : string.Empty))
            .ToArray();
        int foundIndex = ProcessBlacklistRules.FindMatch(entries, _searchField.SelectedIndex, _searchText.Text, startIndex);
        if (foundIndex < 0) return;
        _list.SelectedItems.Clear();
        ListViewItem selected = _list.Items[foundIndex];
        selected.Selected = true;
        selected.Focused = true;
        selected.EnsureVisible();
        _list.Focus();
    }

    private void AddButtonOnClick(object? sender, EventArgs e)
    {
        if (_list.Items.Count >= _host.MaxCount)
        {
            MessageBox.Show(this, "已经达到最多数量，无法添加", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _addButton.Enabled = false;
            return;
        }

        using var dialog = new AddProcessBlacklistDialog(_host);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.AddedEntry is not { } entry) return;

        AddRow(entry with { ProcessMD5 = entry.ProcessMD5.ToUpperInvariant() }, _list.Items.Count + 1);
        _host.SaveProcessBlacklist();
        _host.RebuildProcessBlacklist();
        _addButton.Enabled = _list.Items.Count < _host.MaxCount;
    }

    private void DeleteMenuOnOpening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        bool hasSelectedItem = _list.SelectedItems.Count > 0;
        bool selectedItemHasData = hasSelectedItem && _list.SelectedItems[0].Tag is ProcessBlacklistEntry;
        ProcessBlacklistDeletePopupState state = Wave9_016_ProcessBlacklistPopupPolicy.GetState(
            hasSelectedItem, selectedItemHasData);
        _deleteItem.Visible = state.DeleteItemVisible;
        e.Cancel = state.CancelOpening;
    }

    private void DeleteItemOnClick(object? sender, EventArgs e)
    {
        if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not ProcessBlacklistEntry entry) return;
        if (!_host.DeleteProcess(entry)) return;

        _host.SaveProcessBlacklist();
        _host.RebuildProcessBlacklist();
        _list.Items.Remove(_list.SelectedItems[0]);
        for (int i = 0; i < _list.Items.Count; i++) _list.Items[i].Text = (i + 1).ToString();
        _addButton.Enabled = _list.Items.Count < _host.MaxCount;
    }
}

/// <summary>WinForms counterpart of uFrmAddProcessBlack; successful validation atomically inserts via host.</summary>
internal sealed class AddProcessBlacklistDialog : Form
{
    private readonly IProcessBlacklistHost _host;
    private readonly TextBox _processName;
    private readonly TextBox _md5;

    public ProcessBlacklistEntry? AddedEntry { get; private set; }

    public AddProcessBlacklistDialog(IProcessBlacklistHost host)
    {
        _host = host;
        Text = "添加进程黑名单";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(365, 122);
        Font = new Font("宋体", 9.75f, FontStyle.Regular, GraphicsUnit.Point, 134);

        var group = new GroupBox { Text = "进程信息", Location = new Point(6, 6), Size = new Size(353, 75) };
        group.Controls.Add(new Label { Text = "进程名：", Location = new Point(6, 22), AutoSize = true });
        _processName = new TextBox { Location = new Point(54, 18), Size = new Size(291, 21) };
        group.Controls.Add(_processName);
        group.Controls.Add(new Label { Text = "MD5值：", Location = new Point(11, 48), AutoSize = true });
        _md5 = new TextBox { Location = new Point(54, 44), Size = new Size(291, 21), MaxLength = 32 };
        group.Controls.Add(_md5);
        Controls.Add(group);

        var ok = new Button { Text = "确定", Location = new Point(200, 88), Size = new Size(75, 25) };
        ok.Click += OkOnClick;
        Controls.Add(ok);
        var cancel = new Button { Text = "取消", Location = new Point(284, 88), Size = new Size(75, 25), DialogResult = DialogResult.Cancel };
        Controls.Add(cancel);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void OkOnClick(object? sender, EventArgs e)
    {
        string md5 = _md5.Text;
        string? validationError = ProcessBlacklistRules.ValidateAdd(_processName.Text, md5,
            _host.Snapshot().Count, _host.MaxCount);
        if (validationError is not null)
        {
            MessageBox.Show(this, validationError, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            if (validationError == "进程名不能为空" || validationError == "已经达到最多数量，无法添加") _processName.Focus();
            else _md5.Focus();
            return;
        }
        md5 = ProcessBlacklistRules.DelphiTrim(md5);
        if (!_host.TryAddProcess(_processName.Text, md5, out ProcessBlacklistEntry? added) || added is null)
        {
            MessageBox.Show(this, "进程MD5已经存在于黑名单中", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _md5.Focus();
            return;
        }

        AddedEntry = added;
        DialogResult = DialogResult.OK;
        Close();
    }
}
