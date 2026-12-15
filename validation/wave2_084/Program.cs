using System.Text;
using GameOfGeeM2.CSharp.ClientHge.GameConfig;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var hints = new List<string>();
string root = Path.Combine(Path.GetTempPath(), "filter-items-port-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var host = new FileFilterItemsHost(
    root + Path.DirectorySeparatorChar,
    "ServerA",
    () => "A/B:Hero",
    () => (true, 100, 100),
    hints.Add,
    new UTF8Encoding(false));

using var db = new FilterItemsDatabase(host);
Check((int)FilterItemType.All == 0 && (int)FilterItemType.Custom == 8, "Enum ordinals must match the Delphi declaration.");
Check(FilterItemsDatabase.GetItemType("未知类别") == FilterItemType.Custom, "Unknown names fall back to custom.");
Check(FilterItemsDatabase.GetItemTypeName(FilterItemType.HpMpDrug) == "药品类", "Category labels must preserve display text.");

db.LoadFormList(
[
    "; comment",
    "1,红药,1,1,0,1,0",
    "4\t裁决\t0\t0\t1\t0\t1",
    "99,Bad,1,1,1,1,1"
], fromSystem: false);
Check(db.ShownItems.Count == 2 && db.FileItems.Count == 2, "Valid items load once into shown and persistence lists.");
Check(db.Find("红药")!.Pickup && db.Find("红药")!.ShowSpecial, "Boolean columns map to the five behavior flags.");
Check(db.Find("裁决")!.AutoMove && db.Find("裁决")!.ItemType == FilterItemType.Weapon, "Tab separators parse like commas.");

using (var trimDb = new FilterItemsDatabase(host))
{
trimDb.LoadFormList(
[
    "\u00A01,LeadingNbsp,1,1,1,1,1",
    "1,TrailingNbsp,0,0,0,0,1\u00A0",
    "\u001F1,ControlTrim,1,0,0,0,0\u001F"
], fromSystem: false);
Check(trimDb.Find("LeadingNbsp") is null,
    "Delphi Trim preserves a leading NBSP, so it remains part of the invalid numeric field");
Check(trimDb.Find("TrailingNbsp") is { AutoMove: false },
    "Delphi Trim preserves a trailing NBSP in the final flag field");
Check(trimDb.Find("ControlTrim") is { HintMessage: true },
    "Delphi Trim removes leading and trailing control characters through U+0020");
}

var subset = new List<FilterShowItem>();
db.Get(FilterItemType.Weapon, subset);
Check(subset.Count == 1 && subset[0].ItemName == "裁决", "Typed category lookup.");
subset.Clear();
db.Get("(全部分类)", subset);
Check(subset.Count == 2, "String category all-items lookup.");
Check(!db.Add(new FilterShowItem { ItemName = "红药" }), "Add rejects duplicate names case-insensitively.");

string saved = Path.Combine(root, "user-filter.dat");
db.ExportToFile(saved);
string[] lines = File.ReadAllLines(saved, Encoding.UTF8);
Check(lines.Length == 2 && lines[0] == "1,红药,1,1,0,1,0", "Export format is seven comma-separated fields.");

var imported = new FilterItemsDatabase(host);
imported.ImportFormStrings(lines);
Check(imported.ShownItems.Count == 2 && imported.FileItems.Count == 2, "Import replaces both backing lists.");
imported.Find("红药")!.Pickup = false;
var exported = new List<string>();
imported.ExportToStrings(exported);
Check(exported[0] == "1,红药,1,0,0,1,0", "Export follows the live shown record, not the file snapshot.");

// Existing system entries are updated in place when user settings load; the
// source does not add a second file-list entry in that branch.
var merged = new FilterItemsDatabase(host);
merged.LoadFormList(["2,药,0,0,0,0,0"], fromSystem: true);
merged.LoadFormList(["8,药,1,1,1,1,1"], fromSystem: false);
Check(merged.ShownItems.Count == 1 && merged.ShownItems[0].ItemType == FilterItemType.Custom,
    "A user record may reclassify a matching system item.");
Check(merged.ShownItems[0].HintMessage && !merged.ShownItems[0].FromSystem,
    "User flags and source marker overwrite a matching system entry.");
Check(merged.FileItems.Count == 1, "Matching-entry load leaves the existing file-list snapshot untouched.");

// System rows preserve existing flags when reloaded from the system list.
merged.LoadFormList(["2,药,0,0,0,0,0"], fromSystem: true);
Check(merged.ShownItems[0].HintMessage && merged.ShownItems[0].FromSystem,
    "System reload changes type/source marker but retains flags.");

Check(db.Delete("裁决") && db.ShownItems.Count == 1 && db.FileItems.Count == 1, "Custom deletion removes same-index persistence entry.");
Check(!merged.Delete("药") && merged.Find("药") is not null, "A system-origin row cannot be deleted.");
Check(FilterItemsDatabase.GetNextDirection(10, 10, 10, 10) == 4, "Equal coordinates preserve the source's default down direction.");
Check(FilterItemsDatabase.GetNextDirection(10, 10, 11, 9) == 1, "Eight-way direction mapping.");
Check(FilterItemsDatabase.SanitizeFileName("A/B:C*D?E\"F<G>H|I") == "A{B;C@D!E~F(G)H-I",
    "Player filename replacement map.");

db.Hint("红药", 102, 99);
Check(hints.Single().Contains("右上↗", StringComparison.Ordinal), "Hint uses the player's direction and Chinese message format.");
Check(db.GetPerCharacterFileName().EndsWith("ServerA.A{B;Hero.ItemFilter.dat", StringComparison.Ordinal),
    "Per-character path uses sanitized account name.");

var diskBacked = new FilterItemsDatabase(host);
diskBacked.LoadFormList(["3,装甲,1,0,1,0,1"], fromSystem: false);
diskBacked.SaveToFile();
var diskReloaded = new FilterItemsDatabase(host);
diskReloaded.LoadFormFile();
Check(diskReloaded.Find("装甲") is { HintMessage: true, ShowName: true, AutoMove: true },
    "Per-character persistence round trip.");

merged.Dispose();
imported.Dispose();
diskBacked.Dispose();
diskReloaded.Dispose();
try { Directory.Delete(root, recursive: true); } catch { }
Console.WriteLine("FilterItems compatibility checks passed.");
