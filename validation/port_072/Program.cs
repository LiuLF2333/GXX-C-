using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Reflection;
using System.Windows.Forms;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

DateTime baseline = new(2025, 3, 1, 10, 30, 0, DateTimeKind.Unspecified);
MonsterDropRule rule = MonsterDropConfigRules.CreateDefaultRule(baseline);
Check(rule.MapName == "*" && rule.ClearInterval == 1 && rule.IntervalType == DropRuleIntervalType.Day && rule.LimitCount == 1,
    "Ctrl+Insert default rule fields changed.");
Check(MonsterDropConfigRules.GetNextClearDate(rule) == baseline.AddDays(1), "Day due date mismatch.");
Check(MonsterDropConfigRules.FormatCell(rule, 0) == "*" && MonsterDropConfigRules.FormatCell(rule, 7) == "2025/03/02" &&
      MonsterDropConfigRules.FormatCell(rule, 8) == "10:30:00", "Default row text mismatch.");
Check(MonsterDropConfigRules.FormatCell(rule, 6) == "1" && MonsterDropConfigRules.FormatCell(rule, 10) == "查看", "Row remaining/log cells mismatch.");
Check(MonsterDropConfigRules.CanEditColumn(0) && MonsterDropConfigRules.CanEditColumn(5) && MonsterDropConfigRules.CanEditColumn(8) &&
      !MonsterDropConfigRules.CanEditColumn(6) && !MonsterDropConfigRules.CanEditColumn(7) && !MonsterDropConfigRules.CanEditColumn(9) &&
      !MonsterDropConfigRules.CanEditColumn(10), "Editable columns differ from Delphi." );

rule.LimitCount = 8;
rule.DroppedCount = 7;
Check(MonsterDropConfigRules.EditInteger(rule, 4, 3), "Lowering limit should report changed.");
Check(rule.LimitCount == 3 && rule.DroppedCount == 3, "Lowering the limit must clamp dropped count.");
rule.DroppedCount = 5;
Check(!MonsterDropConfigRules.EditInteger(rule, 4, 3), "Same-value edit should retain the Delphi IsChanged result.");
Check(rule.DroppedCount == 3, "Same-value limit edit still clamps the in-memory dropped count.");
rule.LimitCount = 9;
Check(MonsterDropConfigRules.EditInteger(rule, 5, 12) && rule.DroppedCount == 9, "Dropped count edit must clamp to the limit.");
Check(MonsterDropConfigRules.EditInteger(rule, 1, 60), "Clear interval update failed.");
Check(!MonsterDropConfigRules.EditInteger(rule, 1, 60), "Same clear interval must not mark changed.");
try
{
    MonsterDropConfigRules.EditInteger(rule, 1, 61);
    throw new InvalidOperationException("Clear interval should respect the SpinEdit 1..60 limit.");
}
catch (ArgumentOutOfRangeException) { }

rule.LastClearDate = baseline;
rule.ClearInterval = 2;
rule.IntervalType = DropRuleIntervalType.Hour;
Check(MonsterDropConfigRules.GetNextClearDate(rule) == baseline.AddHours(2), "Hour due date mismatch.");
DateTime newDue = baseline.AddHours(10);
Check(MonsterDropConfigRules.EditNextClearDate(rule, newDue), "Changed due time was not detected.");
Check(rule.LastClearDate == baseline.AddHours(8) && MonsterDropConfigRules.GetNextClearDate(rule) == newDue,
    "Due date edit must back-calculate LastClearDate by interval.");
Check(MonsterDropConfigRules.FormatCell(rule, 7) == "2025/03/01" && MonsterDropConfigRules.FormatCell(rule, 8) == "20:30:00",
    "Hour-based date/time display mismatch.");

Check(MonsterDropConfigRules.EditMapName(rule, "Mir1") && !MonsterDropConfigRules.EditMapName(rule, "mir1"), "Map names must compare case-insensitively for edits.");
Check(MonsterDropConfigRules.EditIntervalType(rule, DropRuleIntervalType.Minute), "Interval type update failed.");
rule.LastClearDate = baseline;
rule.ClearInterval = 30;
Check(MonsterDropConfigRules.FormatCell(rule, 8) == "11:00:00", "Minute due time mismatch.");
Check(MonsterDropConfigRules.FormatCell(rule, 6) == "0", "Remaining count should be clamped at zero.");
rule.LimitCount = 0;
Check(MonsterDropConfigRules.FormatCell(rule, 6) == "-", "Unlimited count marker mismatch.");

string[] maps = MonsterDropConfigRules.CreateMapChoices(["ZMap", "Alpha", "alpha", "*"]).ToArray();
Check(maps.SequenceEqual(["*", "Alpha", "ZMap"]), "Map picker must prepend *, dedupe ignoring case, and sort.");
var fake = new FakeItem("Sword");
var matches = MonsterDropConfigRules.FilterItems([fake, new FakeItem("swordfish")], "Sword");
Check(matches.Count == 1 && matches[0].Name == "Sword", "Search must use Delphi's case-sensitive substring semantics.");
Check(MonsterDropConfigRules.FilterItems([fake], "").Count == 1, "Empty search should expose every limit item.");

var existingLimit = new FakeItem("Potion");
var existingHost = new FakeHost(["Potion"], [existingLimit]);
using (var form = new MonsterDropConfigForm(existingHost))
{
    TestHelpers.GetField<TextBox>(form, "_search").Text = "no match";
    TestHelpers.GetField<ListBox>(form, "_allItems").SelectedIndex = 0;
    TestHelpers.Invoke(form, "AddOrSelectLimitItem");
    var visibleLimits = TestHelpers.GetField<ListBox>(form, "_limitItems");
    Check(visibleLimits.Items.Count == 1 && visibleLimits.SelectedItem is not null,
        "Selecting an existing item from the standard list must reveal it even while the limit search text filters it out.");
    Check(existingLimit.SaveCount == 0, "Selecting an existing limit item must not save a new item.");
}

var newHost = new FakeHost(["Sword"], []);
using (var form = new MonsterDropConfigForm(newHost))
{
    TestHelpers.GetField<ListBox>(form, "_allItems").SelectedIndex = 0;
    TestHelpers.Invoke(form, "AddOrSelectLimitItem");
    Check(((FakeItem)newHost.LimitItems.Single()).SaveCount == 1,
        "Adding a limit item must save it immediately, as the Delphi double-click handler does.");
}

MonsterDropConfigRules.SaveIfChanged(fake, false);
MonsterDropConfigRules.SaveIfChanged(fake, true);
Check(fake.SaveCount == 1, "Save should occur only on changed rule edits.");

Console.WriteLine("MonsterConfig drop-rule behavior checks passed.");

sealed class FakeItem(string name) : IMonsterDropLimitItem
{
    public string Name { get; } = name;
    public bool IsRecordLog { get; set; }
    public IList<MonsterDropRule> Rules { get; } = new List<MonsterDropRule>();
    public int SaveCount { get; private set; }
    public void Save() => SaveCount++;
}

sealed class FakeHost(IReadOnlyList<string> allItems, IEnumerable<IMonsterDropLimitItem> items) : IMonsterDropConfigHost
{
    private readonly List<IMonsterDropLimitItem> _items = items.ToList();
    public IReadOnlyList<string> AllStandardItemNames { get; } = allItems;
    public IReadOnlyList<IMonsterDropLimitItem> LimitItems => _items;
    public IReadOnlyList<string> EditableMapNames { get; } = [];
    public IMonsterDropLimitItem? FindLimitItem(string itemName) => LimitItems.FirstOrDefault(item => item.Name == itemName);
    public IMonsterDropLimitItem AddLimitItem(string itemName)
    {
        var item = new FakeItem(itemName);
        _items.Add(item);
        return item;
    }
    public bool RemoveLimitItem(IMonsterDropLimitItem item) => _items.Remove(item);
    public void ShowDropLog(string itemName, string mapName) { }
}

static class TestHelpers
{
    public static T GetField<T>(MonsterDropConfigForm form, string name) where T : class =>
        (T)(typeof(MonsterDropConfigForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(form)
            ?? throw new InvalidOperationException($"Field {name} not found."));

    public static void Invoke(MonsterDropConfigForm form, string name)
    {
        var method = typeof(MonsterDropConfigForm).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Method {name} not found.");
        method.Invoke(form, null);
    }
}
