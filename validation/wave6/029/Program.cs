using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var sorted = new[] { 2, 5, 8, 12 };
Check(ItemRulesSearchPolicy.Search(sorted, 2, out int index) && index == 0, "first item returns index zero");
Check(ItemRulesSearchPolicy.Search(sorted, 8, out index) && index == 2, "middle item returns matching index");
Check(!ItemRulesSearchPolicy.Search(sorted, 7, out index) && index == 2, "missing value returns insertion slot");
Check(!ItemRulesSearchPolicy.Search(sorted, -4, out index) && index == 0, "less-than range returns zero");
Check(!ItemRulesSearchPolicy.Search(sorted, 99, out index) && index == sorted.Length, "greater-than range returns count");

// The source algorithm does not normalize duplicates to the first entry: with three
// equal entries, its first midpoint is retained as the returned match/index.
var duplicates = new[] { 5, 5, 5, 5 };
Check(ItemRulesSearchPolicy.Search(duplicates, 5, out index) && index == 1,
    "duplicate midpoint behavior is preserved");

// Compare is a signed 32-bit subtraction, including wraparound at integer limits.
Check(ItemRulesSearchPolicy.Compare(int.MinValue, 1) == int.MaxValue,
    "comparison preserves Delphi 32-bit subtraction wraparound");
Check(ItemRulesSearchPolicy.Compare(int.MaxValue, -1) == int.MinValue,
    "comparison wraps positive overflow");
Check(ItemRulesSearchPolicy.Search(Array.Empty<int>(), 1, out index) == false && index == 0,
    "empty list returns insertion zero");

bool nullRejected = false;
try { ItemRulesSearchPolicy.Search(null!, 1, out _); }
catch (ArgumentNullException ex) { nullRejected = ex.ParamName == "sortedItemIndices"; }
Check(nullRejected, "null sequence is rejected explicitly");

Console.WriteLine("ItemRulesSearchPolicy checks passed.");
