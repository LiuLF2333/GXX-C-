using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Live values edited by ConfigClient's tsDrugAndRestore page.</summary>
public sealed record ConfigClientDrugRestoreSettings
{
    public int PerHealth { get; init; }
    public int PerSpell { get; init; }
    public int IncHealthSpellTime { get; init; }

    public int HealthFillTime { get; init; }
    public int HealthFillTimeHumanWarrior { get; init; }
    public int HealthFillTimeHumanTaoistAndWizard { get; init; }
    public int HealthFillTimeHeroWarrior { get; init; }
    public int HealthFillTimeHeroTaoistAndWizard { get; init; }
    public int SpellFillTime { get; init; }
    public int SpellFillTimeHumanWarrior { get; init; }
    public int SpellFillTimeHumanTaoistAndWizard { get; init; }
    public int SpellFillTimeHeroWarrior { get; init; }
    public int SpellFillTimeHeroTaoistAndWizard { get; init; }

    public int HealthBaseNum { get; init; }
    public int HealthBaseNumHumanWarrior { get; init; }
    public int HealthBaseNumHumanTaoistAndWizard { get; init; }
    public int HealthBaseNumHeroWarrior { get; init; }
    public int HealthBaseNumHeroTaoistAndWizard { get; init; }
    public int SpellBaseNum { get; init; }
    public int SpellBaseNumHumanWarrior { get; init; }
    public int SpellBaseNumHumanTaoistAndWizard { get; init; }
    public int SpellBaseNumHeroWarrior { get; init; }
    public int SpellBaseNumHeroTaoistAndWizard { get; init; }

    public uint UseItemIntervalTime { get; init; }
    public uint UseAttackItemIntervalTime { get; init; }
    public uint UseOrdinaryTimeHumanWarrior { get; init; }
    public uint UseSpecialTimeHumanWarrior { get; init; }
    public uint UseOrdinaryTimeHumanTaoistAndWizard { get; init; }
    public uint UseSpecialTimeHumanTaoistAndWizard { get; init; }
    public uint UseOrdinaryTimeHeroWarrior { get; init; }
    public uint UseSpecialTimeHeroWarrior { get; init; }
    public uint UseOrdinaryTimeHeroTaoistAndWizard { get; init; }
    public uint UseSpecialTimeHeroTaoistAndWizard { get; init; }

    public int IncHealingLimite { get; init; }
    public int PerHealing { get; init; }
    public int PerHealingTime { get; init; }
    public int BigPerHealing { get; init; }
    public int BigPerHealingTime { get; init; }
}

/// <summary>Live global configuration, INI persistence, server sync, and save-button boundary.</summary>
public interface IConfigClientDrugRestoreHost
{
    ConfigClientDrugRestoreSettings ReadLiveSettings();
    void SetLiveInteger(string configField, int value);
    void SetLiveUInt32(string configField, uint value);
    void WriteInteger(string section, string key, int value);
    void SendServerConfig();
    void ClearConfigSaveButtons();
}

/// <summary>
/// The full drug/restore page from ConfigClient.pas. Spin changes are applied live; only the eight
/// class-specific ordinary/special medicine intervals request server synchronization. Save writes
/// all 38 Setup values in the source order and sends only when that flag was raised.
/// </summary>
public sealed class ConfigClientDrugRestorePage
{
    private readonly IConfigClientDrugRestoreHost _host;
    private ConfigClientDrugRestoreSettings _values = new();

    public ConfigClientDrugRestorePage(IConfigClientDrugRestoreHost host) =>
        _host = host ?? throw new ArgumentNullException(nameof(host));

    public bool IsOpen { get; private set; }
    public bool SaveEnabled { get; private set; }
    public bool HasUnsavedChanges { get; private set; }
    public bool NeedsServerConfig { get; private set; }
    public ConfigClientDrugRestoreSettings Values => _values;

    /// <summary>Called while ConfigClient.boOpened is false: control population has no live effects.</summary>
    public void Open()
    {
        IsOpen = false;
        _values = _host.ReadLiveSettings();
        SaveEnabled = false;
        HasUnsavedChanges = false;
        NeedsServerConfig = false;
        IsOpen = true;
    }

    /// <summary>Handles a TSpinEditEx OnChange assignment. Unsigned fields preserve 32-bit wrap.</summary>
    public bool ChangeValue(string controlName, int controlValue)
    {
        ArgumentException.ThrowIfNullOrEmpty(controlName);
        var (updated, unsigned, serverSync) = UpdateValue(_values, controlName, controlValue);
        if (updated == _values) return false;
        _values = updated;
        if (!IsOpen) return true;

        if (unsigned)
            _host.SetLiveUInt32(ConfigField(controlName), ReadUInt32(_values, controlName));
        else
            _host.SetLiveInteger(ConfigField(controlName), controlValue);

        MarkDirty(serverSync);
        return true;
    }

    /// <summary>
    /// Implements btnRestoreDefaultClick's exact control assignment order and constants. Individual
    /// OnChange callbacks update live globals only when the spin value actually changes; the final
    /// ModValue call marks the form dirty even when all values already matched defaults.
    /// </summary>
    public void RestoreDefaults()
    {
        SetDefault("UseOrdinaryTimeHumanWarrior", 300);
        SetDefault("UseSpecialTimeHumanWarrior", 1000);
        SetDefault("UseOrdinaryTimeHumanTaoistAndWizard", 300);
        SetDefault("UseSpecialTimeHumanTaoistAndWizard", 1000);
        SetDefault("UseOrdinaryTimeHeroWarrior", 300);
        SetDefault("UseSpecialTimeHeroWarrior", 1000);
        SetDefault("UseOrdinaryTimeHeroTaoistAndWizard", 300);
        SetDefault("UseSpecialTimeHeroTaoistAndWizard", 1000);

        SetDefault("PerHealth", 10);
        SetDefault("PerSpell", 10);
        SetDefault("IncHealthSpellTime", 700);
        SetDefault("UseItemIntervalTime", 500);
        SetDefault("UseAttackItemIntervalTime", 500);

        SetDefault("HealthFillTimeHumanWarrior", 350);
        SetDefault("HealthBaseNumHumanWarrior", 75);
        SetDefault("SpellFillTimeHumanWarrior", 800);
        SetDefault("SpellBaseNumHumanWarrior", 18);
        SetDefault("HealthFillTimeHumanTaoistAndWizard", 350);
        SetDefault("HealthBaseNumHumanTaoistAndWizard", 75);
        SetDefault("SpellFillTimeHumanTaoistAndWizard", 800);
        SetDefault("SpellBaseNumHumanTaoistAndWizard", 18);

        SetDefault("HealthFillTimeHeroWarrior", 350);
        SetDefault("HealthBaseNumHeroWarrior", 75);
        SetDefault("SpellFillTimeHeroWarrior", 800);
        SetDefault("SpellBaseNumHeroWarrior", 18);
        SetDefault("HealthFillTimeHeroTaoistAndWizard", 350);
        SetDefault("HealthBaseNumHeroTaoistAndWizard", 75);
        SetDefault("SpellFillTimeHeroTaoistAndWizard", 800);
        SetDefault("SpellBaseNumHeroTaoistAndWizard", 18);

        SetDefault("HealthFillTime", 450);
        SetDefault("HealthBaseNum", 75);
        SetDefault("SpellFillTime", 800);
        SetDefault("SpellBaseNum", 18);

        SetDefault("PerHealingTime", 700);
        SetDefault("PerHealing", 5);
        SetDefault("BigPerHealingTime", 700);
        SetDefault("BigPerHealing", 5);

        // Source calls ModValue unconditionally, but does not itself set boSendServerConfig.
        MarkDirty(serverSync: false);
    }

    /// <summary>Persists the current live g_Config values, not speculative control values.</summary>
    public void Save()
    {
        var s = _host.ReadLiveSettings();
        foreach (var (key, value) in GetPersistenceEntries(s))
            _host.WriteInteger("Setup", key, value);

        if (NeedsServerConfig)
        {
            _host.SendServerConfig();
            NeedsServerConfig = false;
        }
        HasUnsavedChanges = false;
        SaveEnabled = false;
        _host.ClearConfigSaveButtons();
    }

    public static IReadOnlyList<(string Key, int Value)> GetPersistenceEntries(ConfigClientDrugRestoreSettings s) =>
    [
        ("PerSpell", s.PerSpell),
        ("PerHealth", s.PerHealth),
        ("IncHealthSpellTime", s.IncHealthSpellTime),

        ("HealthFillTime", s.HealthFillTime),
        ("HealthFillTime_Human_Warrior", s.HealthFillTimeHumanWarrior),
        ("HealthFillTime_Human_TaoistAndWizard", s.HealthFillTimeHumanTaoistAndWizard),
        ("HealthFillTime_Hero_Warrior", s.HealthFillTimeHeroWarrior),
        ("HealthFillTime_Hero_TaoistAndWizard", s.HealthFillTimeHeroTaoistAndWizard),

        ("SpellFillTime", s.SpellFillTime),
        ("SpellFillTime_Human_Warrior", s.SpellFillTimeHumanWarrior),
        ("SpellFillTime_Human_TaoistAndWizard", s.SpellFillTimeHumanTaoistAndWizard),
        ("SpellFillTime_Hero_Warrior", s.SpellFillTimeHeroWarrior),
        ("SpellFillTime_Hero_TaoistAndWizard", s.SpellFillTimeHeroTaoistAndWizard),

        ("HealthBaseNum", s.HealthBaseNum),
        ("SpellBaseNum", s.SpellBaseNum),

        ("HealthBaseNum_Human_Warrior", s.HealthBaseNumHumanWarrior),
        ("HealthBaseNum_Human_TaoistAndWizard", s.HealthBaseNumHumanTaoistAndWizard),
        ("HealthBaseNum_Hero_Warrior", s.HealthBaseNumHeroWarrior),
        ("HealthBaseNum_Hero_TaoistAndWizard", s.HealthBaseNumHeroTaoistAndWizard),

        ("SpellBaseNum_Human_Warrior", s.SpellBaseNumHumanWarrior),
        ("SpellBaseNum_Human_TaoistAndWizard", s.SpellBaseNumHumanTaoistAndWizard),
        ("SpellBaseNum_Hero_Warrior", s.SpellBaseNumHeroWarrior),
        ("SpellBaseNum_Hero_TaoistAndWizard", s.SpellBaseNumHeroTaoistAndWizard),

        ("UseItemIntervalTime", unchecked((int)s.UseItemIntervalTime)),
        ("UseAttackItemIntervalTime", unchecked((int)s.UseAttackItemIntervalTime)),

        ("UseOrdinaryTime_Human_Warrior", unchecked((int)s.UseOrdinaryTimeHumanWarrior)),
        ("UseSpecialTime_Human_Warrior", unchecked((int)s.UseSpecialTimeHumanWarrior)),
        ("UseOrdinaryTime_Human_TaoistAndWizard", unchecked((int)s.UseOrdinaryTimeHumanTaoistAndWizard)),
        ("UseSpecialTime_Human_TaoistAndWizard", unchecked((int)s.UseSpecialTimeHumanTaoistAndWizard)),
        ("UseOrdinaryTime_Hero_Warrior", unchecked((int)s.UseOrdinaryTimeHeroWarrior)),
        ("UseSpecialTime_Hero_Warrior", unchecked((int)s.UseSpecialTimeHeroWarrior)),
        ("UseOrdinaryTime_Hero_TaoistAndWizard", unchecked((int)s.UseOrdinaryTimeHeroTaoistAndWizard)),
        ("UseSpecialTime_Hero_TaoistAndWizard", unchecked((int)s.UseSpecialTimeHeroTaoistAndWizard)),

        ("IncHealingLimite", s.IncHealingLimite),
        ("PerHealing", s.PerHealing),
        ("PerHealingTime", s.PerHealingTime),
        ("BigPerHealing", s.BigPerHealing),
        ("BigPerHealingTime", s.BigPerHealingTime)
    ];

    private void SetDefault(string field, int value) => ChangeValue(field, value);

    private void MarkDirty(bool serverSync)
    {
        SaveEnabled = true;
        HasUnsavedChanges = true;
        NeedsServerConfig |= serverSync;
    }

    private static (ConfigClientDrugRestoreSettings Settings, bool IsUnsigned, bool NeedsServerSync) UpdateValue(
        ConfigClientDrugRestoreSettings s, string name, int value)
    {
        var u = unchecked((uint)value);
        var result = name switch
        {
            "PerHealth" => (s with { PerHealth = value }, false, false),
            "PerSpell" => (s with { PerSpell = value }, false, false),
            "IncHealthSpellTime" => (s with { IncHealthSpellTime = value }, false, false),
            "HealthFillTime" => (s with { HealthFillTime = value }, false, false),
            "HealthFillTimeHumanWarrior" => (s with { HealthFillTimeHumanWarrior = value }, false, false),
            "HealthFillTimeHumanTaoistAndWizard" => (s with { HealthFillTimeHumanTaoistAndWizard = value }, false, false),
            "HealthFillTimeHeroWarrior" => (s with { HealthFillTimeHeroWarrior = value }, false, false),
            "HealthFillTimeHeroTaoistAndWizard" => (s with { HealthFillTimeHeroTaoistAndWizard = value }, false, false),
            "SpellFillTime" => (s with { SpellFillTime = value }, false, false),
            "SpellFillTimeHumanWarrior" => (s with { SpellFillTimeHumanWarrior = value }, false, false),
            "SpellFillTimeHumanTaoistAndWizard" => (s with { SpellFillTimeHumanTaoistAndWizard = value }, false, false),
            "SpellFillTimeHeroWarrior" => (s with { SpellFillTimeHeroWarrior = value }, false, false),
            "SpellFillTimeHeroTaoistAndWizard" => (s with { SpellFillTimeHeroTaoistAndWizard = value }, false, false),
            "HealthBaseNum" => (s with { HealthBaseNum = value }, false, false),
            "HealthBaseNumHumanWarrior" => (s with { HealthBaseNumHumanWarrior = value }, false, false),
            "HealthBaseNumHumanTaoistAndWizard" => (s with { HealthBaseNumHumanTaoistAndWizard = value }, false, false),
            "HealthBaseNumHeroWarrior" => (s with { HealthBaseNumHeroWarrior = value }, false, false),
            "HealthBaseNumHeroTaoistAndWizard" => (s with { HealthBaseNumHeroTaoistAndWizard = value }, false, false),
            "SpellBaseNum" => (s with { SpellBaseNum = value }, false, false),
            "SpellBaseNumHumanWarrior" => (s with { SpellBaseNumHumanWarrior = value }, false, false),
            "SpellBaseNumHumanTaoistAndWizard" => (s with { SpellBaseNumHumanTaoistAndWizard = value }, false, false),
            "SpellBaseNumHeroWarrior" => (s with { SpellBaseNumHeroWarrior = value }, false, false),
            "SpellBaseNumHeroTaoistAndWizard" => (s with { SpellBaseNumHeroTaoistAndWizard = value }, false, false),
            "UseItemIntervalTime" => (s with { UseItemIntervalTime = u }, true, false),
            "UseAttackItemIntervalTime" => (s with { UseAttackItemIntervalTime = u }, true, false),
            "UseOrdinaryTimeHumanWarrior" => (s with { UseOrdinaryTimeHumanWarrior = u }, true, true),
            "UseSpecialTimeHumanWarrior" => (s with { UseSpecialTimeHumanWarrior = u }, true, true),
            "UseOrdinaryTimeHumanTaoistAndWizard" => (s with { UseOrdinaryTimeHumanTaoistAndWizard = u }, true, true),
            "UseSpecialTimeHumanTaoistAndWizard" => (s with { UseSpecialTimeHumanTaoistAndWizard = u }, true, true),
            "UseOrdinaryTimeHeroWarrior" => (s with { UseOrdinaryTimeHeroWarrior = u }, true, true),
            "UseSpecialTimeHeroWarrior" => (s with { UseSpecialTimeHeroWarrior = u }, true, true),
            "UseOrdinaryTimeHeroTaoistAndWizard" => (s with { UseOrdinaryTimeHeroTaoistAndWizard = u }, true, true),
            "UseSpecialTimeHeroTaoistAndWizard" => (s with { UseSpecialTimeHeroTaoistAndWizard = u }, true, true),
            "IncHealingLimite" => (s with { IncHealingLimite = value }, false, false),
            "PerHealing" => (s with { PerHealing = value }, false, false),
            "PerHealingTime" => (s with { PerHealingTime = value }, false, false),
            "BigPerHealing" => (s with { BigPerHealing = value }, false, false),
            "BigPerHealingTime" => (s with { BigPerHealingTime = value }, false, false),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown ConfigClient drug/restore control.")
        };
        return result;
    }

    private static string ConfigField(string controlName) => controlName switch
    {
        "PerHealth" => "nPerHealth",
        "PerSpell" => "nPerSpell",
        "IncHealthSpellTime" => "nIncHealthSpellTime",
        "HealthFillTime" => "nHealthFillTime",
        "HealthFillTimeHumanWarrior" => "nHealthFillTime_Human_Warrior",
        "HealthFillTimeHumanTaoistAndWizard" => "nHealthFillTime_Human_TaoistAndWizard",
        "HealthFillTimeHeroWarrior" => "nHealthFillTime_Hero_Warrior",
        "HealthFillTimeHeroTaoistAndWizard" => "nHealthFillTime_Hero_TaoistAndWizard",
        "SpellFillTime" => "nSpellFillTime",
        "SpellFillTimeHumanWarrior" => "nSpellFillTime_Human_Warrior",
        "SpellFillTimeHumanTaoistAndWizard" => "nSpellFillTime_Human_TaoistAndWizard",
        "SpellFillTimeHeroWarrior" => "nSpellFillTime_Hero_Warrior",
        "SpellFillTimeHeroTaoistAndWizard" => "nSpellFillTime_Hero_TaoistAndWizard",
        "HealthBaseNum" => "nHealthBaseNum",
        "HealthBaseNumHumanWarrior" => "nHealthBaseNum_Human_Warrior",
        "HealthBaseNumHumanTaoistAndWizard" => "nHealthBaseNum_Human_TaoistAndWizard",
        "HealthBaseNumHeroWarrior" => "nHealthBaseNum_Hero_Warrior",
        "HealthBaseNumHeroTaoistAndWizard" => "nHealthBaseNum_Hero_TaoistAndWizard",
        "SpellBaseNum" => "nSpellBaseNum",
        "SpellBaseNumHumanWarrior" => "nSpellBaseNum_Human_Warrior",
        "SpellBaseNumHumanTaoistAndWizard" => "nSpellBaseNum_Human_TaoistAndWizard",
        "SpellBaseNumHeroWarrior" => "nSpellBaseNum_Hero_Warrior",
        "SpellBaseNumHeroTaoistAndWizard" => "nSpellBaseNum_Hero_TaoistAndWizard",
        "UseItemIntervalTime" => "dwUseItemIntervalTime",
        "UseAttackItemIntervalTime" => "dwUseAttackItemIntervalTime",
        "UseOrdinaryTimeHumanWarrior" => "dwUseOrdinaryTime_Human_Warrior",
        "UseSpecialTimeHumanWarrior" => "dwUseSpecialTime_Human_Warrior",
        "UseOrdinaryTimeHumanTaoistAndWizard" => "dwUseOrdinaryTime_Human_TaoistAndWizard",
        "UseSpecialTimeHumanTaoistAndWizard" => "dwUseSpecialTime_Human_TaoistAndWizard",
        "UseOrdinaryTimeHeroWarrior" => "dwUseOrdinaryTime_Hero_Warrior",
        "UseSpecialTimeHeroWarrior" => "dwUseSpecialTime_Hero_Warrior",
        "UseOrdinaryTimeHeroTaoistAndWizard" => "dwUseOrdinaryTime_Hero_TaoistAndWizard",
        "UseSpecialTimeHeroTaoistAndWizard" => "dwUseSpecialTime_Hero_TaoistAndWizard",
        "IncHealingLimite" => "nIncHealingLimite",
        "PerHealing" => "nPerHealing",
        "PerHealingTime" => "nPerHealingTime",
        "BigPerHealing" => "nBigPerHealing",
        "BigPerHealingTime" => "nBigPerHealingTime",
        _ => throw new ArgumentOutOfRangeException(nameof(controlName), controlName, "Unknown ConfigClient field.")
    };

    private static uint ReadUInt32(ConfigClientDrugRestoreSettings s, string name) => name switch
    {
        "UseItemIntervalTime" => s.UseItemIntervalTime,
        "UseAttackItemIntervalTime" => s.UseAttackItemIntervalTime,
        "UseOrdinaryTimeHumanWarrior" => s.UseOrdinaryTimeHumanWarrior,
        "UseSpecialTimeHumanWarrior" => s.UseSpecialTimeHumanWarrior,
        "UseOrdinaryTimeHumanTaoistAndWizard" => s.UseOrdinaryTimeHumanTaoistAndWizard,
        "UseSpecialTimeHumanTaoistAndWizard" => s.UseSpecialTimeHumanTaoistAndWizard,
        "UseOrdinaryTimeHeroWarrior" => s.UseOrdinaryTimeHeroWarrior,
        "UseSpecialTimeHeroWarrior" => s.UseSpecialTimeHeroWarrior,
        "UseOrdinaryTimeHeroTaoistAndWizard" => s.UseOrdinaryTimeHeroTaoistAndWizard,
        "UseSpecialTimeHeroTaoistAndWizard" => s.UseSpecialTimeHeroTaoistAndWizard,
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };
}
