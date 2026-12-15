using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// The ability values copied and scaled by TCopyMon.RecalcAbilitys_Add. The original
/// TAbility has more fields; this model deliberately exposes only the fields touched by
/// that routine's inherited-percent block.
/// </summary>
public struct TCopyMonAbilitySlice
{
    public int AC1, AC2, MAC1, MAC2, DC1, DC2, MC1, MC2, SC1, SC2;
    public uint HP, MP, MaxHP, MaxMP;

    public static TCopyMonAbilitySlice FromMaster(
        int ac1, int ac2, int mac1, int mac2, int dc1, int dc2,
        int mc1, int mc2, int sc1, int sc2, uint hp, uint mp,
        uint maxHp, uint maxMp) => new()
        {
            AC1 = ac1, AC2 = ac2, MAC1 = mac1, MAC2 = mac2,
            DC1 = dc1, DC2 = dc2, MC1 = mc1, MC2 = mc2,
            SC1 = sc1, SC2 = sc2, HP = hp, MP = mp,
            MaxHP = maxHp, MaxMP = maxMp
        };
}

/// <summary>Fields read from TMonInfo in THumMon.RecalcLevelAbilitys.</summary>
public readonly record struct TSmartMonsterLevelInfo(
    uint MaxHP, uint MaxMP, int AC, int MAC, int DC, int MaxDC, int MC, int SC);

/// <summary>
/// Source home/target range predicate from THumMon.CheckRestrictRange and
/// CheckTargetRestrictRange. Coordinates are map cells; the range is independently
/// applied to X and Y (Chebyshev bounds), not Manhattan or Euclidean distance.
/// </summary>
public readonly record struct TSmartMonsterRangeState(
    bool HasMaster,
    bool ProtectMode,
    int ProtectRange,
    int InitX,
    int InitY,
    int CurrentX,
    int CurrentY,
    bool LockAttack,
    bool HasTarget,
    int TargetX,
    int TargetY);

public static class TSmartMonsterRules
{
    /// <summary>
    /// Models THumMon.TakeItemsToPlayer's source-item commit point. The Delphi routine
    /// removes equipment/list loot before trying the recipient bag; that loses the
    /// source item when stacking fails and the bag is full. Callers should remove the
    /// source item only after either the stack merge or bag insertion succeeds.
    /// </summary>
    public static bool TryTransferButchItem(
        Func<bool> mergeIntoExistingStack,
        Func<bool> addToBag,
        Action consumeSourceItem)
    {
        ArgumentNullException.ThrowIfNull(mergeIntoExistingStack);
        ArgumentNullException.ThrowIfNull(addToBag);
        ArgumentNullException.ThrowIfNull(consumeSourceItem);

        if (mergeIntoExistingStack())
        {
            consumeSourceItem();
            return true;
        }

        if (!addToBag()) return false;
        consumeSourceItem();
        return true;
    }

    /// <summary>Applies the custom monster stat override after inherited level recalculation.</summary>
    public static TCopyMonAbilitySlice ApplyLevelInfo(
        TCopyMonAbilitySlice ability, TSmartMonsterLevelInfo? info)
    {
        if (info is not TSmartMonsterLevelInfo value) return ability;
        ability.MaxHP = value.MaxHP;
        ability.MaxMP = value.MaxMP;
        ability.AC1 = value.AC;
        ability.AC2 = value.AC;
        ability.MAC1 = value.MAC;
        ability.MAC2 = value.MAC;
        ability.DC1 = value.DC;
        ability.DC2 = value.MaxDC;
        ability.MC1 = value.MC;
        ability.MC2 = value.MC;
        ability.SC1 = value.SC;
        ability.SC2 = value.SC;
        return ability;
    }

    /// <summary>Ports THumMon.CheckRestrictRange.</summary>
    public static bool IsOutsideHomeRange(TSmartMonsterRangeState state)
        => !state.HasMaster && state.ProtectMode &&
           (Math.Abs((long)state.InitX - state.CurrentX) > state.ProtectRange ||
            Math.Abs((long)state.InitY - state.CurrentY) > state.ProtectRange ||
            state.LockAttack);

    /// <summary>Ports THumMon.CheckTargetRestrictRange, including its null-target gate.</summary>
    public static bool IsTargetOutsideHomeRange(TSmartMonsterRangeState state)
        => !state.HasMaster && state.HasTarget && state.ProtectMode &&
           (Math.Abs((long)state.InitX - state.TargetX) > state.ProtectRange ||
            Math.Abs((long)state.InitY - state.TargetY) > state.ProtectRange ||
            state.LockAttack);
}

/// <summary>
/// Runtime-independent portion of TCopyMon from ObjSmartMon.pas. This keeps the source
/// defaults and implements the inherited ability scaling before change-ability overrides.
/// Movement, combat, target selection, maps, protocol notifications and plugin callbacks
/// remain part of the Delphi host runtime and are not simulated here.
/// </summary>
public sealed class TCopyMonAbilityRules
{
    public const int DefaultViewRange = 8;
    public const int DefaultRunTimeMilliseconds = 100;

    public TCopyMonAbilityRules(uint creationTick)
    {
        CreateTick = creationTick;
    }

    public uint CreateTick { get; }
    public int InheritedPercent { get; set; } = 100;
    public bool AliveRebelled { get; set; }
    public int ViewRange => DefaultViewRange;
    public int RunTimeMilliseconds => DefaultRunTimeMilliseconds;

    /// <summary>
    /// Applies the first block of TCopyMon.RecalcAbilitys_Add. When a master exists the
    /// values come from the master's effective ability; otherwise they come from the
    /// clone's base ability. HP and MP are intentionally copied unchanged, as in the
    /// commented-out Delphi lines. Delphi Math.Round uses ties-to-even.
    /// </summary>
    public TCopyMonAbilitySlice ApplyInheritedPercent(
        TCopyMonAbilitySlice baseAbility,
        TCopyMonAbilitySlice? masterEffectiveAbility)
    {
        if (InheritedPercent == 100)
            return baseAbility;

        TCopyMonAbilitySlice source = masterEffectiveAbility ?? baseAbility;
        // Preserve the Delphi expression order: Round(value / 100 * percent).
        // Precomputing percent / 100 can round a halfway value down in binary
        // floating point (e.g. 50 / 100 * 203 is exactly 101.5).
        baseAbility.AC1 = ScaleInherited(source.AC1, InheritedPercent);
        baseAbility.AC2 = ScaleInherited(source.AC2, InheritedPercent);
        baseAbility.MAC1 = ScaleInherited(source.MAC1, InheritedPercent);
        baseAbility.MAC2 = ScaleInherited(source.MAC2, InheritedPercent);
        baseAbility.DC1 = ScaleInherited(source.DC1, InheritedPercent);
        baseAbility.DC2 = ScaleInherited(source.DC2, InheritedPercent);
        baseAbility.MC1 = ScaleInherited(source.MC1, InheritedPercent);
        baseAbility.MC2 = ScaleInherited(source.MC2, InheritedPercent);
        baseAbility.SC1 = ScaleInherited(source.SC1, InheritedPercent);
        baseAbility.SC2 = ScaleInherited(source.SC2, InheritedPercent);
        baseAbility.MaxHP = unchecked((uint)ScaleInherited(source.MaxHP, InheritedPercent));
        baseAbility.MaxMP = unchecked((uint)ScaleInherited(source.MaxMP, InheritedPercent));
        return baseAbility;
    }

    private static int ScaleInherited(int value, int percent)
        => unchecked((int)RoundToInt64(value / 100.0 * percent));

    private static long ScaleInherited(uint value, int percent)
        => RoundToInt64(value / 100.0 * percent);

    private static int RoundToInt32(double value)
        => unchecked((int)RoundToInt64(value));

    private static long RoundToInt64(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) ||
            value < long.MinValue || value > long.MaxValue)
            throw new OverflowException("Ability percentage is outside Delphi Int64 Round range.");
        return checked((long)Math.Round(value, MidpointRounding.ToEven));
    }
}
