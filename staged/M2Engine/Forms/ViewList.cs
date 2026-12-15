using System.ComponentModel;
using System.Globalization;
using System.Net;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Replaces the Delphi ViewList administration dialog. The original form edits shared
/// M2Share lists and UserEngine records; these are deliberately supplied by the host
/// instead of being copied into a second, disconnected global state store.
/// </summary>
public sealed class ViewListForm : Form
{
    private readonly IViewListHost _host;
    private ViewListSnapshot _snapshot = new();
    private readonly TreeView _pagesTree = new() { Dock = DockStyle.Left, Width = 165, HideSelection = false };
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<ViewListCategory, ListBox> _selectedLists = new();
    private readonly Dictionary<ViewListCategory, ListBox> _availableLists = new();
    private readonly Dictionary<ViewListCategory, Button> _saveButtons = new();
    private bool _hasLoadedSnapshot;
    private ListBox _selectedItemSources = new();
    private ListBox _availableItemSources = new();
    private Button _saveItemSources = new();
    private readonly Dictionary<ViewListBindingKind, DataGridView> _bindingGrids = new();
    private readonly Dictionary<ViewListBindingKind, (TextBox ItemName, NumericUpDown ItemIndex, NumericUpDown MakeIndex, TextBox BoundValue)> _bindingEditors = new();
    private bool _loading;

    private DataGridView _dropGrid = new();
    private DataGridView _adminGrid = new();
    private DataGridView _previewGrid = new();
    private NumericUpDown _previewDuration = new();
    private TextBox _verifyChars = new();
    private NumericUpDown _verifyLength = new();
    private NumericUpDown _verifyTimeout = new();
    private NumericUpDown _verifyRefresh = new();
    private NumericUpDown _verifyFailure = new();
    private TextBox _nameFilter = new();
    private TextBox _inputFilter = new();
    private CheckBox _moveSuperPick = new();
    private CheckBox _moveSuperAttackMonster = new();
    private CheckBox _moveSuperAttackPet = new();
    private CheckBox _moveArcherPick = new();

    public ViewListForm(IViewListHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "查看列表信息";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MinimizeBox = true;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new System.Drawing.Size(910, 610);
        _pagesTree.AfterSelect += (_, e) =>
        {
            if (e.Node?.Tag is int page && page >= 0 && page < _tabs.TabPages.Count)
                _tabs.SelectedIndex = page;
        };
        _tabs.SelectedIndexChanged += (_, _) =>
        {
            if (_tabs.SelectedIndex >= 0 && _tabs.SelectedIndex < _pagesTree.Nodes.Count)
                _pagesTree.SelectedNode = _pagesTree.Nodes[_tabs.SelectedIndex];
        };
        Controls.Add(_tabs);
        Controls.Add(_pagesTree);
        BuildPages();
        Load += (_, _) =>
        {
            if (!_hasLoadedSnapshot) RefreshFromHost();
        };
    }

    /// <summary>Loads current lists and shows the administration dialog modally.</summary>
    public DialogResult Open(IWin32Window? owner = null)
    {
        RefreshFromHost();
        return owner is null ? ShowDialog() : ShowDialog(owner);
    }

    public void RefreshFromHost()
    {
        _loading = true;
        try
        {
            _snapshot = _host.LoadSnapshot();
            foreach (var pair in _selectedLists)
            {
                pair.Value.Items.Clear();
                if (_snapshot.Rules.TryGetValue(pair.Key, out var values))
                    pair.Value.Items.AddRange(values.Cast<object>().ToArray());
                _saveButtons[pair.Key].Enabled = false;
            }
            foreach (var pair in _availableLists)
            {
                pair.Value.Items.Clear();
                if (_snapshot.Choices.TryGetValue(pair.Key, out var values))
                    pair.Value.Items.AddRange(values.Cast<object>().ToArray());
            }
            _selectedItemSources.Items.Clear();
            _selectedItemSources.Items.AddRange(_snapshot.DisabledItemSourceRules.Cast<object>().ToArray());
            _availableItemSources.Items.Clear();
            _availableItemSources.Items.AddRange(
                ViewListItemSourcePolicy.CreateAvailableChoices(_snapshot.StandardItemNames).Cast<object>().ToArray());
            _saveItemSources.Enabled = false;
            _nameFilter.Lines = _snapshot.NameFilter.ToArray();
            _inputFilter.Lines = _snapshot.InputBoxFilter.ToArray();
            _moveSuperPick.Checked = _snapshot.MoveSuperGuardPickItem;
            _moveSuperAttackMonster.Checked = _snapshot.MoveSuperGuardAttackMonster;
            _moveSuperAttackPet.Checked = _snapshot.MoveSuperGuardAttackPet;
            _moveArcherPick.Checked = _snapshot.MoveArcherGuardPickItem;
            _verifyChars.Text = _snapshot.VerifyCodeCharacters;
            _verifyLength.Value = ClampNumeric(_verifyLength, _snapshot.VerifyCodeLength);
            _verifyTimeout.Value = ClampNumeric(_verifyTimeout, _snapshot.VerifyCodeTimeout);
            _verifyRefresh.Value = ClampNumeric(_verifyRefresh, _snapshot.VerifyCodeRefreshCount);
            _verifyFailure.Value = ClampNumeric(_verifyFailure, _snapshot.VerifyCodeFailCount);
            _previewDuration.Value = ClampNumeric(_previewDuration, _snapshot.PreviewMonsterShowTime);
            foreach (var kind in _bindingGrids.Keys) LoadBindingGrid(kind);
            LoadDropGrid();
            LoadAdminGrid();
            LoadPreviewGrid();
            _tabs.SelectedIndex = 0;
            if (_pagesTree.Nodes.Count > 0)
                _pagesTree.SelectedNode = _pagesTree.Nodes[0];
        }
        finally { _loading = false; }
        _hasLoadedSnapshot = true;
    }

    private static decimal ClampNumeric(NumericUpDown control, int value) =>
        Math.Max(control.Minimum, Math.Min(control.Maximum, value));

    private void BuildPages()
    {
        AddRulePage("禁止制造物品", ViewListCategory.DisabledCraftItems, ViewListCategory.DisabledCraftItems);
        AddRulePage("允许制造物品", ViewListCategory.EnabledCraftItems, ViewListCategory.EnabledCraftItems);
        AddRulePage("游戏日志过滤", ViewListCategory.GameLogItems, ViewListCategory.GameLogItems);
        AddRulePage("禁止传送地图", ViewListCategory.DisabledMoveMaps, ViewListCategory.DisabledMoveMaps);
        AddBindingPage("物品帐号绑定", ViewListBindingKind.Account);
        AddBindingPage("物品人物绑定", ViewListBindingKind.Character);
        AddBindingPage("物品 IP 绑定", ViewListBindingKind.IpAddress);
        AddMoveGuardPage("巡逻怪捡取物品");
        AddDropPage("怪物爆物品限制");
        AddRulePage("禁止取下物品", ViewListCategory.DisabledTakeOffItems, ViewListCategory.DisabledTakeOffItems);
        AddRulePage("禁止清理怪物", ViewListCategory.NoClearMonsters, ViewListCategory.NoClearMonsters);
        AddAdminPage("管理员列表");
        AddRulePage("允许捡取物品", ViewListCategory.EnabledPickUpItems, ViewListCategory.EnabledPickUpItems);
        AddRulePage("优先捡取物品", ViewListCategory.PriorityPickUpItems, ViewListCategory.PriorityPickUpItems);
        AddFilterPage("字符过滤列表");
        AddItemSourcePage("禁止显示装备出处");
        AddVerifyPage("验证码设置");
        AddPreviewPage("允许透视怪物");
        AddRulePage("禁止范围拾取", ViewListCategory.DisabledRangePickItems, ViewListCategory.DisabledRangePickItems);
        AddRulePage("禁止自动入包", ViewListCategory.DisabledAutoDropToBagItems, ViewListCategory.DisabledAutoDropToBagItems);
    }

    private void AddRulePage(string caption, ViewListCategory category, ViewListCategory choicesKey)
    {
        var page = new TabPage(caption);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = new Padding(8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        var source = NewListBox();
        var target = NewListBox();
        _availableLists[choicesKey] = source;
        _selectedLists[category] = target;
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var add = NewButton("添加选中 →");
        var addAll = NewButton("全部添加 →");
        var remove = NewButton("删除选中");
        var clear = NewButton("全部删除");
        var save = NewButton("保存");
        save.Enabled = false;
        _saveButtons[category] = save;
        add.Click += (_, _) => { CopySelected(source, target); MarkChanged(category); };
        addAll.Click += (_, _) => { target.Items.Clear(); target.Items.AddRange(source.Items.Cast<object>().ToArray()); MarkChanged(category); };
        remove.Click += (_, _) => { RemoveSelected(target); MarkChanged(category); };
        clear.Click += (_, _) => { target.Items.Clear(); MarkChanged(category); };
        save.Click += (_, _) => SaveRuleList(category, target);
        actions.Controls.AddRange([add, addAll, remove, clear, save]);
        layout.Controls.Add(LabeledList("可选列表", source), 0, 0);
        layout.Controls.Add(actions, 1, 0);
        layout.Controls.Add(LabeledList("配置列表", target), 2, 0);
        page.Controls.Add(layout);
        AddPage(caption, page);
    }

    private void AddItemSourcePage(string caption)
    {
        var page = new TabPage(caption);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = new Padding(8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        _availableItemSources = NewListBox();
        _availableItemSources.DisplayMember = nameof(ViewListItemSource.ChoiceText);
        _selectedItemSources = NewListBox();
        _selectedItemSources.DisplayMember = nameof(ViewListItemSource.RuleText);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var add = NewButton("添加选中 →");
        var addAll = NewButton("全部添加 →");
        var remove = NewButton("删除选中");
        var clear = NewButton("全部删除");
        _saveItemSources = NewButton("保存");
        _saveItemSources.Enabled = false;
        add.Click += (_, _) => { CopySelectedItemSources(); _saveItemSources.Enabled = true; };
        addAll.Click += (_, _) =>
        {
            _selectedItemSources.Items.Clear();
            _selectedItemSources.Items.AddRange(_availableItemSources.Items.Cast<object>().ToArray());
            _saveItemSources.Enabled = true;
        };
        remove.Click += (_, _) => { RemoveSelected(_selectedItemSources); _saveItemSources.Enabled = true; };
        clear.Click += (_, _) => { _selectedItemSources.Items.Clear(); _saveItemSources.Enabled = true; };
        _saveItemSources.Click += (_, _) => SaveItemSources();
        actions.Controls.AddRange([add, addAll, remove, clear, _saveItemSources]);
        layout.Controls.Add(LabeledList("可选列表", _availableItemSources), 0, 0);
        layout.Controls.Add(actions, 1, 0);
        layout.Controls.Add(LabeledList("配置列表", _selectedItemSources), 2, 0);
        page.Controls.Add(layout);
        AddPage(caption, page);
    }

    private void CopySelectedItemSources()
    {
        var updated = ViewListItemSourcePolicy.AddSelected(
            _selectedItemSources.Items.Cast<ViewListItemSource>(),
            _availableItemSources.SelectedItems.Cast<ViewListItemSource>());
        _selectedItemSources.Items.Clear();
        _selectedItemSources.Items.AddRange(updated.Cast<object>().ToArray());
    }

    private void SaveItemSources()
    {
        var values = ViewListItemSourcePolicy.SortForSave(
            _selectedItemSources.Items.Cast<ViewListItemSource>());
        _snapshot.DisabledItemSourceRules = values.ToList();
        _host.SaveDisabledItemSources(values);
        _saveItemSources.Enabled = false;
    }

    private void AddMoveGuardPage(string caption)
    {
        var page = new TabPage(caption);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 70)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
        var source = NewListBox(); var target = NewListBox();
        _availableLists[ViewListCategory.MoveGuardPickItems] = source;
        _selectedLists[ViewListCategory.MoveGuardPickItems] = target;
        var lists = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44)); lists.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120)); lists.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        var add = NewButton("添加选中 →"); var addAll = NewButton("全部添加 →"); var remove = NewButton("删除选中"); var clear = NewButton("全部删除"); var save = NewButton("保存"); save.Enabled = false;
        _saveButtons[ViewListCategory.MoveGuardPickItems] = save;
        add.Click += (_, _) => { CopySelected(source, target); MarkChanged(ViewListCategory.MoveGuardPickItems); };
        addAll.Click += (_, _) => { target.Items.Clear(); target.Items.AddRange(source.Items.Cast<object>().ToArray()); MarkChanged(ViewListCategory.MoveGuardPickItems); };
        remove.Click += (_, _) => { RemoveSelected(target); MarkChanged(ViewListCategory.MoveGuardPickItems); };
        clear.Click += (_, _) => { target.Items.Clear(); MarkChanged(ViewListCategory.MoveGuardPickItems); };
        save.Click += (_, _) => SaveRuleList(ViewListCategory.MoveGuardPickItems, target);
        actions.Controls.AddRange([add, addAll, remove, clear, save]);
        lists.Controls.Add(LabeledList("物品列表", source), 0, 0); lists.Controls.Add(actions, 1, 0); lists.Controls.Add(LabeledList("允许捡取列表", target), 2, 0);
        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown };
        _moveSuperPick = new CheckBox { Text = "超级卫士允许捡物品", AutoSize = true };
        _moveSuperAttackMonster = new CheckBox { Text = "超级卫士攻击怪物", AutoSize = true };
        _moveSuperAttackPet = new CheckBox { Text = "超级卫士攻击宝宝", AutoSize = true };
        _moveArcherPick = new CheckBox { Text = "弓箭手卫士允许捡物品", AutoSize = true };
        _moveSuperPick.CheckedChanged += (_, _) => PersistMoveOption("MoveSuperGuardPickItem", _moveSuperPick.Checked);
        _moveSuperAttackMonster.CheckedChanged += (_, _) => PersistMoveOption("MoveSuperGuardAttackMon", _moveSuperAttackMonster.Checked);
        _moveSuperAttackPet.CheckedChanged += (_, _) => PersistMoveOption("MoveSuperGuardAttackBB", _moveSuperAttackPet.Checked);
        _moveArcherPick.CheckedChanged += (_, _) => PersistMoveOption("MoveArcherGuardPickItem", _moveArcherPick.Checked);
        options.Controls.AddRange([_moveSuperPick, _moveSuperAttackMonster, _moveSuperAttackPet, _moveArcherPick]);
        root.Controls.Add(lists, 0, 0); root.Controls.Add(options, 0, 1); page.Controls.Add(root); AddPage(caption, page);
    }

    private void PersistMoveOption(string key, bool value)
    {
        if (_loading) return;
        _host.WriteBool(key, value);
        switch (key)
        {
            case "MoveSuperGuardPickItem": _snapshot.MoveSuperGuardPickItem = value; break;
            case "MoveSuperGuardAttackMon": _snapshot.MoveSuperGuardAttackMonster = value; break;
            case "MoveSuperGuardAttackBB": _snapshot.MoveSuperGuardAttackPet = value; break;
            case "MoveArcherGuardPickItem": _snapshot.MoveArcherGuardPickItem = value; break;
        }
    }

    private void AddBindingPage(string caption, ViewListBindingKind kind)
    {
        var page = new TabPage(caption);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 70));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 30));
        var grid = NewGrid();
        grid.Columns.Add("ItemName", "物品名称");
        grid.Columns.Add("ItemIndex", "物品 IDX");
        grid.Columns.Add("MakeIndex", "物品系列号");
        grid.Columns.Add("BoundValue", kind switch { ViewListBindingKind.Account => "绑定帐号", ViewListBindingKind.Character => "绑定人物", _ => "绑定 IP" });
        grid.SelectionChanged += (_, _) => LoadBindingEditorFromSelection(kind, grid);
        _bindingGrids[kind] = grid;
        var editor = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true };
        var bindingItemName = new TextBox { Width = 165, ReadOnly = true };
        var bindingItemIndex = NewNumeric(0, int.MaxValue, 0, 115);
        var bindingMakeIndex = NewNumeric(0, int.MaxValue, 0, 115);
        var bindingValue = new TextBox { Width = 180 };
        _bindingEditors[kind] = (bindingItemName, bindingItemIndex, bindingMakeIndex, bindingValue);
        editor.Controls.AddRange([
            Labeled("物品", bindingItemName), Labeled("IDX", bindingItemIndex),
            Labeled("系列号", bindingMakeIndex), Labeled("绑定值", bindingValue),
            NewButton("从物品名选择", () => ChooseItemName(kind)),
            NewButton("添加", () => AddBinding(kind)), NewButton("修改", () => ModifyBinding(kind)),
            NewButton("删除", () => DeleteBinding(kind)), NewButton("刷新", () => LoadBindingGrid(kind))
        ]);
        root.Controls.Add(grid, 0, 0);
        page.Enter += (_, _) => LoadBindingGrid(kind);
        root.Controls.Add(editor, 0, 1);
        page.Controls.Add(root);
        AddPage(caption, page);
    }

    private void AddDropPage(string caption)
    {
        var page = new TabPage(caption);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 78));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 22));
        _dropGrid = NewGrid(); _dropGrid.ReadOnly = false;
        _dropGrid.Columns.Add("ItemName", "物品名称");
        _dropGrid.Columns.Add("DropCount", "爆数量");
        _dropGrid.Columns.Add("CountLimit", "限制数量");
        _dropGrid.Columns.Add("NoDropCount", "未爆数量");
        _dropGrid.Columns.Add("ClearDay", "清零天数");
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        actions.Controls.AddRange([NewButton("添加", AddDropRule), NewButton("删除", DeleteDropRule), NewButton("刷新", LoadDropGrid), NewButton("保存", SaveDropGrid)]);
        root.Controls.Add(_dropGrid, 0, 0); root.Controls.Add(actions, 0, 1);
        page.Controls.Add(root); AddPage(caption, page);
    }

    private void AddAdminPage(string caption)
    {
        var page = new TabPage(caption);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 78)); root.RowStyles.Add(new RowStyle(SizeType.Percent, 22));
        _adminGrid = NewGrid();
        _adminGrid.Columns.Add("CharacterName", "角色名称"); _adminGrid.Columns.Add("Level", "角色等级");
        _adminGrid.Columns.Add("IpAddress", "登录 IP");
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        actions.Controls.AddRange([NewButton("添加", AddAdmin), NewButton("修改", ModifyAdmin), NewButton("删除", DeleteAdmin), NewButton("保存", () => _host.SaveAdmins(_snapshot.Admins.ToArray()))]);
        root.Controls.Add(_adminGrid, 0, 0); root.Controls.Add(actions, 0, 1); page.Controls.Add(root); AddPage(caption, page);
    }

    private void AddFilterPage(string caption)
    {
        var page = new TabPage(caption);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 2, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 90)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        _nameFilter = new TextBox { Multiline = true, ScrollBars = ScrollBars.Both, Dock = DockStyle.Fill, AcceptsReturn = true };
        _inputFilter = new TextBox { Multiline = true, ScrollBars = ScrollBars.Both, Dock = DockStyle.Fill, AcceptsReturn = true };
        root.Controls.Add(LabeledList("禁止装备改名、行会名/封号、商店名包含字符（每行一个）", _nameFilter), 0, 0);
        root.Controls.Add(LabeledList("禁止自定义输入框包含字符（每行一个）", _inputFilter), 1, 0);
        var save = NewButton("保存", SaveFilters); root.Controls.Add(save, 1, 1); page.Controls.Add(root); AddPage(caption, page);
    }

    private void AddVerifyPage(string caption)
    {
        var page = new TabPage(caption);
        var grid = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, RowCount = 5, Padding = new Padding(16), AutoSize = true };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36)); grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        _verifyChars = new TextBox { Dock = DockStyle.Fill };
        _verifyLength = NewNumeric(0, 100, 0, 160); _verifyTimeout = NewNumeric(0, 100000, 0, 160);
        _verifyRefresh = NewNumeric(0, 100000, 0, 160); _verifyFailure = NewNumeric(0, 100000, 0, 160);
        AddSettingRow(grid, 0, "验证码字符", _verifyChars); AddSettingRow(grid, 1, "验证码长度", _verifyLength);
        AddSettingRow(grid, 2, "超时时间", _verifyTimeout); AddSettingRow(grid, 3, "刷新次数", _verifyRefresh);
        AddSettingRow(grid, 4, "失败次数", _verifyFailure);
        var button = NewButton("确定", SaveVerifySettings); button.Top = 230; button.Left = 20;
        page.Controls.Add(button); page.Controls.Add(grid); AddPage(caption, page);
    }

    private void AddPreviewPage(string caption)
    {
        var page = new TabPage(caption);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, Padding = new Padding(8) };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 80)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 50)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        _previewGrid = NewGrid(); _previewGrid.ReadOnly = false; _previewGrid.Columns.Add("MonsterName", "怪物名称"); _previewGrid.Columns.Add("RefreshMinutes", "刷新间隔（分钟）");
        _previewDuration = NewNumeric(0, 100000, 0, 150); _previewDuration.ValueChanged += (_, _) => { if (!_loading) _host.WriteInteger("PreviewMonItemShowTime", (int)_previewDuration.Value); };
        var time = new FlowLayoutPanel { Dock = DockStyle.Fill }; time.Controls.AddRange([new Label { Text = "透视物品显示时间（秒）", AutoSize = true, Padding = new Padding(3, 8, 0, 0) }, _previewDuration]);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill };
        actions.Controls.AddRange([NewButton("添加", AddPreviewMonster), NewButton("删除", DeletePreviewMonster), NewButton("全部删除", () => { _snapshot.PreviewMonsters.Clear(); LoadPreviewGrid(); }), NewButton("保存", SavePreviewGrid)]);
        root.Controls.Add(_previewGrid, 0, 0); root.Controls.Add(time, 0, 1); root.Controls.Add(actions, 0, 2); page.Controls.Add(root); AddPage(caption, page);
    }

    private void AddPage(string caption, TabPage page)
    {
        _tabs.TabPages.Add(page);
        _pagesTree.Nodes.Add(new TreeNode(caption) { Tag = _tabs.TabPages.Count - 1 });
    }

    private void LoadBindingGrid(ViewListBindingKind kind)
    {
        if (!_bindingGrids.TryGetValue(kind, out var grid) || grid.Columns.Count == 0) return;
        grid.Rows.Clear();
        foreach (var row in _snapshot.Bindings.Where(x => x.Kind == kind))
            grid.Rows.Add(row.ItemName, row.ItemIndex, row.MakeIndex, row.BoundValue);
    }

    private void LoadBindingEditorFromSelection(ViewListBindingKind kind, DataGridView grid)
    {
        if (! _bindingEditors.TryGetValue(kind, out var editor) || grid.CurrentRow is not { Index: >= 0 } row || row.IsNewRow) return;
        editor.ItemName.Text = Convert.ToString(row.Cells[0].Value, CultureInfo.InvariantCulture) ?? "";
        editor.ItemIndex.Value = ClampNumeric(editor.ItemIndex, ParseInt(row.Cells[1].Value));
        editor.MakeIndex.Value = ClampNumeric(editor.MakeIndex, ParseInt(row.Cells[2].Value));
        editor.BoundValue.Text = Convert.ToString(row.Cells[3].Value, CultureInfo.InvariantCulture) ?? "";
    }

    private void ChooseItemName(ViewListBindingKind kind)
    {
        var picker = new Form { Text = "选择物品", StartPosition = FormStartPosition.CenterParent, Width = 360, Height = 460 };
        var list = NewListBox(); list.Dock = DockStyle.Fill; list.Items.AddRange(_snapshot.ItemNames.Cast<object>().ToArray());
        var ok = new Button { Text = "确定", Dock = DockStyle.Bottom, Height = 34, DialogResult = DialogResult.OK };
        picker.Controls.Add(list); picker.Controls.Add(ok); picker.AcceptButton = ok;
        if (picker.ShowDialog(this) == DialogResult.OK && list.SelectedItem is not null) _bindingEditors[kind].ItemName.Text = list.SelectedItem.ToString();
    }

    private void AddBinding(ViewListBindingKind kind)
    {
        var row = ReadBindingEditor(kind);
        if (row is null) return;
        if (_snapshot.Bindings.Any(x => x.Kind == kind && x.ItemIndex == row.ItemIndex && x.MakeIndex == row.MakeIndex && string.Equals(x.BoundValue, row.BoundValue, StringComparison.OrdinalIgnoreCase)))
        { MessageBox.Show(this, "该绑定规则已存在。", Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        _snapshot.Bindings.Insert(0, row); LoadBindingGrid(kind); _host.SaveBindings(kind, _snapshot.Bindings.Where(x => x.Kind == kind).ToArray());
    }

    private void ModifyBinding(ViewListBindingKind kind)
    {
        if (!_bindingGrids.TryGetValue(kind, out var grid) || grid.CurrentRow is not { Index: >= 0 } gridRow || gridRow.IsNewRow) return;
        var rows = _snapshot.Bindings.Where(x => x.Kind == kind).ToList();
        var old = rows[gridRow.Index]; var updated = ReadBindingEditor(kind); if (updated is null) return;
        var index = _snapshot.Bindings.IndexOf(old); _snapshot.Bindings[index] = updated; LoadBindingGrid(kind);
        _host.SaveBindings(kind, _snapshot.Bindings.Where(x => x.Kind == kind).ToArray());
    }

    private void DeleteBinding(ViewListBindingKind kind)
    {
        if (!_bindingGrids.TryGetValue(kind, out var grid) || grid.CurrentRow is not { Index: >= 0 } gridRow || gridRow.IsNewRow) return;
        var rows = _snapshot.Bindings.Where(x => x.Kind == kind).ToList();
        if (gridRow.Index >= rows.Count) return;
        _snapshot.Bindings.Remove(rows[gridRow.Index]); LoadBindingGrid(kind); _host.SaveBindings(kind, _snapshot.Bindings.Where(x => x.Kind == kind).ToArray());
    }

    private ViewListItemBinding? ReadBindingEditor(ViewListBindingKind kind)
    {
        var editor = _bindingEditors[kind];
        var itemName = editor.ItemName.Text.Trim(); var bound = editor.BoundValue.Text.Trim();
        if (itemName.Length == 0 || bound.Length == 0) { MessageBox.Show(this, "物品名称与绑定值不能为空。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return null; }
        if (kind == ViewListBindingKind.IpAddress && !IPAddress.TryParse(bound, out _))
        { MessageBox.Show(this, "IP 地址格式无效。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return null; }
        return new ViewListItemBinding(kind, itemName, (int)editor.ItemIndex.Value, (int)editor.MakeIndex.Value, bound);
    }

    private void LoadDropGrid()
    {
        if (_dropGrid.Columns.Count == 0) return;
        _dropGrid.Rows.Clear();
        foreach (var row in _snapshot.MonsterDropRules)
            _dropGrid.Rows.Add(row.ItemName, row.DropCount, row.CountLimit, row.NoDropCount, row.ClearDays);
    }

    private void AddDropRule()
    {
        using var dialog = new DropRuleDialog(_snapshot.ItemNames);
        if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Rule is null) return;
        _snapshot.MonsterDropRules.Add(dialog.Rule); LoadDropGrid(); _host.SaveMonsterDropRules(_snapshot.MonsterDropRules.ToArray());
    }

    private void DeleteDropRule()
    {
        if (_dropGrid.CurrentRow is not { Index: >= 0 } row || row.IsNewRow || row.Index >= _snapshot.MonsterDropRules.Count) return;
        _snapshot.MonsterDropRules.RemoveAt(row.Index); LoadDropGrid(); _host.SaveMonsterDropRules(_snapshot.MonsterDropRules.ToArray());
    }

    private void SaveDropGrid()
    {
        var parsed = new List<ViewListMonsterDropRule>();
        foreach (DataGridViewRow row in _dropGrid.Rows)
        {
            if (row.IsNewRow) continue;
            parsed.Add(new ViewListMonsterDropRule(Convert.ToString(row.Cells[0].Value) ?? "", ParseInt(row.Cells[1].Value), ParseInt(row.Cells[2].Value), ParseInt(row.Cells[3].Value), ParseInt(row.Cells[4].Value)));
        }
        _snapshot.MonsterDropRules = parsed; _host.SaveMonsterDropRules(parsed); LoadDropGrid();
    }

    private void LoadAdminGrid()
    {
        if (_adminGrid.Columns.Count == 0) return;
        _adminGrid.Rows.Clear(); foreach (var row in _snapshot.Admins) _adminGrid.Rows.Add(row.CharacterName, row.Level, row.IpAddress);
    }

    private void AddAdmin()
    {
        using var dialog = new BindingEditorDialog("添加管理员"); if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Admin is null) return;
        _snapshot.Admins.Add(dialog.Admin); LoadAdminGrid(); SaveAdminSnapshot();
    }
    private void ModifyAdmin()
    {
        if (_adminGrid.CurrentRow is not { Index: >= 0 } row || row.IsNewRow || row.Index >= _snapshot.Admins.Count) return;
        using var dialog = new BindingEditorDialog("修改管理员", _snapshot.Admins[row.Index]); if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Admin is null) return;
        _snapshot.Admins[row.Index] = dialog.Admin; LoadAdminGrid(); SaveAdminSnapshot();
    }
    private void DeleteAdmin()
    {
        if (_adminGrid.CurrentRow is not { Index: >= 0 } row || row.IsNewRow || row.Index >= _snapshot.Admins.Count) return;
        _snapshot.Admins.RemoveAt(row.Index); LoadAdminGrid(); SaveAdminSnapshot();
    }
    private void SaveAdminSnapshot() => _host.SaveAdmins(_snapshot.Admins.ToArray());

    private void SaveFilters()
    {
        _snapshot.NameFilter = NormalizeFilter(_nameFilter.Lines);
        _snapshot.InputBoxFilter = NormalizeFilter(_inputFilter.Lines);
        _host.SaveNameFilters(_snapshot.NameFilter, _snapshot.InputBoxFilter);
    }

    private static List<string> NormalizeFilter(IEnumerable<string> lines)
    {
        var result = new List<string>();
        var culture = CultureInfo.CurrentCulture;
        var seen = new HashSet<string>(StringComparer.Create(culture, ignoreCase: true));
        foreach (var line in lines)
        {
            var value = culture.TextInfo.ToLower(line);
            if (seen.Add(value)) result.Add(value);
        }
        return result;
    }

    private void SaveVerifySettings()
    {
        _snapshot.VerifyCodeCharacters = _verifyChars.Text;
        _snapshot.VerifyCodeLength = (int)_verifyLength.Value;
        _snapshot.VerifyCodeTimeout = (int)_verifyTimeout.Value;
        _snapshot.VerifyCodeRefreshCount = (int)_verifyRefresh.Value;
        _snapshot.VerifyCodeFailCount = (int)_verifyFailure.Value;
        _host.SaveVerifyCodeSettings(_snapshot.VerifyCodeCharacters, _snapshot.VerifyCodeLength, _snapshot.VerifyCodeTimeout, _snapshot.VerifyCodeRefreshCount, _snapshot.VerifyCodeFailCount);
    }

    private void LoadPreviewGrid()
    {
        if (_previewGrid.Columns.Count == 0) return;
        _previewGrid.Rows.Clear(); foreach (var row in _snapshot.PreviewMonsters) _previewGrid.Rows.Add(row.MonsterName, row.RefreshMinutes);
    }
    private void AddPreviewMonster()
    {
        var selected = SelectValueDialog("选择怪物", _snapshot.MonsterNames); if (selected is null) return;
        if (_snapshot.PreviewMonsters.Any(x => Wave8_065_UserShopViewDelphiTextPolicy.SameText(
                x.MonsterName, selected, CultureInfo.CurrentCulture))) return;
        _snapshot.PreviewMonsters.Add(new ViewListPreviewMonster(selected, 0)); LoadPreviewGrid();
    }
    private void DeletePreviewMonster()
    {
        if (_previewGrid.CurrentRow is not { Index: >= 0 } row || row.IsNewRow || row.Index >= _snapshot.PreviewMonsters.Count) return;
        _snapshot.PreviewMonsters.RemoveAt(row.Index); LoadPreviewGrid();
    }
    private void SavePreviewGrid()
    {
        var rows = new List<ViewListPreviewMonster>();
        foreach (DataGridViewRow row in _previewGrid.Rows)
        {
            if (row.IsNewRow) continue;
            rows.Add(new ViewListPreviewMonster(Convert.ToString(row.Cells[0].Value) ?? "", ParseInt(row.Cells[1].Value)));
        }
        rows.Sort((a, b) => string.Compare(a.MonsterName, b.MonsterName, StringComparison.CurrentCulture));
        _snapshot.PreviewMonsters = rows; _host.SavePreviewMonsters(rows);
    }

    private void SaveRuleList(ViewListCategory category, ListBox target)
    {
        var values = target.Items.Cast<string>().OrderBy(x => x, StringComparer.CurrentCulture).ToArray();
        _snapshot.Rules[category] = values.ToList();
        _host.SaveRuleList(category, values);
        _saveButtons[category].Enabled = false;
    }

    private void MarkChanged(ViewListCategory category)
    {
        if (!_loading && _saveButtons.TryGetValue(category, out var button)) button.Enabled = true;
    }

    private static void CopySelected(ListBox source, ListBox target)
    {
        foreach (var selected in source.SelectedItems.Cast<string>())
            if (!target.Items.Contains(selected)) target.Items.Add(selected);
    }
    private static void RemoveSelected(ListBox list)
    {
        for (var i = list.SelectedIndices.Count - 1; i >= 0; i--) list.Items.RemoveAt(list.SelectedIndices[i]);
    }

    private static ListBox NewListBox() => new() { Dock = DockStyle.Fill, SelectionMode = SelectionMode.MultiExtended, IntegralHeight = false, HorizontalScrollbar = true };
    private static Button NewButton(string text, Action? action = null)
    {
        var button = new Button { Text = text, Width = 104, Height = 32, Margin = new Padding(4) };
        if (action is not null) button.Click += (_, _) => action();
        return button;
    }
    private static DataGridView NewGrid() => new()
    {
        Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, MultiSelect = false,
        ReadOnly = true, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect
    };
    private static Control LabeledList(string label, Control list)
    {
        var group = new GroupBox { Text = label, Dock = DockStyle.Fill, Padding = new Padding(8) };
        group.Controls.Add(list); return group;
    }
    private static Control Labeled(string label, Control control)
    {
        var panel = new Panel { Width = control.Width + 60, Height = 48, Margin = new Padding(3) };
        panel.Controls.Add(new Label { Text = label, Left = 0, Top = 5, Width = 58, AutoSize = false }); control.Left = 60; control.Top = 2; panel.Controls.Add(control); return panel;
    }
    private static NumericUpDown NewNumeric(decimal min, decimal max, decimal value, int width) => new() { Minimum = min, Maximum = max, Value = value, Width = width, ThousandsSeparator = false };
    private static void AddSettingRow(TableLayoutPanel panel, int row, string label, Control control)
    {
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        panel.Controls.Add(new Label { Text = label, Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft }, 0, row);
        control.Dock = DockStyle.Left; panel.Controls.Add(control, 1, row);
    }

    private static int ParseInt(object? value) => int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;

    private string? SelectValueDialog(string title, IReadOnlyList<string> values)
    {
        using var dialog = new Form { Text = title, StartPosition = FormStartPosition.CenterParent, Width = 360, Height = 460 };
        var list = NewListBox(); list.Dock = DockStyle.Fill; list.SelectionMode = SelectionMode.One; list.Items.AddRange(values.Cast<object>().ToArray());
        var accept = new Button { Text = "确定", Dock = DockStyle.Bottom, Height = 34, DialogResult = DialogResult.OK };
        dialog.Controls.Add(list); dialog.Controls.Add(accept); dialog.AcceptButton = accept;
        return dialog.ShowDialog(this) == DialogResult.OK ? list.SelectedItem?.ToString() : null;
    }
}

public enum ViewListCategory
{
    DisabledCraftItems, EnabledCraftItems, GameLogItems, DisabledMoveMaps,
    MoveGuardPickItems, DisabledTakeOffItems, NoClearMonsters, EnabledPickUpItems,
    PriorityPickUpItems, DisabledItemSources, DisabledRangePickItems, DisabledAutoDropToBagItems
}
public enum ViewListBindingKind { Account, Character, IpAddress }

public sealed class ViewListSnapshot
{
    public Dictionary<ViewListCategory, List<string>> Rules { get; init; } = new();
    public Dictionary<ViewListCategory, List<string>> Choices { get; init; } = new();
    public List<string> ItemNames { get; init; } = new();
    /// <summary>Names in UserEngine.StdItemList order; the ordinal is persisted as ItemIdx.</summary>
    public List<string> StandardItemNames { get; init; } = new();
    public List<ViewListItemSource> DisabledItemSourceRules { get; set; } = new();
    public List<string> MonsterNames { get; init; } = new();
    public List<ViewListItemBinding> Bindings { get; init; } = new();
    public List<ViewListMonsterDropRule> MonsterDropRules { get; set; } = new();
    public List<ViewListAdmin> Admins { get; set; } = new();
    public List<ViewListPreviewMonster> PreviewMonsters { get; set; } = new();
    public List<string> NameFilter { get; set; } = new();
    public List<string> InputBoxFilter { get; set; } = new();
    public bool MoveSuperGuardPickItem { get; set; }
    public bool MoveSuperGuardAttackMonster { get; set; }
    public bool MoveSuperGuardAttackPet { get; set; }
    public bool MoveArcherGuardPickItem { get; set; }
    public int VerifyCodeLength { get; set; }
    public int VerifyCodeTimeout { get; set; }
    public int VerifyCodeRefreshCount { get; set; }
    public int VerifyCodeFailCount { get; set; }
    public int PreviewMonsterShowTime { get; init; }
    public string VerifyCodeCharacters { get; set; } = string.Empty;
}

public sealed record ViewListItemBinding(ViewListBindingKind Kind, string ItemName, int ItemIndex, int MakeIndex, string BoundValue);
public sealed record ViewListItemSource(int ItemIndex, string ItemName)
{
    public string ChoiceText => ItemName;
    public string RuleText => $"{ItemIndex}  {ItemName}";
}

/// <summary>
/// Keeps the Delphi ViewList item-source rule's zero-based StdItemList index attached
/// to its display value. The persisted TSortItem.ItemIdx is this ordinal, while runtime
/// item wIndex is one-based and is compared after subtracting one.
/// </summary>
internal static class ViewListItemSourcePolicy
{
    public static IReadOnlyList<ViewListItemSource> CreateAvailableChoices(IEnumerable<string> standardItemNames)
    {
        ArgumentNullException.ThrowIfNull(standardItemNames);
        var choices = new List<ViewListItemSource>();
        foreach (var name in standardItemNames)
            choices.Add(new ViewListItemSource(choices.Count, name));
        return choices;
    }

    public static IReadOnlyList<ViewListItemSource> AddSelected(
        IEnumerable<ViewListItemSource> current,
        IEnumerable<ViewListItemSource> selected)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(selected);
        var result = current.ToList();
        var indexes = result.Select(item => item.ItemIndex).ToHashSet();
        foreach (var item in selected)
            if (indexes.Add(item.ItemIndex)) result.Add(item);
        return result;
    }

    public static IReadOnlyList<ViewListItemSource> SortForSave(IEnumerable<ViewListItemSource> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.OrderBy(item => item.ItemIndex).ToArray();
    }
}
public sealed record ViewListMonsterDropRule(string ItemName, int DropCount, int CountLimit, int NoDropCount, int ClearDays);
public sealed record ViewListAdmin(string CharacterName, int Level, string IpAddress);
public sealed record ViewListPreviewMonster(string MonsterName, int RefreshMinutes);

/// <summary>Host adapter for Delphi M2Share lists, UserEngine data and Save* routines.</summary>
public interface IViewListHost
{
    ViewListSnapshot LoadSnapshot();
    void SaveRuleList(ViewListCategory category, IReadOnlyList<string> values);
    void SaveDisabledItemSources(IReadOnlyList<ViewListItemSource> values);
    void SaveBindings(ViewListBindingKind kind, IReadOnlyList<ViewListItemBinding> values);
    void SaveMonsterDropRules(IReadOnlyList<ViewListMonsterDropRule> values);
    void SaveAdmins(IReadOnlyList<ViewListAdmin> values);
    void SavePreviewMonsters(IReadOnlyList<ViewListPreviewMonster> values);
    void SaveNameFilters(IReadOnlyList<string> nameFilters, IReadOnlyList<string> inputBoxFilters);
    void SaveVerifyCodeSettings(string characters, int length, int timeout, int refreshCount, int failCount);
    void WriteBool(string setupKey, bool value);
    void WriteInteger(string setupKey, int value);
}

internal sealed class BindingEditorDialog : Form
{
    private readonly TextBox _name = new() { Width = 160 };
    private readonly TextBox _ip = new() { Width = 160 };
    private readonly NumericUpDown _level = new() { Minimum = 0, Maximum = 100000, Width = 120 };
    public ViewListAdmin? Admin { get; private set; }
    public BindingEditorDialog(string title, ViewListAdmin? current = null)
    {
        Text = title; Width = 390; Height = 210; StartPosition = FormStartPosition.CenterParent;
        if (current is not null) { _name.Text = current.CharacterName; _ip.Text = current.IpAddress; _level.Value = Math.Max(0, Math.Min(100000, current.Level)); }
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4, Padding = new Padding(12) };
        layout.Controls.Add(new Label { Text = "角色名称", AutoSize = true }, 0, 0); layout.Controls.Add(_name, 1, 0);
        layout.Controls.Add(new Label { Text = "角色等级", AutoSize = true }, 0, 1); layout.Controls.Add(_level, 1, 1);
        layout.Controls.Add(new Label { Text = "登录 IP", AutoSize = true }, 0, 2); layout.Controls.Add(_ip, 1, 2);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.None }; ok.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_name.Text)) { MessageBox.Show(this, "角色名称不能为空。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Admin = new ViewListAdmin(_name.Text.Trim(), (int)_level.Value, _ip.Text.Trim()); DialogResult = DialogResult.OK; Close();
        };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel };
        buttons.Controls.AddRange([ok, cancel]); layout.Controls.Add(buttons, 1, 3); Controls.Add(layout); AcceptButton = ok; CancelButton = cancel;
    }
}

internal sealed class DropRuleDialog : Form
{
    private readonly ComboBox _item = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190 };
    private readonly NumericUpDown _drop = new() { Minimum = 0, Maximum = int.MaxValue, Width = 120 };
    private readonly NumericUpDown _limit = new() { Minimum = 0, Maximum = int.MaxValue, Width = 120 };
    private readonly NumericUpDown _noDrop = new() { Minimum = 0, Maximum = int.MaxValue, Width = 120 };
    private readonly NumericUpDown _days = new() { Minimum = 0, Maximum = 36500, Width = 120 };
    public ViewListMonsterDropRule? Rule { get; private set; }
    public DropRuleDialog(IEnumerable<string> itemNames)
    {
        Text = "怪物爆物品限制"; Width = 430; Height = 300; StartPosition = FormStartPosition.CenterParent;
        _item.Items.AddRange(itemNames.Cast<object>().ToArray());
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = new Padding(10) };
        Add(grid, 0, "物品", _item); Add(grid, 1, "爆数量", _drop); Add(grid, 2, "限制数量", _limit); Add(grid, 3, "未爆数量", _noDrop); Add(grid, 4, "清零天数", _days);
        var ok = new Button { Text = "添加", DialogResult = DialogResult.None }; ok.Click += (_, _) =>
        {
            if (_item.SelectedItem is null) { MessageBox.Show(this, "请选择物品。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Rule = new ViewListMonsterDropRule(_item.SelectedItem.ToString()!, (int)_drop.Value, (int)_limit.Value, (int)_noDrop.Value, (int)_days.Value);
            DialogResult = DialogResult.OK; Close();
        };
        grid.Controls.Add(ok, 1, 5); Controls.Add(grid); AcceptButton = ok;
    }
    private static void Add(TableLayoutPanel grid, int row, string label, Control value)
    {
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 36)); grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row); grid.Controls.Add(value, 1, row);
    }
}

