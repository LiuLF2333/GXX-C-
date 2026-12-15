using System.Reflection;
using System.Text.Json;
using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.MirReturn;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Mirs;
using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var assignmentDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
var assignedFiles = assignmentDocument.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(task => task.GetProperty("id").GetString() == "012")
    .GetProperty("files").EnumerateArray().ToArray();
var expectedMappings = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["Client-HGE\\GameConfig\\MirReturn\\MirReturnConfigDlg.pas"] = "CSharpPort\\staged\\Client-HGE\\GameConfig\\MirReturnConfigDlg.cs",
    ["Client-HGE\\GameConfig\\Mirs\\MirsConfigDlg.pas"] = "CSharpPort\\staged\\Client-HGE\\GameConfig\\Mirs\\MirsConfigDlg.cs",
    ["Client-HGE\\GlobalString-加密前备份.pas"] = "",
    ["Client-HGE\\GlobalString.pas"] = "CSharpPort\\staged\\Client-HGE\\GlobalString.cs",
    ["Client-HGE\\GUI\\Mir\\HeroWindowsDlg.pas"] = "CSharpPort\\staged\\Client-HGE\\GUI\\Mir\\HeroWindowsDlg.cs"
};
Check(assignedFiles.Length == expectedMappings.Count, "manifest 012 includes its five sources");
foreach (var file in assignedFiles)
{
    var source = file.GetProperty("source").GetString()!;
    var candidates = file.GetProperty("stagedCandidates").EnumerateArray().Select(candidate => candidate.GetString()!).ToArray();
    Check(expectedMappings.TryGetValue(source, out var expectedCandidate), $"source is assigned to manifest 012: {source}");
    Check(candidates.Length == (expectedCandidate!.Length == 0 ? 0 : 1), $"candidate count matches for {source}");
    if (expectedCandidate.Length != 0)
    {
        Check(candidates[0] == expectedCandidate, $"candidate mapping is exact for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(source))), $"Pascal source is present for {source}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, Path.GetFileName(expectedCandidate))), $"C# candidate is present for {source}");
    }
}
Check(File.Exists(Path.Combine(AppContext.BaseDirectory, "GlobalString-加密前备份.pas")), "the no-candidate backup source is still included");

var mirReturnSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MirReturnConfigDlg.pas"));
var mirReturnPort = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MirReturnConfigDlg.cs"));
Check(mirReturnSource.Contains("SameText(Name, PlugScrollBoxBoss.Lines[I])", StringComparison.Ordinal) &&
      mirReturnSource.Contains("SameText(Name, PlugScrollBoxMons.Lines[I])", StringComparison.Ordinal),
    "MirReturn source checks boss and monster names case-insensitively");
Check(mirReturnPort.Contains("StringComparison.OrdinalIgnoreCase", StringComparison.Ordinal),
    "MirReturn port keeps the source duplicate-name comparison case-insensitive");
Check(mirReturnSource.Contains("g_sPlugUserName[I] := '{'", StringComparison.Ordinal) &&
      mirReturnSource.Contains("g_sPlugUserName[I] := '}'", StringComparison.Ordinal) &&
      mirReturnSource.Contains("Format(BOSSCONFIGFILE, [g_sPlugServerName, g_sPlugUserName])", StringComparison.Ordinal),
    "MirReturn source sanitizes user names and uses the server/user Boss filename");
Check(mirReturnPort.Contains("'/' => '{'", StringComparison.Ordinal) &&
      mirReturnPort.Contains("'\\\\' => '}'", StringComparison.Ordinal) &&
      mirReturnPort.Contains("{_serverName}.{_host.PluginUserName}.{suffix}", StringComparison.Ordinal),
    "MirReturn port maps invalid filename characters and includes server and user");
Check(mirReturnSource.Contains("PlugScrollBoxBoss.Lines.Text", StringComparison.Ordinal) &&
      mirReturnPort.Contains("string.Join(\"\\r\\n\", lines) + \"\\r\\n\"", StringComparison.Ordinal),
    "MirReturn list text preserves Delphi CRLF and trailing line break");

var mirsSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MirsConfigDlg.pas"));
var mirsPort = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MirsConfigDlg.cs"));
Check(mirsSource.Contains("g_Config.CheckHpPercents[g_Config.MedicaMode] := PlugEditCheckMPPercent.Value", StringComparison.Ordinal) &&
      mirsSource.Contains("procedure TMirsConfigDlg.DEditCheckMPPercentChange", StringComparison.Ordinal),
    "Mirs Pascal MP percentage event preserves the source's CheckHpPercents assignment");
Check(mirsPort.Contains("else Settings.CheckHpPercents[mode] = percent", StringComparison.Ordinal),
    "Mirs MP percentage setter matches the source event assignment");

var globalStringSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GlobalString.pas"));
var globalStringPort = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GlobalString.cs"));
Check(ParsePascalStrings(globalStringSource).Count == ParseCSharpStrings(globalStringPort).Count,
    "GlobalString has the same resource-string keys as the Pascal unit");
foreach (var (key, value) in ParsePascalStrings(globalStringSource))
    Check(ParseCSharpStrings(globalStringPort).TryGetValue(key, out var portValue) && value == portValue,
        $"GlobalString value matches Pascal for {key}");
Check(globalStringSource.Contains("SBTMemoryMoudleErr01 = ' '", StringComparison.Ordinal) &&
      globalStringPort.Contains("#else", StringComparison.OrdinalIgnoreCase),
    "GlobalString default build uses the non-test resource-string branch");

var heroSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HeroWindowsDlg.pas"));
var heroPort = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HeroWindowsDlg.cs"));
Check(heroSource.Contains("  inherited;", StringComparison.Ordinal) && heroSource.Contains("ClientVersion := cvHero;", StringComparison.Ordinal) &&
      heroSource.Contains("destructor THeroWindows.Destroy();", StringComparison.Ordinal) &&
      System.Text.RegularExpressions.Regex.IsMatch(heroSource,
          @"destructor THeroWindows\.Destroy\(\);\s*begin\s*inherited;", System.Text.RegularExpressions.RegexOptions.CultureInvariant),
    "Hero Pascal constructor sets version after inherited creation and delegates destruction");
Check(heroPort.Contains("_host.ConstructSerialWindows();", StringComparison.Ordinal) && heroPort.Contains("_host.ClientVersion = 2;", StringComparison.Ordinal) &&
      heroPort.Contains("_host.DestroySerialWindows();", StringComparison.Ordinal), "Hero C# specialization preserves inherited lifecycle order");

CheckMirReturnNameList();
CheckMirsMpPercentEvent();
CheckHeroWindowsLifecycle();
Console.WriteLine("Wave13 manifest 012 checks passed.");

static Dictionary<string, string> ParsePascalStrings(string source)
{
    var result = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(source,
                 @"(?m)^\s*(\w+)\s*=\s*'((?:''|[^'])*)'\s*;"))
        result[match.Groups[1].Value] = match.Groups[2].Value.Replace("''", "'", StringComparison.Ordinal);
    return result;
}

static Dictionary<string, string> ParseCSharpStrings(string source)
{
    var result = new Dictionary<string, string>(StringComparer.Ordinal);
    foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(source,
                 """(?m)^\s*public const string (\w+) = ("(?:\\.|[^"\\])*");"""))
        result[match.Groups[1].Value] = JsonSerializer.Deserialize<string>(match.Groups[2].Value)!;
    return result;
}

static void CheckMirReturnNameList()
{
    var host = new MirReturnHost { CurrentUserName = "a/b:c*d?e\"f<g>h|i\\j" };
    var lists = new MirReturnNameListSettings(host, "TestServer");
    Check(MirReturnNameListSettings.SanitizeUserName(host.CurrentUserName) == "a{b;c@d!e~f(g)h-i}j", "MirReturn username substitutions");
    Check(lists.GetBossFilePath().EndsWith("TestServer.a{b;c@d!e~f(g)h-i}j.Boss.set", StringComparison.Ordinal), "MirReturn user-specific boss path");
    Check(!lists.AddBoss() && host.Messages[^1] == "Boss名不能为空", "MirReturn rejects empty boss name");
    lists.SetBossEditText("  Dragon  ");
    Check(lists.AddBoss() && lists.BossNames.SequenceEqual(["Dragon"]), "MirReturn trims and adds boss name");
    Check(!lists.AddBoss() && host.Messages[^1] == "Boss名已存在，添加失败", "MirReturn rejects duplicate ignoring case");
    lists.SelectBoss(0);
    lists.SetBossEditText("Red Dragon");
    Check(lists.ModifyBoss() && lists.BossNames[0] == "Red Dragon", "MirReturn selected boss rename");
    lists.SetBossEditText("  ");
    Check(!lists.ModifyBoss() && host.Writes.Count == 2, "MirReturn rejects blank-name changes before writing");
    Check(lists.DeleteSelectedBoss() && lists.BossNames.Count == 0 && host.Writes[^1].Lines.Length == 0 && host.BossText == string.Empty,
        "MirReturn deletes selection and represents an empty Delphi string list");
    host.Files[lists.GetGJMonsterFilePath()] = ["Rat", "Boar"];
    lists.LoadGJMonsterList();
    Check(lists.GJMonsterNames.SequenceEqual(["Rat", "Boar"]) && lists.SelectedGJMonsterIndex == -1 && !lists.GJMonsterDeleteEnabled,
        "MirReturn loads monster file and clears selection controls");
    lists.SelectGJMonster(1);
    Check(lists.GJMonsterEditText == "Boar" && lists.GJMonsterModifyEnabled, "MirReturn selection copies monster name");
    lists.SetGJMonsterEditText("Rat");
    Check(!lists.ModifyGJMonster() && host.Messages[^1] == "怪物名已存在，修改失败", "MirReturn rejects duplicate monster rename");
    lists.SetGJMonsterEditText(" Wolf ");
    Check(lists.ModifyGJMonster() && host.GjMonsterText == "Rat\r\nWolf\r\n", "MirReturn persists full monster list as Delphi text");
}

static void CheckMirsMpPercentEvent()
{
    var dlg = new MirsConfigDlg(new MirsHost());
    dlg.SetCheckPercent(hp: true, mode: 2, percent: 35);
    dlg.SetCheckPercent(hp: false, mode: 2, percent: 77);
    Check(dlg.Settings.CheckHpPercents[2] == 77 && dlg.Settings.CheckMpPercents[2] == 0,
        "Mirs MP percentage event writes the HP array, matching the source handler");
    Check(dlg.Settings.CheckHpPercents[1] == 0, "Mirs percentage edit is isolated to selected mode");
}

static void CheckHeroWindowsLifecycle()
{
    var host = new HeroHost();
    var dialog = new HeroWindowsDialog(host);
    Check(host.Events.SequenceEqual(["construct"]) && host.ClientVersion == 2, "Hero form constructs its base before selecting cvHero");
    dialog.Dispose();
    dialog.Dispose();
    Check(host.Events.SequenceEqual(["construct", "destroy"]), "Hero form delegates destruction only once");
}

sealed class MirReturnHost : IMirReturnConfigHost
{
    public string ApplicationDirectory { get; } = Path.Combine(Path.GetTempPath(), "manifest012");
    public string CurrentUserName { get; set; } = string.Empty;
    public string PluginUserName { get; set; } = string.Empty;
    public bool IsInitialized { get; set; }
    public Dictionary<string, string[]> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<(string Path, string[] Lines)> Writes { get; } = [];
    public List<string> Messages { get; } = [];
    public string BossText { get; private set; } = string.Empty;
    public string GjMonsterText { get; private set; } = string.Empty;
    public void EnsureDirectory(string path) { }
    public bool FileExists(string path) => Files.ContainsKey(path);
    public IReadOnlyList<string> ReadLines(string path) => Files[path];
    public void WriteLines(string path, IReadOnlyList<string> lines) => Writes.Add((path, lines.ToArray()));
    public void SetBossListText(string text) => BossText = text;
    public void SetGJMonsterListText(string text) => GjMonsterText = text;
    public void ShowMessage(string text) => Messages.Add(text);
    public void RefConfig() { }
}

sealed class MirsHost : IMirsConfigHost
{
    public string ApplicationDirectory => string.Empty;
    public string ServerName => string.Empty;
    public string CharacterName => string.Empty;
    public string? CurrentCharacterName => null;
    public bool SoundEnabled { get; set; }
    public bool WindowVisible { get; set; }
    public uint TickCount => 0;
    public IMirsIniStore OpenIni(string path) => throw new NotSupportedException();
    public void InitializeUi(nint handle, byte screenMode, ClientGameVersion clientVersion, bool windowMode) { }
    public void LoadHelpFile() { }
    public void RefreshConfiguration(IReadOnlyDictionary<TConfigChecked, bool> flags, MirsSettings settings) { }
    public void ApplyBackgroundAudio(bool backgroundMusic, bool repeatBackgroundMusic) { }
    public void SendPluginConfig(int index) { }
    public void LoadItemFile() { }
    public void SaveItemFile() { }
    public void BackupItemFile() { }
    public IList<TShowItem> ShowItems { get; } = new List<TShowItem>();
    public IReadOnlyList<TShowItem> GetDefaultItems(TItemType itemType) => [];
    public bool ConfirmRestoreItemDefaults() => false;
    public void ShowItemHint(string itemName, int x, int y) { }
    public void ShowSoundConfigHint() { }
    public void ApplyClientConfig(MirsClientConfigData config, bool showHeroControls, IReadOnlyList<int> visibleTabIndexes) { }
    public void RunAutoItemCycle() { }
    public void LogError(string message) { }
}

sealed class HeroHost : IHeroWindowsHost
{
    public byte ClientVersion { get; set; }
    public List<string> Events { get; } = [];
    public void ConstructSerialWindows() => Events.Add("construct");
    public void DestroySerialWindows() => Events.Add("destroy");
}
