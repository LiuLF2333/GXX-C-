using System.Collections;
using System.Text.Json;
using GameOfGeeM2.CSharp.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var root = Path.Combine(AppContext.BaseDirectory, "audit-assignments.json");
using var document = JsonDocument.Parse(File.ReadAllText(root));
var task = document.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "045");
var expected = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["M2Engine\\Forms\\dlgReplaceText.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\dlgReplaceText.cs",
    ["M2Engine\\Forms\\dlgSearchText.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\dlgSearchText.cs",
    ["M2Engine\\Forms\\FSrvValue.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\FSrvValue.cs",
    ["M2Engine\\Forms\\fTxtEditor.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\fTxtEditor.cs",
    ["M2Engine\\Forms\\FunctionConfig.pas"] = "CSharpPort\\staged\\M2Engine\\Forms\\FunctionConfig.cs"
};
var files = task.GetProperty("files").EnumerateArray().ToArray();
Check(files.Length == expected.Count, "task 045 has exactly five assigned Pascal sources");
foreach (var file in files)
{
    var source = file.GetProperty("source").GetString()!;
    var candidates = file.GetProperty("stagedCandidates").EnumerateArray().Select(x => x.GetString()!).ToArray();
    Check(expected.TryGetValue(source, out var candidate) && candidates.Length == 1 && candidates[0] == candidate,
        $"task 045 mapping is exact for {source}");
    Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))), $"Pascal source is present for {source}");
}

var replacePas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dlgReplaceText.pas"));
var searchPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dlgSearchText.pas"));
var serverPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FSrvValue.pas"));
var editorPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fTxtEditor.pas"));
var configPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FunctionConfig.pas"));
Check(replacePas.Contains("if i >= 10 then", StringComparison.Ordinal) && replacePas.Contains("cbReplaceText.Items.IndexOf(s)", StringComparison.Ordinal), "Delphi replace dialog limits history and promotes exact matches");
Check(searchPas.Contains("rgSearchDirection.ItemIndex = 1", StringComparison.Ordinal) && searchPas.Contains("cbRegularExpression.Checked", StringComparison.Ordinal), "Delphi search dialog maps direction and regex state");
Check(serverPas.Contains("g_Config.nSendBlock := Max(10, ESendBlock.Value)", StringComparison.Ordinal) && serverPas.Contains("g_dwHumLimit := Min(150, EHum.Value)", StringComparison.Ordinal), "Delphi server settings enforce source limits");
Check(serverPas.Contains("Config.WriteBool('Setup', 'SendCompressDataToRunGate2'", StringComparison.Ordinal), "Delphi server settings persist compression toggle");
Check(editorPas.Contains("'EditorHisory.txt'", StringComparison.Ordinal) && editorPas.Contains("SameText(FCurrFile, THistory", StringComparison.Ordinal), "Delphi editor preserves history file name and duplicate promotion");
Check(editorPas.Contains("if gbSearchRegex then", StringComparison.Ordinal) && editorPas.Contains("ssoSelectedOnly", StringComparison.Ordinal), "Delphi editor applies regex and selection search options");
Check(configPas.Contains("Config.WriteBool('Setup', 'LockShop'", StringComparison.Ordinal) && configPas.Contains("boSendServerConfig := True", StringComparison.Ordinal), "Delphi function config marks server propagation for shop/stall changes");

var history = new ArrayList { "one", "two", "three" };
Check(TextSearchDialog.GetHistoryText(history) == "one\r\ntwo\r\nthree", "search history uses CRLF and preserves order");
TextSearchDialog.SetHistoryText(history, "a\r\nb\r\n");
Check(history.Count == 2 && (string)history[0]! == "a" && (string)history[1]! == "b", "search history ignores final delimiter");
TextSearchDialog.PromoteHistory(history, "a");
Check(history.Count == 2 && (string)history[0]! == "a" && (string)history[1]! == "b", "search history promotes exact duplicate once");
var replaceHistory = new ArrayList { "old", "new" };
TextReplaceDialog.PromoteHistory(replaceHistory, "new");
Check(replaceHistory.Count == 2 && (string)replaceHistory[0]! == "new" && (string)replaceHistory[1]! == "old", "replace history promotes exact duplicate");

var settings = new ServerValueSettings();
settings.RestoreDefaults();
Check(settings.HumLimit == 30 && settings.MonLimit == 10 && settings.ZenLimit == 5 && settings.SocLimit == 10 &&
      settings.DecLimit == 20 && settings.NpcLimit == 5 && settings.SendBlock == 4000 && settings.CheckBlock == 10000 &&
      settings.AvailableBlock == 8000 && settings.GateLoad == 0 && settings.MonGenRate == 10 &&
      settings.RegenMonstersTime == 200 && settings.ProcessMonstersTime == 250 && settings.ProcessMonsterInterval == 3 &&
      settings.IsOldClient && !settings.SendCompressDataToRunGate, "server settings restore Delphi defaults");

var editorSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fTxtEditor.pas"));
var editorCandidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fTxtEditor.cs"));
Check(editorCandidate.Contains("EditorHisory.txt", StringComparison.Ordinal) && editorCandidate.Contains("while (_history.Items.Count > 100)", StringComparison.Ordinal), "editor candidate keeps history persistence and bounded MRU");
Check(editorSource.Contains("gsSearchTextHistory := ''", StringComparison.Ordinal) && editorSource.Contains("gsReplaceTextHistory := ''", StringComparison.Ordinal), "Delphi resets search and replacement histories on file load");
Check(editorCandidate.Contains("_searchText = _searchTextHistory = _replaceText = _replaceTextHistory = \"\"", StringComparison.Ordinal), "editor clears both search histories on file load");
Check(TfrmTXTEditor.GetInitialSearchText("prior", true, "alpha beta", 1, 3) == "lph", "selected single-line text pre-fills search");
Check(TfrmTXTEditor.GetInitialSearchText("prior", true, "alpha beta", 2, 0) == "alpha", "caret word pre-fills search when there is no selection");
Check(TfrmTXTEditor.GetInitialSearchText("prior", true, "alpha\nbeta", 2, 4) == "alpha", "multiline selection falls back to caret word");
Check(TfrmTXTEditor.GetInitialSearchText("prior", false, "alpha beta", 1, 3) == "prior", "caret prefill can be disabled");
var recentSearch = new ArrayList { "old", "new" };
TextSearchDialog.PromoteHistory(recentSearch, "new");
Check(recentSearch.Count == 2 && (string)recentSearch[0]! == "new", "accepted search value is promoted in its MRU history");
var recentReplace = new ArrayList { "old", "new" };
TextReplaceDialog.PromoteHistory(recentReplace, "new");
Check(recentReplace.Count == 2 && (string)recentReplace[0]! == "new", "accepted replacement value is promoted in its MRU history");
Check(editorCandidate.Contains("Path.Combine(EnvirDirectory, \"MapQuest_def\")", StringComparison.Ordinal) && editorCandidate.Contains("Path.Combine(EnvirDirectory, \"Robot_def\")", StringComparison.Ordinal), "editor candidate preserves merchant script directories");
Check(editorCandidate.Contains("if (_searchWholeWords) pattern =", StringComparison.Ordinal) && editorCandidate.Contains("_searchSelectionOnly", StringComparison.Ordinal), "editor candidate applies whole-word and selection filters");

var configCandidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FunctionConfig.cs"));
Check(configCandidate.Contains("if (key is nameof(PasswordLockSettings.LockShop) or nameof(PasswordLockSettings.LockStall))", StringComparison.Ordinal), "function config candidate propagates shop and stall edits");
Check(configCandidate.Contains("WriteBool(\"Setup\", write.Key, write.Value)", StringComparison.Ordinal) && configCandidate.Contains("PasswordErrorCountLock", StringComparison.Ordinal), "function config candidate persists all password-lock settings");

var configHost = new ConfigHost(new PasswordLockSettings(
    PasswordLockSystem: true,
    LockGetBackItemAction: true,
    LockDealAction: true,
    LockDropAction: true,
    LockWalkAction: true,
    LockRunAction: true,
    LockHitAction: true,
    LockSpellAction: true,
    LockSendMsgAction: true,
    LockInObModeAction: true,
    LockUserItemAction: true,
    LockHumanLogin: true,
    LockChallenge: true,
    LockSummonHero: true,
    LockShop: true,
    LockStall: true));
using (var form = new FunctionConfigPasswordLockForm(configHost))
{
    form.PasswordChecks[nameof(PasswordLockSettings.PasswordLockSystem)].Checked = false;
    Check(!form.PasswordChecks[nameof(PasswordLockSettings.LockGetBackItemAction)].Checked &&
          !form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Checked &&
          !form.PasswordChecks[nameof(PasswordLockSettings.LockGetBackItemAction)].Enabled &&
          !form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Enabled,
        "disabling password lock clears and disables Delphi-dependent controls");

    form.PasswordChecks[nameof(PasswordLockSettings.PasswordLockSystem)].Checked = true;
    form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Checked = true;
    form.PasswordChecks[nameof(PasswordLockSettings.LockShop)].Checked = true;
    form.PasswordChecks[nameof(PasswordLockSettings.LockStall)].Checked = true;
    form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Checked = false;
    Check(!form.PasswordChecks[nameof(PasswordLockSettings.LockWalkAction)].Checked &&
          !form.PasswordChecks[nameof(PasswordLockSettings.LockRunAction)].Checked &&
          !form.PasswordChecks[nameof(PasswordLockSettings.LockDealAction)].Checked &&
          !form.PasswordChecks[nameof(PasswordLockSettings.LockDropAction)].Checked &&
          !form.PasswordChecks[nameof(PasswordLockSettings.LockShop)].Checked &&
          !form.PasswordChecks[nameof(PasswordLockSettings.LockStall)].Checked &&
          !form.PasswordChecks[nameof(PasswordLockSettings.LockShop)].Enabled,
        "disabling human login clears and disables subordinate controls");
    form.PasswordChecks[nameof(PasswordLockSettings.LockHumanLogin)].Checked = true;
    form.PasswordChecks[nameof(PasswordLockSettings.LockShop)].Checked = true;
    form.SavePasswordLockSettings();
    Check(configHost.ServerConfigSends == 1, "saving shop lock changes sends server configuration");
}

Console.WriteLine("Wave13 manifest task 045 checks passed.");

sealed class ConfigHost(PasswordLockSettings settings) : IFunctionConfigHost
{
    public int ServerConfigSends { get; private set; }
    public PasswordLockSettings LoadPasswordLockSettings() => settings;
    public void UpdatePasswordLockSettings(PasswordLockSettings value) => settings = value;
    public void WriteBool(string section, string key, bool value) { }
    public void WriteInteger(string section, string key, int value) { }
    public bool ConfirmDiscardChanges() => true;
    public void SendServerConfig() => ServerConfigSends++;
}
