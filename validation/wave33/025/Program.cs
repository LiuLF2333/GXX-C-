using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uCustomMagicUtils.pas"));
string commonSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));
string iniSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "IniFilesEx.pas"));
Check(source.Contains("// MagicClientConfig.TargetStatus1_PlayTime := 100;", StringComparison.Ordinal),
    "Delphi leaves TargetStatus1_PlayTime unassigned in the constructor");
Check(source.Contains("// MagicClientConfig.TargetStatus2_PlayTime := 100;", StringComparison.Ordinal),
    "Delphi leaves TargetStatus2_PlayTime unassigned in the constructor");
Check(commonSource.Contains("// TargetStatus1_PlayTime: Word;", StringComparison.Ordinal) &&
      commonSource.Contains("// TargetStatus2_PlayTime: Word;", StringComparison.Ordinal),
    "the deprecated target-status play-time fields are absent from the client record");
Check(!commonSource.Contains("TargetStatus1_LightRange", StringComparison.Ordinal) &&
      !commonSource.Contains("TargetStatus2_LightRange", StringComparison.Ordinal) &&
      !source.Contains("TargetStatus1_LightRange", StringComparison.Ordinal) &&
      !source.Contains("TargetStatus2_LightRange", StringComparison.Ordinal),
    "Delphi has no target-status light-range fields or INI serialization");
Check(source.Contains("IniFile := TIniFileEx.Create(FileName);", StringComparison.Ordinal) &&
      iniSource.Contains("List.LoadFromFile(FileName);", StringComparison.Ordinal) &&
      iniSource.Contains("List.SaveToFile(FFileName);", StringComparison.Ordinal) &&
      iniSource.Contains("(S[1] <> ';')", StringComparison.Ordinal) &&
      iniSource.Contains("I := Strings.IndexOfName(Ident);", StringComparison.Ordinal),
    "custom-magic INI uses the Delphi list's default text-file encoding");

MagicIniDocument defaults = CustomMagicMetadata.CreateDefaults();
Check(defaults.GetInteger("ClientAttack0", "Self_PlayTime") == 100,
    "ordinary self effect keeps its 100ms default");
Check(defaults.GetInteger("ClientAttack0", "SelfKeep_PlayTime") == 0,
    "persistent self effect keeps its zero default");
Check(defaults.GetInteger("ClientAttack0", "Target_PlayTime") == 100,
    "target effect keeps its 100ms default");
Check(!defaults.Contains("ClientAttack0", "TargetStatus1_PlayTime") &&
      !defaults.Contains("ClientAttack0", "TargetStatus2_PlayTime") &&
      !defaults.Contains("ClientAttack0", "TargetStatus1_LightRange") &&
      !defaults.Contains("ClientAttack0", "TargetStatus2_LightRange"),
    "deprecated target-status play-time and light-range keys are absent from the Delphi defaults");
Check(defaults.GetInteger("ClientAttack0", "Self_LightRange", -1) == 0 &&
      defaults.GetInteger("ClientAttack0", "Target_LightRange", -1) == 0 &&
      defaults.GetInteger("ClientAttack0", "FastMove_LightRange", -1) == 0,
    "supported effect light-range defaults remain present");

Encoding legacyEncoding = CustomMagicMetadata.GetDefaultLegacyEncoding();
if (OperatingSystem.IsWindows())
    Check(legacyEncoding.CodePage == checked((int)GetACP()), "default custom-magic encoding matches Windows ACP");
else
    Check(legacyEncoding.CodePage == System.Globalization.CultureInfo.CurrentCulture.TextInfo.ANSICodePage,
        "default custom-magic encoding follows the current ANSI text code page");

string root = Path.Combine(Path.GetTempPath(), "wave33-custom-magic-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    string iniPath = Path.Combine(root, "legacy.ini");
    var ini = new MagicIniDocument();
    ini.SetString("ServerConfig", "HintText", "药水恢复体力");
    ini.Save(iniPath);
    byte[] expectedBytes = legacyEncoding.GetBytes("[ServerConfig]" + Environment.NewLine +
        "HintText=药水恢复体力" + Environment.NewLine);
    Check(File.ReadAllBytes(iniPath).SequenceEqual(expectedBytes),
        "default MagicIniDocument.Save writes text in the legacy code page without a BOM");
    Check(MagicIniDocument.Load(iniPath).GetString("ServerConfig", "HintText") == "药水恢复体力",
        "default MagicIniDocument.Load decodes the same legacy text");

    string duplicatePath = Path.Combine(root, "duplicates.ini");
    File.WriteAllText(duplicatePath,
        "[ServerConfig]" + Environment.NewLine +
        "#VendorKey=enabled" + Environment.NewLine +
        "Duplicate=first" + Environment.NewLine +
        "duplicate=second" + Environment.NewLine, legacyEncoding);
    MagicIniDocument duplicateIni = MagicIniDocument.Load(duplicatePath, legacyEncoding);
    Check(duplicateIni.GetString("serverconfig", "DUPLICATE") == "first",
        "duplicate INI key reads use Delphi's first matching entry");
    Check(duplicateIni.GetString("ServerConfig", "#VendorKey") == "enabled",
        "Delphi ignores semicolon comments and treats hash-prefixed lines as ordinary entries");
    duplicateIni.SetString("ServerConfig", "Duplicate", "edited");
    duplicateIni.Save(duplicatePath, legacyEncoding);
    string[] duplicateLines = File.ReadAllLines(duplicatePath, legacyEncoding);
    Check(duplicateLines.Contains("Duplicate=edited", StringComparer.OrdinalIgnoreCase) &&
          duplicateLines.Contains("duplicate=second", StringComparer.Ordinal),
        "editing a duplicated key updates the first entry and retains later entries");

    var config = new CustomMagicConfig("Potion", 1001, false, root);
    config.SetString("ServerConfig", "SucceedMsg", "药水已生效");
    config.SaveToIniFile();
    MagicIniDocument savedConfig = MagicIniDocument.Load(config.IniFilePath);
    Check(savedConfig.GetString("ServerConfig", "SucceedMsg") == "药水已生效",
        "CustomMagicConfig uses the same default legacy code page for save and load");
    Check(!savedConfig.Contains("ClientAttack0", "TargetStatus1_LightRange") &&
          !savedConfig.Contains("ClientAttack0", "TargetStatus2_LightRange") &&
          savedConfig.GetInteger("ClientAttack0", "Self_LightRange", -1) == 0 &&
          savedConfig.GetInteger("ClientAttack0", "Target_LightRange", -1) == 0,
        "serialized defaults omit unsupported target-status light ranges and retain supported effect ranges");
}
finally
{
    Directory.Delete(root, recursive: true);
}

Console.WriteLine("Wave33 custom-magic defaults and legacy encoding checks passed.");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
