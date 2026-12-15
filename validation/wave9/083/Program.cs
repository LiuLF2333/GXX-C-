using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

Check(!Wave9_083_GroupItemNameComparisonPolicy.NamesEqual("I", "ı"),
    "Delphi CompareText does not apply Turkish casing to ASCII I and dotless i");
Check(Wave9_083_GroupItemNameComparisonPolicy.NamesEqual("I", "i"),
    "ordinal case-insensitive comparison folds ordinary ASCII letters");
Check(!Wave9_083_GroupItemNameComparisonPolicy.NamesEqual("É", "é"),
    "Delphi CompareText only folds ASCII letters");
Check(Wave9_083_GroupItemNameComparisonPolicy.NamesEqual("Helm", "hELM"),
    "ordinary case-insensitive item-name match");

var host = new GroupItemsHost();
var groups = new GroupItems(host);
var group = new GroupItem { Index = 1, RequiredCount = 1 };
group.ItemNames.Add("I");
groups.Add(group);
var useItems = new[] { new GroupUserItem { Index = 10 } };

var matches = new List<GroupItem>();
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
Check(groups.Get(useItems, [], [], [], 0, matches) == 0,
    "production GroupItems.Get does not fold Turkish dotless-i under Turkish culture");

CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
Check(groups.Get(useItems, [], [], [], 0, matches) == 0,
    "production GroupItems.Get is also locale-independent under English culture");

group.ItemNames[0] = "Helm";
host.StandardName = "hELM";
Check(groups.Get(useItems, [], [], [], 0, matches) == 1,
    "production GroupItems.Get matches ASCII casing under English culture");
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
matches.Clear();
Check(groups.Get(useItems, [], [], [], 0, matches) == 1,
    "production GroupItems.Get matches ASCII casing under Turkish culture too");

Console.WriteLine("Wave9/083 GroupItems locale comparison checks passed.");

sealed class GroupItemsHost : IGroupItemsHost
{
    public string EnvironmentDirectory => string.Empty;
    public bool SupportsRenamedItems => false;
    public bool JewelryCalculatesGroupAbilities => false;
    public System.Text.Encoding TextEncoding => System.Text.Encoding.UTF8;
    public string StandardName { get; set; } = "ı";
    public GroupStandardItem? GetStandardItem(int index) => index == 10 ? new GroupStandardItem(StandardName, 1) : null;
    public bool IsValidSkillPowerItem(int skillId) => false;
    public int ReadSkillPowerPercent(string filePath, string section, string key, int defaultValue) => defaultValue;
    public void WriteSkillPowerPercent(string filePath, string section, string key, int value) { }
}
