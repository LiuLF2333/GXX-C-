using System;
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
