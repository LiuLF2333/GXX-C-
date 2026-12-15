using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

ApplicationConfiguration.Initialize();
CheckManifest();
CheckGlobalVariableEditor();
CheckHeroMagicCondition();
CheckHeroMagicSettings();
CheckCustomNpcEditor();
CheckDummySettings();
Console.WriteLine("Wave13 manifest 050 behavior and coverage checks passed.");

static void CheckManifest()
{
    using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    var task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "050");
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["M2Engine\\Forms\\uFrmCustomNpc.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\uFrmCustomNpc.cs"],
        ["M2Engine\\Forms\\uFrmDummySetting.pas"] =
        [
            "CSharpPort\\staged\\M2Engine\\Forms\\uFrmDummySetting.cs",
            "CSharpPort\\staged\\M2Engine\\Forms\\_buildcheck\\uFrmDummySetting.cs"
        ],
        ["M2Engine\\Forms\\uFrmGlobalVarEdit.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\uFrmGlobalVarEdit.cs"],
        ["M2Engine\\Forms\\uFrmHeroMagicCondition.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\uFrmHeroMagicCondition.cs"],
        ["M2Engine\\Forms\\uFrmHeroMagicSetting.pas"] = ["CSharpPort\\staged\\M2Engine\\Forms\\uFrmHeroMagicSetting.cs"]
    };
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 050 assigns exactly five Delphi source units");
    foreach (var file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(candidate => candidate.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string[]? exact) && candidates.SequenceEqual(exact),
            $"task 050 candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))), $"Delphi source is present for {source}");
        foreach (string candidate in candidates)
            Check(File.Exists(RepoPath(candidate)), $"assigned staged candidate exists: {candidate}");
    }

    string primaryDummy = File.ReadAllText(RepoPath(expected["M2Engine\\Forms\\uFrmDummySetting.pas"][0]));
    string buildcheckDummy = File.ReadAllText(RepoPath(expected["M2Engine\\Forms\\uFrmDummySetting.pas"][1]));
    Check(primaryDummy == buildcheckDummy, "both assigned DummySetting candidate paths contain the same port");

    string sourceNpc = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmCustomNpc.pas"));
    string sourceDummy = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmDummySetting.pas"));
    string sourceVariables = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmGlobalVarEdit.pas"));
    string sourceCondition = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmHeroMagicCondition.pas"));
    string sourceMagic = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmHeroMagicSetting.pas"));
    Check(sourceNpc.Contains("(seNpcCalcPlayCount.Value + seNpcCalcEmptyCount.Value) * (I - 1)", StringComparison.Ordinal) &&
          sourceNpc.Contains("FCurrentNpcCustomConfig.DirActions[I - 1].Std_Count := seNpcCalcPlayCount.Value", StringComparison.Ordinal),
        "Pascal source fixes NPC frame-index calculation and play-count semantics");
    Check(sourceDummy.Contains("g_MapManager.FindMap(g_Config.sDummyHomeMap) = nil", StringComparison.Ordinal) &&
          sourceDummy.Contains("'DummyWarrorAttackTime'", StringComparison.Ordinal),
        "Pascal source validates dummy home maps and preserves legacy config key spelling");
    Check(sourceVariables.Contains("StrToIntDef(strngrdVar.Cells[1, I + 1], 0)", StringComparison.Ordinal) &&
          sourceVariables.Contains("btnSave.Enabled := True", StringComparison.Ordinal),
        "Pascal source defines global-variable integer fallback and clear dirty state");
    Check(sourceCondition.Contains("FCondition.HeroMPCheck.CompareType := THeroHPCompareType", StringComparison.Ordinal) &&
          sourceCondition.Contains("FCondition.boStraightLineCheck := chkStraightLineCheck.Checked", StringComparison.Ordinal),
        "Pascal source defines condition enum assignment and straight-line flag mapping");
    Check(sourceMagic.Contains("g_CustomHeroMagicMgr.SaveToFile", StringComparison.Ordinal) &&
          sourceMagic.Contains("NodeData.HeroMagic.IsChanged := True", StringComparison.Ordinal),
        "Pascal source defines hero-magic dirty tracking and save behavior");
}

static string RepoPath(string relative) => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../../", relative));

static void CheckGlobalVariableEditor()
{
    var host = new VariableHost { ConfirmResult = true };
    host.GlobalVal = [7, -2];
    host.GlobalAVal = ["alpha", "beta"];
    var session = new GlobalVarEditSession(0, host);
    Check(session.Title == "全局G变量编辑" && session.Rows[0].Name == "G0", "global G rows use source order and names");
    session.SetCell(1, 0, "$10");
    session.SetCell(1, 1, "not-an-integer");
    session.SaveValues();
    Check(host.GlobalVal.SequenceEqual([16, 0]) && !session.SaveEnabled,
        "global G save uses Delphi-compatible integer parsing and zero fallback");

    host.ConfirmResult = false;
    session.ClearValues();
    Check(host.GlobalVal.SequenceEqual([16, 0]) && session.SaveEnabled,
        "declining clear leaves values intact and still enables Save as Delphi does");
    session.RefreshValues();
    Check(!session.SaveEnabled && session.Rows[0].Value == "16", "refresh reloads live values and clears Save state");
    session.SetCell(2, 1, "memo");
    session.SaveDescriptions();
    Check(host.Descriptions.ContainsKey(("VarG", "1")) && !session.SaveDescriptionEnabled,
        "description save writes indexed VarG entries and clears its button state");

    host.ConfirmResult = true;
    var strings = new GlobalVarEditSession(1, host);
    strings.ClearValues();
    Check(host.GlobalAVal.All(string.IsNullOrEmpty) && strings.Rows.All(row => row.Value.Length == 0),
        "global A clear uses empty strings");
}

static void CheckHeroMagicCondition()
{
    var original = new UCustomHeroMagicUseCondition();
    original.HeroLevelCheck.Checked = true;
    original.HeroLevelCheck.CompareSymbol = CompareSymbol.GreaterOrEqual;
    original.HeroLevelCheck.CompareType = UCustomHeroLevelCompareType.FixedLevel;
    original.HeroLevelCheck.CompareValue = 33;
    original.HeroMpCheck.Checked = true;
    original.HeroMpCheck.CompareType = UCustomHeroHpCompareType.Percentage;
    original.HeroMpCheck.CompareValue = 70;
    original.TargetStatusCheck.UnPoisonDecreaseHealth = true;
    original.FriendCountCheck.Checked = true;
    original.FriendCountCheck.CheckRange = 5;
    original.FriendCountCheck.CheckValue = 2;

    using var form = new uFrmHeroMagicCondition(original);
    Check(form.Types["HeroLevel"].SelectedIndex == (int)UCustomHeroLevelCompareType.FixedLevel &&
          form.Values["HeroLevel"].Value == 33,
        "condition editor restores the fixed-level enum and input value");
    form.Checks["HeroLevel"].Checked = false;
    form.Symbols["HeroLevel"].SelectedIndex = (int)CompareSymbol.Less;
    form.Values["HeroLevel"].Value = 28;
    form.Checks["UnPoisonDecreaseHealth"].Checked = false;
    form.Values["FriendRange"].Value = 8;
    form.Values["FriendCount"].Value = 4;
    form.ApplyTo(original);
    Check(!original.HeroLevelCheck.Checked && original.HeroLevelCheck.CompareSymbol == CompareSymbol.Less &&
          original.HeroLevelCheck.CompareValue == 28, "condition editor applies compare fields to its target");
    Check(!original.TargetStatusCheck.UnPoisonDecreaseHealth && original.FriendCountCheck.CheckRange == 8 &&
          original.FriendCountCheck.CheckValue == 4 && original.HeroMpCheck.CompareValue == 70,
        "condition editor preserves unrelated fields while applying status and count edits");
}

static void CheckHeroMagicSettings()
{
    var iniHost = new MagicIniHost();
    var manager = new CustomHeroMagicManager(iniHost);
    var magic = manager.Add();
    magic.MagicId = 42;
    magic.MagicType = UCustomHeroMagicType.WarriorAttack;
    magic.IsCustomMagic = true;
    magic.Checked = true;
    magic.UseRate = 50;
    var host = new MagicSettingHost(manager);
    using var form = new uFrmHeroMagicSetting(host);
    var grid = form.MagicGrids[0];
    Check(grid.Rows.Count == 1 && grid.Rows[0].Cells[1].Value is int id && id == 42,
        "hero-skill setting loads catalog-backed custom magic rows");
    grid.Rows[0].Cells[0].Value = false;
    grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
    Check(!magic.Checked && magic.IsChanged, "checkbox edits update the manager object and mark it changed");
    InvokePrivate(form, "SaveClicked", null, EventArgs.Empty);
    Check(!magic.IsChanged && iniHost.IntegerWrites[("HeroMagic1", "MagicID")] == 42 &&
          iniHost.BooleanWrites[("HeroMagic1", "Checked")] == false,
        "hero-skill save persists the edited row and clears dirty state");
}

static void CheckCustomNpcEditor()
{
    var config = new CustomNpcEditorConfig(123);
    config.Actions[0].Enabled = false;
    var services = new NpcServices(config);
    using var form = new FrmCustomNpc(services);
    form.Open();
    Field<ListBox>(form, "_npcList").SelectedIndex = 0;
    form.SetAllActionFiles(NpcActionKind.Stand, effects: false, fileIndex: 3);
    form.SetAllActionTimes(NpcActionKind.Stand, 77);
    form.CalculateIndexes(NpcActionKind.Stand, effects: false, startIndex: 4,
        playCount: 3, emptyCount: 3, directionCount: 2);
    Check(config.Actions[0].StandIndex == 4 && config.Actions[1].StandIndex == 10 &&
          config.Actions[0].StandCount == 3 && config.Actions[1].StandCount == 3,
        "NPC batch index calculation uses start + (play + empty) * direction and sets count");
    Check(config.Actions.All(action => action.StandFile == 3 && action.StandTime == 77) &&
          config.Actions.All(action => action.ActionTime == 200),
        "NPC stand batch file/time edits cover all directions and leave action time untouched");
    InvokePrivate(form, "SaveNpcChanges");
    var record = services.Rebuilt.Single();
    Check(record.Appearance == 123 && record.EnabledDirectionCount == 7 &&
          record.Actions.Take(7).All(action => action.Enabled) && !record.Actions[^1].Enabled,
        "NPC save persists edits and moves disabled directions after enabled ones");
    Check(services.Saved.SequenceEqual([config]) && services.IntegerWrites[("Setup", "CustomNpcMoveTime")] == 200,
        "NPC save writes changed config and the setup move interval");
}

static void CheckDummySettings()
{
    var environment = new DummyEnvironment();
    environment.Config["nDummyLogonTime"] = 20;
    using var form = new DummySettingForm(environment);
    Field<TextBox>(form, "_homeMap").Text = " Home ";
    Field<NumericUpDown>(form, "_homeX").Value = 12;
    Field<NumericUpDown>(form, "_homeY").Value = 34;
    InvokePrivate(form, "SaveSettings");
    Check((string)environment.Config["sDummyHomeMap"] == "Home" &&
          (int)environment.Config["nDummyHomeX"] == 12 && (int)environment.Config["nDummyHomeY"] == 34,
        "dummy settings trim and validate the home map before saving coordinates");
    Check(environment.StringWrites[("Setup", "DummyHomeMap")] == "Home" &&
          environment.IntegerWrites.ContainsKey(("Setup", "DummyWarrorAttackTime")) &&
          environment.BooleanWrites.ContainsKey(("Setup", "DiableDummyRun")),
        "dummy settings persist source-compatible Setup keys and types");
    Check(environment.DummyNamesSaved == 1, "dummy settings save the dummy-name list");
}

static T Field<T>(object target, string name) where T : class =>
    (T)(target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target)
        ?? throw new InvalidOperationException($"Missing field {name}"));

static void InvokePrivate(object target, string name, params object?[]? arguments) =>
    (target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException($"Missing method {name}"))
    .Invoke(target, arguments ?? []);

sealed class VariableHost : IGlobalVarEditHost
{
    public int[] GlobalVal { get; set; } = [];
    public string[] GlobalAVal { get; set; } = [];
    public bool ConfirmResult { get; set; }
    public Dictionary<(string Section, string Key), string> Descriptions { get; } = [];
    public bool Confirm(string message, string title) => ConfirmResult;
    public string ReadDescription(string section, string key, string defaultValue) => Descriptions.GetValueOrDefault((section, key), defaultValue);
    public void WriteDescription(string section, string key, string value) => Descriptions[(section, key)] = value;
}

sealed class MagicIniHost : ICustomHeroMagicHost, IHeroMagicIniFile
{
    public Dictionary<(string Section, string Key), int> IntegerWrites { get; } = [];
    public Dictionary<(string Section, string Key), bool> BooleanWrites { get; } = [];
    public string EnvironmentDirectory => "test\\";
    public bool FileExists(string path) => false;
    public bool DirectoryExists(string path) => true;
    public void CreateDirectory(string path) { }
    public IHeroMagicIniFile OpenIni(string path) => this;
    public bool IsCustomMagic(int magicId) => true;
    public bool HasCustomHeroMagic(int magicId) => true;
    public bool HasStandardHeroMagic(int magicId) => true;
    public int ReadInteger(string section, string key, int defaultValue) => defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue) => defaultValue;
    public void WriteInteger(string section, string key, int value) => IntegerWrites[(section, key)] = value;
    public void WriteBoolean(string section, string key, bool value) => BooleanWrites[(section, key)] = value;
    public void Dispose() { }
}

sealed class MagicSettingHost(CustomHeroMagicManager manager) : IHeroMagicSettingHost
{
    public CustomHeroMagicManager MagicManager { get; } = manager;
    public IReadOnlyList<HeroMagicCatalogEntry> GetMagicCatalog() =>
        [new HeroMagicCatalogEntry(42, "Test Hero Magic", true, true, true)];
    public bool ShowConditionEditor(UCustomHeroMagicUseCondition conditionCopy) => false;
}

sealed class NpcServices(CustomNpcEditorConfig config) : ICustomNpcEditorServices
{
    public object NpcListSyncRoot { get; } = new();
    public IReadOnlyList<CustomNpcEditorConfig> CustomNpcs { get; } = [config];
    public IReadOnlyList<string> EffectImageNames { get; } = ["zero", "one", "two", "three"];
    public bool SendCustomNpcConfig { get; set; }
    public int CustomNpcMoveTime { get; set; } = 200;
    public string CustomNpcClientConfigFileName { get; set; } = string.Empty;
    public string ApplicationDirectory { get; } = AppContext.BaseDirectory;
    public bool MultiThreadRun => true;
    public List<CustomNpcEditorConfig> Saved { get; } = [];
    public List<NpcClientConfig> Rebuilt { get; } = [];
    public Dictionary<(string Section, string Key), int> IntegerWrites { get; } = [];
    public void WriteSetupBool(string key, bool value) { }
    public void WriteSetupInteger(string key, int value) => IntegerWrites[("Setup", key)] = value;
    public void WriteSetupString(string key, string value) { }
    public void SaveNpcToIni(CustomNpcEditorConfig value) => Saved.Add(value);
    public void RebuildCompressedNpcList(IReadOnlyList<NpcClientConfig> enabledDirectionsFirst) => Rebuilt.AddRange(enabledDirectionsFirst);
    public void SaveClientConfigs(IReadOnlyList<CustomNpcEditorConfig> configs, string fileName) { }
}

sealed class DummyEnvironment : IDummySettingsEnvironment
{
    public IDictionary<string, object> Config { get; } = new Dictionary<string, object>(StringComparer.Ordinal);
    public IList<string> DummyNames { get; } = new List<string>();
    public IList<string> DisabledMoveMaps { get; } = new List<string>();
    public IList<string> NoAttackMonsters { get; } = new List<string>();
    public IReadOnlyList<DummyMap> Maps { get; } = [new DummyMap("Home")];
    public IReadOnlyList<DummyMonster> Monsters { get; } = [];
    public object SyncRoot { get; } = new();
    public Dictionary<(string Section, string Key), bool> BooleanWrites { get; } = [];
    public Dictionary<(string Section, string Key), int> IntegerWrites { get; } = [];
    public Dictionary<(string Section, string Key), string> StringWrites { get; } = [];
    public int DummyNamesSaved { get; private set; }
    public bool MapExists(string mapName) => Maps.Any(map => map.Name == mapName);
    public bool IsCharacterOnline(string characterName) => false;
    public bool IsDummyLoginQueued(string characterName) => false;
    public void QueueDummyLogin(DummySpawn spawn) { }
    public void SaveDummyNameList() => DummyNamesSaved++;
    public void SaveDisabledMoveMaps() { }
    public void SaveNoAttackMonsters() { }
    public void WriteConfigBool(string section, string name, bool value) => BooleanWrites[(section, name)] = value;
    public void WriteConfigInteger(string section, string name, int value) => IntegerWrites[(section, name)] = value;
    public void WriteConfigString(string section, string name, string value) => StringWrites[(section, name)] = value;
}
