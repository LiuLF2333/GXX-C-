// C# port of M2Engine/Forms/uFrmDummySetting.pas.
// The old form reads process-wide M2Share globals and calls UserEngine/Config directly.
// IDummySettingsEnvironment is the explicit integration boundary for those application services.
// The form and its behavior are implemented here; the host must adapt its config, maps, monsters,
// dummy-login queue and persistence services to that interface.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public sealed record DummyMap(string Name);
public sealed record DummyMonster(string Name);
public sealed record DummySpawn(string CharacterName, string MapName, int X, int Y);

public interface IDummySettingsEnvironment
{
    IDictionary<string, object> Config { get; }
    IList<string> DummyNames { get; }
    IList<string> DisabledMoveMaps { get; }
    IList<string> NoAttackMonsters { get; }
    IReadOnlyList<DummyMap> Maps { get; }
    IReadOnlyList<DummyMonster> Monsters { get; }
    object SyncRoot { get; }

    bool MapExists(string mapName);
    bool IsCharacterOnline(string characterName);
    bool IsDummyLoginQueued(string characterName);
    void QueueDummyLogin(DummySpawn spawn);
    void SaveDummyNameList();
    void SaveDisabledMoveMaps();
    void SaveNoAttackMonsters();
    void WriteConfigBool(string section, string name, bool value);
    void WriteConfigInteger(string section, string name, int value);
    void WriteConfigString(string section, string name, string value);
}

/// <summary>Settings UI and behavior migrated from TFrmDummySetting.</summary>
public sealed class DummySettingForm : Form
{
    private readonly IDummySettingsEnvironment _environment;
    private readonly Dictionary<string, Control> _inputs = new(StringComparer.Ordinal);
    private readonly ListBox _dummyNames = new();
    private readonly ListBox _disabledMaps = new();
    private readonly ListBox _maps = new();
    private readonly ListBox _noAttackMonsters = new();
    private readonly ListBox _monsters = new();
    private readonly TextBox _dummyName = new();
    private readonly TextBox _homeMap = new();
    private readonly NumericUpDown _homeX = Number(1, 2000);
    private readonly NumericUpDown _homeY = Number(1, 2000);
    private readonly NumericUpDown _logonTime = Number(1, 2000);
    private readonly Button _loginSelected = new() { Text = "登录选中假人", Enabled = false, AutoSize = true };
    private readonly Button _deleteDummy = new() { Text = "删除假人", Enabled = false, AutoSize = true };
    private readonly Button _save = new() { Text = "保存(&S)", AutoSize = true };
    private bool _initializing = true;
    private bool _disabledMapsChanged;
    private bool _noAttackMonstersChanged;

    private static NumericUpDown Number(decimal min, decimal max) => new()
    {
        Minimum = min,
        Maximum = max,
        Width = 92,
        ThousandsSeparator = false
    };

    public DummySettingForm(IDummySettingsEnvironment environment)
    {
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        Text = "假人设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(660, 455);

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(BuildIdentityTab());
        tabs.TabPages.Add(BuildCombatTab());
        tabs.TabPages.Add(BuildMovementTab());
        tabs.TabPages.Add(BuildListsTab());

        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 44,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8),
            WrapContents = false
        };
        var close = new Button { Text = "关闭", AutoSize = true, DialogResult = DialogResult.Cancel };
        var defaults = new Button { Text = "默认", AutoSize = true };
        footer.Controls.Add(close);
        footer.Controls.Add(_save);
        footer.Controls.Add(defaults);
        Controls.Add(tabs);
        Controls.Add(footer);
        AcceptButton = _save;
        CancelButton = close;

        _save.Click += (_, _) => SaveSettings();
        defaults.Click += (_, _) => ApplyRecoveryDefaults();
        _dummyNames.SelectedIndexChanged += (_, _) => UpdateDummySelection();
        _deleteDummy.Click += (_, _) => DeleteSelectedDummy();
        _loginSelected.Click += (_, _) => LoginSelectedDummies();
        _disabledMaps.SelectedIndexChanged += (_, _) => { };
        _noAttackMonsters.SelectedIndexChanged += (_, _) => { };

        LoadFromEnvironment();
        _initializing = false;
        _save.Enabled = false;
    }

    public static DialogResult ShowFrmDummySetting(IDummySettingsEnvironment environment, IWin32Window? owner = null)
    {
        using var form = new DummySettingForm(environment);
        return form.ShowDialog(owner);
    }

    private TabPage BuildIdentityTab()
    {
        var page = new TabPage("假人列表");
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(10) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        _dummyNames.Dock = DockStyle.Fill;
        _dummyNames.SelectionMode = SelectionMode.MultiExtended;
        root.Controls.Add(_dummyNames, 0, 0);

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 8, Padding = new Padding(8) };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.Controls.Add(new Label { Text = "名称", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
        _dummyName.Dock = DockStyle.Fill;
        right.Controls.Add(_dummyName, 1, 0);
        var add = new Button { Text = "添加", AutoSize = true };
        add.Click += (_, _) => AddDummy();
        right.Controls.Add(add, 1, 1);
        right.Controls.Add(_deleteDummy, 1, 2);
        right.Controls.Add(_loginSelected, 1, 3);
        right.Controls.Add(new Label { Text = "出生地图", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 4);
        _homeMap.Dock = DockStyle.Fill;
        right.Controls.Add(_homeMap, 1, 4);
        right.Controls.Add(new Label { Text = "出生坐标 X / Y", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 5);
        var xy = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        xy.Controls.Add(_homeX);
        xy.Controls.Add(_homeY);
        right.Controls.Add(xy, 1, 5);
        right.Controls.Add(new Label { Text = "登录间隔（秒）", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 6);
        right.Controls.Add(_logonTime, 1, 6);
        BindInteger("nDummyHomeX", _homeX);
        BindInteger("nDummyHomeY", _homeY);
        BindInteger("nDummyLogonTime", _logonTime);
        var randomized = AddBoundBoolean("boDummyLogonRand", "随机登录间隔");
        right.Controls.Add(randomized, 1, 7);
        root.Controls.Add(right, 1, 0);
        page.Controls.Add(root);
        return page;
    }

    private TabPage BuildCombatTab()
    {
        var page = new TabPage("战斗与恢复");
        var flow = SettingsFlow();
        flow.Controls.Add(AddBoundBoolean("boDummyAutoRepairItem", "自动修理装备"));
        flow.Controls.Add(AddBoundBoolean("boDummyAutoRecallHero", "自动召回英雄"));
        flow.Controls.Add(AddBoundBoolean("boDummyAutoAddHP", "自动补充 HP"));
        flow.Controls.Add(AddBoundInteger("nDummyAddHPPercent", "HP 低于百分比", 1, 100));
        flow.Controls.Add(AddBoundBoolean("boDummyAutoAddMP", "自动补充 MP"));
        flow.Controls.Add(AddBoundInteger("nDummyAddMPPercent", "MP 低于百分比", 1, 100));
        flow.Controls.Add(Section("攻击间隔（毫秒）"));
        flow.Controls.Add(AddBoundInteger("dwDummyWarrorAttackTime", "战士", min: 10, max: 10000));
        flow.Controls.Add(AddBoundInteger("dwDummyWizardAttackTime", "法师", min: 10, max: 10000));
        flow.Controls.Add(AddBoundInteger("dwDummyTaoistAttackTime", "道士", min: 10, max: 10000));
        flow.Controls.Add(Section("移动间隔（毫秒）"));
        flow.Controls.Add(AddBoundInteger("dwDummyWarrorWalkTime", "战士", min: 10, max: 10000));
        flow.Controls.Add(AddBoundInteger("dwDummyWizardWalkTime", "法师", min: 10, max: 10000));
        flow.Controls.Add(AddBoundInteger("dwDummyTaoistWalkTime", "道士", min: 10, max: 10000));
        AddRecoveryGroup(flow, "角色恢复（毫秒 / 基数）", "Dummy");
        AddRecoveryGroup(flow, "英雄恢复（毫秒 / 基数）", "DummyHero");
        page.Controls.Add(new Panel { Dock = DockStyle.Fill, AutoScroll = true, Controls = { flow } });
        return page;
    }

    private static FlowLayoutPanel SettingsFlow() => new()
    {
        Dock = DockStyle.Top,
        AutoSize = true,
        FlowDirection = FlowDirection.TopDown,
        WrapContents = false,
        Padding = new Padding(10),
        AutoSizeMode = AutoSizeMode.GrowAndShrink
    };

    private void AddRecoveryGroup(FlowLayoutPanel parent, string title, string prefix)
    {
        parent.Controls.Add(Section(title));
        foreach (var className in new[] { "Warrior", "DF" })
        {
            foreach (var resource in new[] { "HP", "MP" })
            {
                parent.Controls.Add(AddBoundInteger($"n{prefix}{resource}Time_{className}", $"{className} {resource} 间隔"));
                parent.Controls.Add(AddBoundInteger($"n{prefix}{resource}Base_{className}", $"{className} {resource} 基数"));
            }
        }
    }

    private TabPage BuildMovementTab()
    {
        var page = new TabPage("穿人设置");
        var flow = SettingsFlow();
        flow.Controls.Add(AddBoundBoolean("boDiableDummyRun", "禁止假人跑步穿越", inverse: true));
        flow.Controls.Add(AddBoundBoolean("boDummyRunHum", "允许穿过人物"));
        flow.Controls.Add(AddBoundBoolean("boDummyRunMon", "允许穿过怪物"));
        flow.Controls.Add(AddBoundBoolean("boDummyRunNpc", "允许穿过 NPC"));
        flow.Controls.Add(AddBoundBoolean("boDummyRunGuard", "允许穿过守卫"));
        flow.Controls.Add(AddBoundBoolean("boDummySafeAreaLimited", "安全区不受控制"));
        flow.Controls.Add(AddBoundBoolean("boDummyWarDisHumRun", "攻城区域禁止穿越人物/怪物"));
        flow.Controls.Add(AddBoundBoolean("boDummyWarHreoRun", "攻城期间允许穿越英雄"));
        flow.Controls.Add(AddBoundBoolean("boDummySafeAreaDisNpcRun", "安全区禁止穿 NPC"));
        flow.Controls.Add(AddBoundBoolean("boSafeAreaDisShopStallDummyRun", "安全区禁止穿摆摊人物"));
        flow.Controls.Add(AddBoundBoolean("boSafeAreaDisOffLineDummyRun", "安全区禁止穿离线人物"));
        var disabledRun = (CheckBox)_inputs["boDiableDummyRun"];
        disabledRun.CheckedChanged += (_, _) =>
        {
            if (_initializing) return;
            ApplyRunOptionState(disabledRun.Checked, clearDisabledOptions: true);
        };
        var war = (CheckBox)_inputs["boDummyWarDisHumRun"];
        war.CheckedChanged += (_, _) =>
        {
            if (_initializing) return;
            var hero = (CheckBox)_inputs["boDummyWarHreoRun"];
            hero.Enabled = war.Checked;
            _environment.Config["boDummyWarHreoRun"] = hero.Enabled && hero.Checked;
        };
        page.Controls.Add(new Panel { Dock = DockStyle.Fill, AutoScroll = true, Controls = { flow } });
        return page;
    }

    private TabPage BuildListsTab()
    {
        var page = new TabPage("地图与怪物名单");
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = new Padding(8) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        var mapColumn = BuildListColumn("禁止移动地图", _disabledMaps, "地图", _maps, true);
        var monsterColumn = BuildListColumn("不主动攻击怪物", _noAttackMonsters, "怪物", _monsters, false);
        root.Controls.Add(mapColumn, 0, 0);
        root.Controls.Add(new Label { Text = "选择一侧项目后，使用中间按钮添加或删除。\r\n\r\n所有更改在主保存按钮处提交。", AutoSize = true, Anchor = AnchorStyles.Top, Padding = new Padding(8) }, 1, 0);
        root.Controls.Add(monsterColumn, 2, 0);
        page.Controls.Add(root);
        return page;
    }

    private Control BuildListColumn(string title, ListBox chosen, string sourceTitle, ListBox source, bool maps)
    {
        chosen.SelectionMode = SelectionMode.One;
        source.SelectionMode = SelectionMode.MultiExtended;
        chosen.Dock = source.Dock = DockStyle.Fill;
        var group = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        group.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        group.RowStyles.Add(new RowStyle(SizeType.Percent, 45));
        group.RowStyles.Add(new RowStyle(SizeType.Percent, 55));
        group.Controls.Add(new Label { Text = title, AutoSize = true }, 0, 0);
        group.Controls.Add(chosen, 0, 1);
        group.Controls.Add(source, 0, 2);
        var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4) };
        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 34, WrapContents = false, AutoScroll = true };
        var add = new Button { Text = "添加所选", AutoSize = true };
        var addAll = new Button { Text = "全部添加", AutoSize = true };
        var remove = new Button { Text = "删除所选", AutoSize = true };
        var removeAll = new Button { Text = "全部清除", AutoSize = true };
        add.Click += (_, _) => AddSelectedItems(source, chosen, maps);
        addAll.Click += (_, _) => ReplaceAllItems(source, chosen, maps);
        remove.Click += (_, _) => RemoveSelectedItem(chosen, maps);
        removeAll.Click += (_, _) => ClearItems(chosen, maps);
        actions.Controls.AddRange(new Control[] { add, addAll, remove, removeAll });
        wrap.Controls.Add(group);
        wrap.Controls.Add(actions);
        return wrap;
    }

    private static Control Section(string caption) => new Label
    {
        Text = caption,
        AutoSize = true,
        Font = new Font(SystemFonts.DefaultFont, FontStyle.Bold),
        Padding = new Padding(0, 8, 0, 2)
    };

    private Control AddBoundBoolean(string key, string caption, bool inverse = false)
    {
        var checkbox = new CheckBox { Text = caption, AutoSize = true, Margin = new Padding(3, 4, 3, 4) };
        _inputs.Add(key, checkbox);
        checkbox.CheckedChanged += (_, _) =>
        {
            if (_initializing) return;
            _environment.Config[key] = inverse ? !checkbox.Checked : checkbox.Checked;
            MarkDirty();
        };
        return checkbox;
    }

    private Control AddBoundInteger(string key, string? caption = null, decimal min = int.MinValue, decimal max = int.MaxValue)
    {
        var number = Number(min, max);
        BindInteger(key, number);
        if (caption is null) return number;
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(3, 2, 3, 2) };
        row.Controls.Add(new Label { Text = caption, AutoSize = true, Width = 178, Anchor = AnchorStyles.Left, TextAlign = ContentAlignment.MiddleLeft });
        row.Controls.Add(number);
        return row;
    }

    private void BindInteger(string key, NumericUpDown number)
    {
        _inputs.Add(key, number);
        number.ValueChanged += (_, _) =>
        {
            if (_initializing) return;
            _environment.Config[key] = decimal.ToInt32(number.Value);
            MarkDirty();
        };
    }

    private void LoadFromEnvironment()
    {
        lock (_environment.SyncRoot)
        {
            _dummyNames.Items.AddRange(_environment.DummyNames.Cast<object>().ToArray());
            _disabledMaps.Items.AddRange(_environment.DisabledMoveMaps.Cast<object>().ToArray());
            _noAttackMonsters.Items.AddRange(_environment.NoAttackMonsters.Cast<object>().ToArray());
        }
        _maps.Items.AddRange(_environment.Maps.Select(x => x.Name).Cast<object>().ToArray());
        _monsters.Items.AddRange(_environment.Monsters.Select(x => x.Name).Cast<object>().ToArray());
        _homeMap.Text = ReadString("sDummyHomeMap");
        _homeX.Value = Clamp(ReadInt("nDummyHomeX"), _homeX);
        _homeY.Value = Clamp(ReadInt("nDummyHomeY"), _homeY);
        _logonTime.Value = Clamp(ReadInt("nDummyLogonTime"), _logonTime);

        foreach (var (key, control) in _inputs)
        {
            if (control is CheckBox check)
            {
                var value = ReadBool(key);
                check.Checked = key == "boDiableDummyRun" ? !value : value;
            }
            else if (control is NumericUpDown number)
            {
                number.Value = Clamp(ReadInt(key), number);
            }
        }

        ((CheckBox)_inputs["boDummyWarHreoRun"]).Enabled = ReadBool("boDummyWarDisHumRun");
        UpdateDummySelection();
    }

    private string ReadString(string key) => _environment.Config.TryGetValue(key, out var value) ? Convert.ToString(value) ?? string.Empty : string.Empty;
    private int ReadInt(string key) => _environment.Config.TryGetValue(key, out var value) ? Convert.ToInt32(value) : 0;
    private bool ReadBool(string key) => _environment.Config.TryGetValue(key, out var value) && Convert.ToBoolean(value);
    private static decimal Clamp(int value, NumericUpDown input) => Math.Min(input.Maximum, Math.Max(input.Minimum, value));

    private void MarkDirty()
    {
        if (!_initializing) _save.Enabled = true;
    }

    private void UpdateDummySelection()
    {
        bool selected = _dummyNames.SelectedIndices.Count > 0;
        _deleteDummy.Enabled = selected;
        _loginSelected.Enabled = selected;
        if (_dummyNames.SelectedItem is string name) _dummyName.Text = name;
    }

    private void AddDummy()
    {
        var name = _dummyName.Text.Trim();
        if (name.Length == 0) return;
        lock (_environment.SyncRoot)
        {
            if (_environment.DummyNames.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase))) return;
            _environment.DummyNames.Add(name);
            _dummyNames.Items.Add(name);
        }
        MarkDirty();
    }

    private void DeleteSelectedDummy()
    {
        if (_dummyNames.SelectedIndices.Count == 0) return;
        var remove = _dummyNames.SelectedItems.Cast<string>().ToHashSet(StringComparer.Ordinal);
        foreach (var item in remove) _dummyNames.Items.Remove(item);
        lock (_environment.SyncRoot)
        {
            for (int i = _environment.DummyNames.Count - 1; i >= 0; i--)
                if (remove.Contains(_environment.DummyNames[i])) _environment.DummyNames.RemoveAt(i);
        }
        MarkDirty();
    }

    private void LoginSelectedDummies()
    {
        var map = ReadString("sDummyHomeMap");
        if (!_environment.MapExists(map))
        {
            MessageBox.Show(this, "出生地图设置错误！", "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _homeMap.Focus();
            return;
        }
        foreach (string name in _dummyNames.SelectedItems.Cast<string>().ToArray())
        {
            if (!_environment.IsCharacterOnline(name) && !_environment.IsDummyLoginQueued(name))
                _environment.QueueDummyLogin(new DummySpawn(name, map, decimal.ToInt32(_homeX.Value), decimal.ToInt32(_homeY.Value)));
        }
        _loginSelected.Enabled = false;
    }

    private void SaveSettings()
    {
        var map = _homeMap.Text.Trim();
        if (map.Length == 0 || !_environment.MapExists(map))
        {
            MessageBox.Show(this, "出生地图设置错误！", "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _homeMap.Focus();
            return;
        }
        _environment.Config["sDummyHomeMap"] = map;
        _environment.Config["nDummyHomeX"] = decimal.ToInt32(_homeX.Value);
        _environment.Config["nDummyHomeY"] = decimal.ToInt32(_homeY.Value);
        foreach (var (key, control) in _inputs)
        {
            _environment.Config[key] = control switch
            {
                CheckBox checkbox when key == "boDiableDummyRun" => !checkbox.Checked,
                CheckBox checkbox => checkbox.Checked,
                NumericUpDown number => decimal.ToInt32(number.Value),
                _ => 0
            };
        }

        WriteConfiguration();

        // These keys match the Delphi Config.WriteBool/WriteInteger calls exactly.
        lock (_environment.SyncRoot)
        {
            _environment.SaveDummyNameList();
            if (_disabledMapsChanged)
            {
                ReplaceThreadSafe(_environment.DisabledMoveMaps, _disabledMaps.Items.Cast<string>(), sorted: true);
                _environment.SaveDisabledMoveMaps();
                _disabledMapsChanged = false;
            }
            if (_noAttackMonstersChanged)
            {
                ReplaceThreadSafe(_environment.NoAttackMonsters, _noAttackMonsters.Items.Cast<string>(), sorted: true);
                _environment.SaveNoAttackMonsters();
                _noAttackMonstersChanged = false;
            }
        }
        _save.Enabled = false;
    }

    private void WriteConfiguration()
    {
        const string section = "Setup";
        void B(string name, string key) => _environment.WriteConfigBool(section, name, ReadBool(key));
        void I(string name, string key) => _environment.WriteConfigInteger(section, name, ReadInt(key));

        _environment.WriteConfigBool(section, "DummyLogonRand", ReadBool("boDummyLogonRand"));
        I("DummyLogonTime", "nDummyLogonTime");
        I("DummyHomeX", "nDummyHomeX");
        I("DummyHomeY", "nDummyHomeY");
        _environment.WriteConfigString(section, "DummyHomeMap", ReadString("sDummyHomeMap"));
        B("DummyAutoRepairItem", "boDummyAutoRepairItem");
        B("DummyAutoRecallHero", "boDummyAutoRecallHero");
        I("DummyWarrorAttackTime", "dwDummyWarrorAttackTime");
        I("DummyWizardAttackTime", "dwDummyWizardAttackTime");
        I("DummyTaoistAttackTime", "dwDummyTaoistAttackTime");
        I("DummyWarrorWalkTime", "dwDummyWarrorWalkTime");
        I("DummyWizardWalkTime", "dwDummyWizardWalkTime");
        I("DummyTaoistWalkTime", "dwDummyTaoistWalkTime");
        B("DummyAutoAddHP", "boDummyAutoAddHP");
        I("DummyAddHPPercent", "nDummyAddHPPercent");
        B("DummyAutoAddMP", "boDummyAutoAddMP");
        I("DummyAddMPPercent", "nDummyAddMPPercent");
        I("DummyHPTime_Warrior", "nDummyHPTime_Warrior");
        I("DummyHPBase_Warrior", "nDummyHPBase_Warrior");
        I("DummyMPTime_Warrior", "nDummyMPTime_Warrior");
        I("DummyMPBase_Warrior", "nDummyMPBase_Warrior");
        I("DummyHPTime_DF", "nDummyHPTime_DF");
        I("DummyHPBase_DF", "nDummyHPBase_DF");
        I("DummyMPTime_DF", "nDummyMPTime_DF");
        I("DummyMPBase_DF", "nDummyMPBase_DF");
        I("DummyHeroHPTime_Warrior", "nDummyHeroHPTime_Warrior");
        I("DummyHeroHPBase_Warrior", "nDummyHeroHPBase_Warrior");
        I("DummyHeroMPTime_Warrior", "nDummyHeroMPTime_Warrior");
        I("DummyHeroMPBase_Warrior", "nDummyHeroMPBase_Warrior");
        I("DummyHeroHPTime_DF", "nDummyHeroHPTime_DF");
        I("DummyHeroHPBase_DF", "nDummyHeroHPBase_DF");
        I("DummyHeroMPTime_DF", "nDummyHeroMPTime_DF");
        I("DummyHeroMPBase_DF", "nDummyHeroMPBase_DF");
        B("DiableDummyRun", "boDiableDummyRun");
        B("DummyRunHum", "boDummyRunHum");
        B("DummyRunMon", "boDummyRunMon");
        B("DummyRunNpc", "boDummyRunNpc");
        B("DummyRunGuard", "boDummyRunGuard");
        B("DummyWarDisHumRun", "boDummyWarDisHumRun");
        B("DummyWarHreoRun", "boDummyWarHreoRun");
        B("DummySafeAreaLimited", "boDummySafeAreaLimited");
        B("DummySafeAreaDisNpcRun", "boDummySafeAreaDisNpcRun");
        B("SafeAreaDisShopStallDummyRun", "boSafeAreaDisShopStallDummyRun");
        B("SafeAreaDisOffLineDummyRun", "boSafeAreaDisOffLineDummyRun");
    }

    private static void ReplaceThreadSafe(IList<string> target, IEnumerable<string> values, bool sorted)
    {
        target.Clear();
        var items = values.ToList();
        if (sorted) items.Sort(StringComparer.CurrentCulture);
        foreach (var item in items) target.Add(item);
    }

    private void ApplyRecoveryDefaults()
    {
        foreach (var key in new[]
        {
            "nDummyHPTime_Warrior", "nDummyHPTime_DF", "nDummyHeroHPTime_Warrior", "nDummyHeroHPTime_DF"
        }) SetInteger(key, 350);
        foreach (var key in new[]
        {
            "nDummyMPTime_Warrior", "nDummyMPTime_DF", "nDummyHeroMPTime_Warrior", "nDummyHeroMPTime_DF"
        }) SetInteger(key, 800);
        foreach (var key in new[]
        {
            "nDummyHPBase_Warrior", "nDummyHPBase_DF", "nDummyHeroHPBase_Warrior", "nDummyHeroHPBase_DF"
        }) SetInteger(key, 75);
        foreach (var key in new[]
        {
            "nDummyMPBase_Warrior", "nDummyMPBase_DF", "nDummyHeroMPBase_Warrior", "nDummyHeroMPBase_DF"
        }) SetInteger(key, 18);
        MarkDirty();
    }

    private void SetInteger(string key, int value)
    {
        if (_inputs.TryGetValue(key, out var control) && control is NumericUpDown number)
            number.Value = Clamp(value, number);
        _environment.Config[key] = value;
    }

    private void ApplyRunOptionState(bool enabled, bool clearDisabledOptions)
    {
        foreach (var key in new[]
        {
            "boDummyRunHum", "boDummyRunMon", "boDummyRunNpc", "boDummyRunGuard", "boDummySafeAreaLimited",
            "boDummySafeAreaDisNpcRun", "boSafeAreaDisShopStallDummyRun", "boSafeAreaDisOffLineDummyRun"
        })
        {
            var option = (CheckBox)_inputs[key];
            if (!enabled && clearDisabledOptions) option.Checked = false;
            option.Enabled = enabled;
        }
    }

    private void AddSelectedItems(ListBox source, ListBox target, bool maps)
    {
        foreach (string item in source.SelectedItems.Cast<string>().ToArray())
            if (!target.Items.Contains(item)) target.Items.Add(item);
        SetListDirty(maps);
    }

    private void ReplaceAllItems(ListBox source, ListBox target, bool maps)
    {
        target.Items.Clear();
        foreach (string item in source.Items.Cast<string>())
            if (!target.Items.Contains(item)) target.Items.Add(item);
        SetListDirty(maps);
    }

    private void RemoveSelectedItem(ListBox target, bool maps)
    {
        if (target.SelectedIndex >= 0) target.Items.RemoveAt(target.SelectedIndex);
        SetListDirty(maps);
    }

    private void ClearItems(ListBox target, bool maps)
    {
        target.Items.Clear();
        SetListDirty(maps);
    }

    private void SetListDirty(bool maps)
    {
        if (maps) _disabledMapsChanged = true;
        else _noAttackMonstersChanged = true;
        MarkDirty();
    }
}
