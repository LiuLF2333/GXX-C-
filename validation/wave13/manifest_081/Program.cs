using System.Text.Json;
using GameOfGeeM2.CSharp.DBServer;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

CheckManifestAndSourceAnchors();
CheckIntervalRules();
CheckItemCooldownRules();
CheckPacketLoggingRules();
CheckMagicCooldownRules();
CheckMappedMainCandidateCompiles();

Console.WriteLine("Wave13 manifest task 081 Release checks passed");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckManifestAndSourceAnchors()
{
    string basePath = AppContext.BaseDirectory;
    using JsonDocument document = JsonDocument.Parse(File.ReadAllText(Path.Combine(basePath, "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "081");

    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["RunGate-NewIOCP2\\uFrmInterval.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\uFrmInterval.cs"],
        ["RunGate-NewIOCP2\\uFrmItemEatCD.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\uFrmItemEatCD.cs"],
        ["RunGate-NewIOCP2\\uFrmLogClientPacketSetting.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\uFrmLogClientPacketSetting.cs"],
        ["RunGate-NewIOCP2\\uFrmMagicCD.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\uFrmMagicCD.cs"],
        ["RunGate-NewIOCP2\\uFrmMain.pas"] = ["CSharpPort\\staged\\DBServer\\uFrmMain.cs"]
    };
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 081 has exactly five assigned Pascal sources");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
            .Select(value => value.GetString()!).ToArray();
        Check(expected.TryGetValue(source, out string[]? paths) && candidates.SequenceEqual(paths),
            $"task 081 preserves the exact candidate mapping for {source}");
        Check(File.Exists(Path.Combine(basePath, Path.GetFileName(source))), $"assigned Delphi source is present: {source}");
        Check(candidates.Length == 1 && File.Exists(CandidatePath(basePath, candidates[0])),
            $"assigned staged candidate is present: {source}");
    }

    string validation = Path.Combine(FindRepoRoot(basePath), "GameOfGeeM2", "CSharpPort", "validation");
    Check(!Directory.Exists(Path.Combine(validation, "wave12", "081")), "wave12 has no task 081 validator");

    string interval = Read("uFrmInterval.pas");
    Check(interval.Contains("g_wActionSpeedIntervals[FActionMode][I] := Value", StringComparison.Ordinal) &&
          interval.Contains("IniFile.WriteInteger('Intervals'", StringComparison.Ordinal) &&
          interval.Contains("seSpeed0.Value - seIncSpeedDecTime.Value *", StringComparison.Ordinal),
        "interval checks are anchored to Delphi mutation, persistence, and batch formula");

    string itemEat = Read("uFrmItemEatCD.pas");
    Check(itemEat.Contains("g_EatItemCDConfig.Hum[0].NormalHP := seHumNormalHP0.Value", StringComparison.Ordinal) &&
          itemEat.Contains("g_EatItemCDConfig.Hero[2].Other := seHeroOther2.Value", StringComparison.Ordinal) &&
          itemEat.Contains("IniFile.WriteInteger('HeroItemEatCD'", StringComparison.Ordinal),
        "item cooldown checks are anchored to both populations and INI writes");

    string packet = Read("uFrmLogClientPacketSetting.pas");
    Check(packet.Contains("if chkLogShop.Checked then LogClientPacketType := LogClientPacketType or CPT_SHOP", StringComparison.Ordinal) &&
          packet.Contains("g_LogClientPacketUser.Lock", StringComparison.Ordinal) &&
          packet.Contains("IniFile.WriteInteger(GateClass, 'LogClientPacketType'", StringComparison.Ordinal),
        "packet logging checks are anchored to the Delphi flag, lock, and persistence sequence");

    string magic = Read("uFrmMagicCD.pas");
    Check(magic.Contains("not SameText(MagicDescr, '英雄')", StringComparison.Ordinal) &&
          magic.Contains("not SameText(MagicDescr, '静之')", StringComparison.Ordinal) &&
          magic.Contains("not SameText(MagicDescr, '怒之')", StringComparison.Ordinal) &&
          magic.Contains("Result := FrmMagicCD.ShowModal = mrOK", StringComparison.Ordinal),
        "magic cooldown checks are anchored to source row filtering and modal result");

    string runGateMain = Read("uFrmMain.pas");
    string mappedCandidate = File.ReadAllText(Path.Combine(basePath, "candidates", "DBServer-uFrmMain.cs"));
    Check(runGateMain.Contains("TFrmMain = class(TForm)", StringComparison.Ordinal) &&
          mappedCandidate.Contains("namespace GameOfGeeM2.CSharp.DBServer;", StringComparison.Ordinal) &&
          mappedCandidate.Contains("public sealed partial class DbServerMainForm : Form", StringComparison.Ordinal),
        "task 081's final source/candidate mapping is retained and its distinct form identities are visible");
}

static void CheckIntervalRules()
{
    var host = new IntervalHost();
    var editor = new SpeedIntervalEditor(IntervalActionMode.Hit, host);
    Check(editor.CreateRows().Count == 401 && editor.CreateRows()[200].SpeedLabel == "+0",
        "speed interval rows cover -200 through +200");
    Check(SpeedIntervalEditor.TryCreateBatch(100, 3, out int[] batch) &&
          batch[0] == 700 && batch[200] == 100 && batch[400] == 5,
        "batch interval formula and five millisecond floor");

    string?[] values = Enumerable.Repeat<string?>("250", 401).ToArray();
    values[0] = "70000";
    Check(editor.TryApply(values, out int invalidIndex) && invalidIndex == -1 &&
          host.Intervals[0] == unchecked((ushort)70000) && host.Saved.Count == 401,
        "positive interval values persist as Delphi Word values");
}

static void CheckItemCooldownRules()
{
    var configuration = new ItemEatCooldownConfiguration();
    ItemEatCooldownTimes human = default;
    ItemEatCooldownRules.SetValue(ref human, 6, uint.MaxValue);
    Check(ItemEatCooldownRules.GetValue(human, 6) == uint.MaxValue &&
          ItemEatCooldownRules.AsDelphiIniInteger(uint.MaxValue) == -1,
        "cooldown fields preserve unsigned storage and signed Delphi INI bit patterns");
    configuration.Human[0] = human;
    ItemEatCooldownConfiguration copy = configuration.Clone();
    copy.Human[0].Other = 0;
    Check(configuration.Human[0].Other == uint.MaxValue, "cooldown configuration clone is independent");
}

static void CheckPacketLoggingRules()
{
    int flags = LogClientPacketSettingsRules.ComposePacketType(true, false, true, false, true, false, true);
    Check(flags == (LogClientPacketSettingsRules.Move | LogClientPacketSettingsRules.Spell |
                    LogClientPacketSettingsRules.Team | LogClientPacketSettingsRules.Shop),
        "packet categories compose the source flag mask");
    Check(LogClientPacketSettingsRules.ValidateUserName("  Alice  ", ["Bob"]) == string.Empty &&
          LogClientPacketSettingsRules.ValidateUserName(" Alice ", ["alice"]) == "人物名称已经在列表中存在" &&
          LogClientPacketSettingsRules.ValidateUserName(" \t ", Array.Empty<string>()) == "人物名称不能为空",
        "packet user names use source-compatible trim, empty, and duplicate rules");
}

static void CheckMagicCooldownRules()
{
    MagicCooldownRow[] cooldowns = [new(1, "", 1250), new(8, "", 700)];
    MagicDatabaseRow[] database =
    [
        new(0, "普通", "无效"), new(1, "普通", "火球"), new(1, "普通", "重复"),
        new(2, "英雄", "过滤英雄"), new(3, "静之", "过滤静之"), new(4, "怒之", "过滤怒之"),
        new(5, "普通", "冰咆哮")
    ];
    IReadOnlyList<MagicCooldownRow> rows = MagicCooldownRules.BuildRows(database, cooldowns);
    Check(rows.SequenceEqual([new MagicCooldownRow(1, "火球", 1250), new MagicCooldownRow(5, "冰咆哮", 0)]),
        "magic database rows filter, deduplicate, and preserve configured cooldowns");
    Check(MagicCooldownRules.FindFirst(rows, "球") == 0 && MagicCooldownRules.FindNext(rows, "火", 0) == -1 &&
          MagicCooldownRules.ForSave(rows).SequenceEqual(rows),
        "magic search is case-sensitive/non-wrapping and save order is stable");
}

static void CheckMappedMainCandidateCompiles()
{
    Check(typeof(DbServerMainForm).FullName == "GameOfGeeM2.CSharp.DBServer.DbServerMainForm",
        "the task's mapped main-form candidate is compiled");
}

static string Read(string fileName) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName));

static string CandidatePath(string basePath, string manifestPath)
{
    string normalized = manifestPath.Replace('\\', Path.DirectorySeparatorChar);
    return Path.Combine(FindRepoRoot(basePath), "GameOfGeeM2", normalized);
}

static string FindRepoRoot(string start)
{
    DirectoryInfo? current = new(start);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "RunGate-NewIOCP2", "uFrmInterval.pas")))
            return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate the GameOfGeeM2 source tree.");
}

sealed class IntervalHost : IIntervalSettingsHost
{
    public ushort[] Intervals { get; } = new ushort[SpeedIntervalEditor.IntervalCount];
    public List<(int Speed, ushort Interval)> Saved { get; } = [];
    public ushort[] ReadIntervals(IntervalActionMode mode) => (ushort[])Intervals.Clone();
    public void SetInterval(IntervalActionMode mode, int index, ushort value) => Intervals[index] = value;
    public bool ReadSendToClient(IntervalActionMode mode) => false;
    public void SetSendToClient(IntervalActionMode mode, bool enabled) { }
    public void SaveIntervalFile(string fileName, IReadOnlyList<(int Speed, ushort Interval)> values) => Saved.AddRange(values);
    public void SaveSendToClientSetting(string section, bool enabled) { }
    public void RebuildSendToClientSpeedIntervalsText() { }
    public void ShowError(string message) => throw new InvalidOperationException("Unexpected interval error: " + message);
}
