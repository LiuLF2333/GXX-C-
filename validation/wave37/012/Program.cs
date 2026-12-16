using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GroupItems.pas"));
var shared = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));
var m2Share = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
Check(shared.Contains("MAX_USE_ITEM_COUNT = 30", StringComparison.Ordinal), "source worn-item capacity is 30");
Check(shared.Contains("THumanJewelryBoxItems = array [0 .. 5]", StringComparison.Ordinal), "source jewelry capacity is 6");
Check(shared.Contains("THumanGodBlessItems = array [0 .. 11]", StringComparison.Ordinal), "source blessing capacity is 12");
Check(source.Contains("UseItems: THumanUseItems", StringComparison.Ordinal) &&
      source.Contains("JewelryBoxItems: THumanJewelryBoxItems", StringComparison.Ordinal) &&
      source.Contains("GodBlessItems: THumanGodBlessItems", StringComparison.Ordinal), "source Get uses fixed arrays");
Check(source.Contains("ExtractStrings(['|'], [], PChar(Trim(sBooleans)), TempList)", StringComparison.Ordinal) &&
      source.Contains("GroupItem.FLD_FLAG[II] := TempList.Strings[II] = '1'", StringComparison.Ordinal),
    "source trims the complete flag field and compares each token exactly");
Check(m2Share.Contains("SC := Trim(sList.Strings[i])", StringComparison.Ordinal),
    "source trims loaded item names individually through TrimStringList");

var root = Path.Combine(Path.GetTempPath(), "wave37-012-groups-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    string zeros = string.Join('|', Enumerable.Repeat("0", 40));
    File.WriteAllText(Path.Combine(root, "GroupItemList.txt"),
        "1\t1\tFlags\tTarget\t1| 1|1 |0\t" + zeros + "\t" + zeros + "\tHint\r\n", Encoding.UTF8);
    var loaded = new GroupItems(new Host(root));
    loaded.LoadFromFile();
    Check(loaded.Count == 1 && loaded[0].Flags[0] && !loaded[0].Flags[1] && !loaded[0].Flags[2] && !loaded[0].Flags[3],
        "flag tokens are compared exactly after trimming only the whole field, as in Delphi");
}
finally
{
    Directory.Delete(root, recursive: true);
}

var host = new Host();
var groups = new GroupItems(host);
var group = new GroupItem { Index = 1, RequiredCount = 1 };
group.ItemNames.Add("Target");
groups.Add(group);

var worn = Enumerable.Range(0, 31)
    .Select(index => new GroupUserItem { Index = index + 1, Name = index == 30 ? "Target" : "" })
    .ToArray();
var jewelry = Enumerable.Range(0, 7)
    .Select(index => new GroupUserItem { Index = 100 + index, Name = index == 6 ? "Target" : "" })
    .ToArray();
var blessing = Enumerable.Range(0, 13)
    .Select(index => new GroupUserItem { Index = 200 + index, Name = index == 12 ? "Target" : "" })
    .ToArray();

var result = new List<GroupItem>();
Check(groups.Get(worn, [], [], [], 0, result) == 0, "worn item beyond Delphi slot 29 is ignored");
result.Clear();
Check(groups.Get([], jewelry, [], [], 0, result) == 0, "jewelry item beyond Delphi slot 5 is ignored");
result.Clear();
Check(groups.Get([], [], blessing, [], 0, result) == 0, "blessing item beyond Delphi slot 11 is ignored");

Check(groups.Get([new GroupUserItem { Index = 1 }], [], [], [], 0, result) == 0, "missing standard item cannot match");
host.Items[1] = new GroupStandardItem("Target", 1);
result.Clear();
Check(groups.Get([new GroupUserItem { Index = 1 }], [], [], [], 0, result) == 1, "valid worn item matches by standard name");

host.Items[30] = new GroupStandardItem("Target", 1);
result.Clear();
Check(groups.Get(Enumerable.Range(0, 30).Select(index => new GroupUserItem { Index = index == 29 ? 30 : -1 }).ToArray(),
    [], [], [], 0, result) == 1, "worn item at Delphi slot 29 is included");
host.Items[105] = new GroupStandardItem("Target", 1);
result.Clear();
Check(groups.Get([], Enumerable.Range(0, 6).Select(index => new GroupUserItem { Index = index == 5 ? 105 : -1 }).ToArray(),
    [], [], 0, result) == 1, "jewelry item at Delphi slot 5 is included");
host.Items[211] = new GroupStandardItem("Target", 1);
result.Clear();
Check(groups.Get([], [], Enumerable.Range(0, 12).Select(index => new GroupUserItem { Index = index == 11 ? 211 : -1 }).ToArray(),
    [], 0, result) == 1, "blessing item at Delphi slot 11 is included");

host.Items[300] = new GroupStandardItem("Target", 1);
var fengHao = Enumerable.Range(0, 60)
    .Select(index => new GroupUserItem { Index = index == 58 ? 300 : 0 })
    .ToArray();
result.Clear();
Check(groups.Get([], [], [], fengHao, 58, result) == 1, "FengHao item at source-supported slot 58 is included");
fengHao[58].Index = 0;
fengHao[59].Index = 300;
result.Clear();
Check(groups.Get([], [], [], fengHao, 59, result) == 0, "FengHao item at Delphi's excluded final slot 59 is ignored");

Console.WriteLine("Wave 37/012 GroupItems capacity checks passed.");

sealed class Host(string environmentDirectory = "") : IGroupItemsHost
{
    public Dictionary<int, GroupStandardItem> Items { get; } = new();
    public string EnvironmentDirectory { get; } = environmentDirectory;
    public bool SupportsRenamedItems => false;
    public bool JewelryCalculatesGroupAbilities => true;
    public Encoding TextEncoding => Encoding.UTF8;
    public GroupStandardItem? GetStandardItem(int index) => Items.GetValueOrDefault(index);
    public bool IsValidSkillPowerItem(int skillId) => false;
    public int ReadSkillPowerPercent(string filePath, string section, string key, int defaultValue) => defaultValue;
    public void WriteSkillPowerPercent(string filePath, string section, string key, int value) { }
}
