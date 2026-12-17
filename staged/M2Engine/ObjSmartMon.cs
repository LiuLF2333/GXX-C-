using System;
using System.Collections.Generic;
using System.Numerics;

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

/// <summary>
/// Delphi tick helpers used by ObjSmartMon.pas. Direct LongWord subtraction wraps
/// modulo 2^32, while M2Share.tick_diff deliberately omits the usual +1 in its
/// wrap branch and therefore differs at the uint.MaxValue/zero boundary.
/// </summary>
public static class TSmartMonsterTiming
{
    public static uint Elapsed(uint start, uint current) => unchecked(current - start);

    public static uint TickDiff(uint start, uint current) =>
        current >= start ? current - start : unchecked(uint.MaxValue - start + current);
}

/// <summary>Unchecked Int32 operations matching the Win32 build's default $Q- mode.</summary>
public static class TSmartMonsterMath
{
    public static int AbsInt32(int value) => value < 0 ? unchecked(-value) : value;

    public static int DeltaAbs(int left, int right) => AbsInt32(unchecked(left - right));

    public static int ManhattanDistance(int originX, int originY, int x, int y) =>
        unchecked(DeltaAbs(originX, x) + DeltaAbs(originY, y));

    /// <summary>Ports M2Share.GetNextDirection with unchecked coordinate bounds.</summary>
    public static byte GetNextDirection(int sourceX, int sourceY, int targetX, int targetY)
    {
        int flagX = sourceX < targetX ? 1 : sourceX == targetX ? 0 : -1;
        int flagY = sourceY < targetY ? 1 : sourceY == targetY ? 0 : -1;
        if (DeltaAbs(sourceY, targetY) > 2 &&
            sourceX >= unchecked(targetX - 1) && sourceX <= unchecked(targetX + 1))
        {
            flagX = 0;
        }

        if (DeltaAbs(sourceX, targetX) > 2 &&
            sourceY > unchecked(targetY - 1) && sourceY <= unchecked(targetY + 1))
        {
            flagY = 0;
        }

        return (flagX, flagY) switch
        {
            (0, -1) => 0,
            (1, -1) => 1,
            (1, 0) => 2,
            (1, 1) => 3,
            (0, 1) => 4,
            (-1, 1) => 5,
            (-1, 0) => 6,
            (-1, -1) => 7,
            _ => 4
        };
    }
}

/// <summary>Fields copied from TPlayMonsterConfig by THumMon.Initialize.</summary>
public readonly record struct TSmartMonsterPlayConfig(
    byte Job,
    byte Gender,
    byte Hair,
    bool NonUseSpellPoint,
    bool ProtectMode,
    int ProtectRange,
    int DieDropUseItemRate,
    bool ButchUseItem,
    int ButchUseItemRate,
    bool ButchListItem,
    bool ButchItemTrigger,
    int ButchChargeMode,
    int ButchChargeCount,
    bool OnlyButchItemDelGold,
    bool RunWithAttack,
    int RunWithAttackRate,
    bool NoAttackMode);

/// <summary>
/// Constructor defaults and the config-copy boundary in THumMon.Create/Initialize.
/// A present TPlayMonsterConfig is copied even when it is an all-zero record (the
/// loader leaves it zeroed when the optional txt file does not exist). A null config
/// leaves all constructor defaults untouched.
/// </summary>
public sealed class THumMonConfigRules
{
    public const int DefaultDieDropUseItemRate = 30;
    public const int DefaultViewRange = 8;
    public const int DefaultBodyLeathery = 200;
    public const int DefaultButchUseItemRate = 10;

    // TSmartObject.Create sets m_nProtectRange to its current view range (9)
    // before THumMon.Create changes only m_nViewRange to 8.
    public const int InheritedProtectRange = 9;

    public THumMonConfigRules(uint creationTick)
    {
        ThinkTick = creationTick;
    }

    public uint ThinkTick { get; set; }
    public byte Job { get; set; }
    public byte Gender { get; set; }
    public byte Hair { get; set; }
    public bool NonUseSpellPoint { get; set; }
    public bool ProtectMode { get; set; }
    public int ProtectRange { get; set; } = InheritedProtectRange;
    public int DieDropUseItemRate { get; set; } = DefaultDieDropUseItemRate;
    public bool ButchUseItem { get; set; }
    public int ButchUseItemRate { get; set; } = DefaultButchUseItemRate;
    public bool ButchListItem { get; set; }
    public bool ButchItemTrigger { get; set; }
    public int ButchChargeMode { get; set; }
    public int ButchChargeCount { get; set; }
    public bool OnlyButchItemDelGold { get; set; } = true;
    public bool RunWithAttack { get; set; }
    public int RunWithAttackRate { get; set; }
    public bool NoAttackMode { get; set; }
    public bool Butch { get; private set; }
    public int ViewRange => DefaultViewRange;
    public int BodyLeathery => DefaultBodyLeathery;

    public void ApplyPlayMonsterConfig(TSmartMonsterPlayConfig? config)
    {
        if (config is not TSmartMonsterPlayConfig value)
            return;

        Job = value.Job;
        Gender = value.Gender;
        Hair = value.Hair;
        NonUseSpellPoint = value.NonUseSpellPoint;
        ProtectMode = value.ProtectMode;
        ProtectRange = value.ProtectRange;
        DieDropUseItemRate = value.DieDropUseItemRate;
        ButchUseItem = value.ButchUseItem;
        ButchUseItemRate = value.ButchUseItemRate;
        ButchListItem = value.ButchListItem;
        ButchItemTrigger = value.ButchItemTrigger;
        ButchChargeMode = value.ButchChargeMode;
        ButchChargeCount = value.ButchChargeCount;
        OnlyButchItemDelGold = value.OnlyButchItemDelGold;
        RunWithAttack = value.RunWithAttack;
        RunWithAttackRate = value.RunWithAttackRate;
        NoAttackMode = value.NoAttackMode;
        Butch = value.ButchUseItem || value.ButchListItem;
    }
}

/// <summary>Timing/config values read by THumMon.Run and TCopyMon.Run.</summary>
public sealed class TSmartMonsterSpeedConfig
{
    public uint MonsterWarriorAttackTime { get; set; } = 1200;
    public uint MonsterWizardAttackTime { get; set; } = 1200;
    public uint MonsterTaoistAttackTime { get; set; } = 1200;
    public uint MonsterWarriorWalkTime { get; set; } = 500;
    public uint MonsterWizardWalkTime { get; set; } = 500;
    public uint MonsterTaoistWalkTime { get; set; } = 500;
    public uint HeroWarriorAttackTime { get; set; } = 700;
    public uint HeroWizardAttackTime { get; set; } = 1200;
    public uint HeroTaoistAttackTime { get; set; } = 1200;
    public uint HeroWarriorWalkTime { get; set; } = 500;
    public uint HeroWizardWalkTime { get; set; } = 600;
    public uint HeroTaoistWalkTime { get; set; } = 600;
    public uint MoveFrameTime { get; set; } = 600;
    public uint HitFrameTime { get; set; } = 700;
    public uint MagicHitFrameTime { get; set; } = 500;
    public uint IncSpeedDecInterval { get; set; } = 30;
    public uint IncMoveSpeedDecInterval { get; set; } = 30;
    public uint IncSpellSpeedDecInterval { get; set; } = 30;
}

public static class TSmartMonsterSpeedRules
{
    public static uint GetHumanMonsterWalkTime(int job, TSmartMonsterSpeedConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return job switch
        {
            0 => config.MonsterWarriorWalkTime,
            1 => config.MonsterWizardWalkTime,
            2 => config.MonsterTaoistWalkTime,
            _ => 500
        };
    }

    public static uint GetHumanMonsterRunWalkTime(
        int job,
        bool changeAbilityEnabled,
        int changeWalkSpeed,
        TSmartMonsterSpeedConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (changeAbilityEnabled && changeWalkSpeed > 0)
            return unchecked((uint)changeWalkSpeed);

        return GetHumanMonsterWalkTime(job, config);
    }

    /// <summary>
    /// Returns THumMon.Run's AttackTime variable. The configuration copy narrows to
    /// Integer, the speed expression is widened to Int64 by Delphi, and the clamped
    /// result is assigned back to Integer before being compared with a Cardinal tick.
    /// </summary>
    public static int GetHumanMonsterAttackTime(
        int job,
        bool changeAbilityEnabled,
        int changeNextHitTime,
        int hitSpeed,
        TSmartMonsterSpeedConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (changeAbilityEnabled && changeNextHitTime > 0)
            return changeNextHitTime;

        int attackTime = unchecked((int)config.MonsterWarriorAttackTime);
        long adjusted = unchecked((long)attackTime -
            (long)config.IncSpeedDecInterval * hitSpeed);
        int warriorTime = unchecked((int)Math.Max(0L, adjusted));
        return job switch
        {
            0 => warriorTime,
            1 => unchecked((int)config.MonsterWizardAttackTime),
            2 => unchecked((int)config.MonsterTaoistAttackTime),
            _ => warriorTime
        };
    }

    public static uint GetCopyMonsterWalkTime(
        int job,
        bool inheritedMasterSpeed,
        int moveSpeed,
        TSmartMonsterSpeedConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (inheritedMasterSpeed)
        {
            uint walkTime = config.MoveFrameTime;
            if (moveSpeed != 0)
            {
                long adjusted = unchecked((long)walkTime -
                    (long)config.IncMoveSpeedDecInterval * moveSpeed);
                walkTime = NarrowNonNegativeToUInt32(adjusted);
            }

            return walkTime;
        }

        return job switch
        {
            0 => config.HeroWarriorWalkTime,
            1 => config.HeroWizardWalkTime,
            2 => config.HeroTaoistWalkTime,
            _ => 500
        };
    }

    public static uint GetCopyMonsterAttackTime(
        int job,
        bool inheritedMasterSpeed,
        int attackSpeed,
        int spellSpeed,
        TSmartMonsterSpeedConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        if (inheritedMasterSpeed)
        {
            if (job == 0)
            {
                uint attackTime = config.HitFrameTime;
                if (attackSpeed != 0)
                {
                    long adjusted = unchecked((long)attackTime -
                        (long)config.IncSpeedDecInterval * attackSpeed);
                    attackTime = NarrowNonNegativeToUInt32(adjusted);
                }

                return attackTime;
            }

            // dwMagicHitFrameTime is a LongWord; "+ 600" wraps at 32 bits before
            // the signed speed adjustment is widened to Int64 by Delphi.
            uint baseMagicTime = unchecked(config.MagicHitFrameTime + 600u);
            if (spellSpeed == 0)
                return baseMagicTime;

            long magicAdjusted = unchecked((long)baseMagicTime -
                (long)config.IncSpellSpeedDecInterval * spellSpeed);
            return NarrowNonNegativeToUInt32(magicAdjusted);
        }

        if (job == 0) return config.HeroWarriorAttackTime;
        if (job == 1) return config.HeroWizardAttackTime;
        return config.HeroTaoistAttackTime;
    }

    private static uint NarrowNonNegativeToUInt32(long value)
    {
        if (value < 0) return 0;
        // Delphi assigns the Int64 result of Math.Max to LongWord with $R-, which
        // truncates to the low 32 bits rather than saturating at High(LongWord).
        return unchecked((uint)value);
    }
}

/// <summary>Target-selection rules from THumMon.Struck/SetTargetCreat and TCopyMon.Struck.</summary>
public static class TSmartMonsterTargetRules
{
    public const byte PlayerRace = 0;
    public const byte HeroRace = 1;

    public static bool CanHumanMonsterSetTarget(bool noAttackMode, bool properTarget) =>
        !noAttackMode && properTarget;

    public static bool ShouldHumanMonsterSetStruckTarget(
        bool noAttackMode,
        bool hasMaster,
        bool masterSlaveRelax,
        bool properTarget) =>
        !noAttackMode && properTarget && (!hasMaster || !masterSlaveRelax);

    public static bool ShouldCopyMonsterReplaceTarget(
        bool hitterIsProperTarget,
        bool hasMaster,
        bool masterSlaveRelax,
        int monsterX,
        int monsterY,
        bool hasCurrentTarget,
        int currentTargetX,
        int currentTargetY,
        int hitterX,
        int hitterY,
        int masterX = 0,
        int masterY = 0)
    {
        if (!hitterIsProperTarget || (hasMaster && masterSlaveRelax))
            return false;
        if (!hasCurrentTarget)
            return true;

        int monsterToCurrent = TSmartMonsterMath.ManhattanDistance(
            monsterX, monsterY, currentTargetX, currentTargetY);
        int monsterToHitter = TSmartMonsterMath.ManhattanDistance(
            monsterX, monsterY, hitterX, hitterY);
        if (monsterToCurrent > monsterToHitter)
            return true;

        if (!hasMaster)
            return false;

        int masterToCurrent = TSmartMonsterMath.ManhattanDistance(
            masterX, masterY, currentTargetX, currentTargetY);
        int masterToHitter = TSmartMonsterMath.ManhattanDistance(
            masterX, masterY, hitterX, hitterY);
        return masterToCurrent > masterToHitter;
    }

    public static uint AddHumanMonsterStruckHitDelay(uint hitTick, uint level)
    {
        // TAbility.Level is LongWord. Its multiplication by the literal 4 wraps at
        // 32 bits, then Min(130, product) compares the unsigned wrapped value.
        uint rawReduction = unchecked(level * 4u);
        uint reduction = Math.Min(130u, rawReduction);
        uint delay = 150u - reduction;
        return unchecked(hitTick + delay);
    }

    public static bool ShouldBlockCopyMonsterInSafeZone(
        bool hasMaster,
        byte masterRace,
        bool hasTarget,
        byte targetRace,
        bool targetInSafeZone) =>
        hasMaster && masterRace is PlayerRace or HeroRace &&
        hasTarget && targetRace is PlayerRace or HeroRace &&
        targetInSafeZone;
}

public readonly record struct TSmartMonsterMagicSlot(ushort MagicIndex, bool Exists, int Key);

/// <summary>Host surface used by TCopyMon.AllowUseMagic.</summary>
public interface ICopyMonsterMagicHost
{
    int SlotCount { get; }
    bool MapAllowsMagic(ushort magicIndex);
    bool SlotExists(ushort magicIndex);
    int GetSlotKey(ushort magicIndex);
    bool InheritedAllowUseMagic(ushort magicIndex);
}

/// <summary>Skill gates and target-retention boundaries from TCopyMon and THumMon.Run.</summary>
public static class TSmartMonsterSkillRules
{
    public const ushort HealingSkill = 2;
    public const ushort IlkWangSkill = 4;
    public const ushort ShieldSkill = 31;
    public const ushort UnamyounsulSkill = 34;
    public const ushort CloneSkill74 = 74;
    public const int VkF1 = 0x70;

    public static bool AllowCopyMonsterMagic(ushort magicIndex, ICopyMonsterMagicHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (magicIndex >= host.SlotCount || !host.MapAllowsMagic(magicIndex))
            return false;
        if (!host.SlotExists(magicIndex))
            return false;
        if (host.GetSlotKey(magicIndex) <= 0)
            return false;
        return host.InheritedAllowUseMagic(magicIndex);
    }

    public static bool IsCopyMonsterAttackMagic(TSmartMonsterMagicSlot slot) =>
        slot.Exists && slot.Key > 0 &&
        slot.MagicIndex is not (HealingSkill or IlkWangSkill or UnamyounsulSkill or CloneSkill74);

    public static bool ContainsCopyMonsterAttackMagic(IReadOnlyList<TSmartMonsterMagicSlot> slots)
    {
        ArgumentNullException.ThrowIfNull(slots);
        for (int i = 0; i < slots.Count; i++)
        {
            if (IsCopyMonsterAttackMagic(slots[i]))
                return true;
        }

        return false;
    }

    public static bool ShouldClearHumanMonsterTargetWithoutMagic(
        int job,
        int selectedMagic,
        bool warriorAttackConfig) =>
        selectedMagic <= 0 && job != 0 && !warriorAttackConfig;

    public static bool ShouldClearCopyMonsterTargetWithoutMagic(
        int job,
        int selectedMagic,
        bool hasTarget,
        bool noOffensiveMagic,
        bool copyMonWarriorAttack,
        bool copyMon700HpUseBaseAttack,
        uint targetMaxHp)
    {
        if (selectedMagic > 0 || job != 2 || !hasTarget)
            return false;

        bool keep = (copyMonWarriorAttack && noOffensiveMagic) ||
            (copyMon700HpUseBaseAttack && targetMaxHp < 700);
        return !keep;
    }

    public static bool ShouldCastCopyMonsterShield(int job, bool allowMagic, int shieldStatusTime) =>
        job == 1 && allowMagic && shieldStatusTime == 0;

    public static int GetCopiedMagicKey(int magicJob, int sourceKey) =>
        magicJob == 0 ? VkF1 : sourceKey;
}

public static class TSmartMonsterRules
{
    /// <summary>
    /// Models THumMon.TakeItemsToPlayer's source-item commit point. Delphi clears the
    /// equipment slot or deletes the list entry before trying the recipient bag. A
    /// failed stack merge and bag insertion therefore loses the source item.
    /// </summary>
    public static bool TryTransferButchItem(
        Func<bool> mergeIntoExistingStack,
        Func<bool> addToBag,
        Action consumeSourceItem)
    {
        ArgumentNullException.ThrowIfNull(mergeIntoExistingStack);
        ArgumentNullException.ThrowIfNull(addToBag);
        ArgumentNullException.ThrowIfNull(consumeSourceItem);

        consumeSourceItem();

        if (mergeIntoExistingStack())
            return true;

        return addToBag();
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
           (TSmartMonsterMath.DeltaAbs(state.InitX, state.CurrentX) > state.ProtectRange ||
            TSmartMonsterMath.DeltaAbs(state.InitY, state.CurrentY) > state.ProtectRange ||
            state.LockAttack);

    /// <summary>Ports THumMon.CheckTargetRestrictRange, including its null-target gate.</summary>
    public static bool IsTargetOutsideHomeRange(TSmartMonsterRangeState state)
        => !state.HasMaster && state.HasTarget && state.ProtectMode &&
           (TSmartMonsterMath.DeltaAbs(state.InitX, state.TargetX) > state.ProtectRange ||
            TSmartMonsterMath.DeltaAbs(state.InitY, state.TargetY) > state.ProtectRange ||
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
        // Model the Win32 Extended division and multiplication separately before
        // Delphi's final nearest-even Round. Binary64 can move halfway values across
        // the tie, and exact rational arithmetic alone would miss x87 intermediate rounding.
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
        => unchecked((int)RoundWin32ExtendedScale(value, percent));

    private static long ScaleInherited(uint value, int percent)
        => RoundWin32ExtendedScale(value, percent);

    // Win32 Delphi evaluates these real-valued operations as 80-bit Extended values.
    // Keep the division and multiplication as separate rounded steps, then perform
    // Round's final ties-to-even conversion to Int64.
    private static long RoundWin32ExtendedScale(BigInteger value, int percent)
    {
        Binary80Value divided = Binary80Value.FromRational(value, 100);
        Binary80Value scaled = divided.Multiply(percent);
        return scaled.RoundToInt64();
    }

    private readonly record struct Binary80Value(bool Negative, ulong Significand, int Exponent)
    {
        public static Binary80Value FromRational(BigInteger numerator, BigInteger denominator)
        {
            if (denominator <= BigInteger.Zero)
                throw new ArgumentOutOfRangeException(nameof(denominator));
            if (numerator.IsZero)
                return new Binary80Value(false, 0, 0);

            bool negative = numerator.Sign < 0;
            BigInteger magnitude = BigInteger.Abs(numerator);
            int binaryExponent = checked((int)(magnitude.GetBitLength() - denominator.GetBitLength()));
            if (CompareRatioToPowerOfTwo(magnitude, denominator, binaryExponent) < 0)
                binaryExponent--;

            int unitExponent = binaryExponent - 63;
            BigInteger scaledNumerator = magnitude;
            BigInteger scaledDenominator = denominator;
            if (unitExponent >= 0)
                scaledDenominator <<= unitExponent;
            else
                scaledNumerator <<= -unitExponent;

            BigInteger significand = RoundPositiveRatioToEven(scaledNumerator, scaledDenominator);
            if (significand == (BigInteger.One << 64))
            {
                significand >>= 1;
                unitExponent++;
            }

            return new Binary80Value(negative, checked((ulong)significand), unitExponent);
        }

        public Binary80Value Multiply(int integer)
        {
            if (Significand == 0 || integer == 0)
                return new Binary80Value(false, 0, 0);

            BigInteger numerator = (BigInteger)Significand * BigInteger.Abs((long)integer);
            BigInteger denominator = BigInteger.One;
            if (Exponent >= 0)
                numerator <<= Exponent;
            else
                denominator <<= -Exponent;

            Binary80Value product = FromRational(numerator, denominator);
            return product with { Negative = Negative ^ (integer < 0) };
        }

        public long RoundToInt64()
        {
            if (Significand == 0)
                return 0;

            BigInteger magnitude = Significand;
            if (Exponent >= 0)
                magnitude <<= Exponent;
            else
                magnitude = RoundPositiveRatioToEven(magnitude, BigInteger.One << -Exponent);

            BigInteger rounded = Negative ? -magnitude : magnitude;
            if (rounded < long.MinValue || rounded > long.MaxValue)
                throw new OverflowException("Ability percentage is outside Delphi Int64 Round range.");
            return (long)rounded;
        }
    }

    private static int CompareRatioToPowerOfTwo(BigInteger numerator, BigInteger denominator, int exponent)
        => exponent >= 0
            ? numerator.CompareTo(denominator << exponent)
            : (numerator << -exponent).CompareTo(denominator);

    private static BigInteger RoundPositiveRatioToEven(BigInteger numerator, BigInteger denominator)
    {
        BigInteger quotient = BigInteger.DivRem(numerator, denominator, out BigInteger remainder);
        int midpointComparison = (remainder * 2).CompareTo(denominator);
        if (midpointComparison > 0 || (midpointComparison == 0 && !quotient.IsEven))
            quotient++;
        return quotient;
    }
}

public interface ISmartMonsterMap
{
    bool CanWalk(int x, int y, bool checkSafe);

    /// <summary>
    /// Mirrors TEnvirnoment.GetNextPosition: outputs are always initialized to
    /// <paramref name="originX"/>/<paramref name="originY"/>, even when the method
    /// returns false because the step stayed on the same cell.
    /// </summary>
    bool TryGetNextPosition(int originX, int originY, byte direction, int step, out int x, out int y);
    int GetXYObjCount(int x, int y);
    int GetXYNpcObjCount(int x, int y);
}

public interface ISmartMonsterActor
{
    ISmartMonsterMap? Map { get; }
    int X { get; }
    int Y { get; }
    byte RaceServer { get; }
    int Level { get; }
    uint MaxHP { get; }
    bool Dead { get; }
    bool Ghost { get; }
    bool InSafeZone { get; }
    ISmartMonsterActor? Master { get; }
}

/// <summary>Host surface required by the THumMon.ActThink decision slice.</summary>
public interface IHumanMonsterThinkHost
{
    uint TickCount { get; }
    ISmartMonsterMap Map { get; }
    ISmartMonsterActor? Target { get; }
    ISmartMonsterActor? Master { get; }
    int X { get; }
    int Y { get; }
    bool InSafeZone { get; }
    bool NoAttackMode { get; }
    uint ThinkTick { get; set; }
    uint MoveTimeTick { get; }
    uint LastActThinkTick { get; set; }
    int Job { get; }
    bool RunWithAttack { get; }
    int RunWithAttackRate { get; }
    bool ProtectMode { get; }
    TSmartMonsterSpeedConfig SpeedConfig { get; }

    int NextRandom(int exclusiveUpperBound);
    bool WalkTo(byte direction, bool run);
    void SetTargetXY(int x, int y);
    void GotoTargetXY();
    bool ExecuteInheritedWarriorActThink(ushort magicId);
    void AssignProtectMovePath(int range);
    bool GotoNext();
}

/// <summary>
/// Ports the live decision path in THumMon.ActThink: target/no-attack exits,
/// 2000 ms duplicate-tile escape, warrior circling, inherited warrior think,
/// and the non-warrior protect-mode path step.
/// </summary>
public static class THumanMonsterThinkPolicy
{
    public const uint DuplicateThinkIntervalMilliseconds = 2000;
    public const int ProtectPathRange = 3;

    public static bool ActThink(IHumanMonsterThinkHost host, ushort magicId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ISmartMonsterActor? target = host.Target;
        if (target is null || host.NoAttackMode)
            return false;

        uint now = host.TickCount;
        bool duplicateMode = false;
        if (TSmartMonsterTiming.Elapsed(host.ThinkTick, now) >= DuplicateThinkIntervalMilliseconds)
        {
            host.ThinkTick = now;
            bool useOverlapCount = host.Master is null || !host.InSafeZone ||
                host.Master.RaceServer != TSmartMonsterTargetRules.PlayerRace;
            if (useOverlapCount)
            {
                if (host.Map.GetXYObjCount(host.X, host.Y) >= 2)
                    duplicateMode = true;
            }
            else if (host.Map.GetXYNpcObjCount(host.X, host.Y) >= 1)
            {
                duplicateMode = true;
            }

            if (duplicateMode)
            {
                int oldX = host.X;
                int oldY = host.Y;
                byte direction = unchecked((byte)host.NextRandom(8));
                _ = host.WalkTo(direction, false);
                if (oldX != host.X || oldY != host.Y)
                    return true;
            }
        }

        uint walkTime = TSmartMonsterSpeedRules.GetHumanMonsterWalkTime(host.Job, host.SpeedConfig);
        if (TSmartMonsterTiming.Elapsed(host.MoveTimeTick, now) > walkTime)
        {
            if (host.Job == 0 && host.RunWithAttack &&
                TSmartMonsterTiming.Elapsed(host.LastActThinkTick, now) > walkTime &&
                host.NextRandom(host.RunWithAttackRate) == 0)
            {
                if (TryGetCircleStep(host, target, out int nextX, out int nextY))
                {
                    host.SetTargetXY(nextX, nextY);
                    host.GotoTargetXY();
                    return true;
                }
            }

            host.LastActThinkTick = now;
            if (host.Job == 0)
                return host.ExecuteInheritedWarriorActThink(magicId);

            if (host.ProtectMode)
            {
                host.AssignProtectMovePath(ProtectPathRange);
                if (host.GotoNext())
                    return true;
            }
        }

        return false;
    }

    private static bool TryGetCircleStep(
        IHumanMonsterThinkHost host,
        ISmartMonsterActor target,
        out int nextX,
        out int nextY)
    {
        nextX = host.X;
        nextY = host.Y;
        if (TSmartMonsterMath.DeltaAbs(host.X, target.X) > 1 ||
            TSmartMonsterMath.DeltaAbs(host.Y, target.Y) > 1)
        {
            return false;
        }

        byte direction = TSmartMonsterMath.GetNextDirection(
            target.X, target.Y, host.X, host.Y);
        if (host.NextRandom(2) == 0)
            direction = (byte)((direction + 1) % 8);
        else
            direction = unchecked((byte)((direction - 1) % 8));

        // Delphi ignores GetNextPosition's Boolean result. The helper always
        // initializes its outputs to the input coordinates, and ActThink still
        // compares those outputs with the current cell and calls CanWalk.
        _ = host.Map.TryGetNextPosition(
            target.X, target.Y, direction, 1, out nextX, out nextY);
        if ((nextX == host.X && nextY == host.Y) ||
            !host.Map.CanWalk(nextX, nextY, false))
        {
            return false;
        }

        return true;
    }
}

public interface ICopyMonsterLeashHost
{
    ISmartMonsterMap? Map { get; }
    ISmartMonsterMap? MasterMap { get; }
    string MasterMapName { get; }
    ISmartMonsterActor? Master { get; }
    int X { get; }
    int Y { get; }

    void GetMasterBackPosition(out int x, out int y);
    void DeleteTargetCreat();
    void SetTargetXY(int x, int y);
    void SpaceMove(string mapName, int x, int y, byte direction);
}

/// <summary>Ports TCopyMon.Run's non-rebelled master leash return.</summary>
public static class TCopyMonsterLeashPolicy
{
    public const int MasterLeashRange = 20;

    public static bool TryRecallLeashedCopyMonster(
        ICopyMonsterLeashHost host,
        bool aliveRebelled)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (aliveRebelled)
            return false;

        ISmartMonsterActor? master = host.Master;
        if (master is null)
            return false;

        ISmartMonsterMap masterMap = host.MasterMap ??
            throw new InvalidOperationException("A copy monster's master must have a map.");
        bool wrongMap = !ReferenceEquals(host.Map, masterMap);
        bool outside = TSmartMonsterMath.DeltaAbs(host.X, master.X) > MasterLeashRange ||
            TSmartMonsterMath.DeltaAbs(host.Y, master.Y) > MasterLeashRange;
        if (!wrongMap && !outside)
            return false;

        host.GetMasterBackPosition(out int targetX, out int targetY);
        if (!masterMap.CanWalk(targetX, targetY, true))
        {
            for (int direction = 0; direction < 8; direction++)
            {
                bool moved = masterMap.TryGetNextPosition(
                    master.X, master.Y, (byte)direction, 1,
                    out int neighborX, out int neighborY);
                // TEnvirnoment.GetNextPosition writes its var parameters before
                // returning false, so Delphi retains those coordinates if the scan
                // does not break on a walkable neighbor.
                targetX = neighborX;
                targetY = neighborY;
                if (moved && masterMap.CanWalk(targetX, targetY, true))
                {
                    break;
                }
            }
        }

        host.DeleteTargetCreat();
        host.SetTargetXY(targetX, targetY);
        host.SpaceMove(host.MasterMapName, targetX, targetY, 1);
        return true;
    }
}

/// <summary>Host surface required by TMoonObjectEx.AttackTarget.</summary>
public interface IMoonSpiritAttackHost
{
    uint TickCount { get; }
    ISmartMonsterMap? Map { get; }
    ISmartMonsterActor? Target { get; }
    ISmartMonsterActor? Master { get; }
    int X { get; }
    int Y { get; }
    int AttackRange { get; }
    int TargetX { get; set; }
    int TargetY { get; set; }
    uint HitTick { get; set; }
    int NextHitTime { get; }
    int HitDelay { get; set; }

    void SetTargetFocusTick(uint tick);
    void FlyAttack(ISmartMonsterActor target);
    void BreakHolySeizeMode();
    void DeleteTargetCreat();
    void SetTargetXY(int x, int y);
}

/// <summary>Constructor, recalculation, and attack-range rules for TMoonObjectEx.</summary>
public static class TMoonSpiritRules
{
    public const int MinimumAttackRange = 4;
    public const int MinimumNextHitTime = 500;
    public const int MinimumWalkSpeed = 200;
    public const int RecalculatedWalkDelay = 2000;

    public readonly record struct RecalculatedAbility(
        int WalkSpeed,
        int WalkDelay,
        int NextHitTime);

    public static int GetConfiguredRange(int configuredAttackRange) =>
        Math.Max(configuredAttackRange, MinimumAttackRange);

    public static RecalculatedAbility RecalculateAbility(
        bool hasMaster,
        int currentWalkSpeed,
        int walkSpeedDb,
        byte slaveMakeLevel,
        int nextHitTime)
    {
        int walkSpeed = currentWalkSpeed;
        if (hasMaster)
        {
            walkSpeed = Math.Max(MinimumWalkSpeed,
                unchecked(walkSpeedDb - slaveMakeLevel * 50));
        }

        int clampedNextHit = nextHitTime < MinimumNextHitTime
            ? MinimumNextHitTime
            : nextHitTime;
        return new RecalculatedAbility(
            walkSpeed, RecalculatedWalkDelay, clampedNextHit);
    }

    public static bool AttackTarget(IMoonSpiritAttackHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ISmartMonsterActor? target = host.Target;
        if (target is null)
            return false;

        ISmartMonsterActor? master = host.Master;
        if (TSmartMonsterTargetRules.ShouldBlockCopyMonsterInSafeZone(
            master is not null,
            master?.RaceServer ?? 0,
            hasTarget: true,
            target.RaceServer,
            target.InSafeZone))
        {
            return false;
        }

        if (target.Dead || target.Ghost)
            return false;

        bool sameMap = ReferenceEquals(target.Map, host.Map);
        bool inRange = sameMap &&
            TSmartMonsterMath.DeltaAbs(target.X, host.X) <= host.AttackRange &&
            TSmartMonsterMath.DeltaAbs(target.Y, host.Y) <= host.AttackRange;
        if (inRange)
        {
            // m_nNextHitTime + m_nHitDelay is a signed 32-bit addition. Delphi
            // then widens both sides of "tick_diff(...) > ..." to Int64.
            int cooldown = unchecked(host.NextHitTime + host.HitDelay);
            uint elapsed = TSmartMonsterTiming.TickDiff(host.HitTick, host.TickCount);
            if ((long)elapsed > cooldown)
            {
                host.HitTick = host.TickCount;
                host.HitDelay = 0;
                host.SetTargetFocusTick(host.TickCount);
                host.FlyAttack(target);
                host.BreakHolySeizeMode();
            }

            if (target.X == host.TargetX && target.Y == host.TargetY)
            {
                host.TargetX = -1;
                host.TargetY = -1;
            }

            return true;
        }

        if (sameMap)
            host.SetTargetXY(target.X, target.Y);
        else
            host.DeleteTargetCreat();
        return false;
    }
}
