using GameOfGeeM2.CSharp.DBServer;
using System.Reflection;
using System.Text.RegularExpressions;

string dbSettingDfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Setting.dfm"));
string dbSettingPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Setting.pas"));
Match dbLevelSpin = Regex.Match(dbSettingDfm,
    @"object\s+EditCanDeleteHumanLowLevel:\s*TSpinEdit(?<body>.*?)(?=\r?\n\s*end)",
    RegexOptions.Singleline);
Assert(dbLevelSpin.Success &&
    Regex.IsMatch(dbLevelSpin.Groups["body"].Value, @"\bMinValue\s*=\s*0\b", RegexOptions.CultureInvariant) &&
    Regex.IsMatch(dbLevelSpin.Groups["body"].Value, @"\bMaxValue\s*=\s*0\b", RegexOptions.CultureInvariant),
    "DBServer deletion-level DFM uses unbounded zero/zero sentinel");
Assert(Regex.IsMatch(dbSettingPas,
    @"EditCanDeleteHumanLowLevel\.Value\s*:=\s*g_nCanDeleteHumanLowLevel", RegexOptions.CultureInvariant) &&
    Regex.IsMatch(dbSettingPas,
    @"g_nCanDeleteHumanLowLevel\s*:=\s*EditCanDeleteHumanLowLevel\.Value", RegexOptions.CultureInvariant),
    "DBServer controller passes signed spin Value directly in both directions");
foreach (string memoName in new[] { "MemoFilterNewHumanName", "MemoFilterRankingName" })
{
    Match memo = Regex.Match(dbSettingDfm,
        $@"object\s+{memoName}:\s*TMemo(?<body>.*?)(?=\r?\n\s*end)", RegexOptions.Singleline);
    Assert(memo.Success && Regex.IsMatch(memo.Groups["body"].Value, @"\bScrollBars\s*=\s*ssBoth\b", RegexOptions.CultureInvariant),
        $"{memoName} DFM has both scroll bars");
    Assert(!Regex.IsMatch(memo.Groups["body"].Value, @"\bWantTabs\s*=\s*True\b|\bWordWrap\s*=\s*False\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        $"{memoName} DFM retains VCL tab and word-wrap defaults");
}

var host = new FakeHost();
var controller = new DbSettingController(host);
var opened = controller.Open();
Assert(opened.CanCreateHuman && opened.CanDeleteHuman && opened.CanGetBackDeleteHuman, "default permissions");
Assert(opened.CanDeleteHumanLowLevel == 45 && opened.CreateChrNameCount == 20, "defaults");
Assert(opened.NewHumanNameFilterText == " " + Environment.NewLine + "\t", "new name filters");
Assert(opened.RankingNameFilterText == "GM" + Environment.NewLine + "管理", "ranking defaults");

opened.CreateChrNameCount = 0;
opened.CanDeleteHumanLowLevel = -10;
opened.CanCreateHuman = false;
opened.DenyChrName = true;
opened.NewHumanNameFilterText = "bad" + Environment.NewLine + "blocked" + Environment.NewLine;
opened.RankingNameFilterText = "admin";
controller.Save(opened);
Assert(host.Settings.CreateChrNameCount == 1, "create count lower bound");
Assert(host.Settings.CanDeleteHumanLowLevel == -10, "unbounded delete-level value preserves signed input");
Assert(!host.Settings.CanCreateHuman && host.Settings.DenyChrName, "global setting update");
Assert(host.NewHumanNameFilters.SequenceEqual(new[] { "bad", "blocked" }), "line text filters");
Assert(host.RankingNameFilters.SequenceEqual(new[] { "admin" }), "ranking filter update");
Assert(host.Ini.Values.Count == 11, "legacy INI keys count");
Assert(host.SavedFiles.Count == 2 && host.SavedFiles.Contains("FilterNewHumanNameString.txt"), "filter files persisted");

host.ThrowOnSave = true;
controller.Save(opened); // Both TStringList.SaveToFile exceptions are ignored by Delphi.
using (var form = new DbServerSettingForm(host))
{
    Assert(form.Controls.Count == 3 && form.ClientSize == new Size(737, 490), "DFM-sized WinForms form construction");
    var memos = Descendants(form).OfType<TextBox>().Where(control => control.Multiline).ToArray();
    Assert(memos.Length == 2 && memos.All(control => !control.AcceptsTab && control.WordWrap),
        "filter memos match Delphi WantTabs=False and WordWrap=True defaults");
    var deleteSpin = Descendants(form).OfType<NumericUpDown>()
        .Single(control => control.Minimum == int.MinValue && control.Maximum == int.MaxValue);
    Assert(deleteSpin.Value == -10, "form displays the signed unbounded delete-level value");
    deleteSpin.Value = int.MinValue;
    typeof(DbServerSettingForm).GetMethod("SaveValues", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(form, null);
    Assert(host.Settings.CanDeleteHumanLowLevel == int.MinValue,
        "production form and controller save the signed lower boundary");
    Assert((int)host.Ini.Values["Setup/CanDeleteHumanLowLevel"] == int.MinValue,
        "production controller writes the signed lower boundary to INI");
}
Console.WriteLine("DBServer Setting validation passed.");

static void Assert(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException("Failed: " + label);
}

static IEnumerable<Control> Descendants(Control parent)
{
    foreach (Control child in parent.Controls)
    {
        yield return child;
        foreach (Control descendant in Descendants(child)) yield return descendant;
    }
}

sealed class FakeHost : IDbSettingHost
{
    public DbServerSettingState Settings { get; } = new();
    public IList<string> NewHumanNameFilters { get; } = DbServerSettingState.DefaultNewHumanNameFilters();
    public IList<string> RankingNameFilters { get; } = DbServerSettingState.DefaultRankingNameFilters();
    public string ConfigurationFileName => @"C:\Dbsrc.ini";
    public string FilePathPrefix => @"C:\DB\";
    public FakeIni Ini { get; } = new();
    public List<string> SavedFiles { get; } = new();
    public bool ThrowOnSave { get; set; }

    public IDbSettingIniStore CreateIniStore(string configurationFileName) => Ini;
    public void SaveTextLines(string fileName, IReadOnlyList<string> lines)
    {
        if (ThrowOnSave) throw new IOException("read-only test store");
        SavedFiles.Add(Path.GetFileName(fileName));
    }
}

sealed class FakeIni : IDbSettingIniStore
{
    public Dictionary<string, object> Values { get; } = new();
    public void WriteBool(string section, string key, bool value) => Values[$"{section}/{key}"] = value;
    public void WriteInteger(string section, string key, int value) => Values[$"{section}/{key}"] = value;
    public void Dispose() { }
}
