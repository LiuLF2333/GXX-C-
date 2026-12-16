using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// WinForms port of the Delphi hero-magic condition dialog. Edits are made to a private working
/// copy and written to the caller's condition only after OK, matching the original modal flow.
/// </summary>
public sealed class uFrmHeroMagicCondition : Form
{
    private static readonly string[] CompareSymbols = ["<", "<=", "=", ">", ">="];
    private static readonly string[] LevelCompareTypes = ["目标等级", "固定等级"];
    private static readonly string[] HpCompareTypes = ["固定值", "百分比"];
    private static readonly (string Key, string Caption, string NegativeCaption)[] Statuses =
    [
        ("PoisonDamageArmor", "中红毒", "无红毒"),
        ("PoisonDecreaseHealth", "中绿毒", "无绿毒"),
        ("Poisoning", "中红毒或绿毒", "无红毒或绿毒"),
        ("PoisonStone", "被麻痹", "无麻痹"),
        ("Frozen", "被冻结", "无冰冻"),
        ("ForeverFrozen", "被冰封", "无冰封"),
        ("CobwebWinding", "中蛛网", "无蛛网")
    ];

    private readonly UCustomHeroMagicUseCondition _original;
    private readonly UCustomHeroMagicUseCondition _working;
    private readonly Button _okButton = new() { Text = "确定", Width = 81, Height = 27 };

    public Dictionary<string, CheckBox> Checks { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, ComboBox> Symbols { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, ComboBox> Types { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, NumericUpDown> Values { get; } = new(StringComparer.Ordinal);

    public uFrmHeroMagicCondition(UCustomHeroMagicUseCondition condition)
    {
        _original = condition ?? throw new ArgumentNullException(nameof(condition));
        _working = Clone(condition);
        Text = "技能条件设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(618, 306);
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        BuildLayout();
        LoadCondition(_working);
    }

    public static bool Show(IWin32Window? owner, UCustomHeroMagicUseCondition condition)
    {
        using var form = new uFrmHeroMagicCondition(condition);
        if (form.ShowDialog(owner) != DialogResult.OK) return false;
        form.ApplyTo(form._original);
        return true;
    }

    /// <summary>Applies current control values to an explicitly supplied target condition.</summary>
    public void ApplyTo(UCustomHeroMagicUseCondition target)
    {
        ArgumentNullException.ThrowIfNull(target);
        ReadControls(_working);
        CopyInto(_working, target);
    }

    private void BuildLayout()
    {
        var execution = new GroupBox { Text = "执行条件", Location = new Point(11, 9), Size = new Size(597, 104) };
        AddCompare(execution, "HeroLevel", "英雄等级", 9, 19, level: true);
        AddCompare(execution, "HeroHP", "英雄HP", 9, 45);
        AddCompare(execution, "HeroMP", "英雄MP", 9, 71);
        AddCompare(execution, "TargetHP", "目标HP", 319, 45);
        AddCompare(execution, "TargetMP", "目标MP", 319, 71);
        Controls.Add(execution);

        var status = new GroupBox { Text = "目标状态判断", Location = new Point(11, 121), Size = new Size(599, 78) };
        for (int i = 0; i < Statuses.Length; i++)
        {
            var item = Statuses[i];
            int x = 10 + (i switch { 0 => 0, 1 => 79, 2 => 160, 3 => 278, 4 => 357, 5 => 437, _ => 518 });
            var positive = new CheckBox { Text = item.Caption, AutoSize = true, Location = new Point(x, 23) };
            var negative = new CheckBox { Text = item.NegativeCaption, AutoSize = true, Location = new Point(x, 49) };
            Checks[item.Key] = positive;
            Checks["Un" + item.Key] = negative;
            status.Controls.Add(positive);
            status.Controls.Add(negative);
        }
        Controls.Add(status);

        var counts = new GroupBox { Text = "目标身边角色数量", Location = new Point(11, 207), Size = new Size(599, 53) };
        AddCountRow(counts, "Friend", "目标身边", "格范围朋友数量 >", 9, 82, 123, 223);
        AddCountRow(counts, "Enemy", "目标身边", "格范围敌人数 >", 313, 388, 429, 529);
        Controls.Add(counts);

        var straight = new CheckBox
        {
            Name = "chkStraightLineCheck", Text = "英雄与目标能构成直线时使用", AutoSize = true,
            Location = new Point(11, 271)
        };
        Checks["StraightLine"] = straight;
        Controls.Add(straight);

        _okButton.Location = new Point(529, 267);
        _okButton.Click += (_, _) =>
        {
            ReadControls(_working);
            DialogResult = DialogResult.OK;
            Close();
        };
        Controls.Add(_okButton);
        AcceptButton = _okButton;
        CancelButton = new Button { DialogResult = DialogResult.Cancel };
    }

    private void AddCompare(Control parent, string key, string caption, int x, int y, bool level = false)
    {
        var check = new CheckBox { Name = "chk" + key, Text = caption, AutoSize = false, Size = new Size(77, 19), Location = new Point(x, y + 2) };
        var symbol = new ComboBox { Name = "cbb" + key + "CompareSymbol", DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(x + 73, y), Size = new Size(44, 22) };
        symbol.Items.AddRange(CompareSymbols);
        var type = new ComboBox { Name = "cbb" + key + "CompareType", DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(x + 121, y), Size = new Size(82, 22) };
        type.Items.AddRange(level ? LevelCompareTypes : HpCompareTypes);
        var value = CreateValue("edt" + key + "CompareValue", new Point(x + 205, y), new Size(65, 22));

        Checks[key] = check;
        Symbols[key] = symbol;
        Types[key] = type;
        Values[key] = value;
        parent.Controls.Add(check);
        parent.Controls.Add(symbol);
        parent.Controls.Add(type);
        parent.Controls.Add(value);
        if (level)
        {
            type.SelectedIndexChanged += (_, _) => value.Visible = type.SelectedIndex == (int)UCustomHeroLevelCompareType.FixedLevel;
            value.Visible = false;
        }
    }

    private void AddCountRow(Control parent, string key, string checkCaption, string labelCaption,
        int checkX, int rangeX, int labelX, int valueX)
    {
        var check = new CheckBox { Name = "chk" + key + "Count", Text = checkCaption, AutoSize = false, Size = new Size(73, 19), Location = new Point(checkX, 22) };
        var range = CreateValue("edt" + key + "CheckRange", new Point(rangeX, 20), new Size(40, 22));
        var label = new Label { Text = labelCaption, AutoSize = true, Location = new Point(labelX, 25) };
        var count = CreateValue("edt" + key + "CheckValue", new Point(valueX, 20), new Size(61, 22));
        Checks[key + "Count"] = check;
        Values[key + "Range"] = range;
        Values[key + "Count"] = count;
        parent.Controls.Add(check);
        parent.Controls.Add(range);
        parent.Controls.Add(label);
        parent.Controls.Add(count);
    }

    private static NumericUpDown CreateValue(string name, Point location, Size size) => new()
    {
        Name = name,
        Location = location,
        Size = size,
        Minimum = 0,
        Maximum = uint.MaxValue,
        DecimalPlaces = 0,
        ThousandsSeparator = false
    };

    private void LoadCondition(UCustomHeroMagicUseCondition condition)
    {
        LoadCompare("HeroLevel", condition.HeroLevelCheck.Checked, condition.HeroLevelCheck.CompareSymbol,
            (int)condition.HeroLevelCheck.CompareType, condition.HeroLevelCheck.CompareValue);
        LoadHp("HeroHP", condition.HeroHpCheck);
        LoadHp("HeroMP", condition.HeroMpCheck);
        LoadHp("TargetHP", condition.TargetHpCheck);
        LoadHp("TargetMP", condition.TargetMpCheck);

        var target = condition.TargetStatusCheck;
        foreach (var item in Statuses)
        {
            Checks[item.Key].Checked = GetStatus(target, item.Key);
            Checks["Un" + item.Key].Checked = GetStatus(target, "Un" + item.Key);
        }

        LoadCount("Friend", condition.FriendCountCheck);
        LoadCount("Enemy", condition.EnemyCountCheck);
        Checks["StraightLine"].Checked = condition.StraightLineCheck;
    }

    private void LoadHp(string key, UCustomHeroHpCheck check) =>
        LoadCompare(key, check.Checked, check.CompareSymbol, (int)check.CompareType, check.CompareValue);

    private void LoadCompare(string key, bool enabled, CompareSymbol symbol, int type, uint value)
    {
        Checks[key].Checked = enabled;
        // VCL stores an unmatched ItemIndex as -1. WinForms throws when assigning an index
        // beyond the item list, so normalize it to the same unselected state.
        Symbols[key].SelectedIndex = ValidIndex(Symbols[key], (int)symbol);
        Types[key].SelectedIndex = ValidIndex(Types[key], type);
        Values[key].Value = value;
        if (key == "HeroLevel") Values[key].Visible = type == (int)UCustomHeroLevelCompareType.FixedLevel;
    }

    private static int ValidIndex(ComboBox combo, int index) =>
        index >= 0 && index < combo.Items.Count ? index : -1;

    // The Delphi project uses $Z1, so casting an unmatched ComboBox.ItemIndex (-1)
    // back to one of these enums narrows it to the byte value 255.
    private static int LegacyEnumOrdinal(int index) => unchecked((byte)index);

    private void LoadCount(string key, ActorCountCheck check)
    {
        Checks[key + "Count"].Checked = check.Checked;
        Values[key + "Range"].Value = unchecked((uint)check.CheckRange);
        Values[key + "Count"].Value = unchecked((uint)check.CheckValue);
    }

    private void ReadControls(UCustomHeroMagicUseCondition target)
    {
        ReadLevel(target.HeroLevelCheck);
        ReadHp("HeroHP", target.HeroHpCheck);
        ReadHp("HeroMP", target.HeroMpCheck);
        ReadHp("TargetHP", target.TargetHpCheck);
        ReadHp("TargetMP", target.TargetMpCheck);

        foreach (var item in Statuses)
        {
            SetStatus(target.TargetStatusCheck, item.Key, Checks[item.Key].Checked);
            SetStatus(target.TargetStatusCheck, "Un" + item.Key, Checks["Un" + item.Key].Checked);
        }
        ReadCount("Friend", target.FriendCountCheck);
        ReadCount("Enemy", target.EnemyCountCheck);
        target.StraightLineCheck = Checks["StraightLine"].Checked;
    }

    private void ReadLevel(UCustomHeroLevelCheck check)
    {
        string key = "HeroLevel";
        check.Checked = Checks[key].Checked;
        check.CompareSymbol = (CompareSymbol)LegacyEnumOrdinal(Symbols[key].SelectedIndex);
        check.CompareType = (UCustomHeroLevelCompareType)LegacyEnumOrdinal(Types[key].SelectedIndex);
        check.CompareValue = decimal.ToUInt32(Values[key].Value);
    }

    private void ReadHp(string key, UCustomHeroHpCheck check)
    {
        check.Checked = Checks[key].Checked;
        check.CompareSymbol = (CompareSymbol)LegacyEnumOrdinal(Symbols[key].SelectedIndex);
        check.CompareType = (UCustomHeroHpCompareType)LegacyEnumOrdinal(Types[key].SelectedIndex);
        check.CompareValue = decimal.ToUInt32(Values[key].Value);
    }

    private void ReadCount(string key, ActorCountCheck check)
    {
        check.Checked = Checks[key + "Count"].Checked;
        check.CheckRange = unchecked((int)decimal.ToUInt32(Values[key + "Range"].Value));
        check.CheckValue = unchecked((int)decimal.ToUInt32(Values[key + "Count"].Value));
    }

    private static UCustomHeroMagicUseCondition Clone(UCustomHeroMagicUseCondition source)
    {
        var copy = new UCustomHeroMagicUseCondition();
        CopyInto(source, copy);
        return copy;
    }

    private static void CopyInto(UCustomHeroMagicUseCondition source, UCustomHeroMagicUseCondition target)
    {
        target.HeroLevelCheck.Checked = source.HeroLevelCheck.Checked;
        target.HeroLevelCheck.CompareSymbol = source.HeroLevelCheck.CompareSymbol;
        target.HeroLevelCheck.CompareType = source.HeroLevelCheck.CompareType;
        target.HeroLevelCheck.CompareValue = source.HeroLevelCheck.CompareValue;
        CopyHp(source.HeroHpCheck, target.HeroHpCheck);
        CopyHp(source.HeroMpCheck, target.HeroMpCheck);
        CopyHp(source.TargetHpCheck, target.TargetHpCheck);
        CopyHp(source.TargetMpCheck, target.TargetMpCheck);

        foreach (var item in Statuses)
        {
            SetStatus(target.TargetStatusCheck, item.Key, GetStatus(source.TargetStatusCheck, item.Key));
            SetStatus(target.TargetStatusCheck, "Un" + item.Key, GetStatus(source.TargetStatusCheck, "Un" + item.Key));
        }
        CopyCount(source.FriendCountCheck, target.FriendCountCheck);
        CopyCount(source.EnemyCountCheck, target.EnemyCountCheck);
        target.StraightLineCheck = source.StraightLineCheck;
    }

    private static void CopyHp(UCustomHeroHpCheck source, UCustomHeroHpCheck target)
    {
        target.Checked = source.Checked;
        target.CompareSymbol = source.CompareSymbol;
        target.CompareType = source.CompareType;
        target.CompareValue = source.CompareValue;
    }

    private static void CopyCount(ActorCountCheck source, ActorCountCheck target)
    {
        target.Checked = source.Checked;
        target.CheckRange = source.CheckRange;
        target.CheckValue = source.CheckValue;
    }

    private static bool GetStatus(TargetStatusCheck s, string name) => name switch
    {
        "PoisonDamageArmor" => s.PoisonDamageArmor,
        "PoisonDecreaseHealth" => s.PoisonDecreaseHealth,
        "Poisoning" => s.Poisoning,
        "PoisonStone" => s.PoisonStone,
        "Frozen" => s.Frozen,
        "ForeverFrozen" => s.ForeverFrozen,
        "CobwebWinding" => s.CobwebWinding,
        "UnPoisonDamageArmor" => s.UnPoisonDamageArmor,
        "UnPoisonDecreaseHealth" => s.UnPoisonDecreaseHealth,
        "UnPoisoning" => s.UnPoisoning,
        "UnPoisonStone" => s.UnPoisonStone,
        "UnFrozen" => s.UnFrozen,
        "UnForeverFrozen" => s.UnForeverFrozen,
        "UnCobwebWinding" => s.UnCobwebWinding,
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static void SetStatus(TargetStatusCheck s, string name, bool value)
    {
        switch (name)
        {
            case "PoisonDamageArmor": s.PoisonDamageArmor = value; break;
            case "PoisonDecreaseHealth": s.PoisonDecreaseHealth = value; break;
            case "Poisoning": s.Poisoning = value; break;
            case "PoisonStone": s.PoisonStone = value; break;
            case "Frozen": s.Frozen = value; break;
            case "ForeverFrozen": s.ForeverFrozen = value; break;
            case "CobwebWinding": s.CobwebWinding = value; break;
            case "UnPoisonDamageArmor": s.UnPoisonDamageArmor = value; break;
            case "UnPoisonDecreaseHealth": s.UnPoisonDecreaseHealth = value; break;
            case "UnPoisoning": s.UnPoisoning = value; break;
            case "UnPoisonStone": s.UnPoisonStone = value; break;
            case "UnFrozen": s.UnFrozen = value; break;
            case "UnForeverFrozen": s.UnForeverFrozen = value; break;
            case "UnCobwebWinding": s.UnCobwebWinding = value; break;
            default: throw new ArgumentOutOfRangeException(nameof(name));
        }
    }
}
