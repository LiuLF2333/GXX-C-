namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Immutable settings consumed by TDummyObject. Values and INI key spellings follow
/// M2Share.pas; a gameplay host must load this object and pass it to each dummy.
/// </summary>
public sealed record DummyObjectConfiguration
{
    public const string IniSection = "Setup";

    public const int DefaultWarriorAttackTime = 1200;
    public const int DefaultWizardAttackTime = 1200;
    public const int DefaultTaoistAttackTime = 1200;
    public const int DefaultWarriorWalkTime = 500;
    public const int DefaultWizardWalkTime = 500;
    public const int DefaultTaoistWalkTime = 500;
    public const int DefaultMagicAttackRange = 7;
    public const int DefaultAttackSpeedDecreaseInterval = 30;

    public static DummyObjectConfiguration Defaults { get; } = new(
        DefaultWarriorAttackTime,
        DefaultWizardAttackTime,
        DefaultTaoistAttackTime,
        DefaultWarriorWalkTime,
        DefaultWizardWalkTime,
        DefaultTaoistWalkTime,
        DefaultMagicAttackRange,
        DefaultAttackSpeedDecreaseInterval);

    public int WarriorAttackTime { get; }
    public int WizardAttackTime { get; }
    public int TaoistAttackTime { get; }
    public int WarriorWalkTime { get; }
    public int WizardWalkTime { get; }
    public int TaoistWalkTime { get; }
    public int MagicAttackRange { get; }
    public int AttackSpeedDecreaseInterval { get; }

    public DummyObjectConfiguration(
        int warriorAttackTime,
        int wizardAttackTime,
        int taoistAttackTime,
        int warriorWalkTime,
        int wizardWalkTime,
        int taoistWalkTime,
        int magicAttackRange,
        int attackSpeedDecreaseInterval)
    {
        WarriorAttackTime = warriorAttackTime;
        WizardAttackTime = wizardAttackTime;
        TaoistAttackTime = taoistAttackTime;
        WarriorWalkTime = warriorWalkTime;
        WizardWalkTime = wizardWalkTime;
        TaoistWalkTime = taoistWalkTime;
        MagicAttackRange = magicAttackRange;
        AttackSpeedDecreaseInterval = attackSpeedDecreaseInterval;
    }

    /// <summary>
    /// Loads the fields TDummyObject reads. For the six dummy timing values,
    /// M2Share writes the default when the value is negative, then reads again.
    /// MagicAttackRage and IncSpeedDecInterval use the same negative-value rule.
    /// </summary>
    public static DummyObjectConfiguration Load(IDummyObjectConfigurationIni ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        DummyObjectConfiguration defaults = Defaults;
        return new DummyObjectConfiguration(
            ReadAndRepair(ini, "DummyWarrorAttackTime", defaults.WarriorAttackTime),
            ReadAndRepair(ini, "DummyWizardAttackTime", defaults.WizardAttackTime),
            ReadAndRepair(ini, "DummyTaoistAttackTime", defaults.TaoistAttackTime),
            ReadAndRepair(ini, "DummyWarrorWalkTime", defaults.WarriorWalkTime),
            ReadAndRepair(ini, "DummyWizardWalkTime", defaults.WizardWalkTime),
            ReadAndRepair(ini, "DummyTaoistWalkTime", defaults.TaoistWalkTime),
            ReadAndRepair(ini, "MagicAttackRage", defaults.MagicAttackRange),
            ReadAndRepair(ini, "IncSpeedDecInterval", defaults.AttackSpeedDecreaseInterval));
    }

    private static int ReadAndRepair(IDummyObjectConfigurationIni ini, string key, int defaultValue)
    {
        int value = ini.ReadInteger(IniSection, key, -1);
        if (value >= 0) return value;
        ini.WriteInteger(IniSection, key, defaultValue);
        return ini.ReadInteger(IniSection, key, defaultValue);
    }
}

/// <summary>Only the TIniFile operations used by M2Share's dummy/runtime settings loader.</summary>
public interface IDummyObjectConfigurationIni
{
    int ReadInteger(string section, string key, int defaultValue);
    void WriteInteger(string section, string key, int value);
}
