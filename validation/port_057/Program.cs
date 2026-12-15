using GameOfGeeM2.CSharp.M2Engine;

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

var clone = new TCopyMonAbilityRules(0xFEDCBA98);
Equal(0xFEDCBA98u, clone.CreateTick, "creation tick");
Equal(100, clone.InheritedPercent, "default inherited percentage");
Equal(8, clone.ViewRange, "source view range");
Equal(100, clone.RunTimeMilliseconds, "source runtime interval");
Equal(false, clone.AliveRebelled, "default rebelled state");

var own = TCopyMonAbilitySlice.FromMaster(1, 3, 5, 7, 9, 11, 13, 15, 17, 19,
    101, 102, 103, 104);
var untouched = clone.ApplyInheritedPercent(own, null);
Equal(own, untouched, "100 percent no-op preserves local ability slice");

clone.InheritedPercent = 50;
var master = TCopyMonAbilitySlice.FromMaster(3, 5, 7, 9, 11, 13, 15, 17, 19, 21,
    500, 600, 700, 900);
var scaledFromMaster = clone.ApplyInheritedPercent(own, master);
Equal(TCopyMonAbilitySlice.FromMaster(2, 2, 4, 4, 6, 6, 8, 8, 10, 10,
    101, 102, 350, 450), scaledFromMaster, "all inherited master fields and untouched HP/MP");
Equal(2, scaledFromMaster.AC1, "ties-to-even 1.5");
Equal(2, scaledFromMaster.AC2, "ties-to-even 2.5");
Equal(4, scaledFromMaster.MAC1, "ties-to-even 3.5");
Equal(4, scaledFromMaster.MAC2, "ties-to-even 4.5");
Equal(6, scaledFromMaster.DC1, "ties-to-even 5.5");
Equal(10, scaledFromMaster.SC2, "scaled high field");
Equal(101u, scaledFromMaster.HP, "HP remains local; source scaling is commented out");
Equal(102u, scaledFromMaster.MP, "MP remains local; source scaling is commented out");
Equal(350u, scaledFromMaster.MaxHP, "maximum HP follows master");
Equal(450u, scaledFromMaster.MaxMP, "maximum MP follows master");

var scaledFromSelf = clone.ApplyInheritedPercent(own, null);
Equal(TCopyMonAbilitySlice.FromMaster(0, 2, 2, 4, 4, 6, 6, 8, 8, 10,
    101, 102, 52, 52), scaledFromSelf, "all inherited local fields");
Equal(0, scaledFromSelf.AC1, "no-master uses clone base ability");
Equal(2, scaledFromSelf.AC2, "no-master rounds local ability");
Equal(52u, scaledFromSelf.MaxHP, "no-master maximum HP scaling");
Equal(103u, own.MaxHP, "input struct remains unchanged");

clone.InheritedPercent = 150;
var amplified = clone.ApplyInheritedPercent(own, null);
Equal(2, amplified.AC1, "amplification rounds 1.5 to even");
Equal(4, amplified.AC2, "amplification rounds 4.5 to even");
Equal(154u, amplified.MaxHP, "amplification of unsigned maximum");

// Keep the source's left-to-right division/multiplication order. Factoring the ratio
// first turns the exact Delphi halfway value 50 / 100 * 203 into 101.49999999999999.
clone.InheritedPercent = 203;
var halfwaySource = TCopyMonAbilitySlice.FromMaster(50, 50, 50, 50, 50, 50, 50, 50, 50, 50,
    1, 2, 50, 50);
var halfwayScaled = clone.ApplyInheritedPercent(halfwaySource, null);
Equal(102, halfwayScaled.AC1, "Delphi Round sees the exact 101.5 halfway value");
Equal(102u, halfwayScaled.MaxHP, "unsigned max-HP scaling keeps Delphi expression order");
string smartMonSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjSmartMon.pas"));
Equal(true, smartMonSource.Contains("Round(m_Abil.AC1 / 100 * m_nInheritedPercent)", StringComparison.Ordinal),
    "active Delphi source divides by 100 before multiplying inherited percent");

var levelBase = TCopyMonAbilitySlice.FromMaster(1, 2, 3, 4, 5, 6, 7, 8, 9, 10,
    1, 2, 3, 4);
var levelInfo = new TSmartMonsterLevelInfo(500, 120, 11, 12, 13, 14, 15, 16);
var overridden = TSmartMonsterRules.ApplyLevelInfo(levelBase, levelInfo);
Equal(500u, overridden.MaxHP, "custom monster max HP");
Equal(120u, overridden.MaxMP, "custom monster max MP");
Equal(11, overridden.AC1, "custom monster AC lower");
Equal(11, overridden.AC2, "custom monster AC upper");
Equal(13, overridden.DC1, "custom monster DC lower");
Equal(14, overridden.DC2, "custom monster DC upper");
Equal(15, overridden.MC1, "custom monster MC lower");
Equal(16, overridden.SC2, "custom monster SC upper");
Equal(levelBase, TSmartMonsterRules.ApplyLevelInfo(levelBase, null), "missing monster info retains base stats");

var safeRange = new TSmartMonsterRangeState(false, true, 5, 100, 200, 105, 195,
    false, true, 104, 204);
Equal(false, TSmartMonsterRules.IsOutsideHomeRange(safeRange), "home range inclusive boundary");
Equal(false, TSmartMonsterRules.IsTargetOutsideHomeRange(safeRange), "target range inclusive boundary");
Equal(true, TSmartMonsterRules.IsOutsideHomeRange(safeRange with { CurrentX = 106 }), "home range exceeded on X");
Equal(true, TSmartMonsterRules.IsTargetOutsideHomeRange(safeRange with { TargetY = 206 }), "target range exceeded on Y");
Equal(false, TSmartMonsterRules.IsOutsideHomeRange(safeRange with { HasMaster = true, CurrentX = 999 }), "mastered monster ignores home leash");
Equal(false, TSmartMonsterRules.IsTargetOutsideHomeRange(safeRange with { HasMaster = true, TargetX = 999 }), "mastered monster ignores target leash");
Equal(false, TSmartMonsterRules.IsTargetOutsideHomeRange(safeRange with { HasTarget = false, TargetX = 999 }), "missing target ignores target leash");
Equal(true, TSmartMonsterRules.IsOutsideHomeRange(safeRange with { LockAttack = true }), "lock-attack home restriction");
Equal(true, TSmartMonsterRules.IsTargetOutsideHomeRange(safeRange with { LockAttack = true }), "lock-attack target restriction");
Equal(false, TSmartMonsterRules.IsOutsideHomeRange(safeRange with { ProtectMode = false, LockAttack = true }), "protect-mode gate includes lock attack");
Equal(true, TSmartMonsterRules.IsOutsideHomeRange(safeRange with { ProtectMode = true, ProtectRange = -1 }), "negative range follows source absolute comparison");

Console.WriteLine("ObjSmartMon ability behavior checks passed.");
