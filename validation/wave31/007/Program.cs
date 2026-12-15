using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

var host = new FakeHost();
var groups = new GroupItems(host);
var sharedIndexFirst = new GroupItem { Index = 7, Description = "first" };
var sharedIndexSecond = new GroupItem { Index = 7, Description = "second" };
var third = new GroupItem { Index = 8, Description = "third" };

Check(groups.Add(sharedIndexFirst), "the first add succeeds");
Check(groups.Add(sharedIndexSecond), "duplicate numeric indices remain addable");
Check(groups.Add(third), "the third add succeeds");
Check(groups.Count == 3 && groups.RecordCount == 3, "Add increments list and record counts");
Check(groups.Items.SequenceEqual(new[] { sharedIndexFirst, sharedIndexSecond, third }),
    "Add preserves insertion order");
Check(groups.FindIndex(7) && groups.FindIndex(8) && !groups.FindIndex(9),
    "FindIndex tests numeric keys without requiring uniqueness");
Check(groups.Find(sharedIndexSecond), "Find recognizes the exact object reference");
Check(!groups.Find(new GroupItem { Index = 7, Description = "second" }),
    "Find does not treat matching field values as object identity");

var missing = new GroupItem { Index = 7, Description = "first" };
Check(!groups.Delete(missing), "Delete rejects an equal-valued object that is not stored");
Check(groups.Count == 3 && groups.RecordCount == 3 && ReferenceEquals(groups[0], sharedIndexFirst),
    "a failed Delete leaves list order and counters unchanged");
Check(groups.Delete(sharedIndexSecond), "Delete removes the matching object reference");
Check(groups.Count == 2 && groups.RecordCount == 2 &&
      groups.Items.SequenceEqual(new[] { sharedIndexFirst, third }),
    "Delete preserves the relative order of remaining objects and decrements the count");
Check(!groups.Delete(sharedIndexSecond) && groups.RecordCount == 2,
    "a repeated Delete does not decrement the count again");

var matching = new GroupItems(host);
var alpha = new GroupItem { Index = 20, RequiredCount = 1, Description = "alpha" };
alpha.ItemNames.Add("Alpha");
var beta = new GroupItem { Index = 21, RequiredCount = 1, Description = "beta" };
beta.ItemNames.Add("Beta");
var repeated = new GroupItem { Index = 22, RequiredCount = 2, Description = "twice" };
repeated.ItemNames.AddRange(["Alpha", "Alpha"]);
matching.Add(alpha);
matching.Add(beta);
matching.Add(repeated);

var initialGroup = new GroupItem { Index = 99, Description = "existing" };
var result = new List<GroupItem> { initialGroup };
var matchCount = matching.Get(
    [new GroupUserItem { Index = 1 }],
    [],
    [new GroupUserItem { Index = 2 }],
    [],
    activeFengHao: -1,
    result);
Check(matchCount == 3 && result.SequenceEqual(new[] { initialGroup, alpha, beta }),
    "Get appends satisfied groups in configuration order and returns the resulting list count");

Console.WriteLine("GroupItems membership, ordering, and counter checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

sealed class FakeHost : IGroupItemsHost
{
    private readonly Dictionary<int, GroupStandardItem> _standardItems = new()
    {
        [1] = new("Alpha", 0),
        [2] = new("Beta", 0)
    };

    public string EnvironmentDirectory => Path.GetTempPath();
    public bool SupportsRenamedItems => false;
    public bool JewelryCalculatesGroupAbilities => false;
    public Encoding TextEncoding => Encoding.UTF8;
    public GroupStandardItem? GetStandardItem(int index) => _standardItems.GetValueOrDefault(index);
    public bool IsValidSkillPowerItem(int skillId) => false;
    public int ReadSkillPowerPercent(string filePath, string section, string key, int defaultValue) => defaultValue;
    public void WriteSkillPowerPercent(string filePath, string section, string key, int value) =>
        throw new NotSupportedException();
}
