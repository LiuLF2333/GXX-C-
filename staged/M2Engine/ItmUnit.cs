using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Port of the item-affix generation and standard-item projection rules in
/// M2Engine/ItmUnit.pas. The original mutates packed Grobal2.TUserItem and
/// TStdItem records and reads a large global g_Config. This port uses explicit
/// managed projections and a key/value settings adapter so callers can bind the
/// exact Delphi build's record and configuration layout without guessing it.
/// </summary>
public sealed class ItemUpgradeData
{
    private ushort _durability;
    private ushort _maxDurability;

    public int[] Values { get; } = new int[14];
    public ushort[] NewValues { get; } = new ushort[30];
    // TUserItem.Dura/DuraMax are Word. Int-facing accessors retain the public
    // API while narrowing assignments like the Delphi $R- record assignment.
    public int Durability { get => _durability; set => _durability = unchecked((ushort)value); }
    public int MaxDurability { get => _maxDurability; set => _maxDurability = unchecked((ushort)value); }
    public bool StartedTime { get; set; }
    public int LimitTime { get; set; }
    public byte Color { get; set; }
    public ushort Effect { get; set; }
    public ushort NewLooks { get; set; }
    public ushort NewShape { get; set; }
}

/// <summary>Mutable subset of Grobal2.TStdItem that ItmUnit actually reads/writes.</summary>
public sealed class StandardItemData
{
    private byte _stdMode;
    private ushort _shape;
    private byte _weight;
    private ushort _looks;
    private byte _color;

    // These fields are Byte/Word in TStdItem. Keep int-facing properties for
    // source compatibility, but wrap assignments like Delphi with $R-.
    public int StdMode { get => _stdMode; set => _stdMode = unchecked((byte)value); }
    public int Shape { get => _shape; set => _shape = unchecked((ushort)value); }
    public int Weight { get => _weight; set => _weight = unchecked((byte)value); }
    public int Source { get; set; }
    public byte Reserved { get; set; }
    public int Looks { get => _looks; set => _looks = unchecked((ushort)value); }
    public int AC1 { get; set; }
    public int AC2 { get; set; }
    public int MAC1 { get; set; }
    public int Mac2 { get; set; }
    public int DC1 { get; set; }
    public int DC2 { get; set; }
    public int MC1 { get; set; }
    public int MC2 { get; set; }
    public int SC1 { get; set; }
    public int SC2 { get; set; }
    public int Need { get; set; }
    public int NeedLevel { get; set; }
    public int Color { get => _color; set => _color = unchecked((byte)value); }
}

public interface IItemUpgradeSettings
{
    int GetInteger(string key, int defaultValue = 0);
    bool GetNewAbility(int where, int index);
    int NewAbilityAddRate(int where);
    int NewAbilityValueRate(int where);
    int NewAbilityMaxLimit(int where, bool attackDamage);
}

public interface IItemUpgradeRandom
{
    /// <summary>
    /// Equivalent to Delphi System.Random(range). Positive ranges return [0, range);
    /// zero returns 0; negative ranges follow Delphi's unsigned high-product result.
    /// </summary>
    int Next(int range);
}

/// <summary>Services owned by M2Share/Grobal2; implementations must retain their item rules.</summary>
public interface IItemUpgradeHost
{
    bool IsOverlapItem(StandardItemData item);
    int GetOverlapItemWeight(StandardItemData item, int durability);
    void ApplyItemEffect(ushort effect, StandardItemData item);
}

public sealed class SystemItemUpgradeRandom : IItemUpgradeRandom
{
    private readonly Random _random;
    public SystemItemUpgradeRandom(int? seed = null) => _random = seed.HasValue ? new Random(seed.Value) : Random.Shared;

    public int Next(int range)
    {
        // Delphi Win32 Random(range) returns the high 32 bits of
        // UInt64(UInt32(range)) * UInt64(Random32Proc), consuming a sample even
        // for range 0. Positive ranges match Random.Next(range), while negative
        // ranges retain Delphi's unsigned behavior instead of collapsing to 0.
        uint sample = unchecked((uint)_random.NextInt64(0L, 1L << 32));
        ulong product = (ulong)unchecked((uint)range) * sample;
        return unchecked((int)(product >> 32));
    }
}

public sealed class TItemUnit
{
    private readonly IItemUpgradeSettings _settings;
    private readonly IItemUpgradeRandom _random;
    private readonly IItemUpgradeHost _host;

    public TItemUnit(IItemUpgradeSettings settings, IItemUpgradeHost host, IItemUpgradeRandom? random = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _random = random ?? new SystemItemUpgradeRandom();
    }

    private int Rand(int range) => _random.Next(range);

    /// <summary>Counts successes from nCount independent Random(nRate)==0 trials.</summary>
    public int GetRandomRange(int count, int rate)
    {
        int result = 0;
        for (int i = 0; i < count; i++)
            if (Rand(rate) == 0) result++;
        return result;
    }

    private int Setting(string key) => _settings.GetInteger(key);
    private bool Roll(int rate) => rate > 0 && Rand(rate) == 0;
    private static int Cap(int value, int max) => Math.Min(value, max);
    private void AddDurability(ItemUpgradeData item, int rangeCount, int randomRate, int chanceRate, int chanceThreshold, int scale)
    {
        int amount = GetRandomRange(rangeCount, randomRate);
        if (Rand(chanceRate) < chanceThreshold)
        {
            int add = unchecked((amount + 1) * scale);
            item.MaxDurability = Math.Min(65000, unchecked(item.MaxDurability + add));
            item.Durability = Math.Min(65000, unchecked(item.Durability + add));
        }
    }

    private void ApplyStat(ItemUpgradeData item, string prefix, string stat, int index)
    {
        int maximum = Setting(prefix + stat + "AddValueMaxLimit");
        int amount = GetRandomRange(maximum, Setting(prefix + stat + "AddValueRate"));
        if (Roll(Setting(prefix + stat + "AddRate")))
            item.Values[index] = Cap(unchecked(amount + 1), maximum);
    }

    private void RandomUpgradeFiveStats(ItemUpgradeData item, string prefix)
    {
        ApplyStat(item, prefix, "AC", 0);
        ApplyStat(item, prefix, "MAC", 1);
        ApplyStat(item, prefix, "DC", 2);
        ApplyStat(item, prefix, "MC", 3);
        ApplyStat(item, prefix, "SC", 4);
    }

    private void RandomUpgradeWeaponCore(ItemUpgradeData item, string prefix)
    {
        ArgumentNullException.ThrowIfNull(item);
        ApplyStat(item, prefix, "DC", 0);
        if (prefix == "nFashionWeapon")
        {
            int speedMax = Setting(prefix + "HitSpeedAddValueMaxLimit");
            int speed = GetRandomRange(speedMax, Setting(prefix + "HitSpeedAddValueRate"));
            if (Roll(Setting(prefix + "HitSpeedAddRate")))
            {
                int n14 = unchecked(speed + 1) / 3;
                if (n14 > 0) item.Values[6] = n14;
            }
        }
        else
        {
            int speed = GetRandomRange(Setting(prefix + "HitSpeedAddValueMaxLimit"), Setting(prefix + "HitSpeedAddValueRate"));
            if (Roll(Setting(prefix + "HitSpeedAddRate")))
            {
                int n14 = unchecked(speed + 1) / 3;
                if (n14 > 0) item.Values[6] = n14;
            }
        }
        ApplyStat(item, prefix, "MC", 1);
        ApplyStat(item, prefix, "SC", 2);
        int nC = GetRandomRange(12, 15);
        if (Rand(15) == 0) item.Values[5] = nC / 2 + 1;
        nC = GetRandomRange(12, 12);
        if (Rand(3) < 2)
        {
            int n10 = unchecked((nC + 1) * 2000);
            item.MaxDurability = Math.Min(65000, unchecked(item.MaxDurability + n10));
            item.Durability = Math.Min(65000, unchecked(item.Durability + n10));
        }
        nC = GetRandomRange(12, 15);
        if (Rand(10) == 0) item.Values[7] = nC / 2 + 1;
    }

    public void RandomUpgradeWeapon(ItemUpgradeData item) => RandomUpgradeWeaponCore(item, "nWeapon");
    public void RandomUpgradeFashionWeapon(ItemUpgradeData item) => RandomUpgradeWeaponCore(item, "nFashionWeapon");

    private void RandomUpgradeArmor(ItemUpgradeData item, string prefix, int durabilityCount, int durabilityRate,
        int chanceRate, int chanceThreshold, int durabilityScale)
    {
        ArgumentNullException.ThrowIfNull(item);
        RandomUpgradeFiveStats(item, prefix);
        AddDurability(item, durabilityCount, durabilityRate, chanceRate, chanceThreshold, durabilityScale);
    }

    public void RandomUpgradeDress(ItemUpgradeData item) => RandomUpgradeArmor(item, "nDress", 6, 10, 8, 6, 2000);
    public void RandomUpgradeFashionDress(ItemUpgradeData item) => RandomUpgradeArmor(item, "nFashionDress", 6, 10, 8, 6, 2000);
    public void RandomUpgradeHorse(ItemUpgradeData item) => RandomUpgradeArmor(item, "nHorse", 6, 10, 8, 6, 2000);
    public void RandomUpgradeDrum(ItemUpgradeData item) => RandomUpgradeArmor(item, "nDrum", 6, 10, 8, 6, 2000);
    public void RandomUpgradeShield(ItemUpgradeData item) => RandomUpgradeArmor(item, "nShield", 6, 10, 8, 6, 2000);
    public void RandomUpgrade202124(ItemUpgradeData item) => RandomUpgradeArmor(item, "nNeckLace202124", 6, 12, 20, 15, 1000);
    public void RandomUpgrade26(ItemUpgradeData item) => RandomUpgradeArmor(item, "nArmRing26", 6, 12, 20, 15, 1000);
    public void RandomUpgrade19(ItemUpgradeData item) => RandomUpgradeArmor(item, "nNeckLace19", 6, 10, 4, 3, 1000);
    public void RandomUpgrade22(ItemUpgradeData item) => RandomUpgradeArmor(item, "nRing22", 6, 12, 4, 3, 1000);
    public void RandomUpgrade23(ItemUpgradeData item) => RandomUpgradeArmor(item, "nRing23", 6, 12, 4, 3, 1000);
    public void RandomUpgradeHelMet(ItemUpgradeData item) => RandomUpgradeArmor(item, "nHelMet", 6, 12, 4, 3, 1000);
    public void RandomUpgradeBoots(ItemUpgradeData item) => RandomUpgradeArmor(item, "nBoots", 6, 12, 4, 3, 1000);

    /// <summary>Ports the configured per-location new-affix selection; table indices are zero-based.</summary>
    public void ItemNewAbilRandomUpgrade(ItemUpgradeData item, byte where)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (where > 24) return;
        const int maxIndex = 25;
        if (_settings.GetNewAbility(where, maxIndex))
        {
            int index = Rand(maxIndex);
            if (index >= 0 && index <= maxIndex - 1 && Rand(_settings.NewAbilityAddRate(where)) == 0)
                SetNewAbility(item, where, index);
        }
        else
        {
            for (int index = 0; index < maxIndex; index++)
                if (_settings.GetNewAbility(where, index) && Rand(_settings.NewAbilityAddRate(where)) == 0)
                    SetNewAbility(item, where, index);
        }
    }

    private void SetNewAbility(ItemUpgradeData item, int where, int index)
    {
        bool attackDamage = index is 1 or 7 or 8 or 10 or 22;
        int max = _settings.NewAbilityMaxLimit(where, attackDamage);
        int value = GetRandomRange(max, _settings.NewAbilityValueRate(where));
        item.NewValues[index] = unchecked((ushort)Cap(unchecked(value + 1), max));
    }

    public void UnknowHelmet(ItemUpgradeData item) => RandomUpgradeMystery(item, "nUnknowHelMet", MysteryKind.Helmet);
    public void UnknowRing(ItemUpgradeData item) => RandomUpgradeMystery(item, "nUnknowRing", MysteryKind.Ring);
    public void UnknowNecklace(ItemUpgradeData item) => RandomUpgradeMystery(item, "nUnknowNecklace", MysteryKind.Necklace);

    private enum MysteryKind { Helmet, Ring, Necklace }

    private void RandomUpgradeMystery(ItemUpgradeData item, string prefix, MysteryKind kind)
    {
        ArgumentNullException.ThrowIfNull(item);
        string[] stats = { "AC", "MAC", "DC", "MC", "SC" };
        int total = 0;
        for (int i = 0; i < stats.Length; i++)
        {
            int max = Setting(prefix + stats[i] + "AddValueMaxLimit");
            int value = GetRandomRange(max, Setting(prefix + stats[i] + "AddRate"));
            if (value > 0) item.Values[i] = Cap(value, max);
            total = unchecked(total + value);
        }
        int dura = GetRandomRange(6, 30);
        if (dura > 0)
        {
            int add = unchecked((dura + 1) * 1000);
            item.MaxDurability = Math.Min(65000, unchecked(item.MaxDurability + add));
            item.Durability = Math.Min(65000, unchecked(item.Durability + add));
        }
        if (Rand(30) == 0) item.Values[7] = 1;
        item.Values[8] = 1;
        int threshold = kind == MysteryKind.Necklace ? 2 : 3;
        if (total < threshold) return;

        if (kind == MysteryKind.Helmet)
        {
            if (item.Values[0] >= 5) { item.Values[5] = 1; item.Values[6] = unchecked(item.Values[0] * 3 + 25); return; }
            if (item.Values[2] >= 2) { item.Values[5] = 1; item.Values[6] = unchecked(item.Values[2] * 4 + 35); return; }
            if (item.Values[3] >= 2) { item.Values[5] = 2; item.Values[6] = unchecked(item.Values[3] * 2 + 18); return; }
            if (item.Values[4] >= 2) { item.Values[5] = 3; item.Values[6] = unchecked(item.Values[4] * 2 + 18); return; }
            item.Values[6] = unchecked(total * 2 + 18);
        }
        else if (kind == MysteryKind.Ring)
        {
            if (item.Values[2] >= 3) { item.Values[5] = 1; item.Values[6] = unchecked(item.Values[2] * 3 + 25); return; }
            if (item.Values[3] >= 3) { item.Values[5] = 2; item.Values[6] = unchecked(item.Values[3] * 2 + 18); return; }
            if (item.Values[4] >= 3) { item.Values[5] = 3; item.Values[6] = unchecked(item.Values[4] * 2 + 18); return; }
            item.Values[6] = unchecked(total * 2 + 18);
        }
        else
        {
            if (item.Values[0] >= 3) { item.Values[5] = 1; item.Values[6] = unchecked(item.Values[0] * 3 + 25); return; }
            if (item.Values[2] >= 2) { item.Values[5] = 1; item.Values[6] = unchecked(item.Values[2] * 3 + 30); return; }
            if (item.Values[3] >= 2) { item.Values[5] = 2; item.Values[6] = unchecked(item.Values[3] * 2 + 20); return; }
            if (item.Values[4] >= 2) { item.Values[5] = 3; item.Values[6] = unchecked(item.Values[4] * 2 + 20); return; }
            item.Values[6] = unchecked(total * 2 + 18);
        }
    }

    /// <summary>Applies the exact stdmode groups and item-specific value slots from GetItemAddValue.</summary>
    public void GetItemAddValue(ItemUpgradeData item, StandardItemData standard)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(standard);
        const int maxValue = int.MaxValue;
        switch (standard.StdMode)
        {
            case 5: case 6: case 68: case 69:
                standard.DC1 = AddUnsignedCapped(standard.DC1, item.Values[9], maxValue);
                standard.DC2 = AddUnsignedCapped(standard.DC2, item.Values[0], maxValue);
                standard.MC1 = AddUnsignedCapped(standard.MC1, item.Values[11], maxValue);
                standard.MC2 = AddUnsignedCapped(standard.MC2, item.Values[1], maxValue);
                standard.SC1 = AddUnsignedCapped(standard.SC1, item.Values[12], maxValue);
                standard.SC2 = AddUnsignedCapped(standard.SC2, item.Values[2], maxValue);
                standard.AC1 = AddUnsignedCapped(standard.AC1, item.Values[3], maxValue);
                standard.AC2 = AddUnsignedCapped(standard.AC2, item.Values[5], maxValue);
                int mac2 = standard.Mac2;
                if (item.Values[6] > 0)
                {
                    if (mac2 == 0) mac2 = AddUnsignedCapped(10, item.Values[6], maxValue);
                    else if (mac2 < 10)
                    {
                        mac2 = unchecked(mac2 - item.Values[6]);
                        if (mac2 < 0) mac2 = AddUnsignedCapped(10, unchecked(-mac2), maxValue);
                    }
                    else mac2 = AddUnsignedCapped(mac2, item.Values[6], maxValue);
                }
                standard.Mac2 = mac2;
                standard.MAC1 = AddUnsignedCapped(standard.MAC1, item.Values[4], maxValue);
                if (unchecked((byte)(item.Values[7] - 1)) < 10) standard.Source = item.Values[7];
                if (item.Values[10] != 0) standard.Reserved |= 1;
                break;
            case 10: case 11: case 66: case 67:
                standard.AC2 = AddUnsignedCapped(standard.AC2, item.Values[0], maxValue);
                standard.Mac2 = AddUnsignedCapped(standard.Mac2, item.Values[1], maxValue);
                standard.DC1 = AddUnsignedCapped(standard.DC1, item.Values[9], maxValue);
                standard.DC2 = AddUnsignedCapped(standard.DC2, item.Values[2], maxValue);
                standard.MC1 = AddUnsignedCapped(standard.MC1, item.Values[11], maxValue);
                standard.MC2 = AddUnsignedCapped(standard.MC2, item.Values[3], maxValue);
                standard.SC1 = AddUnsignedCapped(standard.SC1, item.Values[12], maxValue);
                standard.SC2 = AddUnsignedCapped(standard.SC2, item.Values[4], maxValue);
                break;
            case 15: case 12: case 28: case 16: case 19: case 20: case 21: case 22: case 23: case 24:
            case 26: case 29: case 30: case 51: case 52: case 53: case 54: case 62: case 63: case 64:
            case 65: case >= 75 and <= 90:
                standard.AC2 = AddUnsignedCapped(standard.AC2, item.Values[0], maxValue);
                standard.Mac2 = AddUnsignedCapped(standard.Mac2, item.Values[1], maxValue);
                standard.DC1 = AddUnsignedCapped(standard.DC1, item.Values[9], maxValue);
                standard.DC2 = AddUnsignedCapped(standard.DC2, item.Values[2], maxValue);
                standard.MC1 = AddUnsignedCapped(standard.MC1, item.Values[11], maxValue);
                standard.MC2 = AddUnsignedCapped(standard.MC2, item.Values[3], maxValue);
                standard.SC1 = AddUnsignedCapped(standard.SC1, item.Values[12], maxValue);
                standard.SC2 = AddUnsignedCapped(standard.SC2, item.Values[4], maxValue);
                if (item.Values[5] > 0) standard.Need = item.Values[5];
                if (item.Values[6] > 0) standard.NeedLevel = item.Values[6];
                break;
        }

        if (_host.IsOverlapItem(standard)) standard.Weight = _host.GetOverlapItemWeight(standard, item.Durability);
        if (item.Effect > 0) _host.ApplyItemEffect(item.Effect, standard);
        if (standard.Color == 0) standard.Color = 255;
        if (item.Color > 0) standard.Color = item.Color;
        if (standard.Need is 101 or 102 or 103 && item.StartedTime) standard.NeedLevel = item.LimitTime;
        if (item.NewLooks > 0) standard.Looks = item.NewLooks;
        if (item.NewShape > 0) standard.Shape = item.NewShape;
    }

    private static int AddUnsignedCapped(int oldValue, int add, int cap)
    {
        uint result = unchecked((uint)oldValue + (uint)add);
        return (int)Math.Min(result, (uint)cap);
    }
}
