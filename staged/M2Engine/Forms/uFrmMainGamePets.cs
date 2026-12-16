using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Port of M2Engine/Forms/uFrmMainGamePets.pas. The host is the seam to M2Share,
/// Grobal2, UserEngine and the project's INI helpers, which have not yet been
/// migrated. The original Delphi unit remains the source of truth for those APIs.
/// </summary>
public sealed class GamePetEditorForm : Form
{
    private const int MaxChangeLevel = 1000;
    private const uint HighValue = 4_200_000_000;
    private const int RcAnimal = 50;
    private const int RcPlayMonster = 150;
    private const int RcArcherGuard = 112;
    private const int RcMoveArcherGuard = 142;
    private const int RcTruckObject = 128;

    private static readonly HashSet<int> ExcludedMonsterRaces = new()
        { RcPlayMonster, RcArcherGuard, RcMoveArcherGuard, RcTruckObject, 55, 110, 111 };

    private static readonly (string Name, string Caption, object DefaultValue)[] SettingFields =
    {
        ("boOpenGamePet", "开启宠物系统", true),
        ("boEnabledPetAttack", "允许宠物攻击", true),
        ("boDisableMonAttackPet", "怪物不攻击宠物", false),
        ("boDisableAllAttackPet", "宠物不受任何攻击", false),
        ("boEnabledPetPickup", "允许宠物捡取物品", false),
        ("boPetOnlyPickMonsterItem", "宠物只捡怪物掉落", false),
        ("boPetPickupToMaster", "直接捡到主人背包", false),
        ("boPetPickupFullToMaster", "宠物包满时放主人包裹", false),
        ("boPetQuickPickup", "允许快速捡物", false),
        ("boPetRangePickup", "范围捡物", false),
        ("btPetPickupRange", "范围捡物距离", 2),
        ("boPetNoEntity", "宠物无实体", false),
        ("boPetNoShowHPProgress", "不显示宠物血条", false),
        ("boPetSleepControlBySlave", "宠物休息受宝宝控制", true),
        ("nPetAbilToMasterRate", "宠物叠加给主人倍率", 10),
        ("boPetHPToMaster", "叠加 HP给主人", true),
        ("boPetDCToMaster", "叠加攻击给主人", true),
        ("boPetMCToMaster", "叠加魔法给主人", true),
        ("boPetSCToMaster", "叠加道术给主人", true),
        ("boPetACToMaster", "叠加防御给主人", true),
        ("boPetMACToMaster", "叠加魔防给主人", true),
        ("dwPetUseItemIntervalTime", "宠物吃药间隔", 500),
        ("boCapturePetNeedItem", "捕捉需要 StdMode=94 物品", false),
        ("boCaptureOKDecDura", "仅捕捉成功时减持久", false),
        ("boPetShowMasterName", "显示主人名称", false),
        ("btPetNameColor", "宠物名称颜色", 250),
        ("sPetSuffixName", "宠物名称后缀", "的宠物"),
        ("nGamePetMaxCount", "宠物总数量限制", 10),
        ("nGamePetNameCount", "同名宠物数量限制", 10),
        ("nGamePetRecallTime", "宠物死亡召回间隔", 0),
        ("boGamePetKillMonTrigger", "杀怪触发 @GamePetKillMon", false),
        ("boEnablePetUseClientPickItems", "同步客户端挂机捡物配置", false),
        ("boPetUseFixExp", "使用引擎内部固定经验", true),
        ("nPetBaseExp", "宠物基础经验", 100_000_000),
        ("nPetAddExp", "宠物额外经验", 1_000_000),
        ("nPetHighLevel", "宠物最高等级", 100),
        ("nPetHighLevelGetExp", "最高等级获取经验", 1),
    };

    private static readonly HashSet<string> FixedExperienceFields = new(StringComparer.Ordinal)
    {
        "boPetUseFixExp", "nPetBaseExp", "nPetAddExp", "nPetHighLevel", "nPetHighLevelGetExp"
    };

    private static readonly string[] PetIntegerFields =
    {
        "CaptureRate", "LevelDifference", "HPScale", "ShowFile1", "ShowStart1", "ShowCount1", "ShowTime1",
        "ShowOffsetX1", "ShowOffsetY1", "ShowFile2", "ShowStart2", "ShowCount2", "ShowTime2",
        "ShowOffsetX2", "ShowOffsetY2", "AddHP", "AddDC1", "AddDC2", "AddMC1", "AddMC2", "AddSC1",
        "AddSC2", "AddAC1", "AddAC2", "AddMAC1", "AddMAC2",
    };

    private static readonly string[] PetBooleanFields =
    {
        "EnabledLevelDifference", "IsAddHPRate", "IsAddDC1Rate", "IsAddDC2Rate", "IsAddMC1Rate", "IsAddMC2Rate",
        "IsAddSC1Rate", "IsAddSC2Rate", "IsAddAC1Rate", "IsAddAC2Rate", "IsAddMAC1Rate", "IsAddMAC2Rate",
    };

    private static readonly string[] AnimationFields =
    {
        "ShowFile1", "ShowStart1", "ShowCount1", "ShowTime1", "ShowOffsetX1", "ShowOffsetY1",
        "ShowFile2", "ShowStart2", "ShowCount2", "ShowTime2", "ShowOffsetX2", "ShowOffsetY2",
    };

    private static readonly string[] StatFields =
    {
        "AddHP", "IsAddHPRate", "AddDC1", "IsAddDC1Rate", "AddDC2", "IsAddDC2Rate", "AddMC1", "IsAddMC1Rate",
        "AddMC2", "IsAddMC2Rate", "AddSC1", "IsAddSC1Rate", "AddSC2", "IsAddSC2Rate", "AddAC1", "IsAddAC1Rate",
        "AddAC2", "IsAddAC2Rate", "AddMAC1", "IsAddMAC1Rate", "AddMAC2", "IsAddMAC2Rate",
    };

    private readonly IPetEditorHost host;
    private readonly Dictionary<string, Control> fields = new(StringComparer.Ordinal);
    private readonly ListBox monsterList = new() { IntegralHeight = false };
    private readonly ListBox petList = new() { IntegralHeight = false };
    private readonly TabControl mainTabs = new() { Dock = DockStyle.Fill };
    private readonly DataGridView experienceGrid = new();
    private readonly ComboBox experienceScheme = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button savePetsButton = new() { Text = "保存" };
    private readonly Button saveSettingsButton = new() { Text = "保存" };
    private readonly Button saveExperienceButton = new() { Text = "保存" };
    private readonly Button deletePetButton = new() { Text = "删除", Enabled = false };
    private readonly Button editPetButton = new() { Text = "修改", Enabled = false };
    private GamePetConfig? selectedPet;
    private bool opened;
    private bool loading;

    public GamePetEditorForm(IPetEditorHost host)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "宠物设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(920, 680);
        BuildUi();
        WireEvents();
    }

    /// <summary>Loads current engine state and displays the dialog, matching DoOpen.</summary>
    public DialogResult DoOpen(IWin32Window? owner = null)
    {
        loading = true;
        opened = false;
        monsterList.Items.Clear();
        foreach (MonsterInfo monster in host.Monsters)
            if (monster.Race >= RcAnimal && !ExcludedMonsterRaces.Contains(monster.Race))
                monsterList.Items.Add(monster.Name);

        ((ComboBox)fields["ShowFile1"]).Items.Clear();
        ((ComboBox)fields["ShowFile2"]).Items.Clear();
        foreach (string name in new[] { "根据Appr计算" }.Concat(host.EffectImages))
        {
            ((ComboBox)fields["ShowFile1"]).Items.Add(name);
            ((ComboBox)fields["ShowFile2"]).Items.Add(name);
        }
        PopulatePetList();
        PopulateExperienceSchemes();
        LoadSettingsToControls();
        LoadExperienceGrid();
        if (petList.Items.Count > 0)
        {
            petList.SelectedIndex = 0;
            LoadSelectedPet();
        }
        else
        {
            selectedPet = null;
            SetPetButtonsEnabled(false);
        }

        ((CheckBox)fields["boPetPickupFullToMaster"]).Enabled = !ReadSetting<bool>("boPetPickupToMaster", false);
        if (!host.ClientPickItemsKeyEnabled)
            fields["boEnablePetUseClientPickItems"].Visible = false;
        mainTabs.SelectedIndex = 0;
        savePetsButton.Enabled = false;
        saveSettingsButton.Enabled = false;
        experienceScheme.SelectedIndex = -1;
        loading = false;
        opened = true;
        try
        {
            return owner is null ? ShowDialog() : ShowDialog(owner);
        }
        finally
        {
            opened = false;
        }
    }

    private void BuildUi()
    {
        var petsTab = new TabPage("基本设置");
        var expTab = new TabPage("升级经验");
        var settingsTab = new TabPage("参数设置");
        mainTabs.TabPages.AddRange(new[] { petsTab, expTab, settingsTab });
        Controls.Add(mainTabs);

        var petsLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Padding = new Padding(6) };
        petsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        petsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        petsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        petsTab.Controls.Add(petsLayout);
        petsLayout.Controls.Add(WrapList("所有怪物", monsterList), 0, 0);
        petsLayout.Controls.Add(WrapList("已设置的宠物", petList), 1, 0);
        var petPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true, Padding = new Padding(6) };
        petsLayout.Controls.Add(petPanel, 2, 0);
        AddField(petPanel, "Name", "怪物名称");
        AddField(petPanel, "CaptureRate", "捕捉几率（0 表示不支持）");
        AddCheck(petPanel, "EnabledLevelDifference", "判断等级差");
        AddField(petPanel, "LevelDifference", "允许等级差", 2);
        AddField(petPanel, "HPScale", "不可捕捉血量百分比", 50);
        AddSection(petPanel, "宠物动画展示");
        foreach (string name in AnimationFields)
            AddField(petPanel, name, name);
        AddSection(petPanel, "升级增加属性（勾选百分比）");
        foreach (string name in StatFields)
            if (name.StartsWith("Is", StringComparison.Ordinal)) AddCheck(petPanel, name, name);
            else AddField(petPanel, name, name);
        var petButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        var add = new Button { Text = "增加" };
        petButtons.Controls.AddRange(new Control[] { add, deletePetButton, editPetButton, savePetsButton });
        petPanel.Controls.Add(petButtons);
        add.Click += (_, _) => AddPet();
        deletePetButton.Click += (_, _) => DeletePet();
        editPetButton.Click += (_, _) => EditPet();
        savePetsButton.Click += (_, _) => SavePets();

        experienceGrid.Dock = DockStyle.Fill;
        experienceGrid.AllowUserToAddRows = false;
        experienceGrid.AllowUserToDeleteRows = false;
        experienceGrid.RowHeadersVisible = false;
        experienceGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        experienceGrid.Columns.Add("level", "等级");
        experienceGrid.Columns.Add("experience", "经验值");
        experienceGrid.Columns[0].ReadOnly = true;
        var expLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(8) };
        expLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        expLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        expTab.Controls.Add(expLayout);
        var expGridLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        expGridLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        expGridLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        expLayout.Controls.Add(expGridLayout, 0, 0);
        var expSide = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true, Padding = new Padding(10) };
        expLayout.Controls.Add(expSide, 1, 0);
        experienceScheme.Items.AddRange(new object[]
        {
            "原始经验值", "标准经验值", "当前1/2倍经验", "当前1/5倍经验", "当前1/8倍经验", "当前1/10倍经验",
            "当前1/20倍经验", "当前1/30倍经验", "当前1/40倍经验", "当前1/50倍经验", "当前1/60倍经验",
            "当前1/70倍经验", "当前1/80倍经验", "当前1/90倍经验", "当前1/100倍经验", "当前1/150倍经验",
            "当前1/200倍经验", "当前1/250倍经验", "当前1/300倍经验",
        });
        expGridLayout.Controls.Add(experienceScheme, 0, 0);
        expGridLayout.Controls.Add(experienceGrid, 0, 1);
        foreach (var field in SettingFields)
            if (FixedExperienceFields.Contains(field.Name))
                AddField(expSide, field.Name, field.Caption, field.DefaultValue);
        var expButtons = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        expButtons.Controls.Add(saveExperienceButton);
        expSide.Controls.Add(expButtons);
        experienceScheme.Click += (_, _) => ApplyExperienceScheme();
        experienceGrid.CellValueChanged += (_, _) => MarkModified();
        experienceGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (experienceGrid.IsCurrentCellDirty) experienceGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        saveExperienceButton.Click += (_, _) => SaveExperience();

        var settingsPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(12) };
        settingsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        settingsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        settingsTab.Controls.Add(settingsPanel);
        foreach (var field in SettingFields)
            if (!FixedExperienceFields.Contains(field.Name))
                AddField(settingsPanel, field.Name, field.Caption, field.DefaultValue);
        var settingsButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
        settingsButtons.Controls.Add(saveSettingsButton);
        settingsTab.Controls.Add(settingsButtons);
        saveSettingsButton.Click += (_, _) => SaveSettings();
    }

    private static GroupBox WrapList(string caption, Control list)
    {
        var box = new GroupBox { Text = caption, Dock = DockStyle.Fill, Padding = new Padding(6) };
        list.Dock = DockStyle.Fill;
        box.Controls.Add(list);
        return box;
    }

    private void AddSection(Control parent, string text)
    {
        parent.Controls.Add(new Label { Text = text, AutoSize = true, Font = new Font(Font, FontStyle.Bold), Padding = new Padding(0, 8, 0, 4) });
    }

    private void AddField(Control parent, string name, string caption, object? defaultValue = null)
    {
        var row = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = new Padding(2) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
        row.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 5, 0, 0) }, 0, 0);
        Control editor;
        if (name == "Name" || name == "sPetSuffixName")
            editor = new TextBox { Text = Convert.ToString(defaultValue, CultureInfo.InvariantCulture) ?? string.Empty, Width = 170 };
        else if (AnimationFields.Contains(name))
        {
            if (name.StartsWith("ShowFile", StringComparison.Ordinal))
                editor = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
            else editor = MakeNumber(name, 0);
        }
        else if (defaultValue is string)
            editor = new TextBox { Text = (string)defaultValue, Width = 170 };
        else if (defaultValue is bool)
            editor = new CheckBox { AutoSize = true, Checked = (bool)defaultValue };
        else
            editor = MakeNumber(name, defaultValue is int n ? n : 0);
        editor.Dock = DockStyle.Fill;
        fields[name] = editor;
        row.Controls.Add(editor, 1, 0);
        parent.Controls.Add(row);
    }

    private void AddCheck(Control parent, string name, string caption)
    {
        var check = new CheckBox { Text = caption, AutoSize = true, Dock = DockStyle.Top };
        fields[name] = check;
        parent.Controls.Add(check);
    }

    private static NumericUpDown MakeNumber(string name, int initial)
    {
        decimal min = int.MinValue;
        decimal max = int.MaxValue;
        if (name == "btPetNameColor")
        {
            min = 0m;
            max = 255m;
        }
        else if (name is "nPetHighLevel" or "nPetHighLevelGetExp" or "nPetBaseExp" or "nPetAddExp")
        {
            min = 0m;
            max = 2_100_000_000m;
        }
        return new NumericUpDown { Minimum = min, Maximum = max, Value = Math.Clamp((decimal)initial, min, max), ThousandsSeparator = true };
    }

    private void WireEvents()
    {
        petList.SelectedIndexChanged += (_, _) => LoadSelectedPet();
        monsterList.DoubleClick += (_, _) =>
        {
            if (monsterList.SelectedItem is string name) ((TextBox)fields["Name"]).Text = name;
        };
        monsterList.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.F)
            {
                e.SuppressKeyPress = true;
                string? name = PromptForMonsterName();
                if (name is null || name.Length == 0) return;
                int index = monsterList.Items.IndexOf(name);
                if (index >= 0) monsterList.SelectedIndex = index;
            }
        };
        foreach (Control control in fields.Values)
        {
            if (control is CheckBox check) check.CheckedChanged += (_, _) => SettingsFieldChanged(check);
            else if (control is NumericUpDown number) number.ValueChanged += (_, _) => SettingsFieldChanged(number);
            else if (control is TextBox text) text.TextChanged += (_, _) => SettingsFieldChanged(text);
            else if (control is ComboBox combo) combo.SelectedIndexChanged += (_, _) => SettingsFieldChanged(combo);
        }
    }

    private static string? PromptForMonsterName()
    {
        using var prompt = new Form { Text = "怪物查找", FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(300, 105), MinimizeBox = false, MaximizeBox = false };
        var label = new Label { Text = "输入怪物名称:", AutoSize = true, Left = 10, Top = 12 };
        var input = new TextBox { Left = 10, Top = 35, Width = 275 };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Left = 125, Top = 70 };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Left = 210, Top = 70 };
        prompt.Controls.AddRange(new Control[] { label, input, ok, cancel });
        prompt.AcceptButton = ok;
        prompt.CancelButton = cancel;
        return prompt.ShowDialog() == DialogResult.OK ? input.Text : null;
    }

    private void LoadSettingsToControls()
    {
        foreach (var field in SettingFields)
        {
            object value = host.Settings.TryGetValue(field.Name, out object? configured) ? configured : field.DefaultValue;
            SetControlValue(fields[field.Name], value);
        }
        SetValue(fields["btPetNameColor"], ReadSetting<int>("btPetNameColor", 250));
    }

    private void PopulatePetList()
    {
        petList.BeginUpdate();
        petList.Items.Clear();
        foreach (GamePetConfig config in host.GamePetConfigs) petList.Items.Add(config.Name);
        petList.EndUpdate();
    }

    private void PopulateExperienceSchemes()
    {
        // Delphi associates each display name with the ordinal of TLevelExpScheme.
        // WinForms ComboBox stores that ordinal directly in its parallel index.
    }

    private void LoadExperienceGrid()
    {
        experienceGrid.Rows.Clear();
        for (int level = 1; level <= MaxChangeLevel; level++)
        {
            uint experience = level < host.PetNeedExps.Length ? host.PetNeedExps[level] : 0;
            experienceGrid.Rows.Add(level.ToString(CultureInfo.InvariantCulture), experience.ToString(CultureInfo.InvariantCulture));
        }
    }

    private void LoadSelectedPet()
    {
        if (petList.SelectedIndex < 0 || petList.SelectedIndex >= host.GamePetConfigs.Count)
        {
            selectedPet = null;
            SetPetButtonsEnabled(false);
            return;
        }
        selectedPet = host.GamePetConfigs[petList.SelectedIndex];
        SetPetButtonsEnabled(true);
        SetValue(fields["Name"], selectedPet.Name);
        foreach (string name in PetIntegerFields.Concat(PetBooleanFields))
        {
            object fallback = PetBooleanFields.Contains(name)
                ? false
                : name == "LevelDifference" ? 2 : name == "HPScale" ? 50 : 0;
            SetValue(fields[name], selectedPet.Values.TryGetValue(name, out object? value) ? value : fallback);
        }
    }

    private void SetPetButtonsEnabled(bool enabled)
    {
        deletePetButton.Enabled = enabled;
        editPetButton.Enabled = enabled;
    }

    private void SettingsFieldChanged(Control control)
    {
        if (loading || !opened) return;
        if (fields.FirstOrDefault(pair => ReferenceEquals(pair.Value, control)).Key is not string name || name.Length == 0 ||
            !SettingFields.Any(field => field.Name == name)) return;
        object value = control switch
        {
            CheckBox check => check.Checked,
            NumericUpDown number => decimal.ToInt32(number.Value),
            TextBox text => text.Text,
            ComboBox combo => combo.SelectedIndex,
            _ => string.Empty,
        };
        if (name == "sPetSuffixName") value = DelphiTrim((string)value);
        host.Settings[name] = value;
        if (name == "boPetPickupToMaster") fields["boPetPickupFullToMaster"].Enabled = !Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        MarkModified();
    }

    private void MarkModified()
    {
        if (loading) return;
        savePetsButton.Enabled = true;
        saveSettingsButton.Enabled = true;
    }

    private void AddPet()
    {
        string name = DelphiTrim(((TextBox)fields["Name"]).Text);
        if (name.Length == 0) { ShowError("请输入怪物名称！"); fields["Name"].Focus(); return; }
        if (petList.Items.Cast<object>().Any(item => string.Equals(item as string, name, StringComparison.OrdinalIgnoreCase)))
        {
            ShowError($"怪物 {name} 已经存在！");
            fields["Name"].Focus();
            return;
        }
        var pet = new GamePetConfig { Name = ((TextBox)fields["Name"]).Text };
        CopyControlsToPet(pet);
        host.GamePetConfigs.Add(pet);
        PopulatePetList();
        petList.SelectedIndex = petList.Items.Count - 1;
        selectedPet = pet;
        savePetsButton.Enabled = true;
    }

    private void EditPet()
    {
        if (selectedPet is null) { ShowError("请选择一个需要修改的怪物！"); petList.Focus(); return; }
        CopyControlsToPet(selectedPet);
        int index = host.GamePetConfigs.IndexOf(selectedPet);
        PopulatePetList();
        if (index >= 0) petList.SelectedIndex = index;
        savePetsButton.Enabled = true;
    }

    private void DeletePet()
    {
        if (selectedPet is null) { ShowError("请选择一个需要修改的物品！"); petList.Focus(); return; }
        if (!host.GamePetConfigs.Remove(selectedPet)) { ShowError("删除失败！"); return; }
        selectedPet = null;
        PopulatePetList();
    }

    private void CopyControlsToPet(GamePetConfig pet)
    {
        pet.Name = ((TextBox)fields["Name"]).Text;
        foreach (string name in PetIntegerFields.Concat(PetBooleanFields))
            pet.Values[name] = ReadControlValue(fields[name]);
    }

    private void SavePets()
    {
        host.SaveGamePetsConfig();
        savePetsButton.Enabled = false;
    }

    private void SaveSettings()
    {
        foreach (var field in SettingFields)
        {
            if (field.Name == "boEnablePetUseClientPickItems" && !host.ClientPickItemsKeyEnabled) continue;
            if (!host.Settings.TryGetValue(field.Name, out object? value)) value = field.DefaultValue;
            string key = field.Name switch
            {
                "boOpenGamePet" => "OpenGamePet", "boEnabledPetAttack" => "EnabledPetAttack", "boDisableMonAttackPet" => "DisableMonAttackPet",
                "boDisableAllAttackPet" => "DisableAllAttackPet", "boEnabledPetPickup" => "EnabledPetPickup", "boPetOnlyPickMonsterItem" => "PetOnlyPickMonsterItem",
                "boPetPickupToMaster" => "PetPickupToMaster", "boPetPickupFullToMaster" => "PetPickupFullToMaster", "boPetQuickPickup" => "PetQuickPickup",
                "boPetRangePickup" => "PetRangePickup", "btPetPickupRange" => "PetPickupRange", "boPetNoEntity" => "PetNoEntity",
                "boPetNoShowHPProgress" => "PetNoShowHPProgress", "boPetSleepControlBySlave" => "PetSleepControlBySlave", "nPetAbilToMasterRate" => "PetAbilToMasterRate",
                "boPetHPToMaster" => "PetHPToMaster", "boPetDCToMaster" => "PetDCToMaster", "boPetMCToMaster" => "PetMCToMaster", "boPetSCToMaster" => "PetSCToMaster",
                "boPetACToMaster" => "PetACToMaster", "boPetMACToMaster" => "PetMACToMaster", "dwPetUseItemIntervalTime" => "PetUseItemIntervalTime",
                "boCapturePetNeedItem" => "CapturePetNeedItem", "boCaptureOKDecDura" => "CaptureOKDecDura", "boPetShowMasterName" => "PetShowMasterName",
                "btPetNameColor" => "PetNameColor", "sPetSuffixName" => "PetSuffixName", "nGamePetMaxCount" => "GamePetMaxCount", "nGamePetNameCount" => "GamePetNameCount",
                "nGamePetRecallTime" => "GamePetRecallTime", "boGamePetKillMonTrigger" => "GamePetKillMonTrigger",
                "boEnablePetUseClientPickItems" => "EnablePetUseClientPickItems", _ => string.Empty,
            };
            if (key.Length > 0) host.WriteSetupValue(key, value);
        }
        host.SendServerConfig();
        saveSettingsButton.Enabled = false;
    }

    private void ApplyExperienceScheme()
    {
        if (!opened || experienceScheme.SelectedIndex < 0) return;
        if (MessageBox.Show(this, "升级经验计划设置的经验将立即生效，是否确认使用此经验计划？", "确认信息", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
            return;

        int scheme = experienceScheme.SelectedIndex;
        var next = new uint[MaxChangeLevel + 1];
        if (scheme == 0)
        {
            Array.Copy(host.OldPetNeedExps, next, Math.Min(host.OldPetNeedExps.Length, next.Length));
        }
        else if (scheme == 1)
        {
            Array.Copy(host.OldPetNeedExps, next, Math.Min(host.OldPetNeedExps.Length, next.Length));
            uint oneLevel = (uint)(4_000_000_000L / MaxChangeLevel);
            bool high = false;
            for (int i = 1; i <= MaxChangeLevel && 26 + i <= MaxChangeLevel; i++)
            {
                ulong exp = high ? HighValue : (ulong)oneLevel * (uint)i;
                if (exp >= HighValue) { high = true; exp = HighValue; }
                next[26 + i] = exp == 0 ? 1 : (uint)exp;
            }
        }
        else
        {
            Array.Copy(host.PetNeedExps, next, Math.Min(host.PetNeedExps.Length, next.Length));
            int divisor = new[] { 2, 5, 8, 10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 150, 200, 250, 300 }[scheme - 2];
            for (int i = 1; i <= MaxChangeLevel; i++)
                next[i] = Math.Max(1u, next[i] / (uint)divisor);
        }
        Array.Copy(next, host.PetNeedExps, Math.Min(next.Length, host.PetNeedExps.Length));
        for (int i = 1; i <= MaxChangeLevel; i++)
        {
            uint experience = i < host.PetNeedExps.Length ? host.PetNeedExps[i] : 0;
            experienceGrid.Rows[i - 1].Cells[1].Value = experience.ToString(CultureInfo.InvariantCulture);
        }
        MarkModified();
    }

    private void SaveExperience()
    {
        var edited = new uint[MaxChangeLevel + 1];
        for (int level = 1; level <= MaxChangeLevel; level++)
        {
            string text = Convert.ToString(experienceGrid.Rows[level - 1].Cells[1].Value, CultureInfo.InvariantCulture) ?? string.Empty;
            long value = TryParseDelphiInt64(text, out long parsed) ? parsed : 0;
            if (value > uint.MaxValue)
            {
                ShowError($"等级 {level} 升级经验设置错误！");
                experienceGrid.CurrentCell = experienceGrid.Rows[level - 1].Cells[1];
                experienceGrid.Focus();
                return;
            }
            edited[level] = unchecked((uint)value);
        }
        Array.Copy(edited, host.PetNeedExps, Math.Min(edited.Length, host.PetNeedExps.Length));
        for (int i = 0; i < SettingFields.Length; i++)
            if (FixedExperienceFields.Contains(SettingFields[i].Name))
                host.WriteSetupValue(SettingFields[i].Name switch
                {
                    "boPetUseFixExp" => "PetUseFixExp", "nPetBaseExp" => "PetBaseExp", "nPetAddExp" => "PetAddExp",
                    "nPetHighLevel" => "PetHighLevel", _ => "PetHighLevelGetExp",
                }, host.Settings.TryGetValue(SettingFields[i].Name, out object? value) ? value : SettingFields[i].DefaultValue);
        for (int level = 1; level <= MaxChangeLevel; level++)
            host.WritePetExperience($"Level{level}", edited[level]);
        saveExperienceButton.Enabled = false;
    }

    private static bool TryParseDelphiInt64(string text, out long value)
    {
        value = 0;
        int index = 0;
        while (index < text.Length && text[index] == ' ') index++;
        if (index >= text.Length) return false;

        int sign = 1;
        if (text[index] is '+' or '-')
        {
            if (text[index] == '-') sign = -1;
            index++;
        }
        if (index >= text.Length) return false;

        bool hexadecimal = false;
        if (text[index] == '$')
        {
            hexadecimal = true;
            index++;
        }
        else if (text[index] is 'x' or 'X')
        {
            hexadecimal = true;
            index++;
        }
        else if (text[index] == '0' && index + 1 < text.Length && text[index + 1] is 'x' or 'X')
        {
            hexadecimal = true;
            index += 2;
        }
        if (index >= text.Length) return false;

        if (hexadecimal)
        {
            ulong bits = 0;
            bool hasDigit = false;
            for (; index < text.Length; index++)
            {
                char ch = text[index];
                if (ch == '\0' && hasDigit) break;
                int digit = ch is >= '0' and <= '9' ? ch - '0'
                    : ch is >= 'a' and <= 'f' ? ch - 'a' + 10
                    : ch is >= 'A' and <= 'F' ? ch - 'A' + 10 : -1;
                if (digit < 0) return false;
                if (bits > (ulong.MaxValue - (uint)digit) / 16UL) return false;
                bits = bits * 16UL + (uint)digit;
                hasDigit = true;
            }
            if (!hasDigit) return false;
            value = sign < 0 ? unchecked(-(long)bits) : unchecked((long)bits);
            return true;
        }

        ulong decimalValue = 0;
        bool hasDecimalDigit = false;
        for (; index < text.Length; index++)
        {
            char ch = text[index];
            if (ch == '\0' && hasDecimalDigit) break;
            if (ch is < '0' or > '9') return false;
            uint digit = (uint)(ch - '0');
            if (decimalValue > (ulong.MaxValue - digit) / 10UL) return false;
            decimalValue = decimalValue * 10UL + digit;
            hasDecimalDigit = true;
        }
        if (!hasDecimalDigit) return false;
        if (sign > 0)
        {
            if (decimalValue > long.MaxValue) return false;
            value = (long)decimalValue;
        }
        else
        {
            if (decimalValue > 9223372036854775808UL) return false;
            value = decimalValue == 9223372036854775808UL ? long.MinValue : -(long)decimalValue;
        }
        return true;
    }

    private static string DelphiTrim(string value)
    {
        int first = 0;
        int last = value.Length - 1;
        while (first <= last && value[first] <= ' ') first++;
        while (last >= first && value[last] <= ' ') last--;
        return first > last ? string.Empty : value.Substring(first, last - first + 1);
    }

    private T ReadSetting<T>(string name, T fallback)
    {
        if (!host.Settings.TryGetValue(name, out object? value) || value is null) return fallback;
        if (value is T typed) return typed;
        return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
    }

    private static object ReadControlValue(Control control) => control switch
    {
        CheckBox check => check.Checked,
        NumericUpDown number => decimal.ToInt32(number.Value),
        TextBox text => text.Text,
        ComboBox combo => combo.SelectedIndex,
        _ => string.Empty,
    };

    private static void SetControlValue(Control control, object value)
    {
        if (control is CheckBox check) check.Checked = Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        else if (control is NumericUpDown number) SetValue(number, value);
        else if (control is TextBox text) text.Text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static void SetValue(Control control, object value)
    {
        if (control is CheckBox check) check.Checked = Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        else if (control is NumericUpDown number)
        {
            decimal amount = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            number.Value = Math.Clamp(amount, number.Minimum, number.Maximum);
        }
        else if (control is TextBox text) text.Text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        else if (control is ComboBox combo)
        {
            int index = Convert.ToInt32(value, CultureInfo.InvariantCulture);
            combo.SelectedIndex = index >= -1 && index < combo.Items.Count ? index : -1;
        }
    }

    private static void ShowError(string message) => MessageBox.Show(message, "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
}

/// <summary>Host-provided bridge to the engine globals and INI/server services.</summary>
public interface IPetEditorHost
{
    IReadOnlyList<MonsterInfo> Monsters { get; }
    IReadOnlyList<string> EffectImages { get; }
    IList<GamePetConfig> GamePetConfigs { get; }
    IDictionary<string, object> Settings { get; }
    uint[] PetNeedExps { get; }
    uint[] OldPetNeedExps { get; }
    bool ClientPickItemsKeyEnabled { get; }
    void SaveGamePetsConfig();
    void WriteSetupValue(string key, object value);
    void WritePetExperience(string key, uint value);
    void SendServerConfig();
}

public sealed record MonsterInfo(string Name, int Race);

/// <summary>Managed equivalent of M2Share.TGamePetConfig; unknown fields are retained.</summary>
public sealed class GamePetConfig
{
    public string Name { get; set; } = string.Empty;
    public Dictionary<string, object> Values { get; } = new(StringComparer.Ordinal);
}
