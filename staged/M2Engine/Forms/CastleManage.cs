using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public interface ICastleManageBaseObject
{
    string CharacterName { get; }
    int X { get; }
    int Y { get; }
    int Hp { get; }
    int MaxHp { get; }
}

public enum CastleDoorStatus { Closed, Open, Damaged }

public interface ICastleManageUnit
{
    string Name { get; }
    int X { get; }
    int Y { get; }
    ICastleManageBaseObject? BaseObject { get; }
    CastleDoorStatus DoorStatus { get; }
    bool IsMainDoor { get; }
}

public interface ICastleManageAttacker
{
    string GuildName { get; }
    DateTime AttackDate { get; }
}

/// <summary>Mutable castle boundary used by the admin form; the server host owns persistence and war behavior.</summary>
public interface ICastleManageCastle
{
    string ConfigDirectory { get; }
    string Name { get; }
    string OwnerGuildName { get; }
    int TotalGold { get; }
    int TodayIncome { get; }
    int TechLevel { get; }
    int Power { get; }
    string PalaceMap { get; set; }
    string HomeMap { get; set; }
    int HomeX { get; set; }
    int HomeY { get; set; }
    string SecretMap { get; set; }
    bool UnderWar { get; }
    bool StartWarPending { get; set; }
    ICastleManageUnit MainDoor { get; }
    ICastleManageUnit LeftWall { get; }
    ICastleManageUnit CenterWall { get; }
    ICastleManageUnit RightWall { get; }
    IReadOnlyList<ICastleManageUnit> Archers { get; }
    IReadOnlyList<ICastleManageUnit> Guards { get; }
    IList<ICastleManageAttacker> Attackers { get; }
    void Save();
    void AddAttacker(object guild, int mode);
    void StartWar();
    void StopWar();
}

/// <summary>
/// VCL/global services are explicit at the UI boundary. SnapshotCastles must enumerate under
/// the manager lock (the Delphi RefCastleList held g_CastleManager.Lock while building rows).
/// </summary>
public interface ICastleManageHost
{
    IReadOnlyList<ICastleManageCastle> SnapshotCastles();
    IReadOnlyList<object> SnapshotGuilds();
    bool ConfirmDelete(string message, string caption);
    void OpenAttackApplicationEditor(Form owner, int top, int left, bool isNew);
    void DisposeAttacker(ICastleManageAttacker attacker);
    void ShowModal(Form form);
}

/// <summary>
/// WinForms port of M2Engine/Forms/CastleManage.pas. SaveCastleSettings persists the home,
/// palace and tunnel maps plus home coordinates, matching the fields written by the VCL handler.
/// </summary>
public sealed class CastleManageForm : Form
{
    private readonly ICastleManageHost _host;
    private readonly ListView _castleList = new();
    private readonly ListView _guardList = new();
    private readonly ListView _attackList = new();
    private readonly TabControl _tabs = new();
    private readonly TextBox _owner = new();
    private readonly TextBox _castleName = new();
    private readonly TextBox _castleGuild = new();
    private readonly TextBox _homeMap = new();
    private readonly TextBox _palaceMap = new();
    private readonly TextBox _secretMap = new();
    private readonly TextBox _warStatus = new() { Enabled = false, ReadOnly = true };
    private readonly NumericUpDown _totalGold = NewNumeric(0, 2_000_000_000);
    private readonly NumericUpDown _todayIncome = NewNumeric(0, 2_000_000_000);
    private readonly NumericUpDown _techLevel = NewNumeric(0, 2_000_000_000);
    private readonly NumericUpDown _power = NewNumeric(0, 2_000_000_000);
    private readonly NumericUpDown _homeX = NewNumeric(int.MinValue, int.MaxValue);
    private readonly NumericUpDown _homeY = NewNumeric(int.MinValue, int.MaxValue);
    private readonly Button _save = new() { Text = "保存(&S)", Enabled = false };
    private readonly Button _startWar = new() { Text = "开始攻城", Enabled = false };
    private readonly Button _stopWar = new() { Text = "停止攻城", Enabled = false };
    private readonly Button _attackAdd = new() { Text = "增加(&A)", Enabled = false };
    private readonly Button _attackEdit = new() { Text = "编辑(&E)", Enabled = false };
    private readonly Button _attackDelete = new() { Text = "删除(&D)", Enabled = false };
    private readonly Button _attackRefresh = new() { Text = "刷新(&R)", Enabled = false };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000, Enabled = false };
    private readonly List<ICastleManageCastle> _castles = [];

    public CastleManageForm(ICastleManageHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "城堡管理";
        ClientSize = new Size(564, 279);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BuildControls();
        _castleList.Click += (_, _) => SelectCastle(_castleList.SelectedIndices.Count == 0 ? -1 : _castleList.SelectedIndices[0]);
        _attackList.Click += (_, _) => SelectAttack(_attackList.SelectedIndices.Count == 0 ? -1 : _attackList.SelectedIndices[0]);
        _save.Click += (_, _) => SaveCastleSettings();
        _startWar.Click += (_, _) => StartWar();
        _stopWar.Click += (_, _) => StopWar();
        _attackAdd.Click += (_, _) => OpenAttackEditor(isNew: true);
        _attackEdit.Click += (_, _) => OpenAttackEditor(isNew: false);
        _attackDelete.Click += (_, _) => DeleteSelectedAttacker();
        _attackRefresh.Click += (_, _) => RefreshAttackApplications();
        _timer.Tick += (_, _) => TimerTick();
    }

    public ICastleManageCastle? CurrentCastle { get; private set; }
    public ICastleManageAttacker? SelectedAttacker { get; private set; }
    public bool IsRefreshing { get; private set; }
    public bool SaveEnabled => _save.Enabled;
    public bool TimerEnabled => _timer.Enabled;
    public bool StartWarEnabled => _startWar.Enabled;
    public bool StopWarEnabled => _stopWar.Enabled;
    public string WarStatusText => _warStatus.Text;
    public TextBox WarStatusControl => _warStatus;
    public IReadOnlyList<string[]> GuardRows => _guardList.Items.Cast<ListViewItem>().Select(ToColumns).ToArray();
    public IReadOnlyList<string[]> AttackRows => _attackList.Items.Cast<ListViewItem>().Select(ToColumns).ToArray();
    public ListView CastleListControl => _castleList;
    public TabControl PageControl => _tabs;
    public TextBox HomeMapInput => _homeMap;
    public TextBox PalaceMapInput => _palaceMap;
    public TextBox SecretMapInput => _secretMap;
    public NumericUpDown HomeXInput => _homeX;
    public NumericUpDown HomeYInput => _homeY;

    public void Open()
    {
        _save.Enabled = true;
        _tabs.SelectedIndex = 0;
        SelectedAttacker = null;
        RefreshCastleList();
        _timer.Enabled = true;
        _host.ShowModal(this);
    }

    public void RefreshCastleList()
    {
        IReadOnlyList<ICastleManageCastle> current = _host.SnapshotCastles();
        _castleList.BeginUpdate();
        try
        {
            for (int i = 0; i < current.Count; i++)
            {
                ICastleManageCastle castle = current[i];
                // Delphi restarts the local I counter in RefCastleList on each Open,
                // even though it appends to the existing ListView without clearing it.
                int rowIndex = i;
                _castles.Add(castle);
                var item = new ListViewItem(rowIndex.ToString(CultureInfo.InvariantCulture)) { Tag = castle };
                item.SubItems.Add(castle.ConfigDirectory);
                item.SubItems.Add(castle.Name);
                _castleList.Items.Add(item);
            }
        }
        finally { _castleList.EndUpdate(); }
    }

    public void SelectCastle(int index)
    {
        CurrentCastle = null;
        if (index < 0 || index >= _castleList.Items.Count) return;
        CurrentCastle = _castleList.Items[index].Tag as ICastleManageCastle;
        RefreshCastleInfo();
    }

    public void RefreshCastleInfo()
    {
        ICastleManageCastle? castle = CurrentCastle;
        if (castle is null) return;
        IsRefreshing = true;
        _owner.Text = castle.OwnerGuildName;
        SetNumeric(_totalGold, castle.TotalGold);
        SetNumeric(_todayIncome, castle.TodayIncome);
        SetNumeric(_techLevel, castle.TechLevel);
        SetNumeric(_power, castle.Power);
        _guardList.Items.Clear();
        AddGuardRow("0", castle.MainDoor, isDoor: true);
        AddGuardRow("1", castle.LeftWall);
        AddGuardRow("2", castle.CenterWall);
        AddGuardRow("3", castle.RightWall);
        for (int i = 0; i < castle.Archers.Count; i++) AddGuardRow((i + 4).ToString(CultureInfo.InvariantCulture), castle.Archers[i]);
        for (int i = 0; i < castle.Guards.Count; i++) AddGuardRow((i + 4).ToString(CultureInfo.InvariantCulture), castle.Guards[i]);

        _castleName.Text = castle.Name;
        _castleGuild.Text = castle.OwnerGuildName;
        _palaceMap.Text = castle.PalaceMap;
        _homeMap.Text = castle.HomeMap;
        SetNumeric(_homeX, castle.HomeX);
        SetNumeric(_homeY, castle.HomeY);
        _secretMap.Text = castle.SecretMap;
        _startWar.Enabled = !castle.UnderWar;
        _stopWar.Enabled = !_startWar.Enabled;
        _attackAdd.Enabled = true;
        _attackRefresh.Enabled = true;
        _warStatus.Text = castle.UnderWar ? "攻城中..." : "停战中...";
        RefreshAttackApplications();
        IsRefreshing = false;
    }

    public void RefreshAttackApplications()
    {
        ICastleManageCastle? castle = CurrentCastle;
        if (castle is null) return;
        _attackList.BeginUpdate();
        try
        {
            _attackList.Items.Clear();
            for (int i = 0; i < castle.Attackers.Count; i++)
            {
                ICastleManageAttacker attacker = castle.Attackers[i];
                var item = new ListViewItem(i.ToString(CultureInfo.InvariantCulture)) { Tag = attacker };
                item.SubItems.Add(attacker.GuildName);
                item.SubItems.Add(attacker.AttackDate.ToShortDateString());
                _attackList.Items.Add(item);
            }
        }
        finally { _attackList.EndUpdate(); }
    }

    public void SelectAttack(int index)
    {
        _attackEdit.Enabled = false;
        _attackDelete.Enabled = false;
        SelectedAttacker = null;
        if (index < 0 || index >= _attackList.Items.Count) return;
        SelectedAttacker = _attackList.Items[index].Tag as ICastleManageAttacker;
        _attackEdit.Enabled = SelectedAttacker is not null;
        _attackDelete.Enabled = SelectedAttacker is not null;
    }

    public void SaveCastleSettings()
    {
        ICastleManageCastle? castle = CurrentCastle;
        if (castle is null) return;
        castle.HomeMap = _homeMap.Text;
        castle.PalaceMap = _palaceMap.Text;
        castle.HomeMap = _homeMap.Text; // source writes this field twice
        castle.HomeX = decimal.ToInt32(_homeX.Value);
        castle.HomeY = decimal.ToInt32(_homeY.Value);
        castle.SecretMap = _secretMap.Text;
        castle.Save();
        _save.Enabled = false;
    }

    public void StartWar()
    {
        ICastleManageCastle? castle = CurrentCastle;
        if (castle is null || castle.UnderWar) return;
        foreach (object guild in _host.SnapshotGuilds()) castle.AddAttacker(guild, 0);
        castle.Save();
        castle.StartWarPending = false;
        castle.StartWar();
        RefreshCastleInfo();
    }

    public void StopWar()
    {
        ICastleManageCastle? castle = CurrentCastle;
        if (castle is null || !castle.UnderWar) return;
        castle.StopWar();
        RefreshCastleInfo();
    }

    public void OpenAttackEditor(bool isNew)
    {
        if (!isNew && (CurrentCastle is null || SelectedAttacker is null)) return;
        _host.OpenAttackApplicationEditor(this, Top - 50, Left + 150, isNew);
    }

    public void DeleteSelectedAttacker()
    {
        ICastleManageCastle? castle = CurrentCastle;
        ICastleManageAttacker? selected = SelectedAttacker;
        if (castle is null || selected is null) return;
        string message = "是否确认删除此行会攻城申请？\n\n行会名称：" + selected.GuildName + "\n攻城时间：" + selected.AttackDate.ToShortDateString();
        if (!_host.ConfirmDelete(message, "确认信息")) return;

        for (int i = castle.Attackers.Count - 1; i >= 0; i--)
        {
            ICastleManageAttacker attacker = castle.Attackers[i];
            if (!ReferenceEquals(attacker, selected)) continue;
            castle.Attackers.RemoveAt(i);
            castle.Save();
            _host.DisposeAttacker(attacker);
            SelectedAttacker = null;
            break;
        }
        RefreshAttackApplications();
    }

    public void TimerTick()
    {
        _timer.Enabled = false;
        if (_castleList.SelectedIndices.Count == 0 && _castleList.Items.Count > 0)
        {
            _castleList.Items[0].Selected = true;
            _castleList.Items[0].Focused = true;
            SelectCastle(0);
        }
    }

    private void AddGuardRow(string index, ICastleManageUnit unit, bool isDoor = false)
    {
        ICastleManageBaseObject? live = unit.BaseObject;
        string name = live?.CharacterName ?? unit.Name;
        int x = live?.X ?? unit.X;
        int y = live?.Y ?? unit.Y;
        int hp = live?.Hp ?? 0;
        int maxHp = live?.MaxHp ?? 0;
        var row = new ListViewItem(index);
        row.SubItems.Add(name);
        row.SubItems.Add(string.Create(CultureInfo.InvariantCulture, $"{x}:{y}"));
        row.SubItems.Add(string.Create(CultureInfo.InvariantCulture, $"{hp}/{maxHp}"));
        if (isDoor && live is not null)
        {
            string status = unit.DoorStatus switch
            {
                CastleDoorStatus.Damaged => "损坏",
                CastleDoorStatus.Open => "开启",
                _ => "关闭"
            };
            row.SubItems.Add(status);
        }
        _guardList.Items.Add(row);
    }

    private static string[] ToColumns(ListViewItem item) => item.SubItems.Cast<ListViewItem.ListViewSubItem>().Select(x => x.Text).ToArray();

    private static NumericUpDown NewNumeric(decimal min, decimal max) => new() { Minimum = min, Maximum = max, DecimalPlaces = 0, ThousandsSeparator = false };

    private static void SetNumeric(NumericUpDown control, int value)
    {
        decimal narrowed = Math.Clamp((decimal)value, control.Minimum, control.Maximum);
        control.Value = narrowed;
    }

    private void BuildControls()
    {
        var castleGroup = new GroupBox { Text = "城堡列表", Left = 8, Top = 8, Width = 193, Height = 257 };
        _castleList.SetBounds(8, 16, 177, 233);
        ConfigureList(_castleList, ["序号", "编号", "名称"], [36, 36, 100]);
        castleGroup.Controls.Add(_castleList);
        Controls.Add(castleGroup);

        var infoGroup = new GroupBox { Text = "城堡信息", Left = 208, Top = 8, Width = 353, Height = 257 };
        _tabs.SetBounds(8, 16, 337, 233);
        var basic = new TabPage("基本状态");
        var guard = new TabPage("守卫状态");
        var config = new TabPage("设置");
        var attacks = new TabPage("攻城申请");
        _tabs.TabPages.AddRange([basic, guard, config, attacks]);
        infoGroup.Controls.Add(_tabs);
        Controls.Add(infoGroup);

        var basicGroup = new GroupBox { Left = 5, Top = 5, Width = 321, Height = 92 };
        AddLabel(basicGroup, "所属行会:", 8, 20); _owner.SetBounds(64, 16, 81, 20); basicGroup.Controls.Add(_owner);
        AddLabel(basicGroup, "资金总数:", 8, 44); _totalGold.SetBounds(64, 40, 81, 21); basicGroup.Controls.Add(_totalGold);
        AddLabel(basicGroup, "当天收入:", 8, 68); _todayIncome.SetBounds(64, 64, 81, 21); basicGroup.Controls.Add(_todayIncome);
        AddLabel(basicGroup, "等级:", 152, 44); _techLevel.SetBounds(184, 40, 49, 21); basicGroup.Controls.Add(_techLevel);
        AddLabel(basicGroup, "能源:", 152, 68); _power.SetBounds(184, 64, 49, 21); basicGroup.Controls.Add(_power);
        AddLabel(basicGroup, "状态:", 152, 20); _warStatus.SetBounds(184, 16, 81, 20); _warStatus.ReadOnly = true; basicGroup.Controls.Add(_warStatus);
        basic.Controls.Add(basicGroup);
        _startWar.SetBounds(128, 152, 75, 25); basic.Controls.Add(_startWar);
        _stopWar.SetBounds(232, 152, 75, 25); basic.Controls.Add(_stopWar);

        var guardGroup = new GroupBox { Left = 5, Top = 0, Width = 318, Height = 201 };
        _guardList.SetBounds(8, 16, 300, 145);
        ConfigureList(_guardList, ["编号", "名称", "坐标", "生命", "城门状态"], [36, 80, 60, 80, 60]);
        guardGroup.Controls.Add(_guardList);
        var guardRefresh = new Button { Text = "刷新(&R)" }; guardRefresh.SetBounds(240, 168, 65, 25);
        guardRefresh.Click += (_, _) => RefreshCastleInfo(); guardGroup.Controls.Add(guardRefresh);
        guard.Controls.Add(guardGroup);

        var configGroup = new GroupBox { Left = 5, Top = 5, Width = 321, Height = 196 };
        AddLabel(configGroup, "城堡名称:", 8, 20); _castleName.SetBounds(64, 16, 249, 20); configGroup.Controls.Add(_castleName);
        AddLabel(configGroup, "所属行会:", 8, 44); _castleGuild.SetBounds(64, 40, 249, 20); configGroup.Controls.Add(_castleGuild);
        AddLabel(configGroup, "皇宫地图:", 8, 68); _palaceMap.SetBounds(64, 64, 105, 20); configGroup.Controls.Add(_palaceMap);
        AddLabel(configGroup, "回城地图:", 176, 68); _homeMap.SetBounds(232, 64, 81, 20); configGroup.Controls.Add(_homeMap);
        AddLabel(configGroup, "回城坐标:", 8, 92); _homeX.SetBounds(64, 88, 57, 21); configGroup.Controls.Add(_homeX); _homeY.SetBounds(120, 88, 49, 21); configGroup.Controls.Add(_homeY);
        AddLabel(configGroup, "密道地图:", 176, 92); _secretMap.SetBounds(232, 88, 81, 20); configGroup.Controls.Add(_secretMap);
        _save.SetBounds(240, 160, 75, 25); configGroup.Controls.Add(_save);
        config.Controls.Add(configGroup);

        var attackGroup = new GroupBox { Left = 8, Top = 0, Width = 313, Height = 201 };
        _attackList.SetBounds(8, 16, 297, 145);
        ConfigureList(_attackList, ["序号", "行会名称", "攻城时间"], [45, 150, 80]);
        attackGroup.Controls.Add(_attackList);
        _attackAdd.SetBounds(8, 168, 65, 25); attackGroup.Controls.Add(_attackAdd);
        _attackEdit.SetBounds(80, 168, 65, 25); attackGroup.Controls.Add(_attackEdit);
        _attackDelete.SetBounds(152, 168, 65, 25); attackGroup.Controls.Add(_attackDelete);
        _attackRefresh.SetBounds(240, 168, 67, 25); attackGroup.Controls.Add(_attackRefresh);
        attacks.Controls.Add(attackGroup);
        _timer.Enabled = false;
    }

    private static void AddLabel(Control parent, string text, int left, int top)
    {
        var label = new Label { Text = text, AutoSize = true, Left = left, Top = top + 3 };
        parent.Controls.Add(label);
    }

    private static void ConfigureList(ListView list, string[] headers, int[] widths)
    {
        list.View = View.Details;
        list.GridLines = true;
        list.FullRowSelect = true;
        list.MultiSelect = false;
        list.HideSelection = false;
        for (int i = 0; i < headers.Length; i++) list.Columns.Add(headers[i], widths[i]);
    }
}
