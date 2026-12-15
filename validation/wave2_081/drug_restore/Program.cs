using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host
{
    Current = new ConfigClientDrugRestoreSettings
    {
        PerHealth = 7,
        PerSpell = 8,
        IncHealthSpellTime = 321,
        HealthFillTime = 111,
        HealthBaseNum = 112,
        SpellFillTime = 113,
        SpellBaseNum = 114,
        UseItemIntervalTime = 0xFEDCBA98,
        UseAttackItemIntervalTime = 501,
        UseOrdinaryTimeHumanWarrior = 1111,
        UseSpecialTimeHumanWarrior = 2222,
        UseOrdinaryTimeHumanTaoistAndWizard = 3333,
        UseSpecialTimeHumanTaoistAndWizard = 4444,
        UseOrdinaryTimeHeroWarrior = 5555,
        UseSpecialTimeHeroWarrior = 6666,
        UseOrdinaryTimeHeroTaoistAndWizard = 7777,
        UseSpecialTimeHeroTaoistAndWizard = 8888,
        IncHealingLimite = 987,
        PerHealing = 3,
        PerHealingTime = 4,
        BigPerHealing = 5,
        BigPerHealingTime = 6
    }
};
var page = new ConfigClientDrugRestorePage(host);
page.Open();
Check(page.Values == host.Current && !page.SaveEnabled && !page.NeedsServerConfig, "open loads live snapshot without dirtying state");

Check(!page.ChangeValue("PerHealth", 7), "unchanged spin value causes no OnChange work");
Check(page.ChangeValue("PerHealth", 10), "non-server value change accepted");
Check(host.IntegerUpdates.SequenceEqual([("nPerHealth", 10)]), "signed live config field maps exactly");
Check(page.SaveEnabled && !page.NeedsServerConfig, "regular refill values do not ask server config");

Check(page.ChangeValue("UseOrdinaryTimeHeroTaoistAndWizard", -1), "unsigned control value accepts Delphi conversion");
Check(host.UInt32Updates.Last() == ("dwUseOrdinaryTime_Hero_TaoistAndWizard", uint.MaxValue), "LongWord assignment wraps 32-bit");
Check(page.NeedsServerConfig, "class-specific use interval requests server config");
Check(page.ChangeValue("UseItemIntervalTime", 500), "generic use interval changes");
Check(host.UInt32Updates.Last() == ("dwUseItemIntervalTime", 500u) && page.NeedsServerConfig,
    "generic interval does not clear pending server sync");

page.Save();
Check(host.Writes.Count == 38, "save persists every page value");
Check(host.Writes[0] == ("Setup", "PerSpell", 8), "save starts with PerSpell");
Check(host.Writes[23] == ("Setup", "UseItemIntervalTime", unchecked((int)500u)), "UseItemIntervalTime source position");
Check(host.Writes[29] == ("Setup", "UseOrdinaryTime_Hero_Warrior", 5555), "ordinary/special group ordering");
Check(host.Writes[34] == ("Setup", "PerHealing", 3), "healing keys come last in source order");
Check(host.Writes[24] == ("Setup", "UseAttackItemIntervalTime", 501), "attack use interval saves live value");
Check(host.Writes[28] == ("Setup", "UseSpecialTime_Human_TaoistAndWizard", 4444), "human class interval save");
Check(host.ServerSyncs == 1 && host.ClearedSaveButtons == 1, "save sends once and resets ConfigClient save buttons");
Check(!page.SaveEnabled && !page.HasUnsavedChanges && !page.NeedsServerConfig, "save clears page state");
var bitsHost = new Host { Current = new ConfigClientDrugRestoreSettings { UseItemIntervalTime = 0xFEDCBA98 } };
var bitsPage = new ConfigClientDrugRestorePage(bitsHost);
bitsPage.Open();
bitsPage.Save();
Check(bitsHost.Writes[23] == ("Setup", "UseItemIntervalTime", unchecked((int)0xFEDCBA98u)),
    "32-bit Delphi integer storage preserves LongWord bit patterns");

// Restore defaults mutates the same live globals through OnChange in source order.
var restoreHost = new Host { Current = new ConfigClientDrugRestoreSettings { IncHealingLimite = 77 } };
var restorePage = new ConfigClientDrugRestorePage(restoreHost);
restorePage.Open();
restorePage.RestoreDefaults();
var defaults = restoreHost.Current;
Check(defaults.UseOrdinaryTimeHumanWarrior == 300 && defaults.UseSpecialTimeHumanWarrior == 1000 &&
      defaults.UseOrdinaryTimeHeroTaoistAndWizard == 300 && defaults.UseSpecialTimeHeroTaoistAndWizard == 1000,
    "all four human/hero ordinary and special interval pairs reset");
Check(defaults.PerHealth == 10 && defaults.PerSpell == 10 && defaults.IncHealthSpellTime == 700 &&
      defaults.UseItemIntervalTime == 500 && defaults.UseAttackItemIntervalTime == 500,
    "general restore, threshold, and use intervals reset");
Check(defaults.HealthFillTime == 450 && defaults.HealthBaseNum == 75 && defaults.SpellFillTime == 800 && defaults.SpellBaseNum == 18,
    "monster values use their distinct source defaults");
Check(defaults.HealthFillTimeHumanWarrior == 350 && defaults.SpellFillTimeHeroTaoistAndWizard == 800 &&
      defaults.HealthBaseNumHeroWarrior == 75 && defaults.SpellBaseNumHumanTaoistAndWizard == 18,
    "all human and hero profession values reset");
Check(defaults.PerHealing == 5 && defaults.PerHealingTime == 700 && defaults.BigPerHealing == 5 && defaults.BigPerHealingTime == 700,
    "potion healing controls reset");
Check(defaults.IncHealingLimite == 77, "restore defaults intentionally leaves IncHealingLimite unchanged");
Check(restorePage.SaveEnabled && restorePage.NeedsServerConfig, "default interval callbacks mark dirty and server sync");
Check(restoreHost.UInt32Updates.Take(8).Select(x => x.Value).SequenceEqual([300u, 1000u, 300u, 1000u, 300u, 1000u, 300u, 1000u]),
    "default control assignment callback order matches Delphi");

var closedHost = new Host { Current = new ConfigClientDrugRestoreSettings { PerHealth = 1 } };
var closedPage = new ConfigClientDrugRestorePage(closedHost);
Check(closedPage.ChangeValue("PerHealth", 99), "control state can change before Open");
Check(closedHost.IntegerUpdates.Count == 0 && !closedPage.SaveEnabled, "boOpened=false suppresses OnChange side effects");

Console.WriteLine("ConfigClient drug/restore page compatibility checks passed.");

sealed class Host : IConfigClientDrugRestoreHost
{
    public ConfigClientDrugRestoreSettings Current { get; set; } = new();
    public List<(string Field, int Value)> IntegerUpdates { get; } = new();
    public List<(string Field, uint Value)> UInt32Updates { get; } = new();
    public List<(string Section, string Key, int Value)> Writes { get; } = new();
    public int ServerSyncs { get; private set; }
    public int ClearedSaveButtons { get; private set; }
    public ConfigClientDrugRestoreSettings ReadLiveSettings() => Current;
    public void SetLiveInteger(string configField, int value)
    {
        IntegerUpdates.Add((configField, value));
        Current = ApplyInteger(Current, configField, value);
    }
    public void SetLiveUInt32(string configField, uint value)
    {
        UInt32Updates.Add((configField, value));
        Current = ApplyUInt32(Current, configField, value);
    }
    public void WriteInteger(string section, string key, int value) => Writes.Add((section, key, value));
    public void SendServerConfig() => ServerSyncs++;
    public void ClearConfigSaveButtons() => ClearedSaveButtons++;

    private static ConfigClientDrugRestoreSettings ApplyInteger(ConfigClientDrugRestoreSettings s, string field, int value) => field switch
    {
        "nPerHealth" => s with { PerHealth = value },
        "nPerSpell" => s with { PerSpell = value },
        "nIncHealthSpellTime" => s with { IncHealthSpellTime = value },
        "nHealthFillTime" => s with { HealthFillTime = value },
        "nHealthFillTime_Human_Warrior" => s with { HealthFillTimeHumanWarrior = value },
        "nHealthFillTime_Human_TaoistAndWizard" => s with { HealthFillTimeHumanTaoistAndWizard = value },
        "nHealthFillTime_Hero_Warrior" => s with { HealthFillTimeHeroWarrior = value },
        "nHealthFillTime_Hero_TaoistAndWizard" => s with { HealthFillTimeHeroTaoistAndWizard = value },
        "nSpellFillTime" => s with { SpellFillTime = value },
        "nSpellFillTime_Human_Warrior" => s with { SpellFillTimeHumanWarrior = value },
        "nSpellFillTime_Human_TaoistAndWizard" => s with { SpellFillTimeHumanTaoistAndWizard = value },
        "nSpellFillTime_Hero_Warrior" => s with { SpellFillTimeHeroWarrior = value },
        "nSpellFillTime_Hero_TaoistAndWizard" => s with { SpellFillTimeHeroTaoistAndWizard = value },
        "nHealthBaseNum" => s with { HealthBaseNum = value },
        "nHealthBaseNum_Human_Warrior" => s with { HealthBaseNumHumanWarrior = value },
        "nHealthBaseNum_Human_TaoistAndWizard" => s with { HealthBaseNumHumanTaoistAndWizard = value },
        "nHealthBaseNum_Hero_Warrior" => s with { HealthBaseNumHeroWarrior = value },
        "nHealthBaseNum_Hero_TaoistAndWizard" => s with { HealthBaseNumHeroTaoistAndWizard = value },
        "nSpellBaseNum" => s with { SpellBaseNum = value },
        "nSpellBaseNum_Human_Warrior" => s with { SpellBaseNumHumanWarrior = value },
        "nSpellBaseNum_Human_TaoistAndWizard" => s with { SpellBaseNumHumanTaoistAndWizard = value },
        "nSpellBaseNum_Hero_Warrior" => s with { SpellBaseNumHeroWarrior = value },
        "nSpellBaseNum_Hero_TaoistAndWizard" => s with { SpellBaseNumHeroTaoistAndWizard = value },
        "nIncHealingLimite" => s with { IncHealingLimite = value },
        "nPerHealing" => s with { PerHealing = value },
        "nPerHealingTime" => s with { PerHealingTime = value },
        "nBigPerHealing" => s with { BigPerHealing = value },
        "nBigPerHealingTime" => s with { BigPerHealingTime = value },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unexpected signed field")
    };

    private static ConfigClientDrugRestoreSettings ApplyUInt32(ConfigClientDrugRestoreSettings s, string field, uint value) => field switch
    {
        "dwUseItemIntervalTime" => s with { UseItemIntervalTime = value },
        "dwUseAttackItemIntervalTime" => s with { UseAttackItemIntervalTime = value },
        "dwUseOrdinaryTime_Human_Warrior" => s with { UseOrdinaryTimeHumanWarrior = value },
        "dwUseSpecialTime_Human_Warrior" => s with { UseSpecialTimeHumanWarrior = value },
        "dwUseOrdinaryTime_Human_TaoistAndWizard" => s with { UseOrdinaryTimeHumanTaoistAndWizard = value },
        "dwUseSpecialTime_Human_TaoistAndWizard" => s with { UseSpecialTimeHumanTaoistAndWizard = value },
        "dwUseOrdinaryTime_Hero_Warrior" => s with { UseOrdinaryTimeHeroWarrior = value },
        "dwUseSpecialTime_Hero_Warrior" => s with { UseSpecialTimeHeroWarrior = value },
        "dwUseOrdinaryTime_Hero_TaoistAndWizard" => s with { UseOrdinaryTimeHeroTaoistAndWizard = value },
        "dwUseSpecialTime_Hero_TaoistAndWizard" => s with { UseSpecialTimeHeroTaoistAndWizard = value },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Unexpected unsigned field")
    };
}
