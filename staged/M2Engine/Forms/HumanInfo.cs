using System.Globalization;
using System.Collections;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// C# migration of the M2 HumanInfo VCL form. The server domain, item database,
/// game logging, and notification calls are supplied by <see cref="IHumanInfoContext"/>
/// because their implementations still live in Delphi units.
/// </summary>
public sealed class HumanInfoForm : Form
{
    private readonly IHumanInfoContext _context;
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private readonly Dictionary<string, TextBox> _text = new();
    private readonly Dictionary<string, NumericUpDown> _number = new();
    private readonly Dictionary<string, CheckBox> _check = new();
    private readonly Dictionary<string, DataGridView> _grid = new();
    private readonly Dictionary<string, Button> _button = new();
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly TabControl _storageTabs = new() { Dock = DockStyle.Top, Height = 28 };
    private readonly bool[][] _changed = { new bool[500], new bool[500], new bool[500], new bool[500] };
    private IHumanInfoObject? _target;
    private bool _refreshEnabled;

    public HumanInfoForm(IHumanInfoContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        Text = "角色信息";
        Width = 1100;
        Height = 780;
        StartPosition = FormStartPosition.CenterParent;
        Controls.Add(_tabs);
        BuildPage("基本信息", "base");
        BuildPage("属性", "stats");
        BuildPage("物品", "items");
        BuildPage("变量", "vars");
        _tabs.SelectedIndex = 0;
        _timer.Tick += (_, _) => TimerTimer();
        _storageTabs.SelectedIndexChanged += (_, _) => RefHumanInfo();
        FormClosed += (_, _) => _timer.Stop();
    }

    public void Open(IHumanInfoObject target, IWin32Window? owner = null)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        if (target is IHumanInfoPlayer storageOwner)
        {
            while (_storageTabs.TabPages.Count < storageOwner.Storage.Count)
                _storageTabs.TabPages.Add(new TabPage("仓库 " + (_storageTabs.TabPages.Count + 1).ToString(CultureInfo.InvariantCulture)));
            while (_storageTabs.TabPages.Count > storageOwner.Storage.Count && _storageTabs.TabPages.Count > 0)
                _storageTabs.TabPages.RemoveAt(_storageTabs.TabPages.Count - 1);
            if (_storageTabs.TabPages.Count > 0 && _storageTabs.SelectedIndex < 0) _storageTabs.SelectedIndex = 0;
        }
        foreach (var flags in _changed) Array.Clear(flags);
        SetEnabled("saveU", false);
        SetEnabled("saveT", false);
        RefHumanInfo();
        SetEnabled("kick", true);
        _timer.Start();
        try
        {
            if (owner is null) ShowDialog(); else ShowDialog(owner);
        }
        finally
        {
            SetChecked("monitor", false);
            _timer.Stop();
        }
    }

    private void BuildPage(string caption, string kind)
    {
        var page = new TabPage(caption);
        _tabs.TabPages.Add(page);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 2, Padding = new Padding(8) };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        page.Controls.Add(layout);
        if (kind == "base")
        {
            AddFields(layout, 0, ("name", "名称"), ("map", "地图"), ("xy", "坐标"), ("account", "账号"), ("ip", "IP 地址"), ("logonTime", "登录时间"), ("logonLong", "在线时长"), ("status", "状态"));
            AddFields(layout, 1, ("gold", "金币"), ("pk", "PK 点"), ("say", "离线自动消息"));
            AddCheck(layout, 1, "gm", "游戏管理员");
            AddCheck(layout, 1, "superman", "超级模式");
            AddCheck(layout, 1, "observer", "观察者");
            AddCheck(layout, 1, "monitor", "自动刷新");
            AddButton(layout, 1, "kick", "踢下线", ButtonKickClick);
            AddButton(layout, 1, "save", "保存角色数据", ButtonSaveClick);
        }
        else if (kind == "stats")
        {
            AddFields(layout, 0, ("level", "等级"), ("exp", "经验"), ("maxExp", "最大经验"), ("ngLevel", "内功等级"), ("ngExp", "内功经验"), ("ngMaxExp", "内功最大经验"), ("ac", "防御"), ("mac", "魔御"), ("dc", "攻击"), ("mc", "魔法"), ("sc", "道术"), ("hp", "生命"), ("mp", "魔法值"));
            AddFields(layout, 1, ("gameGold", "游戏币"), ("gamePoint", "点券"), ("credit", "信用点"), ("glory", "荣誉"), ("bonus", "未分配属性点"), ("bonusUsed", "已使用属性点"), ("diamond", "游戏钻石"), ("gird", "游戏格"), ("newValue11", "新属性 11"), ("burstRate", "爆率"));
        }
        else if (kind == "items")
        {
            layout.Controls.Add(_storageTabs, 0, layout.RowCount++);
            AddGrid(layout, 0, "equipment", "装备");
            AddGrid(layout, 1, "bag", "背包");
            AddGrid(layout, 0, "storage", "仓库");
            AddGrid(layout, 1, "bigStorage", "扩展仓库");
            AddGrid(layout, 0, "jewelry", "首饰盒");
            AddGrid(layout, 1, "blessing", "祝福物品");
        }
        else
        {
            AddGrid(layout, 0, "varU", "U 变量"); AddVariableSave(layout, 0, "saveU", "保存 U", 0);
            AddGrid(layout, 1, "varT", "T 变量"); AddVariableSave(layout, 1, "saveT", "保存 T", 1);
            AddGrid(layout, 0, "varJ", "J 变量"); AddVariableSave(layout, 0, "saveJ", "保存 J", 2);
            AddGrid(layout, 1, "varZ", "Z 变量"); AddVariableSave(layout, 1, "saveZ", "保存 Z", 3);
        }
    }

    private static readonly string[] ItemColumns = { "序号/位置", "装备名称", "系列号", "持久", "攻", "魔", "道", "防", "魔防", "附加属性" };
    private static readonly string[] EquipmentSlotNames =
    {
        "衣服", "武器", "照明物", "项链", "头盔", "左手镯", "右手镯", "左戒指", "右戒指", "物品",
        "腰带", "鞋子", "宝石", "斗笠", "鼓", "马牌", "盾牌", "灵玉", "时装衣服", "时装武器",
        "时装项链", "时装头盔", "时装左手镯", "时装右手镯", "时装左戒指", "时装右戒指", "时装照明物品",
        "时装腰带", "时装鞋", "时装宝石"
    };

    private void AddGrid(TableLayoutPanel layout, int column, string key, string caption)
    {
        var box = new GroupBox { Text = caption, Dock = DockStyle.Top, Height = 230, Padding = new Padding(6) };
        var grid = new DataGridView { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells };
        if (key.StartsWith("var", StringComparison.Ordinal))
        {
            grid.Columns.Add("index", "变量");
            grid.Columns.Add("value", "值");
            grid.CellValueChanged += (_, e) => MarkVariableChanged(key, e.ColumnIndex, e.RowIndex);
            grid.CurrentCellDirtyStateChanged += (_, _) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        }
        else foreach (var heading in ItemColumns) grid.Columns.Add(heading, heading);
        grid.ReadOnly = !key.StartsWith("var", StringComparison.Ordinal);
        box.Controls.Add(grid);
        layout.Controls.Add(box, column, layout.RowCount++);
        _grid[key] = grid;
    }

    private void AddFields(TableLayoutPanel layout, int column, params (string Key, string Caption)[] fields)
    {
        foreach (var field in fields)
        {
            var row = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, Height = 34 };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            row.Controls.Add(new Label { Text = field.Caption, Dock = DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleLeft }, 0, 0);
            if (IsNumeric(field.Key))
            {
                var input = new NumericUpDown { Dock = DockStyle.Fill, Minimum = decimal.MinValue, Maximum = decimal.MaxValue, ThousandsSeparator = true };
                row.Controls.Add(input, 1, 0);
                _number[field.Key] = input;
            }
            else
            {
                var input = new TextBox { Dock = DockStyle.Fill, ReadOnly = field.Key != "say" };
                row.Controls.Add(input, 1, 0);
                _text[field.Key] = input;
            }
            layout.Controls.Add(row, column, layout.RowCount++);
        }
    }

    private static bool IsNumeric(string key) => key is "gold" or "pk" or "level" or "exp" or "maxExp" or "ngLevel" or "ngExp" or "ngMaxExp" or "gameGold" or "gamePoint" or "credit" or "glory" or "bonus" or "bonusUsed" or "diamond" or "gird";

    private void AddCheck(TableLayoutPanel layout, int column, string key, string caption)
    {
        var input = new CheckBox { Text = caption, Dock = DockStyle.Top, AutoSize = true };
        if (key == "monitor") input.CheckedChanged += CheckBoxMonitorClick;
        layout.Controls.Add(input, column, layout.RowCount++);
        _check[key] = input;
    }

    private void AddButton(TableLayoutPanel layout, int column, string key, string caption, Action action)
    {
        var button = new Button { Text = caption, AutoSize = true, Dock = DockStyle.Top };
        button.Click += (_, _) => action();
        layout.Controls.Add(button, column, layout.RowCount++);
        _button[key] = button;
    }

    private void AddVariableSave(TableLayoutPanel layout, int column, string key, string caption, int kind)
    {
        // Delphi DFM defaults all four save buttons to Enabled. Open explicitly
        // disables only U and T, so J and Z remain enabled until their save handler runs.
        var button = new Button { Text = caption, AutoSize = true, Dock = DockStyle.Top };
        button.Click += (_, _) => SaveVariables(kind);
        layout.Controls.Add(button, column, layout.RowCount++);
        _button[key] = button;
    }

    private void TimerTimer()
    {
        if (_target is null) return;
        if (_target.IsGhost)
        {
            SetText("status", "下线");
            _target = null;
            return;
        }
        if (_refreshEnabled) RefHumanInfo();
    }

    private void CheckBoxMonitorClick(object? sender, EventArgs e)
    {
        _refreshEnabled = _check["monitor"].Checked;
        SetEnabled("save", !_refreshEnabled);
    }

    private void ButtonKickClick()
    {
        if (_target is null) return;
        if (_target is IHumanInfoPlayer player)
        {
            player.Offline = false;
            player.PlayOffline = false;
            player.EmergencyClose = true;
        }
        else if (_target is IHumanInfoHero hero) hero.LogOut();
        SetEnabled("kick", false);
    }

    private void RefHumanInfo()
    {
        if (_target is not IHumanInfoSmartTarget smart) return;
        var player = _target as IHumanInfoPlayer;
        var hero = _target as IHumanInfoHero;
        SetText("name", smart.CharacterName);
        SetText("map", smart.MapName + "(" + smart.MapDescription + ")");
        SetText("xy", smart.X.ToString(CultureInfo.InvariantCulture) + ":" + smart.Y.ToString(CultureInfo.InvariantCulture));
        SetText("account", player?.UserId ?? hero?.UserId ?? "");
        SetText("ip", player?.IpAddress ?? hero?.Master.IpAddress ?? "");
        SetText("logonTime", (player?.LogonTime ?? hero?.LogonTime ?? DateTime.MinValue).ToString(CultureInfo.CurrentCulture));
        uint logonTick = player?.LogonTick ?? hero?.LogonTick ?? _context.TickCount;
        SetText("logonLong", (unchecked(_context.TickCount - logonTick) / 60000).ToString(CultureInfo.InvariantCulture) + " 分钟");
        SetText("say", player?.AutoSendMessage ?? "");
        if (_text.TryGetValue("say", out var say)) say.Enabled = player?.Offline ?? false;
        if (_number.TryGetValue("gold", out var goldControl)) goldControl.Enabled = player is not null;
        SetText("newValue11", Math.Min(smart.World.NewValue11, 100).ToString(CultureInfo.InvariantCulture) + "%");
        SetText("burstRate", smart.KillMonBurstRate.ToString(CultureInfo.InvariantCulture));
        SetNumber("level", smart.Ability.Level);
        SetNumber("gold", smart.Gold);
        SetNumber("pk", smart.PkPoint);
        SetNumber("exp", smart.Ability.Exp);
        SetNumber("maxExp", smart.Ability.MaxExp);
        SetNumber("ngLevel", smart.NgAbility.Level);
        SetNumber("ngExp", smart.TrainingNg ? smart.NgAbility.Exp : 0);
        SetNumber("ngMaxExp", smart.TrainingNg ? smart.NgAbility.MaxExp : 0);
        SetEnabled("ngLevel", smart.TrainingNg);
        SetEnabled("ngExp", false);
        SetEnabled("ngMaxExp", false);
        SetText("ac", Pair(smart.World.Ac1, smart.World.Ac2));
        SetText("mac", Pair(smart.World.Mac1, smart.World.Mac2));
        SetText("dc", Pair(smart.World.Dc1, smart.World.Dc2));
        SetText("mc", Pair(smart.World.Mc1, smart.World.Mc2));
        SetText("sc", Pair(smart.World.Sc1, smart.World.Sc2));
        SetText("hp", Pair(smart.World.Hp, smart.World.MaxHp));
        SetText("mp", Pair(smart.World.Mp, smart.World.MaxMp));
        if (player is not null)
        {
            SetNumber("gameGold", player.GameGold); SetNumber("gamePoint", player.GamePoint);
            SetNumber("credit", smart.World.CreditPoint); SetNumber("glory", player.GameGlory);
            SetNumber("bonus", player.BonusPoint); SetNumber("diamond", player.GameDiamond); SetNumber("gird", player.GameGird);
            SetNumber("bonusUsed", player.BonusAbilities.Total);
            SetChecked("gm", player.AdminMode); SetChecked("superman", player.SuperMan); SetChecked("observer", player.ObserverMode);
        }
        SetText("status", smart.IsDead ? "死亡" : smart.IsGhost ? "下线" : player?.Offline == true ? "离线" : "在线");
        if (smart.IsGhost) { _target = null; return; }
        FillItems("equipment", smart.Equipment, 1, EquipmentSlotNames);
        FillItems("bag", smart.Bag, 0);
        FillItems("jewelry", smart.JewelryBox, 1);
        FillItems("blessing", smart.GodBless, 1);
        if (player is null) return;
        int storageIndex = _storageTabs.SelectedIndex;
        if (storageIndex >= 0 && storageIndex < player.Storage.Count)
        {
            FillItems("storage", player.Storage[storageIndex], 0);
            FillItems("bigStorage", player.BigStorage, 0);
            FillValues("varU", player.UValues.Select(v => v.ToString(CultureInfo.InvariantCulture)));
            FillValues("varT", player.TValues);
            FillValues("varJ", player.JValues.Select(v => v.ToString(CultureInfo.InvariantCulture)));
            FillValues("varZ", player.ZValues);
        }
    }

    private static string Pair(int left, int right) => left.ToString(CultureInfo.InvariantCulture) + "/" + right.ToString(CultureInfo.InvariantCulture);

    private void FillItems(string key, IReadOnlyList<HumanInfoUserItem> items, int indexOffset, IReadOnlyList<string>? rowLabels = null)
    {
        var grid = _grid[key];
        grid.Rows.Clear();
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            string rowLabel = rowLabels is not null && i < rowLabels.Count
                ? rowLabels[i]
                : (i + indexOffset).ToString(CultureInfo.InvariantCulture);
            var definition = _context.GetStandardItem(item.Index);
            if (definition is null)
            {
                grid.Rows.Add(rowLabel, "", "", "", "", "", "", "", "", "");
                continue;
            }
            var values = _context.ApplyItemAddValue(item, definition);
            grid.Rows.Add(rowLabel, values.Name,
                item.MakeIndex.ToString(CultureInfo.InvariantCulture), Pair(item.Durability, item.MaxDurability),
                Pair(values.Dc1, values.Dc2), Pair(values.Mc1, values.Mc2), Pair(values.Sc1, values.Sc2),
                Pair(values.Ac1, values.Ac2), Pair(values.Mac1, values.Mac2), string.Join("/", item.Values.Take(7)));
        }
        if (grid.Rows.Count == 0) grid.Rows.Add("", "", "", "", "", "", "", "", "", "");
    }

    private void FillValues(string key, IEnumerable<string> source)
    {
        var grid = _grid[key];
        grid.Rows.Clear();
        int index = 0;
        foreach (var value in source) grid.Rows.Add(key[^1].ToString() + index++.ToString(CultureInfo.InvariantCulture), value);
    }

    private void ButtonSaveClick()
    {
        if (_target is not IHumanInfoSmartTarget smart) return;
        long level = GetNumber("level");
        uint gold = GetUnsigned("gold");
        int pk = checked((int)GetNumber("pk"));
        uint gameGold = GetUnsigned("gameGold");
        uint gamePoint = GetUnsigned("gamePoint");
        uint diamond = GetUnsigned("diamond");
        uint gird = GetUnsigned("gird");
        int credit = checked((int)GetNumber("credit"));
        int glory = checked((int)GetNumber("glory"));
        int bonus = checked((int)GetNumber("bonus"));
        long ngLevel = GetNumber("ngLevel");
        long maxLevel = _context.MaximumLevelMode switch { 0 => ushort.MaxValue, 1 => int.MaxValue, _ => uint.MaxValue };
        if (level < 0 || level > maxLevel || ngLevel < 0 || ngLevel > _context.MaximumNgLevel || pk < 0 || pk > 2000000 ||
            credit < 0 || glory < 0 || bonus < 0 || bonus > 20000000)
        {
            MessageBox.Show(this, "输入数据不正确！", "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (_target is IHumanInfoPlayer player)
        {
            string message = _text["say"].Text.Trim();
            RecordIfChanged("Gold", "金币", player.Gold, gold, _context.LogGold, smart);
            RecordIfChanged("GameGold", "游戏币", player.GameGold, gameGold, _context.LogGameGold, smart);
            RecordIfChanged("GamePoint", "点券", player.GamePoint, gamePoint, _context.LogGamePoint, smart);
            RecordIfChanged("GameDiamond", "游戏钻石", player.GameDiamond, diamond, true, smart);
            RecordIfChanged("GameGird", "游戏格", player.GameGird, gird, true, smart);
            RecordIfChanged("GameGlory", "荣誉值", player.GameGlory, glory, true, smart);
            RecordIfChanged("CreditPoint", "信用点", smart.World.CreditPoint, credit, true, smart);
            player.AutoSendMessage = message;
            player.Gold = gold;
            if (smart.PkPoint != pk) { smart.PkPoint = pk; _context.RefreshNameColor(smart); }
            int oldBonus = player.BonusPoint;
            player.GameGold = gameGold; player.GamePoint = gamePoint; player.GameDiamond = diamond; player.GameGird = gird;
            smart.World.CreditPoint = credit; player.GameGlory = glory; player.BonusPoint = bonus;
            player.AdminMode = _check["gm"].Checked; player.ObserverMode = _check["observer"].Checked; player.SuperMan = _check["superman"].Checked;
            _context.GameGoldChanged(player); _context.NewGamePointChanged(player); _context.SendGameGlory(player); _context.NotifyAbilityChanged(smart);
            if (oldBonus != bonus) _context.RecordChange("AbilityPoint", "未分配置属性点", bonus, oldBonus, smart, "M2调整 " + oldBonus + "->" + bonus);
        }
        else if (smart.PkPoint != pk) { smart.PkPoint = pk; _context.RefreshNameColor(smart); }

        uint oldLevel = smart.Ability.Level;
        smart.Ability.Level = checked((uint)level);
        if (oldLevel != smart.Ability.Level)
        {
            _context.RecordChange("Level", "等级", smart.Ability.Level, oldLevel, smart, "M2调整 " + oldLevel + "->" + smart.Ability.Level);
            _context.LevelUp(smart);
        }
        if (smart.TrainingNg)
        {
            uint oldNgLevel = smart.NgAbility.Level;
            smart.NgAbility.Level = checked((uint)ngLevel);
            if (oldNgLevel != smart.NgAbility.Level)
            {
                _context.RecordChange("Level", "内功等级", smart.NgAbility.Level, oldNgLevel, smart, "M2调整 " + oldNgLevel + "->" + smart.NgAbility.Level);
                _context.NgLevelUp(smart);
            }
        }
        MessageBox.Show(this, "角色数据已保存。", "提示信息", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void RecordIfChanged<T>(string kind, string name, T oldValue, T newValue, bool enabled, IHumanInfoObject target) where T : IComparable<T>
    {
        if (enabled && oldValue.CompareTo(newValue) != 0)
            _context.RecordChange(kind, name, newValue!, oldValue!, target, "M2调整 " + oldValue + "->" + newValue);
    }

    private void SaveVariables(int kind)
    {
        if (_target is not IHumanInfoPlayer player) return;
        string gridKey = kind switch { 0 => "varU", 1 => "varT", 2 => "varJ", _ => "varZ" };
        var grid = _grid[gridKey];
        int count = kind switch { 0 => player.UValues.Count, 1 => player.TValues.Count, 2 => player.JValues.Count, _ => player.ZValues.Count };
        for (int i = 0; i < count && i < _changed[kind].Length && i < grid.Rows.Count; i++)
        {
            if (!_changed[kind][i]) continue;
            string text = Convert.ToString(grid.Rows[i].Cells[1].Value, CultureInfo.InvariantCulture) ?? "";
            if (kind == 0) player.UValues[i] = int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int u) ? u : 0;
            else if (kind == 1) player.TValues[i] = text;
            else if (kind == 2) player.JValues[i] = int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int j) ? j : 0;
            else player.ZValues[i] = text;
        }
        Array.Clear(_changed[kind]);
        SetEnabled(new[] { "saveU", "saveT", "saveJ", "saveZ" }[kind], false);
    }

    private void MarkVariableChanged(string key, int column, int row)
    {
        if (column != 1) return;
        int kind = key switch { "varU" => 0, "varT" => 1, "varJ" => 2, _ => 3 };
        if (row < 0 || row >= _changed[kind].Length) return;
        _changed[kind][row] = true;
        SetEnabled(new[] { "saveU", "saveT", "saveJ", "saveZ" }[kind], true);
    }

    private long GetNumber(string key) => (long)_number[key].Value;
    private uint GetUnsigned(string key) => checked((uint)Math.Max(0, _number[key].Value));
    private void SetNumber(string key, long value)
    {
        if (_number.TryGetValue(key, out var control))
            control.Value = Math.Clamp((decimal)value, control.Minimum, control.Maximum);
    }
    private void SetText(string key, string value) { if (_text.TryGetValue(key, out var control)) control.Text = value; }
    private void SetChecked(string key, bool value) { if (_check.TryGetValue(key, out var control)) control.Checked = value; }
    private void SetEnabled(string key, bool value)
    {
        if (_button.TryGetValue(key, out var button)) button.Enabled = value;
        else if (_number.TryGetValue(key, out var numeric)) numeric.Enabled = value;
        else if (_text.TryGetValue(key, out var text)) text.Enabled = value;
    }
}

public interface IHumanInfoObject
{
    string CharacterName { get; }
    string MapName { get; }
    string MapDescription { get; }
    int X { get; }
    int Y { get; }
    uint Gold { get; set; }
    HumanInfoAbility Ability { get; }
    HumanInfoWorldAbility World { get; }
    bool IsDead { get; }
    bool IsGhost { get; }
}

public interface IHumanInfoSmartTarget : IHumanInfoObject
{
    int PkPoint { get; set; }
    uint KillMonBurstRate { get; }
    bool TrainingNg { get; }
    HumanInfoAbility NgAbility { get; }
    IReadOnlyList<HumanInfoUserItem> Equipment { get; }
    IReadOnlyList<HumanInfoUserItem> Bag { get; }
    IReadOnlyList<HumanInfoUserItem> JewelryBox { get; }
    IReadOnlyList<HumanInfoUserItem> GodBless { get; }
}

public interface IHumanInfoPlayer : IHumanInfoSmartTarget
{
    string UserId { get; }
    string IpAddress { get; }
    DateTime LogonTime { get; }
    uint LogonTick { get; }
    bool Offline { get; set; }
    bool PlayOffline { get; set; }
    bool EmergencyClose { get; set; }
    string AutoSendMessage { get; set; }
    uint GameGold { get; set; }
    uint GamePoint { get; set; }
    uint GameDiamond { get; set; }
    uint GameGird { get; set; }
    int GameGlory { get; set; }
    int BonusPoint { get; set; }
    bool AdminMode { get; set; }
    bool SuperMan { get; set; }
    bool ObserverMode { get; set; }
    HumanInfoBonusAbilities BonusAbilities { get; }
    IReadOnlyList<IReadOnlyList<HumanInfoUserItem>> Storage { get; }
    IReadOnlyList<HumanInfoUserItem> BigStorage { get; }
    IList<int> UValues { get; }
    IList<string> TValues { get; }
    IList<int> JValues { get; }
    IList<string> ZValues { get; }
}

public interface IHumanInfoHero : IHumanInfoSmartTarget
{
    string UserId { get; }
    DateTime LogonTime { get; }
    uint LogonTick { get; }
    IHumanInfoPlayer Master { get; }
    void LogOut();
}

public interface IHumanInfoContext
{
    uint TickCount { get; }
    int MaximumLevelMode { get; }
    int MaximumNgLevel { get; }
    bool LogGold { get; }
    bool LogGameGold { get; }
    bool LogGamePoint { get; }
    HumanInfoItemDefinition? GetStandardItem(ushort index);
    HumanInfoItemDefinition ApplyItemAddValue(HumanInfoUserItem item, HumanInfoItemDefinition definition);
    void RecordChange(string kind, string name, object newValue, object oldValue, IHumanInfoObject target, string details);
    void RefreshNameColor(IHumanInfoSmartTarget target);
    void GameGoldChanged(IHumanInfoPlayer player);
    void NewGamePointChanged(IHumanInfoPlayer player);
    void SendGameGlory(IHumanInfoPlayer player);
    void NotifyAbilityChanged(IHumanInfoSmartTarget target);
    void LevelUp(IHumanInfoSmartTarget target);
    void NgLevelUp(IHumanInfoSmartTarget target);
}

public sealed class HumanInfoAbility
{
    public uint Level { get; set; }
    public int Exp { get; set; }
    public int MaxExp { get; set; }
}

public sealed class HumanInfoWorldAbility
{
    public int Ac1 { get; set; } public int Ac2 { get; set; }
    public int Mac1 { get; set; } public int Mac2 { get; set; }
    public int Dc1 { get; set; } public int Dc2 { get; set; }
    public int Mc1 { get; set; } public int Mc2 { get; set; }
    public int Sc1 { get; set; } public int Sc2 { get; set; }
    public int Hp { get; set; } public int MaxHp { get; set; }
    public int Mp { get; set; } public int MaxMp { get; set; }
    public int CreditPoint { get; set; }
    public int NewValue11 { get; set; }
}

public sealed class HumanInfoBonusAbilities
{
    public int Dc { get; set; } public int Mc { get; set; } public int Sc { get; set; }
    public int Ac { get; set; } public int Mac { get; set; } public int Hp { get; set; }
    public int Mp { get; set; } public int Hit { get; set; } public int Speed { get; set; } public int X2 { get; set; }
    public int Total => Dc + Mc + Sc + Ac + Mac + Hp + Mp + Hit + Speed + X2;
}

public sealed record HumanInfoUserItem(ushort Index, uint MakeIndex, int Durability, int MaxDurability, IReadOnlyList<byte> Values);
public sealed record HumanInfoItemDefinition(string Name, int Dc1, int Dc2, int Mc1, int Mc2, int Sc1, int Sc2, int Ac1, int Ac2, int Mac1, int Mac2);

