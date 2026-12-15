using System;
using System.IO;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Legacy hero-skill category; ordinals are persisted in CustomHeroMagic.ini.</summary>
public enum UCustomHeroMagicType
{
    WarriorAttack = 0,
    WizardAttack = 1,
    TaoistAttack = 2
}

public enum HeroMagicAttackTarget { Enemy = 0, Self = 1, Master = 2, Partner = 3 }
public enum CompareSymbol { Less = 0, LessOrEqual = 1, Equal = 2, Greater = 3, GreaterOrEqual = 4 }
public enum UCustomHeroLevelCompareType { TargetLevel = 0, FixedLevel = 1 }
public enum UCustomHeroHpCompareType { FixedValue = 0, Percentage = 1 }

public sealed class UCustomHeroLevelCheck
{
    public bool Checked { get; set; }
    public CompareSymbol CompareSymbol { get; set; }
    public UCustomHeroLevelCompareType CompareType { get; set; }
    public uint CompareValue { get; set; }
}

public sealed class UCustomHeroHpCheck
{
    public bool Checked { get; set; }
    public CompareSymbol CompareSymbol { get; set; }
    public UCustomHeroHpCompareType CompareType { get; set; }
    public uint CompareValue { get; set; }
}

public sealed class TargetStatusCheck
{
    public bool PoisonDamageArmor { get; set; }
    public bool PoisonDecreaseHealth { get; set; }
    public bool Poisoning { get; set; }
    public bool PoisonStone { get; set; }
    public bool Frozen { get; set; }
    public bool ForeverFrozen { get; set; }
    public bool CobwebWinding { get; set; }
    public bool UnPoisonDamageArmor { get; set; }
    public bool UnPoisonDecreaseHealth { get; set; }
    public bool UnPoisoning { get; set; }
    public bool UnPoisonStone { get; set; }
    public bool UnFrozen { get; set; }
    public bool UnForeverFrozen { get; set; }
    public bool UnCobwebWinding { get; set; }
}

public sealed class ActorCountCheck
{
    public bool Checked { get; set; }
    public int CheckRange { get; set; }
    public int CheckValue { get; set; }
}

public sealed class UCustomHeroMagicUseCondition
{
    public UCustomHeroLevelCheck HeroLevelCheck { get; } = new();
    public UCustomHeroHpCheck HeroHpCheck { get; } = new();
    public UCustomHeroHpCheck HeroMpCheck { get; } = new();
    public UCustomHeroHpCheck TargetHpCheck { get; } = new();
    public UCustomHeroHpCheck TargetMpCheck { get; } = new();
    public TargetStatusCheck TargetStatusCheck { get; } = new();
    public ActorCountCheck FriendCountCheck { get; } = new();
    public ActorCountCheck EnemyCountCheck { get; } = new();
    public bool StraightLineCheck { get; set; }
}

/// <summary>
/// Mutable managed counterpart of the Delphi THeroMagic record. The original unit stores
/// pointers to these records in TList; the manager returns the same mutable object reference.
/// </summary>
public sealed class HeroMagicDefinition
{
    public bool Checked { get; set; }
    public bool IsChanged { get; set; }
    public UCustomHeroMagicType MagicType { get; set; }
    public int MagicId { get; set; }
    public bool IsCustomMagic { get; set; }
    public int UseRate { get; set; }
    public int AttackRange { get; set; }
    public HeroMagicAttackTarget AttackTarget { get; set; }
    public UCustomHeroMagicUseCondition Condition { get; } = new();
}

/// <summary>Minimal FastIniFile contract; preserve its existing INI file semantics in the host.</summary>
public interface IHeroMagicIniFile : IDisposable
{
    int ReadInteger(string section, string key, int defaultValue);
    bool ReadBoolean(string section, string key, bool defaultValue);
    void WriteInteger(string section, string key, int value);
    void WriteBoolean(string section, string key, bool value);
}

/// <summary>Supplies the legacy config directory, INI implementation, and hero-skill lookup.</summary>
public interface ICustomHeroMagicHost
{
    /// <summary>Equivalent to g_Config.sEnvirDir, including its trailing separator.</summary>
    string EnvironmentDirectory { get; }
    bool FileExists(string path);
    bool DirectoryExists(string path);
    void CreateDirectory(string path);
    IHeroMagicIniFile OpenIni(string path);
    bool IsCustomMagic(int magicId);
    bool HasCustomHeroMagic(int magicId);
    bool HasStandardHeroMagic(int magicId);
}

/// <summary>
/// Managed port of TCustomHeroMagicMgr. INI key spellings and ordinal values match the Delphi
/// source. The helper methods that evaluate these conditions live in other engine units.
/// </summary>
public sealed class CustomHeroMagicManager
{
    private readonly ICustomHeroMagicHost _host;
    private readonly System.Collections.Generic.List<HeroMagicDefinition> _items = new();
    private bool _isChanged;

    public CustomHeroMagicManager(ICustomHeroMagicHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <remarks>The source unit never sets FIsChanged to true; this read-only property preserves that.</remarks>
    public bool IsChanged => _isChanged;
    public int Count => _items.Count;
    public HeroMagicDefinition? this[int index] => (uint)index < (uint)_items.Count ? _items[index] : null;

    public HeroMagicDefinition Add()
    {
        // New + FillChar(0, SizeOf(THeroMagic)) in Delphi.
        var item = new HeroMagicDefinition();
        _items.Add(item);
        return item;
    }

    public bool Remove(HeroMagicDefinition? item)
    {
        if (item is null) return false;
        int index = _items.IndexOf(item);
        if (index < 0) return false;
        _items.RemoveAt(index);
        return true;
    }

    public void Clear() => _items.Clear();

    public HeroMagicDefinition? FindMagic(UCustomHeroMagicType magicType, int magicId)
    {
        foreach (var item in _items)
            if (item.MagicType == magicType && item.MagicId == magicId)
                return item;
        return null;
    }

    public HeroMagicDefinition? AddDefaultMagic(UCustomHeroMagicType magicType, int magicId, int useRate,
        int attackRange = 1, HeroMagicAttackTarget attackTarget = HeroMagicAttackTarget.Enemy)
    {
        var item = FindMagic(magicType, magicId);
        if (item is null)
        {
            if (!_host.HasStandardHeroMagic(magicId)) return null;
            item = Add();
            item.Checked = true;
            item.IsChanged = false;
            item.MagicType = magicType;
            item.MagicId = magicId;
            item.IsCustomMagic = false;
            item.UseRate = useRate;
            item.AttackRange = attackRange;
            item.AttackTarget = attackTarget;
        }
        else
        {
            item.IsChanged = false;
            item.IsCustomMagic = false;
            // The Delphi implementation redundantly assigns IsCustomMagic := False twice.
            item.AttackRange = attackRange;
            item.AttackTarget = attackTarget;
        }

        return item;
    }

    public void LoadFromFile()
    {
        _isChanged = false;
        string path = _host.EnvironmentDirectory + "CustomHeroMagic.ini";
        if (_host.FileExists(path))
        {
            using var ini = _host.OpenIni(path);
            int count = ini.ReadInteger("Setup", "MagicCount", 0);
            for (int i = 0; i < count; i++)
            {
                string section = "HeroMagic" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                int magicId = ini.ReadInteger(section, "MagicID", 0);
                if (magicId <= 0) continue;

                bool custom = _host.IsCustomMagic(magicId);
                bool found = custom ? _host.HasCustomHeroMagic(magicId) : _host.HasStandardHeroMagic(magicId);
                if (!found) continue;

                var item = Add();
                item.MagicId = magicId;
                item.IsCustomMagic = custom;
                item.Checked = ini.ReadBoolean(section, "Checked", false);
                item.MagicType = (UCustomHeroMagicType)ini.ReadInteger(section, "MagicType", 0);
                item.UseRate = ini.ReadInteger(section, "UseRate", 0);
                item.IsChanged = false;

                if (custom) ReadCustomFields(ini, section, item);
            }
        }

        AddDefaultSkills();
    }

    public void SaveToFile()
    {
        _isChanged = false;
        string directory = _host.EnvironmentDirectory;
        if (!_host.DirectoryExists(directory)) _host.CreateDirectory(directory);

        string path = directory + "CustomHeroMagic.ini";
        using var ini = _host.OpenIni(path);
        ini.WriteInteger("Setup", "MagicCount", Count);
        for (int i = 0; i < Count; i++)
        {
            HeroMagicDefinition item = _items[i];
            string section = "HeroMagic" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
            ini.WriteBoolean(section, "Checked", item.Checked);
            ini.WriteInteger(section, "MagicID", item.MagicId);
            ini.WriteInteger(section, "MagicType", (int)item.MagicType);
            ini.WriteInteger(section, "UseRate", item.UseRate);
            item.IsChanged = false;
            if (item.IsCustomMagic) WriteCustomFields(ini, section, item);
        }
    }

    private static uint ReadUInt32(IHeroMagicIniFile ini, string section, string key) =>
        unchecked((uint)ini.ReadInteger(section, key, 0));

    private static void WriteUInt32(IHeroMagicIniFile ini, string section, string key, uint value) =>
        ini.WriteInteger(section, key, unchecked((int)value));

    private static void ReadCustomFields(IHeroMagicIniFile ini, string section, HeroMagicDefinition item)
    {
        item.AttackRange = ini.ReadInteger(section, "AttackRange", 0);
        item.AttackTarget = (HeroMagicAttackTarget)ini.ReadInteger(section, "AttackTarget", 0);

        var c = item.Condition;
        c.HeroLevelCheck.Checked = ini.ReadBoolean(section, "LevelChecked", false);
        c.HeroLevelCheck.CompareSymbol = (CompareSymbol)ini.ReadInteger(section, "LevelCheckSymbol", 0);
        c.HeroLevelCheck.CompareType = (UCustomHeroLevelCompareType)ini.ReadInteger(section, "LevelCheckType", 0);
        c.HeroLevelCheck.CompareValue = ReadUInt32(ini, section, "LevelCheckValue");

        ReadHpCheck(ini, section, "HeroHP", c.HeroHpCheck);
        ReadHpCheck(ini, section, "HeroMP", c.HeroMpCheck);
        ReadHpCheck(ini, section, "TargetHP", c.TargetHpCheck);
        ReadHpCheck(ini, section, "TargetMP", c.TargetMpCheck);

        var s = c.TargetStatusCheck;
        s.PoisonDamageArmor = ini.ReadBoolean(section, "PoisonDamageArmor", false);
        s.PoisonDecreaseHealth = ini.ReadBoolean(section, "PoisonDecHealth", false);
        s.Poisoning = ini.ReadBoolean(section, "Poisoning", false);
        s.PoisonStone = ini.ReadBoolean(section, "PoisonStone", false);
        s.Frozen = ini.ReadBoolean(section, "Frozen", false);
        s.ForeverFrozen = ini.ReadBoolean(section, "ForeverFrozen", false);
        s.CobwebWinding = ini.ReadBoolean(section, "CobwebWinding", false);
        s.UnPoisonDamageArmor = ini.ReadBoolean(section, "UnPoisonDamageArmor", false);
        s.UnPoisonDecreaseHealth = ini.ReadBoolean(section, "UnPoisonDecHealth", false);
        s.UnPoisoning = ini.ReadBoolean(section, "UnPoisoning", false);
        s.UnPoisonStone = ini.ReadBoolean(section, "UnPoisonStone", false);
        s.UnFrozen = ini.ReadBoolean(section, "UnFrozen", false);
        s.UnForeverFrozen = ini.ReadBoolean(section, "UnForeverFrozen", false);
        s.UnCobwebWinding = ini.ReadBoolean(section, "UnCobwebWinding", false);

        ReadCountCheck(ini, section, "FriendCount", c.FriendCountCheck);
        ReadCountCheck(ini, section, "EnemyCount", c.EnemyCountCheck);
        c.StraightLineCheck = ini.ReadBoolean(section, "StraightLineChecked", false);
    }

    private static void ReadHpCheck(IHeroMagicIniFile ini, string section, string prefix, UCustomHeroHpCheck check)
    {
        check.Checked = ini.ReadBoolean(section, prefix + "Checked", false);
        check.CompareSymbol = (CompareSymbol)ini.ReadInteger(section, prefix + "CheckSymbol", 0);
        check.CompareType = (UCustomHeroHpCompareType)ini.ReadInteger(section, prefix + "CheckType", 0);
        check.CompareValue = ReadUInt32(ini, section, prefix + "CheckValue");
    }

    private static void ReadCountCheck(IHeroMagicIniFile ini, string section, string prefix, ActorCountCheck check)
    {
        check.Checked = ini.ReadBoolean(section, prefix + "Checked", false);
        check.CheckRange = ini.ReadInteger(section, prefix + "CheckRange", 0);
        check.CheckValue = ini.ReadInteger(section, prefix + "CheckValue", 0);
    }

    private static void WriteCustomFields(IHeroMagicIniFile ini, string section, HeroMagicDefinition item)
    {
        ini.WriteInteger(section, "AttackRange", item.AttackRange);
        ini.WriteInteger(section, "AttackTarget", (int)item.AttackTarget);

        var c = item.Condition;
        ini.WriteBoolean(section, "LevelChecked", c.HeroLevelCheck.Checked);
        ini.WriteInteger(section, "LevelCheckSymbol", (int)c.HeroLevelCheck.CompareSymbol);
        ini.WriteInteger(section, "LevelCheckType", (int)c.HeroLevelCheck.CompareType);
        WriteUInt32(ini, section, "LevelCheckValue", c.HeroLevelCheck.CompareValue);

        WriteHpCheck(ini, section, "HeroHP", c.HeroHpCheck);
        WriteHpCheck(ini, section, "HeroMP", c.HeroMpCheck);
        WriteHpCheck(ini, section, "TargetHP", c.TargetHpCheck);
        WriteHpCheck(ini, section, "TargetMP", c.TargetMpCheck);

        var s = c.TargetStatusCheck;
        ini.WriteBoolean(section, "PoisonDamageArmor", s.PoisonDamageArmor);
        ini.WriteBoolean(section, "PoisonDecHealth", s.PoisonDecreaseHealth);
        ini.WriteBoolean(section, "Poisoning", s.Poisoning);
        ini.WriteBoolean(section, "PoisonStone", s.PoisonStone);
        ini.WriteBoolean(section, "Frozen", s.Frozen);
        ini.WriteBoolean(section, "ForeverFrozen", s.ForeverFrozen);
        ini.WriteBoolean(section, "CobwebWinding", s.CobwebWinding);
        ini.WriteBoolean(section, "UnPoisonDamageArmor", s.UnPoisonDamageArmor);
        ini.WriteBoolean(section, "UnPoisonDecHealth", s.UnPoisonDecreaseHealth);
        ini.WriteBoolean(section, "UnPoisoning", s.UnPoisoning);
        ini.WriteBoolean(section, "UnPoisonStone", s.UnPoisonStone);
        ini.WriteBoolean(section, "UnFrozen", s.UnFrozen);
        ini.WriteBoolean(section, "UnForeverFrozen", s.UnForeverFrozen);
        ini.WriteBoolean(section, "UnCobwebWinding", s.UnCobwebWinding);

        WriteCountCheck(ini, section, "FriendCount", c.FriendCountCheck);
        WriteCountCheck(ini, section, "EnemyCount", c.EnemyCountCheck);
        ini.WriteBoolean(section, "StraightLineChecked", c.StraightLineCheck);
    }

    private static void WriteHpCheck(IHeroMagicIniFile ini, string section, string prefix, UCustomHeroHpCheck check)
    {
        ini.WriteBoolean(section, prefix + "Checked", check.Checked);
        ini.WriteInteger(section, prefix + "CheckSymbol", (int)check.CompareSymbol);
        ini.WriteInteger(section, prefix + "CheckType", (int)check.CompareType);
        if (prefix == "TargetHP")
        {
            // Keep the source's duplicate-key write: the CompareValue overwrites CheckType.
            // Loading still reads TargetHPCheckValue, so this is a legacy round-trip defect.
            ini.WriteInteger(section, "TargetHPCheckType", unchecked((int)check.CompareValue));
        }
        else
        {
            WriteUInt32(ini, section, prefix + "CheckValue", check.CompareValue);
        }
    }

    private static void WriteCountCheck(IHeroMagicIniFile ini, string section, string prefix, ActorCountCheck check)
    {
        ini.WriteBoolean(section, prefix + "Checked", check.Checked);
        ini.WriteInteger(section, prefix + "CheckRange", check.CheckRange);
        ini.WriteInteger(section, prefix + "CheckValue", check.CheckValue);
    }

    private void AddDefaultSkills()
    {
        // Preserve the exact IDs, use rates, ranges and target policies in the Delphi unit.
        AddDefaults(UCustomHeroMagicType.WarriorAttack,
            (208, 0, 10, HeroMagicAttackTarget.Enemy), (204, 0, 10, HeroMagicAttackTarget.Enemy),
            (56, 0, 4, HeroMagicAttackTarget.Enemy), (66, 0, 2, HeroMagicAttackTarget.Enemy),
            (113, 0, 4, HeroMagicAttackTarget.Enemy), (115, 0, 4, HeroMagicAttackTarget.Enemy),
            (12, 0, 2, HeroMagicAttackTarget.Enemy), (27, 4, 2, HeroMagicAttackTarget.Enemy),
            (7, 10, 1, HeroMagicAttackTarget.Enemy), (114, 0, 1, HeroMagicAttackTarget.Enemy),
            (26, 0, 1, HeroMagicAttackTarget.Enemy), (39, 3, 1, HeroMagicAttackTarget.Enemy),
            (41, 10, 1, HeroMagicAttackTarget.Enemy), (75, 3, 0, HeroMagicAttackTarget.Self),
            (25, 0, 1, HeroMagicAttackTarget.Enemy), (40, 2, 1, HeroMagicAttackTarget.Enemy),
            (42, 2, 1, HeroMagicAttackTarget.Enemy), (43, 3, 1, HeroMagicAttackTarget.Enemy));

        AddDefaults(UCustomHeroMagicType.WizardAttack,
            (74, 0, 0, HeroMagicAttackTarget.Self), (75, 3, 0, HeroMagicAttackTarget.Self),
            (114, 0, 1, HeroMagicAttackTarget.Enemy), (116, 0, 0, HeroMagicAttackTarget.Enemy),
            (31, 0, 0, HeroMagicAttackTarget.Self), (8, 2, 1, HeroMagicAttackTarget.Enemy),
            (47, 10, 1, HeroMagicAttackTarget.Enemy), (33, 8, 1, HeroMagicAttackTarget.Enemy),
            (205, 10, 1, HeroMagicAttackTarget.Enemy), (206, 10, 1, HeroMagicAttackTarget.Enemy),
            (209, 10, 1, HeroMagicAttackTarget.Enemy), (45, 3, 1, HeroMagicAttackTarget.Enemy),
            (11, 3, 1, HeroMagicAttackTarget.Enemy), (37, 0, 1, HeroMagicAttackTarget.Enemy),
            (22, 8, 1, HeroMagicAttackTarget.Enemy), (24, 3, 1, HeroMagicAttackTarget.Enemy),
            (23, 3, 1, HeroMagicAttackTarget.Enemy), (58, 2, 1, HeroMagicAttackTarget.Enemy),
            (67, 3, 1, HeroMagicAttackTarget.Enemy), (68, 3, 1, HeroMagicAttackTarget.Enemy),
            (9, 3, 1, HeroMagicAttackTarget.Enemy), (20, 7, 1, HeroMagicAttackTarget.Enemy),
            (10, 3, 1, HeroMagicAttackTarget.Enemy), (44, 3, 1, HeroMagicAttackTarget.Enemy),
            (32, 3, 1, HeroMagicAttackTarget.Enemy), (1, 0, 1, HeroMagicAttackTarget.Enemy),
            (5, 0, 1, HeroMagicAttackTarget.Enemy));

        AddDefaults(UCustomHeroMagicType.TaoistAttack,
            (114, 0, 1, HeroMagicAttackTarget.Enemy), (117, 0, 0, HeroMagicAttackTarget.Enemy),
            (50, 0, 0, HeroMagicAttackTarget.Self), (51, 6, 1, HeroMagicAttackTarget.Enemy),
            (6, 0, 1, HeroMagicAttackTarget.Enemy), (57, 0, 1, HeroMagicAttackTarget.Enemy),
            (13, 5, 1, HeroMagicAttackTarget.Enemy), (52, 5, 1, HeroMagicAttackTarget.Enemy),
            (202, 5, 1, HeroMagicAttackTarget.Enemy), (203, 6, 1, HeroMagicAttackTarget.Enemy),
            (210, 6, 1, HeroMagicAttackTarget.Enemy), (48, 6, 1, HeroMagicAttackTarget.Enemy),
            (18, 10, 0, HeroMagicAttackTarget.Self), (19, 10, 0, HeroMagicAttackTarget.Partner),
            (55, 0, 0, HeroMagicAttackTarget.Self), (30, 0, 0, HeroMagicAttackTarget.Self),
            (17, 0, 0, HeroMagicAttackTarget.Self), (15, 0, 0, HeroMagicAttackTarget.Master),
            (14, 0, 0, HeroMagicAttackTarget.Master), (34, 0, 0, HeroMagicAttackTarget.Partner),
            (49, 10, 0, HeroMagicAttackTarget.Partner), (2, 8, 0, HeroMagicAttackTarget.Partner),
            (29, 8, 0, HeroMagicAttackTarget.Partner), (75, 3, 0, HeroMagicAttackTarget.Self));
    }

    private void AddDefaults(UCustomHeroMagicType type,
        params (int Id, int Rate, int Range, HeroMagicAttackTarget Target)[] skills)
    {
        foreach (var skill in skills) AddDefaultMagic(type, skill.Id, skill.Rate, skill.Range, skill.Target);
    }
}
