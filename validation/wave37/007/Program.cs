using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string Evidence(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
string formula = Evidence("uCombatPowerUtils.pas");
string share = Evidence("M2Share.pas");
string baseObject = Evidence("ObjBase.pas");
string player = Evidence("ObjPlayer.pas");
string hero = Evidence("ObjHero.pas");
string npc = Evidence("NpcActionCmd.pas");
string settings = Evidence("uFrmCombatPowerSetting.pas");
string ability = Evidence("Grobal2.pas");

Check(formula.Contains("nVarValue, PowerValue: Integer", StringComparison.Ordinal) &&
      formula.Contains("I64: Int64", StringComparison.Ordinal) &&
      formula.Contains("I64 := I64 + nVarValue * PowerValue", StringComparison.Ordinal),
    "the Delphi variable term multiplies two Integer operands before adding to Int64");
Check(ability.Contains("NewValue: array [0 .. 30 - 1] of LongWord", StringComparison.Ordinal) &&
      ability.Contains("MaxHP: LongWord", StringComparison.Ordinal) &&
      ability.Contains("MaxMP: LongWord", StringComparison.Ordinal),
    "the ability's unsigned fields retain their Delphi LongWord storage");
Check(baseObject.Contains("m_nCombatPower: Int64", StringComparison.Ordinal) &&
      baseObject.Contains("m_dwParalysisRate: LongWord", StringComparison.Ordinal) &&
      baseObject.Contains("m_btAntiPoison: Byte", StringComparison.Ordinal),
    "the target's combat-power and selected field widths match the source declarations");
Check(formula.Contains("nVarValue := Player.m_DyVal[n01 - 1000]", StringComparison.Ordinal) &&
      formula.Contains("nVarValue := Player.m_nMval[n01 - 2000]", StringComparison.Ordinal) &&
      formula.Contains("nVarValue := Player.m_nInteger[n01 - 3000]", StringComparison.Ordinal) &&
      formula.Contains("nVarValue := Player.m_UVal[n01 - 8000]", StringComparison.Ordinal) &&
      formula.Contains("nVarValue := Player.m_JVal[n01 - 9000]", StringComparison.Ordinal),
    "the C# variable getters align with the active Delphi per-player branches");
Check(share.Contains("function GetValNameNo(sText: string): Integer", StringComparison.Ordinal) &&
      share.Contains("nValNo := StrToIntDef(sValNo, -1)", StringComparison.Ordinal),
    "the combat-power parser suffix follows the shared Delphi StrToIntDef implementation");
Check(baseObject.Contains("m_nCombatPower := 0", StringComparison.Ordinal) &&
      formula.Contains("if not g_Config.boOpenCombatPowerCalc", StringComparison.Ordinal),
    "disabled calculation resets the stored score to zero");
Check(player.Contains("RecalcPlayCombatPower(Self)", StringComparison.Ordinal) &&
      hero.Contains("RecalcPlayCombatPower(Self)", StringComparison.Ordinal) &&
      npc.Contains("RecalcPlayCombatPower(SmartObject)", StringComparison.Ordinal) &&
      settings.Contains("RecalcPlayCombatPower(PlayObject)", StringComparison.Ordinal),
    "the relevant Delphi player, hero, NPC, and settings callers are present");
Check(Evidence("Grobal2.pas").Contains("RC_PLAYOBJECT = 0", StringComparison.Ordinal),
    "the staged race gate uses the declared player race value");

Check(CombatPowerRuntime.GetVariableNumber("D$1") == 1001 &&
      CombatPowerRuntime.GetVariableNumber("U$1F") == 8031 &&
      CombatPowerRuntime.GetVariableNumber("D-$FFFFFFFF") == 1001 &&
      CombatPowerRuntime.GetVariableNumber("N$points") == -1 &&
      CombatPowerRuntime.GetVariableNumber("S$label") == -1,
    "Delphi variable-number parsing retains hexadecimal indices and custom-list sentinels");

var disabledTarget = new Target { CombatPower = 97 };
new CombatPowerRuntime().Recalculate(disabledTarget);
Check(disabledTarget.CombatPower == 0, "disabled calculation clears existing state");

var extendedRuntime = new CombatPowerRuntime { Enabled = true };
for (int index = 0; index < 25; index++)
    extendedRuntime[0, CombatPowerAttribute.BlastHit + index] = index + 1;
var extendedTarget = new Target();
for (int index = 0; index < 25; index++)
    extendedTarget.Ability.NewValue[index] = (uint)(index + 2);
extendedRuntime.Recalculate(extendedTarget);
long expectedExtended = Enumerable.Range(0, 25).Sum(index => (long)(index + 1) * (index + 2));
Check(extendedTarget.CombatPower == expectedExtended,
    "all 25 LongWord NewValue entries use the matching extended coefficient order");

var variableRuntime = new CombatPowerRuntime { Enabled = true, VariableCalculationEnabled = true };
variableRuntime.Variables.Add("D1", 0, 50_000, 0, string.Empty);
var variableTarget = new Target { Job = 1 };
variableTarget.DValues[1] = 50_000;
variableRuntime.Recalculate(variableTarget);
Check(variableTarget.CombatPower == -1_794_967_296L,
    "the two Integer variable operands wrap to 32 bits before widening into the Int64 score");

var customLists = new CombatPowerRuntime { Enabled = true, VariableCalculationEnabled = true };
customLists.Variables.Add("N$points", 2, 0, 0, string.Empty);
customLists.Variables.Add("S$label", 3, 0, 0, string.Empty);
customLists.Variables.Add("P1", 100, 0, 0, string.Empty);
customLists.Variables.Add("Z1", 100, 0, 0, string.Empty);
var customTarget = new Target();
customTarget.StringValues["S$LABEL"] = 7;
customTarget.IntegerValues["N$POINTS"] = 5;
customLists.Recalculate(customTarget);
Check(customTarget.CombatPower == 31,
    "N$/S$ custom lists contribute while commented P and unhandled Z branches stay inactive");

var nonPlayerRuntime = new CombatPowerRuntime { Enabled = true, VariableCalculationEnabled = true };
nonPlayerRuntime.Variables.Add("D1", 4, 4, 4, string.Empty);
var nonPlayerTarget = new Target { RaceServer = 1 };
nonPlayerTarget.DValues[1] = 9;
nonPlayerRuntime.Recalculate(nonPlayerTarget);
Check(nonPlayerTarget.CombatPower == 0, "variable terms are gated to RC_PLAYOBJECT");

var ini = new MemoryIniStore();
ini.Set("DefaultAttrib", "MaxHP_0", 123);
ini.Set("StaleVariable", "Value0", 10);
ini.Set("D2", "Value0", 1);
ini.Set("D2", "Value1", 2);
ini.Set("D2", "Value2", 3);
ini.Set("D2", "Desc", "fixture");
var configRuntime = new CombatPowerRuntime();
configRuntime.LoadDefaultConfig(ini);
configRuntime.Variables.LoadConfig(ini);
Check(configRuntime[0, CombatPowerAttribute.MaxHP] == 123 &&
      configRuntime.Variables.Count == 2 && configRuntime.Variables.GetValueRecord("D2")?.Value2 == 3,
    "default coefficients and custom sections load independently");
configRuntime.Variables.Remove("StaleVariable");
configRuntime.Variables.SaveConfig(ini);
Check(ini.HasSection("DefaultAttrib") && !ini.HasSection("StaleVariable") &&
      ini.ReadInteger("D2", "Value1", -1) == 2 && ini.FlushCount == 1,
    "variable save preserves DefaultAttrib, replaces custom sections, and flushes once");

Console.WriteLine("Wave37/007 combat-power formula, variable arithmetic, state, and source-boundary checks passed.");

sealed class Target : ICombatPowerPlayer
{
    public byte Job { get; set; }
    public byte RaceServer { get; set; } = CombatPowerRuntime.PlayObjectRace;
    public CombatPowerAbility Ability { get; } = new();
    public int AntiMagic { get; set; }
    public int AntiPoison { get; set; }
    public int PoisonRecover { get; set; }
    public int HealthRecover { get; set; }
    public int SpellRecover { get; set; }
    public int AttackSpeed { get; set; }
    public int SpellSpeed { get; set; }
    public int HitPoint { get; set; }
    public int SpeedPoint { get; set; }
    public int Luck { get; set; }
    public uint ParalysisRate { get; set; }
    public uint MagicDragonParalysisRate { get; set; }
    public uint FrozenRate { get; set; }
    public uint CobwebWindingRate { get; set; }
    public bool Revival { get; set; }
    public bool MagicShield { get; set; }
    public long CombatPower { get; set; }
    public Dictionary<int, int> DValues { get; } = new();
    public Dictionary<string, int> StringValues { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, int> IntegerValues { get; } = new(StringComparer.OrdinalIgnoreCase);
    public int GetDValue(int index) => DValues.GetValueOrDefault(index);
    public int GetMValue(int index) => 0;
    public int GetNValue(int index) => 0;
    public int GetUValue(int index) => 0;
    public int GetJValue(int index) => 0;
    public int GetStringListIntegerValue(string key) => StringValues.GetValueOrDefault(key);
    public int GetIntegerListValue(string key) => IntegerValues.GetValueOrDefault(key);
}

sealed class MemoryIniStore : ICombatPowerIniStore
{
    private readonly Dictionary<string, Dictionary<string, string>> _sections = new(StringComparer.OrdinalIgnoreCase);
    public bool Exists => true;
    public int FlushCount { get; private set; }
    public IEnumerable<string> GetSections() => _sections.Keys.ToArray();
    public int ReadInteger(string section, string key, int defaultValue) =>
        _sections.TryGetValue(section, out var values) && values.TryGetValue(key, out var value) && int.TryParse(value, out int parsed)
            ? parsed : defaultValue;
    public string ReadString(string section, string key, string defaultValue) =>
        _sections.TryGetValue(section, out var values) && values.TryGetValue(key, out var value) ? value : defaultValue;
    public void WriteInteger(string section, string key, int value) => Set(section, key, value);
    public void WriteString(string section, string key, string value) => Set(section, key, value);
    public void EraseSection(string section) => _sections.Remove(section);
    public void Flush() => FlushCount++;
    public void Set(string section, string key, int value) => Set(section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public void Set(string section, string key, string value)
    {
        if (!_sections.TryGetValue(section, out var values)) _sections.Add(section, values = new(StringComparer.OrdinalIgnoreCase));
        values[key] = value;
    }
    public bool HasSection(string section) => _sections.ContainsKey(section);
}
