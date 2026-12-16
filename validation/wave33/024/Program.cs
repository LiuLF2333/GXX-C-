using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCombatPowerUtils.pas"));
string shareSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
string commonSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));
Check(source.Contains("Round(SmartObject.m_WAbil.MaxHP / 1000 * JobValues[cpaMaxHP])", StringComparison.Ordinal),
    "Delphi active formula evaluates MaxHP division then coefficient multiplication before Round");
Check(source.Contains("SmartObject.m_WAbil.NewValue[24] * JobValues[cpaUnBlastHit]", StringComparison.Ordinal),
    "the last extended attribute is included in the Delphi formula");
Check(shareSource.Contains("function GetValNameNo(sText: string): Integer", StringComparison.Ordinal) &&
      shareSource.Contains("nValNo := StrToIntDef(sValNo, -1)", StringComparison.Ordinal),
    "the Delphi variable parser delegates suffix conversion to StrToIntDef");
Check(commonSource.Contains("MaxHP: LongWord", StringComparison.Ordinal) &&
      commonSource.Contains("MaxMP: LongWord", StringComparison.Ordinal) &&
      commonSource.Contains("NewValue: array [0 .. 30 - 1] of LongWord", StringComparison.Ordinal),
    "the Delphi ability uses unsigned 32-bit storage for MaxHP, MaxMP and NewValue");

Check(CombatPowerRuntime.GetVariableNumber("D$1") == 1001,
    "Delphi StrToIntDef hexadecimal suffix is recognized for numeric variable families");
Check(CombatPowerRuntime.GetVariableNumber("U$1F") == 8031,
    "hexadecimal private numeric variable suffix is recognized");
Check(CombatPowerRuntime.GetVariableNumber("N$1") == -1 &&
      CombatPowerRuntime.GetVariableNumber("S$1") == -1,
    "N$ and S$ retain the separate custom-list lookup path");
Check(CombatPowerRuntime.GetVariableNumber("D$FFFFFFFF") == -1 &&
      CombatPowerRuntime.GetVariableNumber("D-1") == -1,
    "out-of-range and negative family indices remain rejected");

Check(Calculate((runtime, _) => runtime[0, CombatPowerAttribute.MaxHP] = 1500,
        target => target.Ability.MaxHP = 1) == 1,
    "Win32 Extended intermediate division makes 1/1000*1500 round to one");
Check(Calculate((runtime, _) => runtime[0, CombatPowerAttribute.MaxHP] = 1500,
        target => target.Ability.MaxHP = 9) == 14,
    "Win32 Extended intermediate division makes 9/1000*1500 round to fourteen");
Check(Calculate((runtime, _) => runtime[0, CombatPowerAttribute.MaxHP] = 6500,
        target => target.Ability.MaxHP = 17) == 110,
    "Win32 Extended intermediate division makes 17/1000*6500 round to 110");
Check(Calculate((runtime, _) => runtime[0, CombatPowerAttribute.MaxHP] = -1500,
        target => target.Ability.MaxHP = 9) == -14,
    "negative Win32 Extended multiplication preserves the source result around a half boundary");
Check(Calculate((runtime, _) => runtime[0, CombatPowerAttribute.MaxMP] = 1500,
        target => target.Ability.MaxMP = 9) == 14,
    "MaxMP uses the same Extended intermediate path as MaxHP");
Check(Calculate((runtime, _) => runtime[0, CombatPowerAttribute.MaxHP] = 1000,
        target => target.Ability.MaxHP = uint.MaxValue) == uint.MaxValue,
    "MaxHP retains the source LongWord range through the formula");

Check(Calculate((runtime, _) => runtime[0, CombatPowerAttribute.AC1] = 50_000,
        target => target.Ability.AC1 = 50_000) == -1_794_967_296,
    "Integer attribute products wrap to 32 bits before addition to the Int64 total");
Check(Calculate((runtime, _) => runtime[0, CombatPowerAttribute.ParalysisRate] = -2,
        target => target.ParalysisRate = uint.MaxValue) == -8_589_934_590L,
    "LongWord rate and signed coefficient multiply in widened signed arithmetic");
Check(Calculate((runtime, _) => runtime[0, CombatPowerAttribute.BlastHit] = 2,
        target => target.Ability.NewValue[0] = uint.MaxValue) == 8_589_934_590L,
    "NewValue preserves its unsigned LongWord range");

var variableRuntime = new CombatPowerRuntime { Enabled = true, VariableCalculationEnabled = true };
variableRuntime.Variables.Add("D$1", 0, 5, 0, string.Empty);
var variableTarget = new Target { Job = 1 };
variableRuntime.Recalculate(variableTarget);
Check(variableTarget.CombatPower == 15,
    "combat-power calculation reads D$1 as a Delphi hexadecimal D-variable index");

Console.WriteLine("Wave33/024 combat-power Delphi parity checks passed.");

static long Calculate(Action<CombatPowerRuntime, Target> configure, Action<Target> prepare)
{
    var runtime = new CombatPowerRuntime { Enabled = true };
    var target = new Target();
    configure(runtime, target);
    prepare(target);
    runtime.Recalculate(target);
    return target.CombatPower;
}

sealed class Target : ICombatPowerPlayer
{
    public byte Job { get; init; }
    public byte RaceServer => CombatPowerRuntime.PlayObjectRace;
    public CombatPowerAbility Ability { get; } = new();
    public int AntiMagic { get; init; }
    public int AntiPoison { get; init; }
    public int PoisonRecover { get; init; }
    public int HealthRecover { get; init; }
    public int SpellRecover { get; init; }
    public int AttackSpeed { get; init; }
    public int SpellSpeed { get; init; }
    public int HitPoint { get; init; }
    public int SpeedPoint { get; init; }
    public int Luck { get; init; }
    public uint ParalysisRate { get; set; }
    public uint MagicDragonParalysisRate { get; init; }
    public uint FrozenRate { get; init; }
    public uint CobwebWindingRate { get; init; }
    public bool Revival { get; init; }
    public bool MagicShield { get; init; }
    public long CombatPower { get; set; }
    public int GetDValue(int index) => index == 1 ? 3 : 0;
    public int GetMValue(int index) => 0;
    public int GetNValue(int index) => 0;
    public int GetUValue(int index) => 0;
    public int GetJValue(int index) => 0;
    public int GetStringListIntegerValue(string key) => 0;
    public int GetIntegerListValue(string key) => 0;
}
