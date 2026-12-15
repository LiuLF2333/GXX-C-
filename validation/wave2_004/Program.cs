using GameOfGeeM2.CSharp.DBServer;
using System.Reflection;
using System.Windows.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var humans = RankingPresenter.BuildRows(RankingCategory.Humans,
[
    new RoleRankData("Alice", "", 99, 0),
    new RoleRankData("Bob", "", 88, 0)
]);
Check(humans.Count == 2 && humans[0] == new RankingRow("0", "Alice", null, "99"), "Human rank projection mismatch.");
var heroes = RankingPresenter.BuildRows(RankingCategory.HeroWarriors,
[
    new RoleRankData("Owner", "Hero", 120, 0)
]);
Check(heroes[0] == new RankingRow("0", "Hero", "Owner", "120"), "Hero rank projection mismatch.");
var masters = RankingPresenter.BuildRows(RankingCategory.Masters,
[
    new RoleRankData("Teacher", "", 0, 17)
]);
Check(masters[0] == new RankingRow("0", "Teacher", null, "17"), "Master count projection mismatch.");

var ini = new MemoryIni();
var setting = new RankingSettings
{
    AutoRefresh = false,
    RankingCount = 80,
    MinimumLevel = 10,
    MaximumLevel = 200,
    RefreshHour1 = 1,
    RefreshHour2 = 2,
    RefreshMinute1 = 3,
    RefreshMinute2 = 4,
    AutoRefreshType = 1
};
RankingSettingsPersistence.Save(ini, setting);
var roundTrip = RankingSettingsPersistence.Load(ini, new RankingSettings());
Check(roundTrip == setting, "Ranking setup values did not round-trip using Delphi INI keys.");
Check(ini.Writes.Count == 9 && ini.Writes.All(x => x.Section == "Setup"), "Expected all nine original Setup keys to be persisted.");

string rankingDfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Ranking.dfm"));
string rankingCs = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Ranking.cs"));
Check(rankingDfm.Split("OnClick = RadioButton1Click", StringSplitOptions.None).Length - 1 == 2,
    "Delphi DFM connects both refresh-type radio buttons to RadioButton1Click.");
Check(rankingCs.Contains("_daily.Click += UpdateAutoRefreshType", StringComparison.Ordinal)
    && rankingCs.Contains("_interval.Click += UpdateAutoRefreshType", StringComparison.Ordinal),
    "C# connects both refresh-type radio buttons to the shared handler.");

var rankingHost = new FakeRankingHost();
using (var form = new RankingForm(rankingHost))
{
    typeof(RankingForm).GetMethod("LoadSettings", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(form, null);
    var interval = (RadioButton)typeof(RankingForm).GetField("_interval", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(form)!;
    var save = (Button)typeof(RankingForm).GetField("_save", BindingFlags.Instance | BindingFlags.NonPublic)!
        .GetValue(form)!;
    interval.Checked = true;
    typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(interval, [EventArgs.Empty]);
    Check(rankingHost.Applied?.AutoRefreshType == 1 && save.Enabled,
        "clicking the interval radio applies type 1 and enables Save.");
}

Console.WriteLine("OK: all rank projections and nine Setup persistence fields verified.");

sealed class MemoryIni : IRankingIniStore
{
    private readonly Dictionary<(string Section, string Key), string> _values = new();
    public List<(string Section, string Key)> Writes { get; } = new();
    public bool ReadBool(string section, string key, bool defaultValue) =>
        _values.TryGetValue((section, key), out string? value) && bool.TryParse(value, out bool parsed) ? parsed : defaultValue;
    public int ReadInteger(string section, string key, int defaultValue) =>
        _values.TryGetValue((section, key), out string? value) && int.TryParse(value, out int parsed) ? parsed : defaultValue;
    public void WriteBool(string section, string key, bool value) { Writes.Add((section, key)); _values[(section, key)] = value.ToString(); }
    public void WriteInteger(string section, string key, int value) { Writes.Add((section, key)); _values[(section, key)] = value.ToString(); }
}

sealed class FakeRankingHost : IRankingHost
{
    public RankingSettings? Applied { get; private set; }
    public RankingSettings LoadRankingSettings() => new() { AutoRefreshType = 0 };
    public void ApplyRankingSettings(RankingSettings settings) => Applied = settings;
    public void SaveRankingSettings(RankingSettings settings) { }
    public bool IsRankingRefreshActive => false;
    public uint GetTickCount() => 0;
    public void SetAutoRefreshTick(uint tick) { }
    public void RefreshRankingEngine() { }
    public IReadOnlyList<RoleRankData> GetRankList(RankingCategory category) => [];
}
