using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public enum DropRuleIntervalType
{
    Day = 0,
    Hour = 1,
    Minute = 2
}

/// <summary>Managed representation of ItemDropLimit.pas:TDropItemRule.</summary>
public sealed class MonsterDropRule
{
    public string MapName { get; set; } = "*";
    public int ClearInterval { get; set; } = 1;
    public int DropInterval { get; set; }
    public DropRuleIntervalType IntervalType { get; set; } = DropRuleIntervalType.Day;
    public int LimitCount { get; set; } = 1;
    public int DroppedCount { get; set; }
    public int AllDroppedCount { get; set; }
    public DateTime LastClearDate { get; set; }
    public double LastDropTime { get; set; }
}

/// <summary>Adapter for TDropLimitItem, including the Delphi Save side effect.</summary>
public interface IMonsterDropLimitItem
{
    string Name { get; }
    bool IsRecordLog { get; set; }
    IList<MonsterDropRule> Rules { get; }
    void Save();
}

/// <summary>Host services used by the drop-item portion of MonsterConfig.</summary>
public interface IMonsterDropConfigHost
{
    IReadOnlyList<string> AllStandardItemNames { get; }
    IReadOnlyList<IMonsterDropLimitItem> LimitItems { get; }
    IReadOnlyList<string> EditableMapNames { get; }
    IMonsterDropLimitItem? FindLimitItem(string itemName);
    IMonsterDropLimitItem AddLimitItem(string itemName);
    bool RemoveLimitItem(IMonsterDropLimitItem item);
    void ShowDropLog(string itemName, string mapName);
}

/// <summary>
/// Executable rules extracted from TfrmMonsterConfig's drop-limit tab. The
/// full Delphi window also owns monster AI, client effect, and server config
/// pages; those large areas are not represented by this focused port slice.
/// </summary>
public static class MonsterDropConfigRules
{
    private static readonly string[] IntervalNames = ["天", "时", "分"];

    public static MonsterDropRule CreateDefaultRule(DateTime? now = null) => new()
    {
        MapName = "*",
        ClearInterval = 1,
        IntervalType = DropRuleIntervalType.Day,
        DropInterval = 0,
        LimitCount = 1,
        DroppedCount = 0,
        LastClearDate = now ?? DateTime.Now,
        AllDroppedCount = 0,
        LastDropTime = 0
    };

    public static IReadOnlyList<IMonsterDropLimitItem> FilterItems(
        IEnumerable<IMonsterDropLimitItem> items, string searchText)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (searchText.Length == 0) return items.ToArray();
        // Delphi Pos(Search.Text, Item.Name) is a case-sensitive substring check.
        return items.Where(item => item.Name.Contains(searchText, StringComparison.Ordinal)).ToArray();
    }

    public static bool CanEditColumn(int column) => column is >= 0 and <= 5 or 8;

    public static IReadOnlyList<string> CreateMapChoices(IEnumerable<string> mapNames)
    {
        ArgumentNullException.ThrowIfNull(mapNames);
        return mapNames.Where(name => name.Length != 0)
            .Where(name => !string.Equals(name, "*", StringComparison.Ordinal))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Prepend("*")
            .ToArray();
    }

    public static DateTime GetNextClearDate(MonsterDropRule rule) => AddInterval(rule.LastClearDate, rule.IntervalType, rule.ClearInterval);

    public static DateTime SetNextClearDate(MonsterDropRule rule, DateTime nextClearDate)
    {
        ArgumentNullException.ThrowIfNull(rule);
        DateTime previous = GetNextClearDate(rule);
        rule.LastClearDate = AddInterval(nextClearDate, rule.IntervalType, -rule.ClearInterval);
        return previous;
    }

    public static bool EditInteger(MonsterDropRule rule, int column, int value)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (!CanEditColumn(column) || column == 8) throw new ArgumentOutOfRangeException(nameof(column));
        if (column == 1 && value is < 1 or > 60) throw new ArgumentOutOfRangeException(nameof(value), "Clear interval must be from 1 through 60.");
        int old = column switch
        {
            1 => rule.ClearInterval,
            3 => rule.DropInterval,
            4 => rule.LimitCount,
            5 => rule.DroppedCount,
            _ => throw new ArgumentOutOfRangeException(nameof(column))
        };
        if (column is 3 or 4 or 5 && value < 0)
            throw new ArgumentOutOfRangeException(nameof(value), "This SpinEdit has a zero minimum.");
        bool changed = old != value;
        switch (column)
        {
            case 1: if (changed) rule.ClearInterval = value; break;
            case 3: if (changed) rule.DropInterval = value; break;
            case 4:
                if (changed) rule.LimitCount = value;
                if (rule.DroppedCount > rule.LimitCount) rule.DroppedCount = rule.LimitCount;
                break;
            case 5:
                if (changed) rule.DroppedCount = value;
                if (rule.DroppedCount > rule.LimitCount) rule.DroppedCount = rule.LimitCount;
                break;
        }
        return changed;
    }

    public static bool EditMapName(MonsterDropRule rule, string value)
    {
        ArgumentNullException.ThrowIfNull(rule);
        value ??= string.Empty;
        if (string.Equals(rule.MapName, value, StringComparison.OrdinalIgnoreCase)) return false;
        rule.MapName = value;
        return true;
    }

    public static bool EditIntervalType(MonsterDropRule rule, DropRuleIntervalType value)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
        if (rule.IntervalType == value) return false;
        rule.IntervalType = value;
        return true;
    }

    public static bool EditNextClearDate(MonsterDropRule rule, DateTime value)
    {
        ArgumentNullException.ThrowIfNull(rule);
        DateTime previous = GetNextClearDate(rule);
        SetNextClearDate(rule, value);
        return Math.Abs((previous - value).TotalDays) > 0.0000001;
    }

    public static string FormatCell(MonsterDropRule rule, int column)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return column switch
        {
            0 => rule.MapName,
            1 => rule.ClearInterval.ToString(CultureInfo.InvariantCulture),
            2 => IntervalNames[(int)rule.IntervalType],
            3 => rule.DropInterval.ToString(CultureInfo.InvariantCulture),
            4 => rule.LimitCount.ToString(CultureInfo.InvariantCulture),
            5 => rule.DroppedCount.ToString(CultureInfo.InvariantCulture),
            6 => rule.LimitCount > 0 ? Math.Max(rule.LimitCount - rule.DroppedCount, 0).ToString(CultureInfo.InvariantCulture) : "-",
            7 => rule.ClearInterval > 0 ? GetNextClearDate(rule).ToString("yyyy/MM/dd", CultureInfo.InvariantCulture) : "-",
            8 => rule.ClearInterval > 0 ? GetNextClearDate(rule).ToString("HH:mm:ss", CultureInfo.InvariantCulture) : "-",
            9 => rule.AllDroppedCount.ToString(CultureInfo.InvariantCulture),
            10 => "查看",
            _ => string.Empty
        };
    }

    public static void SaveIfChanged(IMonsterDropLimitItem item, bool changed)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (changed) item.Save();
    }

    private static DateTime AddInterval(DateTime date, DropRuleIntervalType type, int amount) => type switch
    {
        DropRuleIntervalType.Day => date.AddDays(amount),
        DropRuleIntervalType.Hour => date.AddHours(amount),
        DropRuleIntervalType.Minute => date.AddMinutes(amount),
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}

/// <summary>WinForms implementation of the item-drop tab from MonsterConfig.</summary>
public sealed class MonsterDropConfigForm : Form
{
    private readonly IMonsterDropConfigHost _host;
    private readonly TextBox _search = new();
    private readonly ListBox _allItems = new();
    private readonly ListBox _limitItems = new();
    private readonly DataGridView _rules = new();
    private readonly CheckBox _recordLog = new();
    private readonly Button _clearRules = new();
    private readonly Button _removeItem = new();
    private IMonsterDropLimitItem? _currentItem;

    public MonsterDropConfigForm(IMonsterDropConfigHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "怪物设置 - 爆物品设置";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(911, 717);

        var availableGroup = new GroupBox { Text = "物品列表（双击添加限制）", Location = new Point(8, 8), Size = new Size(250, 690) };
        var searchLabel = new Label { Text = "物品查找：", Location = new Point(10, 22), AutoSize = true };
        _search.Location = new Point(78, 18);
        _search.Width = 160;
        _allItems.Location = new Point(10, 48);
        _allItems.Size = new Size(228, 630);
        _allItems.IntegralHeight = false;
        _allItems.DoubleClick += (_, _) => AddOrSelectLimitItem();
        availableGroup.Controls.AddRange([searchLabel, _search, _allItems]);
        Controls.Add(availableGroup);

        var limitsGroup = new GroupBox { Text = "限制物品", Location = new Point(266, 8), Size = new Size(630, 690) };
        _limitItems.Location = new Point(10, 22);
        _limitItems.Size = new Size(220, 580);
        _limitItems.IntegralHeight = false;
        _limitItems.SelectedIndexChanged += (_, _) => SelectLimitItem();
        _limitItems.DisplayMember = nameof(ItemNameView.Name);
        _rules.Location = new Point(240, 22);
        _rules.Size = new Size(380, 580);
        _rules.AllowUserToAddRows = false;
        _rules.AllowUserToDeleteRows = false;
        _rules.RowHeadersVisible = false;
        _rules.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _rules.MultiSelect = false;
        _rules.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
        string[] headers = ["地图", "清理间隔", "单位", "掉落间隔", "限制数", "已掉落", "剩余", "下次日期", "下次时间", "总掉落", "日志"];
        foreach (string header in headers)
            _rules.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = header, ReadOnly = true, SortMode = DataGridViewColumnSortMode.NotSortable });
        _rules.CellDoubleClick += (_, e) => BeginCellEdit(e.RowIndex, e.ColumnIndex);
        _rules.CellClick += (_, e) => ShowRuleLog(e.RowIndex, e.ColumnIndex);
        _rules.KeyUp += (_, e) => HandleRuleKey(e);
        limitsGroup.Controls.AddRange([_limitItems, _rules]);

        _recordLog.Text = "记录日志";
        _recordLog.Location = new Point(10, 615);
        _recordLog.Enabled = false;
        _recordLog.Click += (_, _) => SetRecordLog();
        _clearRules.Text = "清空规则";
        _clearRules.Location = new Point(250, 615);
        _clearRules.Enabled = false;
        _clearRules.Click += (_, _) => ClearRules();
        _removeItem.Text = "删除物品限制";
        _removeItem.Location = new Point(350, 615);
        _removeItem.Enabled = false;
        _removeItem.Click += (_, _) => RemoveItem();
        limitsGroup.Controls.AddRange([_recordLog, _clearRules, _removeItem]);
        Controls.Add(limitsGroup);

        _search.TextChanged += (_, _) => RefreshLimitItems();
        foreach (string name in _host.AllStandardItemNames) _allItems.Items.Add(name);
        RefreshLimitItems();
    }

    public static MonsterDropConfigForm Open(IMonsterDropConfigHost host)
    {
        var form = new MonsterDropConfigForm(host);
        form.ShowDialog();
        return form;
    }

    private void RefreshLimitItems(bool showAll = false)
    {
        object? selected = _limitItems.SelectedItem;
        _limitItems.BeginUpdate();
        try
        {
            _limitItems.Items.Clear();
            foreach (IMonsterDropLimitItem item in MonsterDropConfigRules.FilterItems(_host.LimitItems, showAll ? string.Empty : _search.Text))
                _limitItems.Items.Add(new ItemNameView(item.Name, item));
        }
        finally { _limitItems.EndUpdate(); }
        if (selected is ItemNameView prior)
        {
            for (int i = 0; i < _limitItems.Items.Count; i++)
                if (ReferenceEquals(((ItemNameView)_limitItems.Items[i]!).Item, prior.Item)) { _limitItems.SelectedIndex = i; break; }
        }
        if (_search.Text.Length == 0 && _limitItems.Items.Count > 0) return;
    }

    private void AddOrSelectLimitItem()
    {
        if (_allItems.SelectedItem is not string itemName) return;
        IMonsterDropLimitItem? item = _host.FindLimitItem(itemName);
        if (item is null)
        {
            item = _host.AddLimitItem(itemName);
            item.Save();
        }
        // Delphi clears the tree's visibility filter before selecting the item,
        // but leaves the search edit text intact.
        RefreshLimitItems(showAll: true);
        for (int i = 0; i < _limitItems.Items.Count; i++)
        {
            if (_limitItems.Items[i] is ItemNameView view && ReferenceEquals(view.Item, item))
            {
                _limitItems.SelectedIndex = i;
                return;
            }
        }
    }

    private void SelectLimitItem()
    {
        _currentItem = (_limitItems.SelectedItem as ItemNameView)?.Item;
        _recordLog.Enabled = _clearRules.Enabled = _removeItem.Enabled = _currentItem is not null;
        _recordLog.Checked = _currentItem?.IsRecordLog ?? false;
        RefreshRules();
    }

    private void RefreshRules()
    {
        _rules.Rows.Clear();
        if (_currentItem is null) return;
        foreach (MonsterDropRule rule in _currentItem.Rules)
        {
            int index = _rules.Rows.Add(Enumerable.Range(0, 11).Select(column => MonsterDropConfigRules.FormatCell(rule, column)).ToArray());
            _rules.Rows[index].Tag = rule;
        }
    }

    private void BeginCellEdit(int rowIndex, int columnIndex)
    {
        if (_currentItem is null || rowIndex < 0 || !MonsterDropConfigRules.CanEditColumn(columnIndex)) return;
        if (_rules.Rows[rowIndex].Tag is not MonsterDropRule rule) return;
        bool changed = false;
        if (columnIndex == 0)
        {
            using var choice = new MapChoiceForm(MonsterDropConfigRules.CreateMapChoices(_host.EditableMapNames), rule.MapName);
            if (choice.ShowDialog(this) != DialogResult.OK) return;
            changed = MonsterDropConfigRules.EditMapName(rule, choice.SelectedMap);
        }
        else if (columnIndex == 2)
        {
            using var choice = new IntervalChoiceForm(rule.IntervalType);
            if (choice.ShowDialog(this) != DialogResult.OK) return;
            changed = MonsterDropConfigRules.EditIntervalType(rule, choice.SelectedType);
        }
        else if (columnIndex == 8)
        {
            using var picker = new DateTimePicker { Format = DateTimePickerFormat.Time, ShowUpDown = true, Value = MonsterDropConfigRules.GetNextClearDate(rule) };
            using var wrapper = new SimpleInputForm("下次清理时间", picker);
            if (wrapper.ShowDialog(this) != DialogResult.OK) return;
            DateTime due = MonsterDropConfigRules.GetNextClearDate(rule);
            DateTime value = due.Date + picker.Value.TimeOfDay;
            changed = MonsterDropConfigRules.EditNextClearDate(rule, value);
        }
        else
        {
            int current = columnIndex switch { 1 => rule.ClearInterval, 3 => rule.DropInterval, 4 => rule.LimitCount, 5 => rule.DroppedCount, _ => 0 };
            int value = PromptInteger(_rules.Columns[columnIndex].HeaderText, current);
            if (value == int.MinValue) return;
            try { changed = MonsterDropConfigRules.EditInteger(rule, columnIndex, value); }
            catch (ArgumentOutOfRangeException) { return; }
        }
        MonsterDropConfigRules.SaveIfChanged(_currentItem, changed);
        RefreshRules();
    }

    private void ClearRules()
    {
        if (_currentItem is null) return;
        _currentItem.Rules.Clear();
        _currentItem.Save();
        RefreshRules();
    }

    private void HandleRuleKey(KeyEventArgs e)
    {
        if (_currentItem is null || !e.Control) return;
        if (e.KeyCode == Keys.Insert)
        {
            MonsterDropRule rule = MonsterDropConfigRules.CreateDefaultRule();
            _currentItem.Rules.Add(rule);
            _currentItem.Save();
            RefreshRules();
            int index = _currentItem.Rules.Count - 1;
            if (index >= 0 && index < _rules.Rows.Count)
            {
                _rules.CurrentCell = _rules.Rows[index].Cells[0];
                BeginCellEdit(index, 0);
            }
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Delete && _rules.CurrentRow?.Tag is MonsterDropRule selected)
        {
            int index = _currentItem.Rules.IndexOf(selected);
            if (index < 0) return;
            _currentItem.Rules.RemoveAt(index);
            _currentItem.Save();
            _currentItem.Save(); // TDropLimitItem.Remove and its key handler both save.
            RefreshRules();
            int next = Math.Min(index, _rules.Rows.Count - 1);
            if (next >= 0) _rules.CurrentCell = _rules.Rows[next].Cells[0];
            e.Handled = true;
        }
    }

    private void ShowRuleLog(int rowIndex, int columnIndex)
    {
        if (_currentItem is null || columnIndex != 10 || rowIndex < 0 || rowIndex >= _rules.Rows.Count) return;
        if (_rules.Rows[rowIndex].Tag is MonsterDropRule rule) _host.ShowDropLog(_currentItem.Name, rule.MapName);
    }

    private void RemoveItem()
    {
        if (_currentItem is null) return;
        if (!_host.RemoveLimitItem(_currentItem)) return;
        _currentItem = null;
        RefreshLimitItems();
        RefreshRules();
        _recordLog.Enabled = _clearRules.Enabled = _removeItem.Enabled = false;
    }

    private void SetRecordLog()
    {
        if (_currentItem is null) return;
        _currentItem.IsRecordLog = _recordLog.Checked;
        _currentItem.Save();
    }

    private static string? PromptText(string title, string prompt, string initial)
    {
        using var input = new TextPromptForm(title, prompt, initial);
        return input.ShowDialog() == DialogResult.OK ? input.Value : null;
    }

    private static int PromptInteger(string title, int initial)
    {
        using var input = new IntegerPromptForm(title, initial);
        return input.ShowDialog() == DialogResult.OK ? (int)input.Value : int.MinValue;
    }

    private sealed record ItemNameView(string Name, IMonsterDropLimitItem Item)
    {
        public override string ToString() => Name;
    }

    private sealed class IntervalChoiceForm : Form
    {
        private readonly ComboBox _combo = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        public DropRuleIntervalType SelectedType => (DropRuleIntervalType)_combo.SelectedIndex;
        public IntervalChoiceForm(DropRuleIntervalType initial)
        {
            Text = "间隔单位"; FormBorderStyle = FormBorderStyle.FixedDialog; ClientSize = new Size(190, 92); StartPosition = FormStartPosition.CenterParent;
            _combo.Items.AddRange(["天", "时", "分"]); _combo.SelectedIndex = (int)initial; _combo.SetBounds(10, 10, 170, 24); Controls.Add(_combo);
            var ok = new Button { Text = "确定", DialogResult = DialogResult.OK }; ok.SetBounds(25, 50, 65, 28); Controls.Add(ok);
            var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel }; cancel.SetBounds(100, 50, 65, 28); Controls.Add(cancel); AcceptButton = ok; CancelButton = cancel;
        }
    }

    private sealed class MapChoiceForm : Form
    {
        private readonly ComboBox _combo = new() { DropDownStyle = ComboBoxStyle.DropDown };
        public string SelectedMap => _combo.Text;
        public MapChoiceForm(IReadOnlyList<string> mapNames, string initial)
        {
            Text = "地图"; FormBorderStyle = FormBorderStyle.FixedDialog; ClientSize = new Size(310, 92); StartPosition = FormStartPosition.CenterParent;
            _combo.Items.AddRange(mapNames.Cast<object>().ToArray()); _combo.Text = initial; _combo.SetBounds(10, 10, 290, 24); Controls.Add(_combo);
            AddButtons(this, 50);
        }
    }

    private sealed class TextPromptForm : Form
    {
        private readonly TextBox _text = new();
        public string Value => _text.Text;
        public TextPromptForm(string title, string prompt, string initial)
        {
            Text = title; FormBorderStyle = FormBorderStyle.FixedDialog; ClientSize = new Size(310, 96); StartPosition = FormStartPosition.CenterParent;
            Controls.Add(new Label { Text = prompt, AutoSize = true, Location = new Point(8, 12) });
            _text.Text = initial; _text.SetBounds(80, 8, 220, 24); Controls.Add(_text);
            AddButtons(this, 35);
        }
    }

    private sealed class IntegerPromptForm : Form
    {
        private readonly NumericUpDown _number = new() { Minimum = int.MinValue, Maximum = int.MaxValue };
        public decimal Value => _number.Value;
        public IntegerPromptForm(string title, int initial)
        {
            Text = title; FormBorderStyle = FormBorderStyle.FixedDialog; ClientSize = new Size(240, 92); StartPosition = FormStartPosition.CenterParent;
            _number.Value = Math.Clamp((decimal)initial, _number.Minimum, _number.Maximum); _number.SetBounds(10, 10, 220, 24); Controls.Add(_number);
            AddButtons(this, 50);
        }
    }

    private sealed class SimpleInputForm : Form
    {
        public SimpleInputForm(string title, Control input)
        {
            Text = title; FormBorderStyle = FormBorderStyle.FixedDialog; ClientSize = new Size(240, 92); StartPosition = FormStartPosition.CenterParent;
            input.SetBounds(10, 10, 220, 24); Controls.Add(input); AddButtons(this, 50);
        }
    }

    private static void AddButtons(Form form, int y)
    {
        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK }; ok.SetBounds(70, y, 65, 28); form.Controls.Add(ok);
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel }; cancel.SetBounds(145, y, 65, 28); form.Controls.Add(cancel);
        form.AcceptButton = ok; form.CancelButton = cancel;
    }
}
