using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Host-side view of ObjNpc.TMerchant.  The Delphi merchant owns substantial engine state
/// (map, goods lists, temporary prices and script runtime); this interface deliberately
/// exposes only the fields edited by ConfigMerchant.pas.
/// </summary>
public interface IMerchantConfigTarget
{
    string ScriptName { get; set; }
    string MapName { get; set; }
    string MapDescription { get; }
    int X { get; set; }
    int Y { get; set; }
    string DisplayName { get; set; }
    int Direction { get; set; }
    int Appearance { get; set; }
    bool IsCastle { get; set; }
    bool CanMove { get; set; }
    uint MoveTime { get; set; }
    bool DenyRefreshStatus { get; set; }
    bool Buy { get; set; }
    bool Sell { get; set; }
    bool MakeDrug { get; set; }
    bool Storage { get; set; }
    bool GetBack { get; set; }
    bool UpgradeNow { get; set; }
    bool GetBackupNow { get; set; }
    bool Repair { get; set; }
    bool SuperRepair { get; set; }
    bool SendMessage { get; set; }
    bool CreateHero { get; set; }
    bool BuyHero { get; set; }
    bool ArmRemoveStone { get; set; }
    int PriceRate { get; set; }
    IList<int> ItemTypes { get; }
    void ClearTemporaryData();
    void ClearScript();
    void LoadNpcScript();
}

/// <summary>Services supplied by the M2Engine host in place of Delphi globals.</summary>
public interface IMerchantConfigHost
{
    IReadOnlyList<IMerchantConfigTarget> Merchants { get; }
    string EnvironmentDirectory { get; }
    Encoding TextEncoding { get; }
    IDisposable AcquireMerchantReadLock(int reason);
    bool ConfirmClearTemporaryData(IWin32Window owner);
}

/// <summary>
/// WinForms port of the transaction-NPC configuration window.  It edits the merchant
/// object directly, writes the legacy tab-delimited Merchant.txt row format, and reads / writes
/// Market_Def scripts using the encoding supplied by the Delphi-host adapter.
/// </summary>
public sealed class ConfigMerchantForm : Form
{
    private const string BuyCommand = "@buy";
    private const string SellCommand = "@sell";
    private const string MakeDrugCommand = "@makedrug";
    private const string StorageCommand = "@storage";
    private const string GetBackCommand = "@getback";
    private const string UpgradeNowCommand = "@upgradenow";
    private const string GetBackupNowCommand = "@getbackupgnow";
    private const string RepairCommand = "@repair";
    private const string SuperRepairCommand = "@s_repair";
    private const string SendMessageCommand = "@@sendmsg";
    private const string CreateHeroCommand = "@@CreateHero";
    private const string BuyHeroCommand = "@@BuHero";
    private const string ArmRemoveStoneCommand = "@armremovestone";

    private readonly IMerchantConfigHost _host;
    private readonly ListBox _merchantList = new() { Dock = DockStyle.Fill };
    private readonly TextBox _searchText = new() { Width = 190 };
    private readonly Button _searchButton = new() { Text = "开始搜索" };
    private readonly Button _searchNextButton = new() { Text = "下一个" };
    private readonly TextBox _scriptName = new();
    private readonly TextBox _mapName = new();
    private readonly TextBox _mapDescription = new() { ReadOnly = true, Enabled = false };
    private readonly TextBox _displayName = new();
    private readonly NumericUpDown _x = new() { Minimum = 1, Maximum = 1000 };
    private readonly NumericUpDown _y = new() { Minimum = 1, Maximum = 1000 };
    private readonly ComboBox _direction = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _appearance = new() { Minimum = 0, Maximum = 65535 };
    private readonly NumericUpDown _moveTime = new() { Minimum = 0, Maximum = 65535 };
    private readonly NumericUpDown _priceRate = new() { Minimum = 60, Maximum = 500 };
    private readonly TextBox _script = new() { Multiline = true, AcceptsReturn = true, AcceptsTab = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill };
    private readonly Button _saveMerchant = new() { Text = "保存 NPC" };
    private readonly Button _saveScript = new() { Text = "保存脚本" };
    private readonly Button _reloadNpc = new() { Text = "重新加载", Enabled = false };
    private readonly Button _clearTemp = new() { Text = "清除临时数据" };
    private readonly CheckBox _denyRefresh = new() { Text = "刷新状态" };
    private readonly CheckBox _isCastle = new() { Text = "属于城堡" };
    private readonly CheckBox _canMove = new() { Text = "自动移动" };
    private readonly Dictionary<string, CheckBox> _actionChecks = new(StringComparer.Ordinal);
    private IMerchantConfigTarget? _selectedMerchant;
    private bool _opened;
    private int _lastSearchIndex = -1;

    public ConfigMerchantForm(IMerchantConfigHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "交易 NPC 配置";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1020, 500);
        MinimumSize = new Size(850, 430);

        for (var i = 0; i <= 7; i++) _direction.Items.Add(i.ToString());
        BuildLayout();
        WireEvents();
        SetDirty(false);
        SetEditorEnabled(false);
    }

    /// <summary>Equivalent to the Delphi form's Open method.</summary>
    public void OpenEditor(IWin32Window? owner = null)
    {
        _opened = false;
        SetDirty(false);
        _denyRefresh.Checked = false;
        _selectedMerchant = null;
        RefreshMerchantList();
        _opened = true;
        if (owner is null) ShowDialog(); else ShowDialog(owner);
    }

    private void BuildLayout()
    {
        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 370, FixedPanel = FixedPanel.Panel1 };
        Controls.Add(split);

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        var listGroup = new GroupBox { Text = "NPC 列表", Dock = DockStyle.Fill };
        listGroup.Controls.Add(_merchantList);
        left.Controls.Add(listGroup, 0, 0);

        var search = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
        search.Controls.Add(new Label { Text = "搜索：", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
        search.Controls.Add(_searchText);
        search.Controls.Add(_searchButton);
        search.Controls.Add(_searchNextButton);
        left.Controls.Add(search, 0, 1);

        var bottomLeft = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        bottomLeft.Controls.Add(_saveMerchant);
        bottomLeft.Controls.Add(_clearTemp);
        bottomLeft.Controls.Add(_denyRefresh);
        left.Controls.Add(bottomLeft, 0, 2);
        split.Panel1.Controls.Add(left);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 154));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 130));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.Controls.Add(BuildNpcSettings(), 0, 0);
        right.Controls.Add(BuildScriptSettings(), 0, 1);
        var editorGroup = new GroupBox { Text = "脚本编辑", Dock = DockStyle.Fill };
        editorGroup.Controls.Add(_script);
        right.Controls.Add(editorGroup, 0, 2);
        split.Panel2.Controls.Add(right);
    }

    private Control BuildNpcSettings()
    {
        var group = new GroupBox { Text = "相关设置", Dock = DockStyle.Fill };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 4, Padding = new Padding(4) };
        for (var i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        for (var i = 0; i < 4; i++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 25));
        AddField(grid, "脚本名称", _scriptName, 0, 0);
        AddField(grid, "地图名称", _mapName, 1, 0);
        AddField(grid, "地图描述", _mapDescription, 2, 0);
        AddField(grid, "X", _x, 0, 1);
        AddField(grid, "Y", _y, 1, 1);
        AddField(grid, "显示名称", _displayName, 2, 1);
        AddField(grid, "方向", _direction, 0, 2);
        AddField(grid, "外形", _appearance, 1, 2);
        AddField(grid, "移动间隔(秒)", _moveTime, 2, 2);
        grid.Controls.Add(_isCastle, 0, 3);
        grid.Controls.Add(_canMove, 1, 3);
        group.Controls.Add(grid);
        return group;
    }

    private Control BuildScriptSettings()
    {
        var group = new GroupBox { Text = "脚本参数", Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 3, Padding = new Padding(4) };
        for (var i = 0; i < 4; i++) layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        for (var i = 0; i < 3; i++) layout.RowStyles.Add(new RowStyle(SizeType.Percent, 33));
        AddAction(layout, "买", "Buy", 0, 0);
        AddAction(layout, "卖", "Sell", 1, 0);
        AddAction(layout, "存仓库", "GetBack", 2, 0);
        AddAction(layout, "取仓库", "Storage", 3, 0);
        AddAction(layout, "合成物品", "MakeDrug", 0, 1);
        AddAction(layout, "升级武器", "UpgradeNow", 1, 1);
        AddAction(layout, "取回升级", "GetBackupNow", 2, 1);
        AddAction(layout, "修理物品", "Repair", 3, 1);
        AddAction(layout, "特殊修理", "SuperRepair", 0, 2);
        AddAction(layout, "祝福语", "SendMessage", 1, 2);
        AddAction(layout, "创建英雄", "CreateHero", 2, 2);
        AddAction(layout, "副将英雄", "BuyHero", 3, 2);
        var pricePanel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 30, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        pricePanel.Controls.Add(new Label { Text = "交易折扣（80 = 80%）", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
        _priceRate.Width = 75;
        pricePanel.Controls.Add(_priceRate);
        pricePanel.Controls.Add(_saveScript);
        pricePanel.Controls.Add(_reloadNpc);
        group.Controls.Add(layout);
        group.Controls.Add(pricePanel);
        return group;
    }

    private static void AddField(TableLayoutPanel grid, string label, Control control, int column, int row)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(1) };
        panel.Controls.Add(new Label { Text = label, Width = 76, AutoSize = false, TextAlign = ContentAlignment.MiddleLeft });
        control.Width = Math.Max(55, (grid.Width - 90) / 4);
        control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        panel.Controls.Add(control);
        grid.Controls.Add(panel, column, row);
    }

    private void AddAction(TableLayoutPanel layout, string caption, string key, int column, int row)
    {
        var check = new CheckBox { Text = caption, AutoSize = true, Dock = DockStyle.Fill };
        _actionChecks.Add(key, check);
        layout.Controls.Add(check, column, row);
    }

    private void WireEvents()
    {
        _merchantList.SelectedIndexChanged += (_, _) => SelectMerchant();
        _searchButton.Click += (_, _) => Search(false);
        // The original DFM exposes a "next" button but the Delphi unit does not wire a handler.
        _searchText.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { Search(false); e.SuppressKeyPress = true; } };
        _saveMerchant.Click += (_, _) => SaveMerchantList();
        _saveScript.Click += (_, _) => SaveScript();
        _reloadNpc.Click += (_, _) => ReloadNpc();
        _clearTemp.Click += (_, _) => ClearTemporaryData();
        _denyRefresh.CheckedChanged += (_, _) => { if (_selectedMerchant is not null) _selectedMerchant.DenyRefreshStatus = _denyRefresh.Checked; };

        _scriptName.TextChanged += (_, _) => UpdateSelected(m => m.ScriptName = _scriptName.Text.Trim());
        _mapName.TextChanged += (_, _) => UpdateSelected(m => m.MapName = _mapName.Text.Trim());
        _displayName.TextChanged += (_, _) => UpdateSelected(m => m.DisplayName = _displayName.Text.Trim());
        _x.ValueChanged += (_, _) => UpdateSelected(m => m.X = decimal.ToInt32(_x.Value));
        _y.ValueChanged += (_, _) => UpdateSelected(m => m.Y = decimal.ToInt32(_y.Value));
        _direction.SelectedIndexChanged += (_, _) => UpdateSelected(m => m.Direction = _direction.SelectedIndex);
        _appearance.ValueChanged += (_, _) => UpdateSelected(m => m.Appearance = decimal.ToInt32(_appearance.Value));
        _moveTime.ValueChanged += (_, _) => UpdateSelected(m => m.MoveTime = decimal.ToUInt32(_moveTime.Value));
        _priceRate.ValueChanged += (_, _) => ChangePriceRate();
        _isCastle.CheckedChanged += (_, _) => UpdateSelected(m => m.IsCastle = _isCastle.Checked);
        _canMove.CheckedChanged += (_, _) => UpdateSelected(m => m.CanMove = _canMove.Checked);
        _script.TextChanged += (_, _) => { if (_opened && _selectedMerchant is not null) SetDirty(true); };
        foreach (var pair in _actionChecks)
            pair.Value.CheckedChanged += (_, _) => ChangeAction(pair.Key, pair.Value.Checked);
    }

    private void RefreshMerchantList()
    {
        using (_host.AcquireMerchantReadLock(13))
        {
            foreach (var merchant in _host.Merchants)
            {
                if (merchant.MapName == "0" && merchant.X == 0 && merchant.Y == 0) continue;
                _merchantList.Items.Add(new MerchantListItem(merchant));
            }
        }
        _merchantList.DisplayMember = nameof(MerchantListItem.DisplayText);
    }

    private void SelectMerchant()
    {
        _denyRefresh.Checked = false;
        SetDirty(false);
        _opened = false;
        if (_merchantList.SelectedItem is not MerchantListItem item)
        {
            _selectedMerchant = null;
            SetEditorEnabled(false);
            _opened = true;
            return;
        }

        var merchant = _selectedMerchant = item.Merchant;
        _scriptName.Text = merchant.ScriptName;
        _mapName.Text = merchant.MapName;
        _mapDescription.Text = merchant.MapDescription;
        _x.Value = Clamp(merchant.X, _x.Minimum, _x.Maximum);
        _y.Value = Clamp(merchant.Y, _y.Minimum, _y.Maximum);
        _displayName.Text = merchant.DisplayName;
        _direction.SelectedIndex = merchant.Direction is >= 0 and <= 7 ? merchant.Direction : -1;
        _appearance.Value = Clamp(merchant.Appearance, _appearance.Minimum, _appearance.Maximum);
        _isCastle.Checked = merchant.IsCastle;
        _canMove.Checked = merchant.CanMove;
        _moveTime.Value = Clamp(merchant.MoveTime, _moveTime.Minimum, _moveTime.Maximum);
        _priceRate.Value = Clamp(merchant.PriceRate, _priceRate.Minimum, _priceRate.Maximum);
        _actionChecks["Buy"].Checked = merchant.Buy;
        _actionChecks["Sell"].Checked = merchant.Sell;
        _actionChecks["MakeDrug"].Checked = merchant.MakeDrug;
        _actionChecks["Storage"].Checked = merchant.Storage;
        _actionChecks["GetBack"].Checked = merchant.GetBack;
        _actionChecks["UpgradeNow"].Checked = merchant.UpgradeNow;
        _actionChecks["GetBackupNow"].Checked = merchant.GetBackupNow;
        _actionChecks["Repair"].Checked = merchant.Repair;
        _actionChecks["SuperRepair"].Checked = merchant.SuperRepair;
        _actionChecks["SendMessage"].Checked = merchant.SendMessage;
        _actionChecks["CreateHero"].Checked = merchant.CreateHero;
        _actionChecks["BuyHero"].Checked = merchant.BuyHero;
        _reloadNpc.Enabled = false;
        LoadScriptFile();
        SetEditorEnabled(true);
        _opened = true;
    }

    private void LoadScriptFile()
    {
        if (_selectedMerchant is null) return;
        var merchant = _selectedMerchant;
        var lines = new List<string>
        {
            BuildAllowedActions(merchant, includeHeroActions: false),
            "%" + merchant.PriceRate.ToString(CultureInfo.InvariantCulture)
        };
        lines.AddRange(merchant.ItemTypes.Select(itemType => "+" + itemType.ToString(CultureInfo.InvariantCulture)));
        var path = GetScriptPath(merchant);
        if (File.Exists(path))
        {
            var noHeader = false;
            foreach (var line in File.ReadAllLines(path, _host.TextEncoding))
            {
                if (line.Length == 0 || line[0] == ';') continue;
                if (line[0] is '[' or '#') noHeader = true;
                if (noHeader) lines.Add(line);
            }
        }

        _script.Text = string.Join(Environment.NewLine, lines);
    }

    private static string BuildAllowedActions(IMerchantConfigTarget merchant, bool includeHeroActions)
    {
        var actions = new List<string>();
        if (merchant.Buy) actions.Add(BuyCommand);
        if (merchant.Sell) actions.Add(SellCommand);
        if (merchant.MakeDrug) actions.Add(MakeDrugCommand);
        if (merchant.Storage) actions.Add(StorageCommand);
        if (merchant.GetBack) actions.Add(GetBackCommand);
        if (merchant.UpgradeNow) actions.Add(UpgradeNowCommand);
        if (merchant.GetBackupNow) actions.Add(GetBackupNowCommand);
        if (merchant.Repair) actions.Add(RepairCommand);
        if (merchant.SuperRepair) actions.Add(SuperRepairCommand);
        if (merchant.SendMessage) actions.Add(SendMessageCommand);
        if (includeHeroActions && merchant.CreateHero) actions.Add(CreateHeroCommand);
        if (includeHeroActions && merchant.BuyHero) actions.Add(BuyHeroCommand);
        if (merchant.ArmRemoveStone) actions.Add(ArmRemoveStoneCommand);
        return "(" + (actions.Count == 0 ? string.Empty : string.Join(" ", actions) + " ") + ")";
    }

    private void ChangeAction(string key, bool value)
    {
        if (!_opened || _selectedMerchant is null) return;
        switch (key)
        {
            case "Buy": _selectedMerchant.Buy = value; break;
            case "Sell": _selectedMerchant.Sell = value; break;
            case "MakeDrug": _selectedMerchant.MakeDrug = value; break;
            case "Storage": _selectedMerchant.Storage = value; break;
            case "GetBack": _selectedMerchant.GetBack = value; break;
            case "UpgradeNow": _selectedMerchant.UpgradeNow = value; break;
            case "GetBackupNow": _selectedMerchant.GetBackupNow = value; break;
            case "Repair": _selectedMerchant.Repair = value; break;
            case "SuperRepair": _selectedMerchant.SuperRepair = value; break;
            case "SendMessage": _selectedMerchant.SendMessage = value; break;
            case "CreateHero": _selectedMerchant.CreateHero = value; break;
            case "BuyHero": _selectedMerchant.BuyHero = value; break;
        }
        SetDirty(true);
        ChangeScriptAllowAction();
    }

    private void ChangeScriptAllowAction()
    {
        if (_selectedMerchant is null) return;
        var lines = _script.Lines;
        if (lines.Length == 0) return;
        lines[0] = BuildAllowedActions(_selectedMerchant, includeHeroActions: true);
        _script.Lines = lines;
    }

    private void ChangePriceRate()
    {
        if (!_opened || _selectedMerchant is null) return;
        _selectedMerchant.PriceRate = decimal.ToInt32(_priceRate.Value);
        var lines = _script.Lines;
        if (lines.Length > 1)
        {
            lines[1] = "%" + _selectedMerchant.PriceRate.ToString(CultureInfo.InvariantCulture);
            _script.Lines = lines;
        }
        SetDirty(true);
    }

    private void UpdateSelected(Action<IMerchantConfigTarget> update)
    {
        if (!_opened || _selectedMerchant is null) return;
        update(_selectedMerchant);
        SetDirty(true);
    }

    private void SaveMerchantList()
    {
        var output = new List<string>();
        using (_host.AcquireMerchantReadLock(11))
        {
            foreach (var merchant in _host.Merchants)
            {
                if (merchant.MapName == "0") continue;
                var script = merchant.ScriptName.Replace('\\', '/');
                output.Add(string.Join("\t", script, merchant.MapName,
                    merchant.X.ToString(CultureInfo.InvariantCulture), merchant.Y.ToString(CultureInfo.InvariantCulture),
                    merchant.DisplayName, merchant.Direction.ToString(CultureInfo.InvariantCulture),
                    merchant.Appearance.ToString(CultureInfo.InvariantCulture),
                    merchant.IsCastle ? "1" : "0", merchant.CanMove ? "1" : "0",
                    merchant.MoveTime.ToString(CultureInfo.InvariantCulture)));
            }
            File.WriteAllLines(Path.Combine(_host.EnvironmentDirectory, "Merchant.txt"), output, _host.TextEncoding);
        }
        SetDirty(false);
    }

    private void SaveScript()
    {
        if (_selectedMerchant is null) return;
        File.WriteAllLines(GetScriptPath(_selectedMerchant), _script.Lines, _host.TextEncoding);
        SetDirty(false);
        _reloadNpc.Enabled = true;
    }

    private void ReloadNpc()
    {
        if (_selectedMerchant is null) return;
        _selectedMerchant.ClearScript();
        _selectedMerchant.LoadNpcScript();
        _reloadNpc.Enabled = false;
    }

    private void ClearTemporaryData()
    {
        if (!_host.ConfirmClearTemporaryData(this)) return;
        using (_host.AcquireMerchantReadLock(12))
            foreach (var merchant in _host.Merchants) merchant.ClearTemporaryData();
    }

    private void Search(bool next)
    {
        var term = _searchText.Text.Trim();
        if (term.Length == 0 || _merchantList.Items.Count == 0) return;
        var start = next ? (_merchantList.SelectedIndex + 1) % _merchantList.Items.Count : 0;
        for (var offset = 0; offset < _merchantList.Items.Count; offset++)
        {
            var index = (start + offset) % _merchantList.Items.Count;
            if (_merchantList.Items[index] is not MerchantListItem item || item.DisplayText.IndexOf(term, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
            _lastSearchIndex = index;
            _merchantList.SelectedIndex = index;
        }
    }

    private string GetScriptPath(IMerchantConfigTarget merchant) => Path.Combine(_host.EnvironmentDirectory, "Market_Def", merchant.ScriptName + "-" + merchant.MapName + ".txt");

    private void SetDirty(bool dirty)
    {
        _saveMerchant.Enabled = dirty;
        _saveScript.Enabled = dirty;
    }

    private void SetEditorEnabled(bool enabled)
    {
        _scriptName.Enabled = enabled;
        _mapName.Enabled = enabled;
        _displayName.Enabled = enabled;
        _x.Enabled = enabled;
        _y.Enabled = enabled;
        _direction.Enabled = enabled;
        _appearance.Enabled = enabled;
        _moveTime.Enabled = enabled;
        _priceRate.Enabled = enabled;
        _isCastle.Enabled = enabled;
        _canMove.Enabled = enabled;
        _script.Enabled = enabled;
        _saveScript.Enabled = enabled && _saveScript.Enabled;
        _reloadNpc.Enabled = enabled && _reloadNpc.Enabled;
        foreach (var check in _actionChecks.Values) check.Enabled = enabled;
    }

    private static decimal Clamp(uint value, decimal min, decimal max) => Math.Min(max, Math.Max(min, value));
    private static decimal Clamp(int value, decimal min, decimal max) => Math.Min(max, Math.Max(min, value));

    private sealed class MerchantListItem
    {
        public IMerchantConfigTarget Merchant { get; }
        public string DisplayText { get; }
        public MerchantListItem(IMerchantConfigTarget merchant)
        {
            Merchant = merchant;
            DisplayText = string.Concat(merchant.DisplayName, " - ", merchant.MapName, " (",
                merchant.X.ToString(CultureInfo.InvariantCulture), ":",
                merchant.Y.ToString(CultureInfo.InvariantCulture), ")");
        }
        public override string ToString() => DisplayText;
    }
}
