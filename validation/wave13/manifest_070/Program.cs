using System.Text.Json;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.MakeGameLogin;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string workspace = FindWorkspaceRoot(AppContext.BaseDirectory);
string csharpPort = Path.Combine(workspace, "GameOfGeeM2", "CSharpPort");
ValidateManifestCoverage(workspace, csharpPort);
ValidateGuiEditSourceEvidence(workspace, csharpPort);
ValidatePluginRules(workspace, csharpPort);
ValidateRegistrationMetadata(workspace, csharpPort);
ValidateClientSettings(workspace, csharpPort);
ValidateMainMappingAnomaly(workspace, csharpPort);
Console.WriteLine("Wave13 manifest_070 Release checks passed; MakeGameLogin Main mapping is recorded as an unresolved source mismatch.");

static void ValidateManifestCoverage(string workspace, string csharpPort)
{
    string manifestPath = Path.Combine(csharpPort, "validation", "wave11", "audit-assignments.json");
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "070");

    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["MakeGameLogin\\DelphiSource\\GuiEdit.pas"] = ["CSharpPort\\staged\\MakeGameLogin\\GuiEdit.cs"],
        ["MakeGameLogin\\DelphiSource\\Main.pas"] = ["CSharpPort\\staged\\Client-HGE\\DxComponent\\Main.cs"],
        ["MakeGameLogin\\DelphiSource\\PlugClientConfig.pas"] = ["CSharpPort\\staged\\MakeGameLogin\\PlugClientConfig.cs"],
        ["MakeGameLogin\\DelphiSource\\RegisterClasses.pas"] = ["CSharpPort\\staged\\MakeGameLogin\\RegisterClasses.cs"],
        ["MakeGameLogin\\DelphiSource\\uFrmClientSetting.pas"] = ["CSharpPort\\staged\\MakeGameLogin\\uFrmClientSetting.cs"]
    };

    JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 070 has exactly five assigned sources");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string[]? expectedCandidates), $"task 070 source is expected: {source}");
        string[] actualCandidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(actualCandidates.SequenceEqual(expectedCandidates!), $"task 070 candidate mapping is exact for {source}");

        string sourcePath = Path.Combine(workspace, "GameOfGeeM2", source.Replace('\\', Path.DirectorySeparatorChar));
        Check(File.Exists(sourcePath), $"assigned Delphi source exists: {source}");
        foreach (string candidate in actualCandidates)
        {
            string candidatePath = Path.Combine(workspace, "GameOfGeeM2", candidate.Replace('\\', Path.DirectorySeparatorChar));
            Check(File.Exists(candidatePath), $"assigned C# candidate exists: {candidate}");
        }
    }
}

static void ValidateGuiEditSourceEvidence(string workspace, string csharpPort)
{
    string pascal = ReadSource(workspace, "MakeGameLogin\\DelphiSource\\GuiEdit.pas");
    string candidate = File.ReadAllText(Path.Combine(csharpPort, "staged", "MakeGameLogin", "GuiEdit.cs"));
    string[] normal = ["Mir", "MirConfigDlg", "StateWin"];
    string[] version205 = ["Mir205", "MirConfigDlg205", "StateWin205"];
    for (int index = 0; index < normal.Length; index++)
    {
        Check(pascal.Contains($"{index}: Result := '{normal[index]}'", StringComparison.Ordinal),
            $"Delphi UiName source maps default index {index}");
        Check(pascal.Contains($"{index}: Result := '{version205[index]}'", StringComparison.Ordinal),
            $"Delphi UiName source maps 205 index {index}");
        Check(GuiEditController.UiName(index, false) == normal[index], $"default UI name for index {index}");
        Check(GuiEditController.UiName(index, true) == version205[index], $"205 UI name for index {index}");
    }
    Check(GuiEditController.UiName(3, false) == string.Empty && GuiEditController.UiName(-1, true) == string.Empty,
        "unsupported names stay empty as in the Delphi source");
    Check(candidate.Contains("public static string UiName", StringComparison.Ordinal), "GuiEdit candidate exposes the recovered name mapping");

    (string Name, int StreamSlot)[] sequence = GuiEditController.GetUiFileSaveSequence().ToArray();
    Check(sequence.SequenceEqual(new[]
    {
        ("Mir", 0), ("MirConfigDlg", 1), ("StateWin", 2),
        ("Mir205", 3), ("MirConfigDlg205", 4), ("StateWin205", 5)
    }), "UI save order follows the six Delphi stream slots");
    Check(pascal.Contains("界面序号 + 3*版本标志", StringComparison.Ordinal), "Delphi source documents the 3-slot version offset");
}

static void ValidatePluginRules(string workspace, string csharpPort)
{
    string pascal = ReadSource(workspace, "MakeGameLogin\\DelphiSource\\PlugClientConfig.pas");
    string candidate = File.ReadAllText(Path.Combine(csharpPort, "staged", "MakeGameLogin", "PlugClientConfig.cs"));
    Check(pascal.Contains("Folder := ExtractFilePath(Application.ExeName) + '补丁文件夹\\Plugin'", StringComparison.Ordinal),
        "Delphi plugin folder is next to the executable");
    Check(pascal.Contains("FindFirst(AFolder + '*.dll'", StringComparison.Ordinal), "Delphi scans only dll wildcard matches");
    Check(pascal.Contains("((AAttr and faDirectory) <> faDirectory) and (AName <> '.') and (AName <> '..')", StringComparison.Ordinal),
        "Delphi excludes directories and dot entries");

    string exePath = Path.Combine(Path.GetTempPath(), "manifest070", "MakeGameLogin.exe");
    string expectedFolder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(exePath))!, "补丁文件夹", "Plugin");
    Check(PlugClientConfigRules.GetPluginFolder(exePath) == expectedFolder, "plugin path resolves beside the executable");
    Check(PlugClientConfigRules.PluginWildcard == "*.dll", "plugin enumeration wildcard");
    Check(PlugClientConfigRules.IsPluginDllEntry("one.dll", false), "regular plugin file is retained");
    Check(!PlugClientConfigRules.IsPluginDllEntry("folder.dll", true), "directory entries are excluded");
    Check(!PlugClientConfigRules.IsPluginDllEntry(".", false) && !PlugClientConfigRules.IsPluginDllEntry("..", false),
        "dot entries are excluded");
    Check(candidate.Contains("public static class PlugClientConfigRules", StringComparison.Ordinal), "candidate exposes source-backed plugin rules");
}

static void ValidateRegistrationMetadata(string workspace, string csharpPort)
{
    string pascal = ReadSource(workspace, "MakeGameLogin\\DelphiSource\\RegisterClasses.pas");
    string candidate = File.ReadAllText(Path.Combine(csharpPort, "staged", "MakeGameLogin", "RegisterClasses.cs"));
    string[] sourceNames = Regex.Matches(pascal, @"(?m)^\s*RegisterClass\((?<name>T\w+)\);")
        .Select(match => match.Groups["name"].Value).ToArray();
    string[] portNames = RegisterClasses.GetRequiredClassNames().ToArray();
    Check(sourceNames.Length == 57, "Delphi source has 57 active registrations");
    Check(portNames.SequenceEqual(sourceNames, StringComparer.Ordinal), "managed metadata preserves the ordered Delphi class names exactly");
    Check(RegisterClasses.RequiredClasses.Count == 57, "runtime metadata has 57 names");
    Check(RegisterClasses.Find("TRzPageControl")?.Group == RuntimeClassGroup.Raize, "Raize metadata group");
    Check(RegisterClasses.Find("TJvCaptionPanel")?.Group == RuntimeClassGroup.Jvcl, "JVCL metadata group");
    Check(RegisterClasses.Find("UnknownDelphiClass") is null, "unknown Delphi classes remain unknown");
    Check(candidate.Contains("These are names only", StringComparison.Ordinal) &&
          !candidate.Contains("RegisterClass(T", StringComparison.Ordinal),
        "candidate records names without fabricating third-party runtime controls or registrations");
}

static void ValidateClientSettings(string workspace, string csharpPort)
{
    string pascal = ReadSource(workspace, "MakeGameLogin\\DelphiSource\\uFrmClientSetting.pas");
    string dfm = ReadSource(workspace, "MakeGameLogin\\DelphiSource\\uFrmClientSetting.dfm");
    string candidate = File.ReadAllText(Path.Combine(csharpPort, "staged", "MakeGameLogin", "uFrmClientSetting.cs"));
    Check(ClientSettingGlobals.gWindowBiMaximize == false && ClientSettingGlobals.gShowHealthNotice &&
          ClientSettingGlobals.gShow1024 == false && ClientSettingGlobals.gShowOpenDoor && ClientSettingGlobals.gShowVersion &&
          ClientSettingGlobals.gShowLoadResProgress == false && ClientSettingGlobals.gShowProgressOnRun &&
          ClientSettingGlobals.gChangeSrceenBitCount == false && ClientSettingGlobals.gMaxClientCount == 9 &&
          ClientSettingGlobals.gWaitStart && ClientSettingGlobals.gEnableCtrlZ && ClientSettingGlobals.gPlayOldVerSound == false &&
          ClientSettingGlobals.gUpdateThreadCount == 6 && ClientSettingGlobals.gUpdateQueueCount == 1,
        "shared setting defaults match the recovered Delphi data initializers");

    string[] sourceSetupKeys = Regex.Matches(pascal,
            @"Ini\.(?:WriteBool|WriteInteger)\('Setup',\s*'(?<key>[^']+)'", RegexOptions.CultureInvariant)
        .Select(match => match.Groups["key"].Value).ToArray();
    string[] candidateSetupKeys = Regex.Matches(candidate,
            @"ini\.(?:WriteBool|WriteInteger)\(""Setup"",\s*""(?<key>[^""]+)""", RegexOptions.CultureInvariant)
        .Select(match => match.Groups["key"].Value).ToArray();
    Check(sourceSetupKeys.Length == 14 && candidateSetupKeys.SequenceEqual(sourceSetupKeys, StringComparer.Ordinal),
        "Config.ini Setup keys and write order match Delphi");
    Check(pascal.Contains("Ini.WriteInteger('GJUseItems', 'Count'", StringComparison.Ordinal) &&
          pascal.Contains("Ini.WriteInteger('BossList', 'Count'", StringComparison.Ordinal) &&
          candidate.Contains("SaveLines(ini, \"GJUseItems\"", StringComparison.Ordinal) &&
          candidate.Contains("SaveLines(ini, \"BossList\"", StringComparison.Ordinal),
        "both source-backed list sections are persisted");
    Check(candidate.Contains("public static bool ShowClientSettingDlg", StringComparison.Ordinal),
        "client settings dialog entry point is present");

    string okButton = Regex.Match(dfm, @"(?ms)^\s*object btnOK: TButton\s*$.*?^\s*end\s*$", RegexOptions.CultureInvariant).Value;
    string cancelButton = Regex.Match(dfm, @"(?ms)^\s*object btn1: TButton\s*$.*?^\s*end\s*$", RegexOptions.CultureInvariant).Value;
    Check(okButton.Length != 0 && !Regex.IsMatch(okButton, @"(?im)^\s*Default\s*=\s*True\s*$"),
        "Delphi client settings OK button is not the default Enter action");
    Check(cancelButton.Length != 0 && Regex.IsMatch(cancelButton, @"(?im)^\s*Cancel\s*=\s*True\s*$"),
        "Delphi client settings btn1 is the Esc cancel action");
    Check(!Regex.IsMatch(candidate, @"(?m)^\s*AcceptButton\s*=\s*btnOK\s*;"),
        "C# client settings form does not add an Enter-to-OK mapping");
    Check(Regex.IsMatch(candidate, @"(?m)^\s*CancelButton\s*=\s*btn1\s*;"),
        "C# client settings form preserves Delphi's Esc-to-cancel mapping");
}

static void ValidateMainMappingAnomaly(string workspace, string csharpPort)
{
    string pascal = ReadSource(workspace, "MakeGameLogin\\DelphiSource\\Main.pas");
    string candidatePath = Path.Combine(csharpPort, "staged", "Client-HGE", "DxComponent", "Main.cs");
    string candidate = File.ReadAllText(candidatePath);
    Check(Regex.IsMatch(pascal, @"\bTFrmMain\s*=\s*class\s*\(", RegexOptions.CultureInvariant),
        "MakeGameLogin Main source declares its TFrmMain form");
    Check(candidate.Contains("namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;", StringComparison.Ordinal) &&
          candidate.Contains("class GuiEditorControl", StringComparison.Ordinal) &&
          !Regex.IsMatch(candidate, @"\bTFrmMain\s*=\s*class\s*\(", RegexOptions.CultureInvariant),
        "manifest Main candidate is the separate Client-HGE GUI editor port, not a MakeGameLogin Main port");
}

static string ReadSource(string workspace, string relativePath) =>
    File.ReadAllText(Path.Combine(workspace, "GameOfGeeM2", relativePath.Replace('\\', Path.DirectorySeparatorChar)));

static string FindWorkspaceRoot(string start)
{
    for (DirectoryInfo? current = new(start); current is not null; current = current.Parent)
    {
        if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "CSharpPort", "validation", "wave11", "audit-assignments.json")) &&
            File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "MakeGameLogin", "DelphiSource", "GuiEdit.pas")))
            return current.FullName;
    }
    throw new DirectoryNotFoundException("Could not locate task 070's audit manifest and Delphi sources.");
}
