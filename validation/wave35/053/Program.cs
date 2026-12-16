using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string dropLimitSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ItemDropLimit.pas"));
string logSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmItemDropLog.pas"));
string iniSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "IniFilesEx.pas"));
Check(dropLimitSource.Contains("StrToIntDef(S2, 0)", StringComparison.Ordinal) &&
      logSource.Contains("StrToIntDef(S6, 0)", StringComparison.Ordinal) &&
      logSource.Contains("StrToIntDef(S7, 0)", StringComparison.Ordinal) &&
      iniSource.Contains("IntStr := '$' + Copy(IntStr, 3, Maxint)", StringComparison.Ordinal) &&
      iniSource.Contains("Result := StrToIntDef(IntStr, Default)", StringComparison.Ordinal),
    "Delphi source routes drop-limit and coordinate integers through StrToIntDef");

Check(ItemDropLogParser.ParseDelphiIntegerDefault("$FFFFFFFF") == -1, "$ hex retains Int32 bit pattern");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("0xFFFFFFFF") == -1, "0x hex is accepted");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("xFFFFFFFF") == -1, "x hex is accepted");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("XFFFFFFFF") == -1, "uppercase X hex is accepted");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("-0xFFFFFFFF") == 1, "signed hex uses unchecked Int32 negation");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("+$80000000") == int.MinValue, "positive hex high bit maps to Int32.MinValue");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("-$80000000") == int.MinValue, "negating Int32.MinValue preserves its bit pattern");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("  +12") == 12, "leading ASCII spaces are accepted");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("12 ") == 0, "trailing ASCII space is rejected");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("\t12") == 0, "leading tab is rejected by StrToIntDef");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("\v12") == 0, "leading control whitespace other than ASCII space is rejected");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("12\v") == 0, "trailing control whitespace is rejected");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("-2147483648") == int.MinValue, "decimal Int32.MinValue is accepted");
Check(ItemDropLogParser.ParseDelphiIntegerDefault("2147483648") == 0, "decimal overflow uses the fallback");

IReadOnlyList<DropItemLogData> parsedRows = ItemDropLogParser.ParseLines(
    ["2025-01-01 12:34:56 owner MobA MapA 12\v 0x10"], "MobA", CultureInfo.InvariantCulture);
Check(parsedRows.Count == 1 && parsedRows[0].X == 0 && parsedRows[0].Y == 16,
    "log token parsing preserves a non-delimiter control so StrToIntDef can reject it");

string root = Path.Combine(Path.GetTempPath(), "wave35-int-parse-" + Guid.NewGuid().ToString("N"));
try
{
    string row = string.Join('\t', "MapA", "  -0xFFFFFFFF", "$FFFFFFFF", "XFFFFFFFF",
        "20250101", "123456", "-XFFFFFFFF", "+0x2", " $80000000", "0.5");
    var runtime = new FakeRuntime(root, row);
    using var manager = new TDropLimitManager(runtime);
    manager.LoadConfig();
    TDropItemRule rule = manager[0]?[0] ?? throw new InvalidOperationException("Drop-limit rule was not loaded.");
    Check(rule.ClearInterval == 1 && rule.LimitCount == -1 && rule.DropedCount == -1 &&
          rule.DropInterval == 1 && rule.IntervalType == TDropIntervalType.Minute && rule.AllDropedCount == int.MinValue,
        "ItemDropLimit accepts Delphi signed hex prefixes with Win32 Int32 semantics");

    var invalidRuntime = new FakeRuntime(Path.Combine(root, "invalid"), "MapA\t12 \t1\t0\t20250101\t123456\t1\t0\t1\t0.5");
    using var invalidManager = new TDropLimitManager(invalidRuntime);
    invalidManager.LoadConfig();
    Check(invalidManager[0]?[0]?.ClearInterval == 0,
        "ItemDropLimit does not accept trailing whitespace that Delphi StrToIntDef rejects");

    var minimumRuntime = new FakeRuntime(Path.Combine(root, "minimum"), "MapA\t-2147483648\t1\t0\t20250101\t123456\t1\t0\t1\t0.5");
    using var minimumManager = new TDropLimitManager(minimumRuntime);
    minimumManager.LoadConfig();
    Check(minimumManager[0]?[0]?.ClearInterval == int.MinValue,
        "ItemDropLimit accepts decimal Int32.MinValue with its leading minus sign");

    var controlRuntime = new FakeRuntime(Path.Combine(root, "control"), "MapA\t\v12\t1\t0\t20250101\t123456\t1\t0\t1\t0.5");
    using var controlManager = new TDropLimitManager(controlRuntime);
    controlManager.LoadConfig();
    Check(controlManager[0]?[0]?.ClearInterval == 0,
        "ItemDropLimit does not treat non-space control characters as leading whitespace");
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
}

Console.WriteLine("Delphi integer parsing boundary checks passed.");

sealed class FakeRuntime(string root, string row) : IDropLimitRuntime
{
    public bool DropLimitEnabled => true;
    public string ConfigDirectory => Path.Combine(root, "config");
    public string LogDirectory => Path.Combine(root, "logs");
    public DateTime Now => new(2025, 1, 1);
    public Encoding LegacyEncoding => Encoding.UTF8;
    public IDropLimitIni OpenIni(string path) => new FakeIni(row);
    public void WriteLogError(string message) { }
}

sealed class FakeIni(string row) : IDropLimitIni
{
    public IReadOnlyList<string> ReadSections() => ["TestItem"];
    public string ReadString(string section, string key, string defaultValue = "") => key == "0" ? row : defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue = false) => defaultValue;
    public void WriteString(string section, string key, string value) { }
    public void WriteBoolean(string section, string key, bool value) { }
    public void ClearSection(string section) { }
    public void EraseSection(string section) { }
    public void UpdateFile() { }
    public void Dispose() { }
}
