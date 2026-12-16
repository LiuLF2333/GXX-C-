using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException($"Failed: {description}");
}

var range = new TRangeSafeArea { MapName = "TestMap", CenterX = 20, CenterY = 30, Range = 4 };
Check(!range.InSafeArea(20, 30), "range bounds are not materialized before Recall");
range.Recall();
Check(range.InSafeArea(16, 26), "range includes lower corner");
Check(range.InSafeArea(24, 34), "range includes upper corner");
Check(!range.InSafeArea(25, 34), "range excludes coordinate past upper edge");
Check(range.GetCenterX() == 20 && range.GetCenterY() == 30, "range center accessors");
var overflowArea = new TRangeSafeArea { CenterX = int.MaxValue, CenterY = int.MinValue, Range = 2 };
overflowArea.Recall();
Check(!overflowArea.InSafeArea(int.MaxValue - 2, int.MinValue + 2), "range arithmetic keeps Delphi Int32 wraparound");

var irregular = new TAllotypeSafeArea { MapName = "Irregular", ID = 7 };
irregular.Add(10, 12, 1, 2);
irregular.Add(20, 12, 3, 4);
irregular.Add(15, 12, 5, 6);
irregular.Add(5, 8, 7, 0);
irregular.Add(30, 20, 8, 1);
Check(irregular.Count == 3, "rows stay sorted and unique by Y");
Check(irregular.GetRow(12)?.Count == 3, "points stay sorted by X");
Check(irregular.GetRow(12)![1].PointX == 15, "row point ordering");
irregular.Add(15, 12, 9, 7);
Check(irregular.GetRow(12)!.Count == 3 && irregular.GetRow(12)![1].ShowType == 9 && irregular.GetRow(12)![1].Dir == 7,
    "adding duplicate point updates metadata");
irregular.Recall();
Check(irregular.GetCenterY() == 12 && irregular.GetCenterX() == 15, "median row center");
Check(irregular.InSafeArea(10, 12), "exact point within row");
Check(irregular.InSafeArea(14, 12), "source uses row min/max span, not exact X membership");
Check(!irregular.InSafeArea(14, 13), "missing Y row is not safe");
Check(!irregular.InSafeArea(4, 12), "outside overall bounds rejected");

var logicalShift = new TAllotypeSafeArea();
logicalShift.Add(-4, -4, 0, 0);
logicalShift.Add(-2, -4, 0, 0);
logicalShift.Recall();
Check(logicalShift.GetCenterX() == 0x7ffffffd, "Delphi shr uses logical right shift after signed overflow");

var manager = new TSafeAreaManager();
manager.Add(range);
manager.Add(irregular);
Check(manager.Count == 2 && ReferenceEquals(manager[0], range), "manager preserves insertion order");
Check(manager[-1] is null && manager[2] is null, "manager invalid indexes return null");
Check(ReferenceEquals(manager.MapSafeArea("testmap"), range), "map lookup ignores case");
Check(ReferenceEquals(manager.MapSafeArea("É"), null) && !manager.PointInSafeArea("É", 16, 26),
    "Delphi SameText does not fold non-ASCII Unicode characters");
Check(manager.PointInSafeArea("TESTMAP", 16, 26), "map-level point query");
Check(ReferenceEquals(manager.GetAllotypeSafeArea("irregular", 7), irregular), "allotype lookup by map and ID");
Check(manager.GetAllotypeSafeArea("érrEgular", 7) is null,
    "allotype map lookup only folds ASCII case");
Check(manager.GetAllotypeSafeArea("irregular", 8) is null, "allotype lookup misses wrong ID");
manager.Clear();
Check(manager.Count == 0 && manager.MapSafeArea("TestMap") is null, "clear removes managed areas");
manager.Dispose();

Console.WriteLine("Safe area manager compatibility checks passed.");
