using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException($"Failed: {description}");
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SafeAreaManager.pas"));
string config = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Check(source.Contains("if SameText(SafeArea.MapName, MapName) then", StringComparison.Ordinal),
    "Delphi MapSafeArea uses SameText");
Check(source.Contains("if SameText(AllotypeArea.MapName, MapName) and (AllotypeArea.FID = ID) then", StringComparison.Ordinal),
    "Delphi allotype lookup uses SameText and ID");
Check(source.Split("SameText(", StringSplitOptions.None).Length - 1 == 3,
    "all three Delphi map-name lookup methods use SameText");
Check(source.Contains("Result := (nX >= FArea.Left) and (nX <= FArea.Right) and (nY >= FArea.Top) and (nY <= FArea.Bottom);", StringComparison.Ordinal),
    "Delphi range bounds are inclusive");
Check(config.Contains("-$Q-", StringComparison.Ordinal) && config.Contains("-$R-", StringComparison.Ordinal),
    "M2Server uses unchecked Integer arithmetic");

var manager = new TSafeAreaManager();
var first = new TRangeSafeArea { MapName = "DUPE", CenterX = 100, CenterY = 100, Range = 2 };
var second = new TRangeSafeArea { MapName = "dupe", CenterX = 200, CenterY = 200, Range = 2 };
first.Recall();
second.Recall();
manager.Add(first);
manager.Add(second);
Check(ReferenceEquals(manager.MapSafeArea("DuPe"), first), "MapSafeArea returns first ASCII case-insensitive match");
Check(manager.PointInSafeArea("DUPE", 100, 100), "point query finds a matching first area");
Check(manager.PointInSafeArea("DUPE", 200, 200),
    "point query examines later matching areas after MapSafeArea's first match");
Check(ReferenceEquals(manager.GetAllotypeSafeArea("DUPE", 4), null), "wrong allotype ID does not match a range area");

string[] exactOnlyNames =
[
    "É",
    "Σ",
    "İ",
    "ı",
    "K",
    "ﬀ",
    "Ā",
    "\U00010400"
];
string[] alternateCaseNames =
[
    "é",
    "σ",
    "i",
    "I",
    "k",
    "ff",
    "ā",
    "\U00010428"
];
for (int i = 0; i < exactOnlyNames.Length; i++)
{
    var area = new TRangeSafeArea { MapName = exactOnlyNames[i] };
    manager.Add(area);
    Check(ReferenceEquals(manager.MapSafeArea(alternateCaseNames[i]), null),
        $"Delphi SameText keeps non-ASCII pair {i} distinct");
    Check(ReferenceEquals(manager.MapSafeArea(exactOnlyNames[i]), area),
        $"exact non-ASCII name {i} matches");
}

var allotype = new TAllotypeSafeArea { MapName = "allotype", ID = 11 };
allotype.Add(int.MinValue, int.MinValue, 1, 0);
allotype.Add(int.MaxValue, int.MinValue, 1, 0);
allotype.Add(int.MinValue, int.MaxValue, 1, 0);
allotype.Add(int.MaxValue, int.MaxValue, 1, 0);
allotype.Recall();
Check(allotype.Count == 2 && allotype.GetCenterY() == int.MinValue,
    "unchecked subtraction in Delphi row search preserves its extreme-integer ordering behavior");
Check(allotype.GetRow(int.MinValue)?.Count == 2, "extreme X points remain searchable in sorted order");
Check(!allotype.InSafeArea(0, int.MinValue),
    "Delphi signed bounds reject coordinates outside an extreme-X extent");
allotype.MapName = "allotype";
allotype.ID = 11;
manager.Add(allotype);
Check(ReferenceEquals(manager.GetAllotypeSafeArea("ALLOTYPE", 11), allotype),
    "allotype map and ID lookup matches ASCII case-insensitively");
Check(manager.GetAllotypeSafeArea("allotype", 12) is null, "allotype ID remains part of the key");

manager.Clear();
Check(manager.Count == 0 && manager.MapSafeArea("DUPE") is null, "Clear releases all managed entries");
manager.Dispose();

Console.WriteLine("SafeAreaManager cross-review checks passed.");
