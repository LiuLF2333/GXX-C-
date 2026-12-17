using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// First-pass C# port of the deterministic/shared portion of M2Engine\Magic.pas.
/// The original unit is roughly 10,000 lines and its spell handlers mutate the
/// Delphi object graph, map, combat event queue, inventory, and global server
/// state. This file ports the reusable power, skill classification, cooldown,
/// amulet, adjacent-push, and area-heal rules. Skill effects and DoSpell dispatch
/// are not yet ported; they must be migrated against the real server object model
/// before this can replace the Delphi unit.
/// </summary>
public static class MagicMath
{
    /// <summary>Delphi TMagic's values consumed by the portable power formulas.</summary>
    public sealed record MagicDefinition(
        int MagicId,
        int Power,
        int MaxPower,
        int DefencePower,
        int MaxDefencePower,
        int TrainLevel,
        string Name = "");

    /// <summary>Delphi TUserMagic values consumed by the portable power formulas.</summary>
    public sealed record UserMagic(MagicDefinition? Definition, int Level, int NewLevel = 0);

    public interface IRandomSource
    {
        /// <summary>
        /// Returns Delphi Random(N)'s signed 32-bit result. Positive bounds return [0, N);
        /// zero and non-positive bounds still consume a draw and use the unsigned multiply-high result.
        /// </summary>
        int Next(int exclusiveUpperBound);
    }

    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random _random;
        public SystemRandomSource(int? seed = null) => _random = seed.HasValue ? new Random(seed.Value) : Random.Shared;
        public int Next(int exclusiveUpperBound)
        {
            uint temp = unchecked((uint)_random.NextInt64(1L << 32));
            ulong product = (ulong)unchecked((uint)exclusiveUpperBound) * temp;
            return unchecked((int)(uint)(product >> 32));
        }
    }

    public static int NewLevelPower(
        int power,
        UserMagic? magic,
        IReadOnlyList<double> defaultRates,
        IReadOnlyList<IReadOnlyList<double>> specificRates,
        double afterLevelNineRate)
    {
        if (magic?.Definition is null || power <= 0)
            return power;

        // TMagic uses Word fields and TUserMagic stores btLevel/btNewLevel as Byte.
        int newLevel = DelphiByte(magic.NewLevel);
        if (newLevel is < 1 or > 99)
            return power;

        int tableIndex = DelphiWord(magic.Definition.MagicId) switch
        {
            3 => 0, 7 => 1, 12 => 2, 25 => 3, 26 => 4, 56 => 5,
            58 => 20, 22 => 21, 31 => 22, 11 => 23, 45 => 24, 33 => 25,
            6 or 51 => 40, 14 => 41, 15 => 42, 13 => 43, 57 => 44, 52 => 45,
            _ => -1
        };

        IReadOnlyList<double> rates;
        if (tableIndex < 0)
        {
            ArgumentNullException.ThrowIfNull(defaultRates);
            rates = defaultRates;
        }
        else
        {
            ArgumentNullException.ThrowIfNull(specificRates);
            if ((uint)tableIndex >= (uint)specificRates.Count)
                throw new ArgumentOutOfRangeException(nameof(specificRates), $"Missing specific new-level rate row {tableIndex}.");
            rates = specificRates[tableIndex];
            ArgumentNullException.ThrowIfNull(rates);
        }

        Binary80Value result;
        if (newLevel <= 9)
            result = Binary80Value.FromDouble(RateAt(rates, newLevel - 1))
                .Divide(100)
                .Multiply(power);
        else
        {
            // Level9Power and Rate are Double locals in Magic.pas; the final
            // Double * Double expression is evaluated in Win32 Extended precision.
            double levelNinePower = Binary80Value.FromDouble(RateAt(rates, 8))
                .Divide(100)
                .Multiply(power)
                .ToDouble();
            double rate = Binary80Value.FromDouble(afterLevelNineRate)
                .Divide(100)
                .Multiply(newLevel - 9)
                .Add(Binary80Value.FromInt64(1))
                .ToDouble();
            result = Binary80Value.FromDouble(levelNinePower).Multiply(Binary80Value.FromDouble(rate));
        }
        return DelphiMinHighInteger(result.RoundToInt64());
    }

    // Source-name aliases make call sites traceable to Magic.pas.
    public static int GetNewLevelPower(int power, UserMagic? magic,
        IReadOnlyList<double> defaultRates,
        IReadOnlyList<IReadOnlyList<double>> specificRates,
        double afterLevelNineRate) =>
        NewLevelPower(power, magic, defaultRates, specificRates, afterLevelNineRate);

    private static double RateAt(IReadOnlyList<double> rates, int index)
    {
        if ((uint)index >= (uint)rates.Count)
            throw new ArgumentOutOfRangeException(nameof(rates), $"Missing new-level rate at index {index}.");
        return rates[index];
    }

    private static int DelphiWord(int value) => unchecked((ushort)value);

    private static int DelphiByte(int value) => unchecked((byte)value);

    // Min(Int64, High(Integer)) followed by an unchecked Integer assignment.
    private static int DelphiMinHighInteger(long value) =>
        unchecked((int)Math.Min(value, (long)int.MaxValue));

    // Min(LongWord(expression), High(Integer)) in a Win32 unchecked build.
    private static int DelphiMinLongWordHighInteger(long value)
    {
        uint narrowed = unchecked((uint)value);
        return narrowed > int.MaxValue ? int.MaxValue : (int)narrowed;
    }

    public static int MinimumPower(int luck, int luckCap, UserMagic magic, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(magic);
        ArgumentNullException.ThrowIfNull(random);
        var definition = magic.Definition ?? throw new ArgumentException("Magic definition is required.", nameof(magic));
        int power = DelphiWord(definition.Power);
        int maxPower = DelphiWord(definition.MaxPower);
        int spread = maxPower >= power ? maxPower - power : 0;
        if (luck > 0 && luck >= luckCap)
            return DelphiMinLongWordHighInteger(power + spread);
        return unchecked(power + random.Next(spread));
    }

    public static int MPow(int luck, int luckCap, UserMagic magic, IRandomSource random) =>
        MinimumPower(luck, luckCap, magic, random);

    public static int DefencePower(int luck, int luckCap, int inputPower, UserMagic magic, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(magic);
        ArgumentNullException.ThrowIfNull(random);
        var definition = magic.Definition ?? throw new ArgumentException("Magic definition is required.", nameof(magic));
        int defencePower = DelphiWord(definition.DefencePower);
        int maxDefencePower = DelphiWord(definition.MaxDefencePower);
        int trainLevel = DelphiByte(definition.TrainLevel);
        int level = DelphiByte(magic.Level);
        int spread = maxDefencePower > defencePower ? maxDefencePower - defencePower : 0;
        int randomOrMax = luck > 0 && luck >= luckCap ? spread : random.Next(spread);
        Binary80Value trainedBase = Binary80Value.FromInt64(inputPower)
            .Divide(trainLevel + 1)
            .Multiply(level + 1);
        int defenceOffset = unchecked(defencePower + randomOrMax);
        long result = unchecked(trainedBase.RoundToInt64() + defenceOffset);
        return DelphiMinLongWordHighInteger(result);
    }

    public static int GetPower(int luck, int luckCap, int inputPower, UserMagic magic, IRandomSource random) =>
        DefencePower(luck, luckCap, inputPower, magic, random);

    public static int SplitPower13(int luck, int luckCap, int inputPower, UserMagic magic, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(magic);
        ArgumentNullException.ThrowIfNull(random);
        var definition = magic.Definition;
        // d10 and d18 are Double locals in Magic.pas; the later division,
        // multiplication, and additions are Win32 Extended operations.
        double oneThird = Binary80Value.FromInt64(inputPower).Divide(3).ToDouble();
        double remainder = Binary80Value.FromInt64(inputPower)
            .Subtract(Binary80Value.FromDouble(oneThird))
            .ToDouble();
        if (definition is null)
            return DelphiMinHighInteger(Binary80Value.FromDouble(remainder).RoundToInt64());

        int defencePower = DelphiWord(definition.DefencePower);
        int maxDefencePower = DelphiWord(definition.MaxDefencePower);
        int trainLevel = DelphiByte(definition.TrainLevel);
        int level = DelphiByte(magic.Level);
        int rawSpread = maxDefencePower - defencePower;
        int randomOrMax = luck > 0 && luck >= luckCap
            ? Math.Max(rawSpread, 0)
            : random.Next(rawSpread);
        int defenceOffset = unchecked(defencePower + randomOrMax);
        Binary80Value result = Binary80Value.FromDouble(remainder)
            .Divide(trainLevel + 1)
            .Multiply(level + 1)
            .Add(Binary80Value.FromDouble(oneThird))
            .Add(Binary80Value.FromInt64(defenceOffset));
        return DelphiMinHighInteger(result.RoundToInt64());
    }

    public static int GetPower13(int luck, int luckCap, int inputPower, UserMagic magic, IRandomSource random) =>
        SplitPower13(luck, luckCap, inputPower, magic, random);

    public static int RandomPower(int luck, int luckCap, int minimum, int maximum, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (maximum <= minimum) return minimum;
        int width = unchecked(maximum - minimum + 1);
        if (luck > 0 && luck >= luckCap)
        {
            // Delphi's capped-luck branch returns minimum + Max(width, 1).
            return DelphiMinLongWordHighInteger(unchecked(minimum + Math.Max(width, 1)));
        }
        int offset = random.Next(width);
        return DelphiMinLongWordHighInteger(unchecked(minimum + offset));
    }

    public static int GetRPow(int luck, int luckCap, int minimum, int maximum, IRandomSource random) =>
        RandomPower(luck, luckCap, minimum, maximum, random);

    public static bool IsWarriorSkill(int magicIndex) => magicIndex is
        3 or 4 or 7 or 12 or 25 or 26 or 27 or 40 or 42 or 43 or 56 or 60 or 66 or
        (>= 100 and <= 103) or 113;

    // Win32 Delphi keeps floating intermediates in 80-bit Extended precision
    // (64-bit significand). Model each divide, multiply, and add operation as
    // a separately rounded Extended result before Delphi's nearest-even Round.
    private readonly record struct Binary80Value(bool Negative, ulong Significand, int Exponent)
    {
        public static Binary80Value FromInt64(long value)
        {
            if (value == 0) return new Binary80Value(false, 0, 0);
            return FromRational(new BigInteger(value), BigInteger.One);
        }

        public static Binary80Value FromDouble(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Delphi rate values must be finite.");

            ulong bits = BitConverter.DoubleToUInt64Bits(value);
            bool negative = (bits & (1UL << 63)) != 0;
            int exponent = (int)((bits >> 52) & 0x7FFUL);
            ulong fraction = bits & ((1UL << 52) - 1);
            if (exponent == 0)
            {
                if (fraction == 0) return new Binary80Value(false, 0, 0);
                int bitLength = 0;
                for (ulong current = fraction; current != 0; current >>= 1)
                    bitLength++;
                int shift = 64 - bitLength;
                return new Binary80Value(negative, fraction << shift, -1074 - shift);
            }

            ulong significand = (1UL << 52) | fraction;
            return new Binary80Value(negative, significand << 11, exponent - 1023 - 63);
        }

        public static Binary80Value FromRational(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero)
                throw new DivideByZeroException();
            if (numerator.IsZero)
                return new Binary80Value(false, 0, 0);
            if (denominator.Sign < 0)
            {
                numerator = -numerator;
                denominator = -denominator;
            }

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

        public Binary80Value Multiply(long integer)
        {
            if (Significand == 0 || integer == 0)
                return new Binary80Value(false, 0, 0);
            BigInteger signed = Negative ? -(BigInteger)Significand : Significand;
            return ScaleRational(signed * new BigInteger(integer), BigInteger.One, Exponent);
        }

        public Binary80Value Divide(long divisor)
        {
            if (divisor == 0)
                throw new DivideByZeroException();
            if (Significand == 0)
                return new Binary80Value(false, 0, 0);
            BigInteger signed = Negative ? -(BigInteger)Significand : Significand;
            return ScaleRational(signed, new BigInteger(divisor), Exponent);
        }

        public Binary80Value Multiply(Binary80Value other)
        {
            if (Significand == 0 || other.Significand == 0)
                return new Binary80Value(false, 0, 0);
            BigInteger product = (BigInteger)Significand * other.Significand;
            if (Negative ^ other.Negative)
                product = -product;
            return ScaleRational(product, BigInteger.One, checked(Exponent + other.Exponent));
        }

        public Binary80Value Add(Binary80Value other)
        {
            if (Significand == 0) return other;
            if (other.Significand == 0) return this;
            int exponent = Math.Min(Exponent, other.Exponent);
            BigInteger left = (BigInteger)Significand << (Exponent - exponent);
            if (Negative) left = -left;
            BigInteger right = (BigInteger)other.Significand << (other.Exponent - exponent);
            if (other.Negative) right = -right;
            return ScaleRational(left + right, BigInteger.One, exponent);
        }

        public Binary80Value Subtract(Binary80Value other)
        {
            if (other.Significand == 0) return this;
            return Add(other with { Negative = !other.Negative });
        }

        public long RoundToInt64()
        {
            if (Significand == 0) return 0;
            BigInteger magnitude = Significand;
            if (Exponent >= 0)
                magnitude <<= Exponent;
            else
                magnitude = RoundPositiveRatioToEven(magnitude, BigInteger.One << -Exponent);
            BigInteger rounded = Negative ? -magnitude : magnitude;
            if (rounded < long.MinValue || rounded > long.MaxValue)
                throw new OverflowException("Delphi Round result is outside the Int64 range.");
            return (long)rounded;
        }

        public double ToDouble()
        {
            if (Significand == 0) return 0.0;

            ulong sign = Negative ? 1UL << 63 : 0;
            int binaryExponent = checked(Exponent + 63);
            if (binaryExponent > 1023)
                return BitConverter.UInt64BitsToDouble(sign | (0x7FFUL << 52));

            if (binaryExponent >= -1022)
            {
                ulong rounded = RoundRightShift(Significand, 11);
                if (rounded == (1UL << 53))
                {
                    rounded >>= 1;
                    binaryExponent++;
                    if (binaryExponent > 1023)
                        return BitConverter.UInt64BitsToDouble(sign | (0x7FFUL << 52));
                }
                ulong exponentBits = (ulong)(binaryExponent + 1023) << 52;
                ulong fractionBits = rounded & ((1UL << 52) - 1);
                return BitConverter.UInt64BitsToDouble(sign | exponentBits | fractionBits);
            }

            int shift = -1074 - Exponent;
            if (shift > 64)
                return BitConverter.UInt64BitsToDouble(sign);
            ulong subnormal = RoundRightShift(Significand, shift);
            if (subnormal == 0)
                return BitConverter.UInt64BitsToDouble(sign);
            if (subnormal >= (1UL << 52))
                return BitConverter.UInt64BitsToDouble(sign | (1UL << 52));
            return BitConverter.UInt64BitsToDouble(sign | subnormal);
        }

        private static Binary80Value ScaleRational(BigInteger numerator, BigInteger denominator, int exponent)
        {
            if (exponent >= 0)
                numerator <<= exponent;
            else
                denominator <<= -exponent;
            return FromRational(numerator, denominator);
        }

        private static ulong RoundRightShift(ulong value, int shift)
        {
            if (shift == 0) return value;
            if (shift > 64) return 0;
            ulong quotient = shift == 64 ? 0 : value >> shift;
            ulong remainderMask = shift == 64 ? ulong.MaxValue : (1UL << shift) - 1;
            ulong remainder = value & remainderMask;
            ulong halfway = 1UL << (shift - 1);
            if (remainder > halfway || (remainder == halfway && (quotient & 1) != 0))
                quotient++;
            return quotient;
        }

        private static int CompareRatioToPowerOfTwo(BigInteger numerator, BigInteger denominator, int exponent) =>
            exponent >= 0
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
}

public enum MagicActorKind { Player, Hero, Monster }

public sealed class MagicItem
{
    public int Index { get; set; }
    public int Durability { get; set; }
    public int MaxDurability { get; set; }
    public int MakeIndex { get; set; }
}

public sealed record StandardMagicItem(int Index, int Mode, int Shape, int NeedIdentify, string Name);

public sealed class MagicItemPolicy
{
    public int HumanNeedItem { get; init; } = 1;
    public int HeroNeedItem { get; init; } = 2;
    public int MonsterNeedItem { get; init; } = 0;
    public int DurabilityPerUse { get; init; } = 100;
    public int PlayerEquipmentCount { get; init; } = 30;
    public int LeftBraceletSlot { get; init; } = 5;
    public int AmuletSlot { get; init; } = 9;
}

/// <summary>Adapter over the server's object, item database, and client notifications.</summary>
/// <remarks>
/// The Delete and UpdateInventory callbacks are notification hooks matching Delphi's
/// SendDelItem and SendUpdateItemDura calls; this manager owns the collection and item
/// field mutations. UpdateEquipmentDurability and SendDurabilityChanged split the local
/// publication and unconditional RM_DURACHANGE delivery of equipment wear.
/// </remarks>
public interface IMagicItemActor
{
    MagicActorKind Kind { get; }
    bool IsDummy { get; }
    int DummyNeedItem { get; }
    IMagicItemActor? Master { get; }
    IReadOnlyList<MagicItem?> Equipment { get; }
    IList<MagicItem> Inventory { get; }
    int FindInventoryItem(int shape, int count, bool exactShape);
    StandardMagicItem? FindStandardItem(int index);
    void DeleteInventoryItem(MagicItem item);
    void DeleteEquipmentItem(int equipmentSlot, MagicItem item);
    void UpdateInventoryDurability(int inventoryIndex, MagicItem item);
    void UpdateEquipmentDurability(int equipmentSlot, MagicItem item);
    void SendDurabilityChanged(int equipmentSlot, MagicItem item);
    void LogItemDisappeared(StandardMagicItem item, MagicItem userItem, string reason);
}

/// <summary>Small adapter used by the portable adjacent-target push effect.</summary>
public interface IMagicPushTarget
{
    int X { get; }
    int Y { get; }
    int Level { get; }
    bool IsDead { get; }
    bool IsStickMode { get; }
    bool IsProperTarget { get; }
    bool IsSelf => false;
    void Push(byte direction, int distance);
}

/// <summary>
/// Small adapter used by the portable area-heal effect. Health and MaximumHealth carry
/// Delphi TAbility.HP and MaxHP LongWord values in the low 32 bits and are compared unsigned.
/// </summary>
public interface IMagicHealingTarget
{
    bool IsProperFriend { get; }
    int Health { get; }
    int MaximumHealth { get; }
    void SendDelayedHealing(int power, int delayMilliseconds);
    void SendHealGauge();
}

/// <summary>
/// C# port of Magic.pas amulet selection/consumption and cooldown rules.
/// Equipment indices and inventory offset follow the Delphi unit's conventions.
/// </summary>
public sealed class MagicManager
{
    private readonly MagicItemPolicy _policy;
    private readonly Func<uint> _tickCount;
    private readonly Action<string>? _sendCooldownHint;

    public MagicManager(MagicItemPolicy policy, Func<uint> tickCount, Action<string>? sendCooldownHint = null)
    {
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
        _tickCount = tickCount ?? throw new ArgumentNullException(nameof(tickCount));
        _sendCooldownHint = sendCooldownHint;
    }

    public static bool NeedsItem(IMagicItemActor actor, MagicItemPolicy policy, bool bagRule)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(policy);
        int requirement = Requirement(actor, policy);
        // The bag helper has a special mode 2 policy; the equipped helper requires an item
        // for any nonzero player/hero setting, as in CheckAmulet in the Pascal source.
        return bagRule ? requirement == 2 : requirement != 0;
    }

    private static int Requirement(IMagicItemActor actor, MagicItemPolicy policy) => actor.Kind switch
    {
        MagicActorKind.Player => actor.IsDummy ? actor.DummyNeedItem : policy.HumanNeedItem,
        MagicActorKind.Hero => actor.IsDummy ? actor.DummyNeedItem : policy.HeroNeedItem,
        _ => actor.Master is not null ? 0 : policy.MonsterNeedItem
    };

    private static int DelphiWord(int value) => unchecked((ushort)value);

    private static int DelphiByte(int value) => unchecked((byte)value);

    private static int DelphiDurability(MagicItem item) => DelphiWord(item.Durability);

    private static bool SendsItemNotifications(IMagicItemActor actor) =>
        actor.Kind is MagicActorKind.Player or MagicActorKind.Hero;

    /// <summary>Checks equipped left-bracelet then amulet slots, removing exhausted items as Delphi does.</summary>
    public bool CheckAmulet(IMagicItemActor actor, ref int shape, int count, out int itemSlot)
    {
        ArgumentNullException.ThrowIfNull(actor);
        itemSlot = -1;
        if (!NeedsItem(actor, _policy, bagRule: false)) return true;
        foreach (int slot in new[] { _policy.LeftBraceletSlot, _policy.AmuletSlot })
        {
            if ((uint)slot >= (uint)actor.Equipment.Count) continue;
            var item = actor.Equipment[slot];
            if (item is null || DelphiWord(item.Index) <= 0) continue;
            var standard = actor.FindStandardItem(DelphiWord(item.Index));
            if (standard is null || DelphiByte(standard.Mode) != 25) continue;
            if (DelphiDurability(item) <= 0)
            {
                if (DelphiByte(standard.NeedIdentify) == 1)
                    actor.LogItemDisappeared(standard, item, "0持久消失");
                if (SendsItemNotifications(actor))
                    actor.DeleteEquipmentItem(slot, item);
                item.Index = 0;
                return false;
            }

            int standardShape = DelphiWord(standard.Shape);
            bool matches = shape == 5
                ? standardShape == shape
                : shape is 1 or 2 && standardShape is 1 or 2;
            if (!matches) continue;
            if (shape is 1 or 2) shape = standardShape;
            itemSlot = slot;
            return true;
        }
        return false;
    }

    /// <summary>Checks inventory fallback. Returned slot is offset by the configured 30-slot equipment array.</summary>
    public bool CheckBagAmulet(IMagicItemActor actor, ref int shape, int count, ref int itemSlot, bool exactShape = false)
    {
        ArgumentNullException.ThrowIfNull(actor);
        itemSlot = -1;
        int requirement = Requirement(actor, _policy);
        if (requirement == 0) return true;
        if (requirement != 2) return false;

        bool exact = exactShape;
        int index = actor.FindInventoryItem(shape, count, exact);
        if (index < 0 && exact)
        {
            index = actor.FindInventoryItem(shape, count, exactShape: false);
            exact = false;
        }
        itemSlot = index;
        if ((uint)index >= (uint)actor.Inventory.Count) return false;
        var item = actor.Inventory[index];
        if (item is null || DelphiWord(item.Index) <= 0) return false;
        var standard = actor.FindStandardItem(DelphiWord(item.Index));
        if (standard is null || DelphiByte(standard.Mode) != 25) return false;
        if (DelphiDurability(item) <= 0)
        {
            if (SendsItemNotifications(actor))
                actor.DeleteInventoryItem(item);
            actor.Inventory.RemoveAt(index);
            return false;
        }

        int standardShape = DelphiWord(standard.Shape);
        bool matches = shape switch
        {
            5 => standardShape == 5,
            1 or 2 when exact => standardShape == shape,
            1 or 2 => standardShape is 1 or 2,
            _ => false
        };
        if (!matches) return false;
        if (shape is 1 or 2) shape = standardShape;
        itemSlot = unchecked(_policy.PlayerEquipmentCount + index);
        return true;
    }

    /// <summary>Consumes durability or removes the selected equipped/inventory item.</summary>
    public void UseAmulet(IMagicItemActor actor, int count, ref int itemSlot)
    {
        ArgumentNullException.ThrowIfNull(actor);
        int needItem = Requirement(actor, _policy);
        if (needItem is not (1 or 2)) return;
        int amount = unchecked(count * _policy.DurabilityPerUse);
        int equipmentCount = _policy.PlayerEquipmentCount;
        if (itemSlot >= equipmentCount)
        {
            itemSlot = unchecked(itemSlot - equipmentCount);
            int index = itemSlot;
            if ((uint)index >= (uint)actor.Inventory.Count) return;
            var item = actor.Inventory[index];
            if (item is null) return;
            int durability = DelphiDurability(item);
            if (durability > amount)
            {
                item.Durability = unchecked((ushort)(durability - amount));
                if (SendsItemNotifications(actor))
                    actor.UpdateInventoryDurability(index, item);
            }
            else
            {
                if (SendsItemNotifications(actor))
                    actor.DeleteInventoryItem(item);
                actor.Inventory.RemoveAt(index);
            }
            return;
        }

        if (itemSlot < 0 || itemSlot >= equipmentCount || itemSlot >= actor.Equipment.Count) return;
        var equipped = actor.Equipment[itemSlot];
        if (equipped is null) return;
        int equippedDurability = DelphiDurability(equipped);
        if (equippedDurability > amount)
        {
            equipped.Durability = unchecked((ushort)(equippedDurability - amount));
            actor.UpdateEquipmentDurability(itemSlot, equipped);
            actor.SendDurabilityChanged(itemSlot, equipped);
        }
        else
        {
            equipped.Durability = 0;
            if (SendsItemNotifications(actor))
                actor.DeleteEquipmentItem(itemSlot, equipped);
            equipped.Index = 0;
        }
    }

    /// <summary>Wrap-safe tick arithmetic and Pascal's exclusive cooldown comparison.</summary>
    public bool CheckCooldown(IDictionary<uint, uint> lastUseBySkill, uint skillId, uint cooldown, bool skipCheck)
    {
        ArgumentNullException.ThrowIfNull(lastUseBySkill);
        if (skipCheck) return true;
        uint now = _tickCount();
        if (skillId > 300) return false; // m_SkillUseTick is [0..300] in ObjBase.pas.
        if (!lastUseBySkill.TryGetValue(skillId, out uint last)) last = 0;
        if (unchecked(now - last) >= cooldown)
        {
            lastUseBySkill[skillId] = now;
            return true;
        }
        uint remainingSeconds = Math.Max(1u, (cooldown - unchecked(now - last)) / 1000u);
        _sendCooldownHint?.Invoke(remainingSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return false;
    }

    /// <summary>Port of MagPushArround for an already captured visible-actor snapshot.</summary>
    public static int MagPushArround(
        int sourceX,
        int sourceY,
        int sourceLevel,
        int skillIndex,
        int pushLevel,
        bool fireWindCanPushSameLevel,
        bool qigongCanPushSameLevel,
        IEnumerable<IMagicPushTarget> visibleActors,
        MagicMath.IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(visibleActors);
        ArgumentNullException.ThrowIfNull(random);
        // UserMagic.wMagIdx is Word; TAbility.Level is LongWord carried in int here.
        bool canPushSameLevel = DelphiWord(skillIndex) == 8 ? fireWindCanPushSameLevel : qigongCanPushSameLevel;
        uint sourceLevelBits = unchecked((uint)sourceLevel);
        int pushed = 0;
        foreach (var target in visibleActors)
        {
            if (target is null) continue;
            if (DelphiAbs(unchecked(sourceX - target.X)) > 1 ||
                DelphiAbs(unchecked(sourceY - target.Y)) > 1)
                continue;
            if (target.IsDead || target.IsSelf || target.IsStickMode)
                continue;
            uint targetLevelBits = unchecked((uint)target.Level);
            bool sameLevel = canPushSameLevel && sourceLevelBits == targetLevelBits;
            if (!(sourceLevelBits > targetLevelBits || sameLevel))
                continue;
            int levelGap = unchecked((int)(sourceLevelBits - targetLevelBits));
            int roll = random.Next(sameLevel ? 10 : 20);
            int threshold = unchecked(6 + pushLevel * 3 + levelGap);
            // Delphi: if (roll >= 6 + pushLevel * 3 + levelGap) continue;
            if (roll >= threshold) continue;
            // Delphi consumes the success roll before checking IsProperTarget.
            // Keep that order so a filtered actor does not shift later RNG results.
            if (!target.IsProperTarget) continue;
            int baseDistance = Math.Max(0, unchecked(pushLevel - 1));
            int distance = unchecked(1 + baseDistance + random.Next(2));
            target.Push(DirectionBetween(sourceX, sourceY, target.X, target.Y), distance);
            pushed++;
        }
        return pushed;
    }

    /// <summary>Port of MagBigHealing over map objects already selected within its radius-one query.</summary>
    public static bool MagBigHealing(int power, bool casterCanSeeHealGauge, IEnumerable<IMagicHealingTarget> mapObjects)
    {
        ArgumentNullException.ThrowIfNull(mapObjects);
        bool healed = false;
        foreach (var target in mapObjects)
        {
            if (target is null || !target.IsProperFriend) continue;
            if (unchecked((uint)target.Health) < unchecked((uint)target.MaximumHealth))
            {
                target.SendDelayedHealing(power, 800);
                healed = true;
            }
            if (casterCanSeeHealGauge) target.SendHealGauge();
        }
        return healed;
    }

    private static byte DirectionBetween(int sourceX, int sourceY, int targetX, int targetY)
    {
        int flagX = sourceX < targetX ? 1 : sourceX == targetX ? 0 : -1;
        if (DelphiAbs(unchecked(sourceY - targetY)) > 2 &&
            sourceX >= unchecked(targetX - 1) && sourceX <= unchecked(targetX + 1))
            flagX = 0;

        int flagY = sourceY < targetY ? 1 : sourceY == targetY ? 0 : -1;
        if (DelphiAbs(unchecked(sourceX - targetX)) > 2 &&
            sourceY > unchecked(targetY - 1) && sourceY <= unchecked(targetY + 1))
            flagY = 0;

        return (flagX, flagY) switch
        {
            (0, -1) => 0, (1, -1) => 1, (1, 0) => 2, (1, 1) => 3,
            (0, 1) => 4, (-1, 1) => 5, (-1, 0) => 6, (-1, -1) => 7,
            _ => 4
        };
    }

    private static int DelphiAbs(int value) => value < 0 ? unchecked(-value) : value;
}
