using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// First-pass C# port of the deterministic/shared portion of M2Engine\Magic.pas.
/// The original unit is roughly 10,000 lines and its spell handlers mutate the
/// Delphi object graph, map, combat event queue, inventory, and global server
/// state. This file ports the reusable power, skill classification, cooldown,
/// and amulet rules. Skill effects and DoSpell dispatch are not yet ported; they
/// must be migrated against the real server object model before this can replace
/// the Delphi unit.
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
        /// <summary>Returns an integer in [0, exclusiveUpperBound), matching Delphi Random(N).</summary>
        int Next(int exclusiveUpperBound);
    }

    public sealed class SystemRandomSource : IRandomSource
    {
        private readonly Random _random;
        public SystemRandomSource(int? seed = null) => _random = seed.HasValue ? new Random(seed.Value) : Random.Shared;
        public int Next(int exclusiveUpperBound)
        {
            if (exclusiveUpperBound <= 0) return 0;
            return _random.Next(exclusiveUpperBound);
        }
    }

    public static int NewLevelPower(
        int power,
        UserMagic? magic,
        IReadOnlyList<double> defaultRates,
        IReadOnlyList<IReadOnlyList<double>> specificRates,
        double afterLevelNineRate)
    {
        if (magic?.Definition is null || magic.NewLevel is < 1 or > 99 || power <= 0)
            return power;

        int tableIndex = magic.Definition.MagicId switch
        {
            3 => 0, 7 => 1, 12 => 2, 25 => 3, 26 => 4, 56 => 5,
            58 => 20, 22 => 21, 31 => 22, 11 => 23, 45 => 24, 33 => 25,
            6 or 51 => 40, 14 => 41, 15 => 42, 13 => 43, 57 => 44, 52 => 45,
            _ => -1
        };

        IReadOnlyList<double> rates;
        if (tableIndex < 0)
            rates = defaultRates;
        else
        {
            if ((uint)tableIndex >= (uint)specificRates.Count)
                throw new ArgumentOutOfRangeException(nameof(specificRates), $"Missing specific new-level rate row {tableIndex}.");
            rates = specificRates[tableIndex];
        }

        double result;
        if (magic.NewLevel <= 9)
            result = power * RateAt(rates, magic.NewLevel - 1) / 100.0;
        else
        {
            double levelNinePower = power * RateAt(rates, 8) / 100.0;
            result = levelNinePower * (1.0 + (magic.NewLevel - 9) * afterLevelNineRate / 100.0);
        }
        return SaturateDelphiLongInt(DelphiRound(result));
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

    // Delphi Round follows the current IEEE rounding mode (normally nearest-even).
    private static long DelphiRound(double value) => checked((long)Math.Round(value, MidpointRounding.ToEven));

    private static int SaturateDelphiLongInt(long value) => value > int.MaxValue
        ? int.MaxValue
        : value < int.MinValue ? int.MinValue : (int)value;

    public static int MinimumPower(int luck, int luckCap, UserMagic magic, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(magic);
        ArgumentNullException.ThrowIfNull(random);
        var definition = magic.Definition ?? throw new ArgumentException("Magic definition is required.", nameof(magic));
        int spread = definition.MaxPower >= definition.Power ? definition.MaxPower - definition.Power : 0;
        int amount = luck > 0 && luck >= luckCap
            ? definition.Power + spread
            : definition.Power + random.Next(spread);
        return SaturateDelphiLongInt((uint)amount);
    }

    public static int MPow(int luck, int luckCap, UserMagic magic, IRandomSource random) =>
        MinimumPower(luck, luckCap, magic, random);

    public static int DefencePower(int luck, int luckCap, int inputPower, UserMagic magic, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(magic);
        ArgumentNullException.ThrowIfNull(random);
        var definition = magic.Definition ?? throw new ArgumentException("Magic definition is required.", nameof(magic));
        int spread = definition.MaxDefencePower > definition.DefencePower
            ? definition.MaxDefencePower - definition.DefencePower
            : 0;
        double trainedBase = (double)inputPower / (definition.TrainLevel + 1) * (magic.Level + 1);
        int randomOrMax = luck > 0 && luck >= luckCap ? spread : random.Next(spread);
        long result = DelphiRound(trainedBase) + definition.DefencePower + randomOrMax;
        return SaturateDelphiLongInt((uint)result);
    }

    public static int GetPower(int luck, int luckCap, int inputPower, UserMagic magic, IRandomSource random) =>
        DefencePower(luck, luckCap, inputPower, magic, random);

    public static int SplitPower13(int luck, int luckCap, int inputPower, UserMagic magic, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(magic);
        ArgumentNullException.ThrowIfNull(random);
        var definition = magic.Definition;
        double oneThird = inputPower / 3.0;
        double remainder = inputPower - oneThird;
        double result;
        if (definition is null)
        {
            result = remainder;
        }
        else
        {
            int randomOrMax = luck > 0 && luck >= luckCap
                ? Math.Max(definition.MaxDefencePower - definition.DefencePower, 0)
                : random.Next(Math.Max(definition.MaxDefencePower - definition.DefencePower, 0));
            result = remainder / (definition.TrainLevel + 1) * (long)(magic.Level + 1)
                     + oneThird + definition.DefencePower + randomOrMax;
        }
        return SaturateDelphiLongInt(DelphiRound(result));
    }

    public static int GetPower13(int luck, int luckCap, int inputPower, UserMagic magic, IRandomSource random) =>
        SplitPower13(luck, luckCap, inputPower, magic, random);

    public static int RandomPower(int luck, int luckCap, int minimum, int maximum, IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(random);
        if (maximum <= minimum) return minimum;
        int width = checked(maximum - minimum + 1);
        // Delphi's capped-luck branch returns minimum + width (one past maximum).
        int offset = luck > 0 && luck >= luckCap ? width : random.Next(width);
        return SaturateDelphiLongInt((long)minimum + offset);
    }

    public static int GetRPow(int luck, int luckCap, int minimum, int maximum, IRandomSource random) =>
        RandomPower(luck, luckCap, minimum, maximum, random);

    public static bool IsWarriorSkill(int magicIndex) => magicIndex is
        3 or 4 or 7 or 12 or 25 or 26 or 27 or 40 or 42 or 43 or 56 or 60 or 66 or
        (>= 100 and <= 103) or 113;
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
    public int HeroNeedItem { get; init; } = 1;
    public int MonsterNeedItem { get; init; } = 1;
    public int DurabilityPerUse { get; init; } = 100;
    public int PlayerEquipmentCount { get; init; } = 14;
    public int LeftBraceletSlot { get; init; } = 5;
    public int AmuletSlot { get; init; } = 9;
}

/// <summary>Adapter over the server's object, item database, and client notifications.</summary>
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
    void Push(byte direction, int distance);
}

/// <summary>Small adapter used by the portable area-heal effect.</summary>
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

    /// <summary>Checks equipped left-bracelet then amulet slots, removing exhausted items as Delphi does.</summary>
    public bool CheckAmulet(IMagicItemActor actor, ref int shape, int count, out int itemSlot)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        itemSlot = -1;
        if (!NeedsItem(actor, _policy, bagRule: false)) return true;
        foreach (int slot in new[] { _policy.LeftBraceletSlot, _policy.AmuletSlot })
        {
            if ((uint)slot >= (uint)actor.Equipment.Count) continue;
            var item = actor.Equipment[slot];
            if (item is null || item.Index <= 0) continue;
            var standard = actor.FindStandardItem(item.Index);
            if (standard is null || standard.Mode != 25) continue;
            if (item.Durability <= 0)
            {
                if (standard.NeedIdentify == 1)
                    actor.LogItemDisappeared(standard, item, "0持久消失");
                actor.DeleteEquipmentItem(slot, item);
                item.Index = 0;
                return false;
            }

            bool matches = shape == 5 ? standard.Shape == shape : shape is 1 or 2 && standard.Shape is 1 or 2;
            if (!matches) continue;
            if (shape is 1 or 2) shape = standard.Shape;
            itemSlot = slot;
            return true;
        }
        return false;
    }

    /// <summary>Checks inventory fallback. Returned slot is offset by Equipment.Count, matching Delphi.</summary>
    public bool CheckBagAmulet(IMagicItemActor actor, ref int shape, int count, ref int itemSlot, bool exactShape = false)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        itemSlot = -1;
        if (!NeedsItem(actor, _policy, bagRule: true)) return true;

        bool exact = exactShape;
        int index = actor.FindInventoryItem(shape, count, exact);
        if (index < 0 && exact)
        {
            index = actor.FindInventoryItem(shape, count, exactShape: false);
            exact = false;
        }
        if ((uint)index >= (uint)actor.Inventory.Count) return false;
        var item = actor.Inventory[index];
        if (item.Index <= 0) return false;
        var standard = actor.FindStandardItem(item.Index);
        if (standard is null || standard.Mode != 25) return false;
        if (item.Durability <= 0)
        {
            actor.DeleteInventoryItem(item);
            actor.Inventory.RemoveAt(index);
            return false;
        }

        bool matches = shape == 5
            ? standard.Shape == shape
            : exact ? standard.Shape == shape : shape is 1 or 2 && standard.Shape is 1 or 2;
        if (!matches) return false;
        if (shape is 1 or 2) shape = standard.Shape;
        itemSlot = checked(_policy.PlayerEquipmentCount + index);
        return true;
    }

    /// <summary>Consumes durability or removes the selected equipped/inventory item.</summary>
    public void UseAmulet(IMagicItemActor actor, int count, ref int itemSlot)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        int needItem = Requirement(actor, _policy);
        if (needItem is not (1 or 2)) return;
        int amount = checked(count * _policy.DurabilityPerUse);
        if (itemSlot >= actor.Equipment.Count)
        {
            int index = itemSlot - actor.Equipment.Count;
            if ((uint)index >= (uint)actor.Inventory.Count) return;
            var item = actor.Inventory[index];
            if (item.Durability > amount)
            {
                item.Durability -= amount;
                actor.UpdateInventoryDurability(index, item);
            }
            else
            {
                actor.DeleteInventoryItem(item);
                actor.Inventory.RemoveAt(index);
            }
            return;
        }

        if ((uint)itemSlot >= (uint)actor.Equipment.Count) return;
        var equipped = actor.Equipment[itemSlot];
        if (equipped is null) return;
        if (equipped.Durability > amount)
        {
            equipped.Durability -= amount;
            actor.UpdateEquipmentDurability(itemSlot, equipped);
            actor.SendDurabilityChanged(itemSlot, equipped);
        }
        else
        {
            equipped.Durability = 0;
            actor.DeleteEquipmentItem(itemSlot, equipped);
            equipped.Index = 0;
        }
    }

    /// <summary>Wrap-safe tick arithmetic and Pascal's exclusive cooldown comparison.</summary>
    public bool CheckCooldown(IDictionary<uint, uint> lastUseBySkill, uint skillId, uint cooldown, bool skipCheck)
    {
        ArgumentNullException.ThrowIfNull(lastUseBySkill);
        if (skipCheck) return true;
        if (skillId > 300) return false; // m_SkillUseTick is [0..300] in ObjBase.pas.
        uint now = _tickCount();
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
        bool canPushSameLevel = skillIndex == 8 ? fireWindCanPushSameLevel : qigongCanPushSameLevel;
        int pushed = 0;
        foreach (var target in visibleActors)
        {
            if (target is null || Math.Abs(sourceX - target.X) > 1 || Math.Abs(sourceY - target.Y) > 1 ||
                target.IsDead || target.IsStickMode)
                continue;
            int levelGap = sourceLevel - target.Level;
            if (levelGap < 0 || (levelGap == 0 && !canPushSameLevel)) continue;
            int roll = random.Next(canPushSameLevel && levelGap == 0 ? 10 : 20);
            if (roll >= 6 + pushLevel * 3 + levelGap) continue;
            // Delphi consumes the success roll before checking IsProperTarget.
            // Keep that order so a filtered actor does not shift later RNG results.
            if (!target.IsProperTarget) continue;
            int distance = 1 + Math.Max(0, pushLevel - 1) + random.Next(2);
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
            if (target.Health < target.MaximumHealth)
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
        int dx = Math.Sign(targetX - sourceX);
        int dy = Math.Sign(targetY - sourceY);
        return (dx, dy) switch
        {
            (0, -1) => 0, (1, -1) => 1, (1, 0) => 2, (1, 1) => 3,
            (0, 1) => 4, (-1, 1) => 5, (-1, 0) => 6, (-1, -1) => 7,
            _ => 4
        };
    }
}
