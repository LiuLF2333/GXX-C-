using System.Text.Json;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var assignments = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
var task = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(entry => entry.GetProperty("id").GetString() == "048");
var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    ["M2Engine\\Forms\\MonsterConfig.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\MonsterConfig.cs"],
    ["M2Engine\\Forms\\OnlineMsg.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\OnlineMsg.cs"],
    ["M2Engine\\Forms\\svMain.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\svMain.cs"],
    ["M2Engine\\Forms\\uFrmClientPlugManager.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\uFrmClientPlugManager.cs"],
    ["M2Engine\\Forms\\uFrmCombatPowerAddVar.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\uFrmCombatPowerAddVar.cs"]
};
var assigned = task.GetProperty("files").EnumerateArray().ToArray();
Check(assigned.Length == expected.Count, "manifest task 048 still has exactly five assigned source units");
foreach (var entry in assigned)
{
    string source = entry.GetProperty("source").GetString()!;
    string[] candidates = entry.GetProperty("stagedCandidates").EnumerateArray()
        .Select(candidate => candidate.GetString()!).ToArray();
    Check(expected.TryGetValue(source, out var paths) && candidates.SequenceEqual(paths),
        $"audit assignment source/candidate mapping is unchanged for {source}");
}

string delphiCombat = ReadDelphi("uFrmCombatPowerAddVar.pas");
string csharpCombat = ReadCandidate("uFrmCombatPowerAddVar.cs");
Check(delphiCombat.Contains("VarName := Trim(FrmCombatPowerAddVar.cbbVarName.Text)", StringComparison.Ordinal) &&
      delphiCombat.Contains("VarName := Trim(cbbVarName.Text)", StringComparison.Ordinal),
    "Delphi trims the selected name using SysUtils.Trim both when returning and validating it");
Check(csharpCombat.Contains("Wave8_037_CombatPowerVariableNamePolicy.TrimSysUtils(variableName)", StringComparison.Ordinal) &&
      csharpCombat.Contains("Wave8_037_CombatPowerVariableNamePolicy.TrimSysUtils(VariableName)", StringComparison.Ordinal) &&
      csharpCombat.Contains("new(Wave8_037_CombatPowerVariableNamePolicy.TrimSysUtils(VariableName)", StringComparison.Ordinal) &&
      csharpCombat.Contains("string baseName = Wave8_037_CombatPowerVariableNamePolicy.TrimSysUtils(selection.VariableName)", StringComparison.Ordinal),
    "combat-power selection and validation use the Delphi-compatible trim policy");
var leadingAscii = new CombatPowerAddVarSelection("\u001fD", false, 0, 1);
Check(leadingAscii.IsValid(out _) && CombatPowerAddVarSelection.IsSupportedVariableName("\u001fD"),
    "ASCII controls are trimmed before the supported-prefix check");
Check(!CombatPowerAddVarSelection.IsSupportedVariableName("\u00a0D"),
    "SysUtils.Trim does not discard NBSP before checking the variable prefix");
var nbspOnly = new CombatPowerAddVarSelection("\u00a0", false, 0, 1);
Check(!nbspOnly.IsValid(out string nbspError) && nbspError == "不支持的变量",
    "NBSP-only input follows the unsupported-variable branch, not the empty-name branch");
var trailingNbsp = new CombatPowerAddVarSelection("D\u00a0", false, 0, 1);
var variableHost = new VariableHost();
CombatPowerAddVarRules.Apply(trailingNbsp, variableHost);
Check(variableHost.Added.SequenceEqual(["D\u00a0"]),
    "valid names retain a trailing NBSP through the add action, as with the Delphi dialog result");
var controlsOnly = new CombatPowerAddVarSelection(" \t\r\n", false, 0, 1);
Check(!controlsOnly.IsValid(out string emptyError) && emptyError == "变量名不能为空",
    "ASCII control whitespace remains empty under Delphi Trim");

string delphiOnline = ReadDelphi("OnlineMsg.pas");
string csharpOnline = ReadCandidate("OnlineMsg.cs");
Check(delphiOnline.Contains("Length(Trim(Msg)) = 0", StringComparison.Ordinal) &&
      csharpOnline.Contains("Wave9_053_OnlineMessageTrimPolicy.HasContent(text)", StringComparison.Ordinal),
    "OnlineMsg blank-message handling retains the source-proven Delphi trim behavior");

string delphiPlugins = ReadDelphi("uFrmClientPlugManager.pas");
string csharpPlugins = ReadCandidate("uFrmClientPlugManager.cs");
Check(delphiPlugins.Contains("ExtractFilePath(Application.ExeName) + 'PlugClient'", StringComparison.Ordinal) &&
      delphiPlugins.Contains("g_PlugFileMD5ListTextCRC := BufferCrc", StringComparison.Ordinal) &&
      csharpPlugins.Contains("MD5.HashData(stream)", StringComparison.Ordinal) &&
      csharpPlugins.Contains("CheckUnit.BufferCrc(encoded, encoded.Length)", StringComparison.Ordinal),
    "the plug-in manifest candidate retains the source's directory, MD5, and encoded CRC stages");

string delphiMonster = ReadDelphi("MonsterConfig.pas");
string csharpMonster = ReadCandidate("MonsterConfig.cs");
Check(delphiMonster.Contains("ItemRule^.DropedCount > ItemRule^.LimitCount", StringComparison.Ordinal) &&
      csharpMonster.Contains("if (rule.DroppedCount > rule.LimitCount) rule.DroppedCount = rule.LimitCount", StringComparison.Ordinal),
    "the monster drop-rule edit slice retains the source's count clamp");

string delphiMain = ReadDelphi("svMain.pas");
string delphiMainDfm = ReadDelphi("svMain.dfm");
string csharpMain = ReadCandidate("svMain.cs");
Check(delphiMain.Contains("procedure TfrmMain.GateSocketClientConnect", StringComparison.Ordinal) &&
      csharpMain.Contains("GateSocketClientConnect(string remoteAddress)", StringComparison.Ordinal) &&
      csharpMain.Contains("_host.RejectGateConnection(remoteAddress)", StringComparison.Ordinal),
    "the server-main candidate contains the source-corresponding gate admission path");
Check(delphiMain.Contains("procedure TfrmMain.MENU_VIEW_LIST2Click", StringComparison.Ordinal) &&
      delphiMainDfm.Contains("Caption = #21015#34920#20449#24687#20108'(&T)'", StringComparison.Ordinal) &&
      delphiMainDfm.Contains("Caption = #21015#34920#20449#24687#19968'(&L)'", StringComparison.Ordinal) &&
      csharpMain.Contains("(\"列表信息一\", ServerMainCommand.ViewList)", StringComparison.Ordinal) &&
      csharpMain.Contains("(\"列表信息二\", ServerMainCommand.ViewSecondaryList)", StringComparison.Ordinal),
    "the secondary list view available in Delphi is exposed by the C# main menu");
Check(delphiMainDfm.Contains("object MENU_CONTROL_RELOAD_MAPMAGICEVENT: TMenuItem\r\n          Caption = ", StringComparison.Ordinal) &&
      delphiMainDfm.Contains("object MENU_CONTROL_RELOAD_MAPMAGICEVENT: TMenuItem\r\n          Caption = #22320#22270#39764#27861#20107#20214#35302#21457\r\n          Visible = False", StringComparison.Ordinal) &&
      !csharpMain.Contains("重新加载地图魔法事件", StringComparison.Ordinal),
    "the disabled Delphi map-magic reload item is not exposed as an active C# command");

foreach (var (timer, interval) in new[]
         {
             ("RunTimer", 1), ("CloseTimer", 100), ("StartTimer", 100),
             ("tmrShow", 100), ("tmrRun", 100), ("SaveVariableTimer", 30_000)
         })
    Check(ReadDfmTimerInterval(delphiMainDfm, timer) == interval,
        $"Delphi {timer} timer interval remains the source baseline");
Check(csharpMain.Contains("_showTimer = new() { Interval = 100 }", StringComparison.Ordinal) &&
      csharpMain.Contains("_startTimer = new() { Interval = 100 }", StringComparison.Ordinal) &&
      csharpMain.Contains("_runTimer = new() { Interval = 1 }", StringComparison.Ordinal) &&
      csharpMain.Contains("_saveVariableTimer = new() { Interval = 30_000 }", StringComparison.Ordinal) &&
      csharpMain.Contains("_closeTimer = new() { Interval = 100 }", StringComparison.Ordinal) &&
      csharpMain.Contains("_processTimer = new() { Interval = 100 }", StringComparison.Ordinal) &&
      csharpMain.Contains("_showTimer.Interval = 2_000", StringComparison.Ordinal),
    "C# main timers preserve Delphi intervals, including the maintenance timer's first-tick adjustment");

Console.WriteLine("Wave13 manifest task 048 source and candidate checks passed.");

static string ReadDelphi(string fileName) =>
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Delphi", fileName));

static string ReadCandidate(string fileName) =>
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Candidate", fileName));

static int ReadDfmTimerInterval(string dfm, string timerName)
{
    int start = dfm.IndexOf($"object {timerName}: T", StringComparison.Ordinal);
    if (start < 0) throw new InvalidOperationException($"Missing Delphi timer {timerName}");
    int end = dfm.IndexOf("\r\n  end", start, StringComparison.Ordinal);
    if (end < 0) throw new InvalidOperationException($"Missing Delphi timer end {timerName}");
    string timer = dfm[start..end];
    int intervalStart = timer.IndexOf("Interval = ", StringComparison.Ordinal);
    if (intervalStart < 0) throw new InvalidOperationException($"Missing Delphi timer interval {timerName}");
    intervalStart += "Interval = ".Length;
    int intervalEnd = timer.IndexOfAny(['\r', '\n'], intervalStart);
    return int.Parse(timer[intervalStart..intervalEnd]);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class VariableHost : ICombatPowerVariableHost
{
    public List<string> Added { get; } = [];
    public bool ContainsVariable(string variableName) => Added.Contains(variableName, StringComparer.Ordinal);
    public void AddVariable(string variableName) => Added.Add(variableName);
    public void FocusVariable(string variableName) { }
    public void ConfigurationChanged(bool isDefinitionChange) { }
}
