using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Attributes used by the legacy combat-power formula, in Delphi enum order.</summary>
public enum CombatPowerAttribute
{
    MaxHP, MaxMP, AC1, AC2, MAC1, MAC2, DC1, DC2, MC1, MC2, SC1, SC2,
    AntiMagic, AntiPoison, PoisonRecover, HPRecover, MPRecover, HitSpeed, SpellSpeed, HitPoint, SpeedPoint,
    LuckOrUnLuck, ParalysisRate, MDParalysisRate, FrozenRate, CobwebWindingRate, Revival, MagicShield,
    BlastHit, DamageAdd, DamageDec, SpellDamageDec, CloseDefense, DamageRebound, AddMonDropRate, MaxHPAdd,
    MaxMPAdd, AngryValueTimAdd, GroupDamageAdd, AddHuamDropRate, AddUndropRate, UnParalysis, UnMagicShield,
    UnRevival, UnPosion, UnTamming, UnFireCross, UnFrozen, UnCobwebWinding, FatalBlowRate, FatalBlowPower,
    FatalBlowDefense, UnBlastHit
}

public sealed class CombatPowerVariable
{
    private readonly Encoding _ansiEncoding;
    private string _name = string.Empty;

    public CombatPowerVariable(string name, int value0, int value1, int value2, string description,
        Encoding? ansiEncoding = null)
    {
        _ansiEncoding = ansiEncoding ?? CombatPowerShortStringPolicy.GetCurrentAnsiEncoding();
        Name = name;
        Value0 = value0;
        Value1 = value1;
        Value2 = value2;
        Description = description ?? string.Empty;
    }

    /// <summary>The Delphi source used string[40], limiting names to 40 active-ANSI bytes.</summary>
    public string Name
    {
        get => _name;
        set => _name = CombatPowerShortStringPolicy.Assign(value, _ansiEncoding);
    }
    public int Value0 { get; set; }
    public int Value1 { get; set; }
    public int Value2 { get; set; }
    public string Description { get; set; }

}

/// <summary>
/// Thread-safe only when callers use Lock/Unlock around compound operations, matching the
/// original manager's explicit critical-section contract.
/// </summary>
public sealed class CombatPowerVariableManager : IDisposable
{
    private readonly object _criticalSection = new();
    private readonly List<CombatPowerVariable> _variables = new();
    private readonly List<CombatPowerVariable> _sortedVariables = new();
    private readonly Encoding _ansiEncoding;
    private bool _disposed;

    public CombatPowerVariableManager(Encoding? ansiEncoding = null) =>
        _ansiEncoding = ansiEncoding ?? CombatPowerShortStringPolicy.GetCurrentAnsiEncoding();

    public int Count => _variables.Count;
    public CombatPowerVariable this[int index] => _variables[index];

    public void Lock()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Monitor.Enter(_criticalSection);
    }

    public void Unlock() => Monitor.Exit(_criticalSection);

    public void Clear()
    {
        _sortedVariables.Clear();
        _variables.Clear();
    }

    public CombatPowerVariable? Add(string name, int value0, int value1, int value2, string description)
    {
        if (FindIndex(name, out var index))
            return null;

        var item = new CombatPowerVariable(name, value0, value1, value2, description, _ansiEncoding);
        _variables.Add(item);
        _sortedVariables.Insert(index, item);
        return item;
    }

    public bool Remove(string name)
    {
        if (FindIndex(name, out var sortedIndex))
            _sortedVariables.RemoveAt(sortedIndex);

        for (var index = 0; index < _variables.Count; index++)
        {
            if (!string.Equals(_variables[index].Name, name, StringComparison.CurrentCultureIgnoreCase))
                continue;
            _variables.RemoveAt(index);
            return true;
        }
        return false;
    }

    public CombatPowerVariable? GetValueRecord(string name) =>
        FindIndex(name, out var index) ? _sortedVariables[index] : null;

    public IReadOnlyList<CombatPowerVariable> Snapshot()
    {
        Lock();
        try { return _variables.ToArray(); }
        finally { Unlock(); }
    }

    public void LoadConfig(ICombatPowerIniStore ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        if (!ini.Exists)
            return;

        Clear();
        foreach (var section in ini.GetSections())
        {
            if (string.Equals(section, "DefaultAttrib", StringComparison.CurrentCultureIgnoreCase))
                continue;
            Add(section,
                ini.ReadInteger(section, "Value0", 0),
                ini.ReadInteger(section, "Value1", 0),
                ini.ReadInteger(section, "Value2", 0),
                ini.ReadString(section, "Desc", string.Empty));
        }
    }

    public void SaveConfig(ICombatPowerIniStore ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        foreach (var section in ini.GetSections().ToArray())
        {
            if (!string.Equals(section, "DefaultAttrib", StringComparison.CurrentCultureIgnoreCase))
                ini.EraseSection(section);
        }

        foreach (var item in _variables)
        {
            ini.WriteInteger(item.Name, "Value0", item.Value0);
            ini.WriteInteger(item.Name, "Value1", item.Value1);
            ini.WriteInteger(item.Name, "Value2", item.Value2);
            ini.WriteString(item.Name, "Desc", item.Description);
        }
        ini.Flush();
    }

    private bool FindIndex(string name, out int index)
    {
        var low = 0;
        var high = _sortedVariables.Count - 1;
        var found = false;
        while (low <= high)
        {
            var middle = (low + high) >> 1;
            var comparison = string.Compare(_sortedVariables[middle].Name, name,
                StringComparison.CurrentCultureIgnoreCase);
            if (comparison < 0)
                low = middle + 1;
            else
            {
                high = middle - 1;
                if (comparison == 0)
                    found = true;
            }
        }
        index = low;
        return found;
    }

    public void Dispose()
    {
        _disposed = true;
        _variables.Clear();
        _sortedVariables.Clear();
    }
}

/// <summary>Adapter boundary for Delphi TIniFile / Windows profile APIs used by the server.</summary>
public interface ICombatPowerIniStore
{
    bool Exists { get; }
    IEnumerable<string> GetSections();
    int ReadInteger(string section, string key, int defaultValue);
    string ReadString(string section, string key, string defaultValue);
    void WriteInteger(string section, string key, int value);
    void WriteString(string section, string key, string value);
    void EraseSection(string section);
    void Flush();
}

/// <summary>Equivalent fields used by TSmartObject.m_WAbil in the source unit.</summary>
public sealed class CombatPowerAbility
{
    public uint MaxHP { get; set; }
    public uint MaxMP { get; set; }
    public int AC1 { get; set; }
    public int AC2 { get; set; }
    public int MAC1 { get; set; }
    public int MAC2 { get; set; }
    public int DC1 { get; set; }
    public int DC2 { get; set; }
    public int MC1 { get; set; }
    public int MC2 { get; set; }
    public int SC1 { get; set; }
    public int SC2 { get; set; }
    public uint[] NewValue { get; } = new uint[25];
}

/// <summary>Subset of TSmartObject that the combat-power formula consumes.</summary>
public interface ICombatPowerTarget
{
    byte Job { get; }
    byte RaceServer { get; }
    CombatPowerAbility Ability { get; }
    int AntiMagic { get; }
    int AntiPoison { get; }
    int PoisonRecover { get; }
    int HealthRecover { get; }
    int SpellRecover { get; }
    int AttackSpeed { get; }
    int SpellSpeed { get; }
    int HitPoint { get; }
    int SpeedPoint { get; }
    int Luck { get; }
    uint ParalysisRate { get; }
    uint MagicDragonParalysisRate { get; }
    uint FrozenRate { get; }
    uint CobwebWindingRate { get; }
    bool Revival { get; }
    bool MagicShield { get; }
    long CombatPower { get; set; }
}

/// <summary>Player-only custom variables referenced by the optional variable formula.</summary>
public interface ICombatPowerPlayer : ICombatPowerTarget
{
    int GetDValue(int index);
    int GetMValue(int index);
    int GetNValue(int index);
    int GetUValue(int index);
    int GetJValue(int index);
    int GetStringListIntegerValue(string key);
    int GetIntegerListValue(string key);
}

/// <summary>Configuration and the three job coefficient tables from the original globals.</summary>
public sealed class CombatPowerRuntime
{
    private readonly int[][] _jobValues =
    {
        new int[Enum.GetValues<CombatPowerAttribute>().Length],
        new int[Enum.GetValues<CombatPowerAttribute>().Length],
        new int[Enum.GetValues<CombatPowerAttribute>().Length]
    };

    public bool Enabled { get; set; }
    public bool VariableCalculationEnabled { get; set; }
    public CombatPowerVariableManager Variables { get; }

    public CombatPowerRuntime(CombatPowerVariableManager? variables = null) =>
        Variables = variables ?? new CombatPowerVariableManager();

    public int this[int jobIndex, CombatPowerAttribute attribute]
    {
        get => _jobValues[jobIndex][(int)attribute];
        set => _jobValues[jobIndex][(int)attribute] = value;
    }

    public void LoadDefaultConfig(ICombatPowerIniStore ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        if (!ini.Exists)
            return;
        foreach (var attribute in Enum.GetValues<CombatPowerAttribute>())
        {
            var ident = AttributeIdents[(int)attribute];
            for (var job = 0; job < 3; job++)
                this[job, attribute] = ini.ReadInteger("DefaultAttrib", $"{ident}_{job}", this[job, attribute]);
        }
    }

    public void SaveDefaultConfig(ICombatPowerIniStore ini)
    {
        ArgumentNullException.ThrowIfNull(ini);
        foreach (var attribute in Enum.GetValues<CombatPowerAttribute>())
        {
            var ident = AttributeIdents[(int)attribute];
            for (var job = 0; job < 3; job++)
                ini.WriteInteger("DefaultAttrib", $"{ident}_{job}", this[job, attribute]);
        }
        ini.Flush();
    }

    public void Recalculate(ICombatPowerTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!Enabled)
        {
            target.CombatPower = 0;
            return;
        }

        var coefficients = _jobValues[target.Job == 1 ? 1 : target.Job == 2 ? 2 : 0];
        var ability = target.Ability;
        long score = unchecked(
            RoundWin32ExtendedScale(ability.MaxHP, coefficients[(int)CombatPowerAttribute.MaxHP], 1000)
          + RoundWin32ExtendedScale(ability.MaxMP, coefficients[(int)CombatPowerAttribute.MaxMP], 1000)
          + DelphiIntegerProduct(ability.AC1, coefficients[(int)CombatPowerAttribute.AC1])
          + DelphiIntegerProduct(ability.AC2, coefficients[(int)CombatPowerAttribute.AC2])
          + DelphiIntegerProduct(ability.MAC1, coefficients[(int)CombatPowerAttribute.MAC1])
          + DelphiIntegerProduct(ability.MAC2, coefficients[(int)CombatPowerAttribute.MAC2])
          + DelphiIntegerProduct(ability.DC1, coefficients[(int)CombatPowerAttribute.DC1])
          + DelphiIntegerProduct(ability.DC2, coefficients[(int)CombatPowerAttribute.DC2])
          + DelphiIntegerProduct(ability.MC1, coefficients[(int)CombatPowerAttribute.MC1])
          + DelphiIntegerProduct(ability.MC2, coefficients[(int)CombatPowerAttribute.MC2])
          + DelphiIntegerProduct(ability.SC1, coefficients[(int)CombatPowerAttribute.SC1])
          + DelphiIntegerProduct(ability.SC2, coefficients[(int)CombatPowerAttribute.SC2])
          + DelphiIntegerProduct(target.AntiMagic, coefficients[(int)CombatPowerAttribute.AntiMagic])
          + DelphiIntegerProduct(target.AntiPoison, coefficients[(int)CombatPowerAttribute.AntiPoison])
          + DelphiIntegerProduct(target.PoisonRecover, coefficients[(int)CombatPowerAttribute.PoisonRecover])
          + DelphiIntegerProduct(target.HealthRecover, coefficients[(int)CombatPowerAttribute.HPRecover])
          + DelphiIntegerProduct(target.SpellRecover, coefficients[(int)CombatPowerAttribute.MPRecover])
          + DelphiIntegerProduct(target.AttackSpeed, coefficients[(int)CombatPowerAttribute.HitSpeed])
          + DelphiIntegerProduct(target.SpellSpeed, coefficients[(int)CombatPowerAttribute.SpellSpeed])
          + DelphiIntegerProduct(target.HitPoint, coefficients[(int)CombatPowerAttribute.HitPoint])
          + DelphiIntegerProduct(target.SpeedPoint, coefficients[(int)CombatPowerAttribute.SpeedPoint])
          + DelphiIntegerProduct(target.Luck, coefficients[(int)CombatPowerAttribute.LuckOrUnLuck])
          + (long)target.ParalysisRate * coefficients[(int)CombatPowerAttribute.ParalysisRate]
          + (long)target.MagicDragonParalysisRate * coefficients[(int)CombatPowerAttribute.MDParalysisRate]
          + (long)target.FrozenRate * coefficients[(int)CombatPowerAttribute.FrozenRate]
          + (long)target.CobwebWindingRate * coefficients[(int)CombatPowerAttribute.CobwebWindingRate]
          + (target.Revival ? coefficients[(int)CombatPowerAttribute.Revival] : 0L)
          + (target.MagicShield ? coefficients[(int)CombatPowerAttribute.MagicShield] : 0L));

        // NewValue[0..24] maps to the extended combat-power attributes in enum order.
        for (var offset = 0; offset < 25; offset++)
            score = unchecked(score + (long)ability.NewValue[offset] *
                coefficients[(int)CombatPowerAttribute.BlastHit + offset]);

        if (VariableCalculationEnabled && target.RaceServer == PlayObjectRace && target is ICombatPowerPlayer player)
            score = AddVariableContributions(score, player);

        target.CombatPower = score;
    }

    private long AddVariableContributions(long score, ICombatPowerPlayer player)
    {
        Variables.Lock();
        try
        {
            for (var index = 0; index < Variables.Count; index++)
            {
                var variable = Variables[index];
                if (variable.Name.Length == 0)
                    continue;

                var variableNumber = GetVariableNumber(variable.Name);
                var value = 0;
                if (variableNumber >= 0)
                {
                    switch (variableNumber)
                    {
                        // P, I, G, A, S, T and several other legacy variable families were
                        // intentionally commented out in the Delphi calculation itself.
                        case >= 1000 and <= 1999: value = player.GetDValue(variableNumber - 1000); break;
                        case >= 2000 and <= 2999: value = player.GetMValue(variableNumber - 2000); break;
                        case >= 3000 and <= 3999: value = player.GetNValue(variableNumber - 3000); break;
                        case >= 8000 and <= 8499: value = player.GetUValue(variableNumber - 8000); break;
                        case >= 9000 and <= 9499: value = player.GetJValue(variableNumber - 9000); break;
                    }
                }
                else if (variable.Name.Length > 2 && char.ToUpperInvariant(variable.Name[0]) == 'S' && variable.Name[1] == '$')
                {
                    value = player.GetStringListIntegerValue(variable.Name.ToUpperInvariant());
                }
                else if (variable.Name.Length > 2 && char.ToUpperInvariant(variable.Name[0]) == 'N' && variable.Name[1] == '$')
                {
                    value = player.GetIntegerListValue(variable.Name.ToUpperInvariant());
                }

                if (value == 0)
                    continue;
                var power = player.Job == 1 ? variable.Value1 : player.Job == 2 ? variable.Value2 : variable.Value0;
                if (power != 0)
                    score = unchecked(score + (long)value * power);
            }
        }
        finally { Variables.Unlock(); }
        return score;
    }

    /// <summary>Matches M2Share.GetValNameNo, including the N$/S$ custom-list distinction.</summary>
    public static int GetVariableNumber(string? name)
    {
        var text = (name ?? string.Empty).Trim();
        if (text.Length < 2)
            return -1;
        var prefix = char.ToUpperInvariant(text[0]);
        var suffix = text[1..];
        if ((prefix == 'N' || prefix == 'S') && suffix.StartsWith('$'))
            return -1;
        if (!TryParseDelphiInt32(suffix, out var number))
            return -1;
        return prefix switch
        {
            'P' when number is >= 0 and < 1000 => number,
            'D' when number is >= 0 and < 1000 => number + 1000,
            'M' when number is >= 0 and < 1000 => number + 2000,
            'N' when number is >= 0 and < 1000 => number + 3000,
            'I' when number is >= 0 and < 1000 => number + 4000,
            'G' when number is >= 0 and < 1000 => number + 5000,
            'A' when number is >= 0 and < 1000 => number + 6000,
            'S' when number is >= 0 and < 1000 => number + 7000,
            'U' when number is >= 0 and < 500 => number + 8000,
            'T' when number is >= 0 and < 500 => number + 8500,
            'J' when number is >= 0 and < 500 => number + 9000,
            'Z' when number is >= 0 and < 500 => number + 9500,
            _ => -1
        };
    }

    private static int DelphiIntegerProduct(int value, int coefficient)
        => unchecked(value * coefficient);

    private static long RoundWin32ExtendedScale(uint value, int coefficient, int denominator)
    {
        Binary80Value divided = Binary80Value.FromRational(value, denominator);
        return divided.Multiply(coefficient).RoundToInt64();
    }

    private static bool TryParseDelphiInt32(string value, out int result)
    {
        value = value.Trim();
        if (value.Length == 0)
        {
            result = 0;
            return false;
        }

        bool negative = false;
        if (value[0] is '+' or '-')
        {
            negative = value[0] == '-';
            value = value[1..];
            if (value.Length == 0)
            {
                result = 0;
                return false;
            }
        }

        if (value[0] == '$')
        {
            string digits = value[1..];
            if (digits.Length == 0 || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint raw) || (negative && raw > 0x80000000U))
            {
                result = 0;
                return false;
            }
            result = negative
                ? raw == 0x80000000U ? int.MinValue : -(int)raw
                : unchecked((int)raw);
            return true;
        }

        return int.TryParse((negative ? "-" : string.Empty) + value,
            NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out result);
    }

    // Win32 Delphi evaluates the active calculation in 80-bit Extended precision.
    // Preserve the divide and multiply as separate rounded operations before Round.
    private readonly record struct Binary80Value(bool Negative, ulong Significand, int Exponent)
    {
        public static Binary80Value FromRational(BigInteger numerator, BigInteger denominator)
        {
            if (numerator.IsZero) return new Binary80Value(false, 0, 0);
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
            if (Significand == 0 || integer == 0) return new Binary80Value(false, 0, 0);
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
            if (Significand == 0) return 0;
            BigInteger magnitude = Significand;
            if (Exponent >= 0)
                magnitude <<= Exponent;
            else
                magnitude = RoundPositiveRatioToEven(magnitude, BigInteger.One << -Exponent);
            BigInteger rounded = Negative ? -magnitude : magnitude;
            if (rounded < long.MinValue || rounded > long.MaxValue)
                throw new OverflowException("Combat power contribution exceeds Delphi Round's Int64 range.");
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

    // RC_PLAYOBJECT in Grobal2. The server adapter can override this value if its protocol enum differs.
    public const byte PlayObjectRace = 0;

    private static readonly string[] AttributeIdents =
    {
        "MaxHP", "MaxMP", "AC1", "AC2", "MAC1", "MAC2", "DC1", "DC2", "MC1", "MC2", "SC1", "SC2",
        "AntiMagic", "AntiPoison", "PoisonRecover", "HPRecover", "MPRecover", "HitSpeed", "SpellSpeed", "HitPoint", "SpeedPoint",
        "LuckOrUnLuck", "ParalysisRate", "MDParalysisRate", "FrozenRate", "CobwebWindingRate", "Revival", "MagicShield", "BlastHit",
        "DamageAdd", "DamageDec", "SpellDamageDec", "CloseDefense", "DamageRebound", "AddMonDropRate", "MaxHPAdd", "MaxMPAdd",
        "AngryValueTimAdd", "GroupDamageAdd", "AddHuamDropRate", "AddUndropRate", "UnParalysis", "UnMagicShield", "UnRevival", "UnPosion",
        "UnTamming", "UnFireCross", "UnFrozen", "UnCobwebWinding", "FatalBlowRate", "FatalBlowPower", "FatalBlowDefense", "UnBlastHit"
    };
}
