using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string caseName)
{
    if (!condition) throw new Exception($"SDK compatibility regression: {caseName}");
}

// Delphi zero-initialization maps Duplicates to dupIgnore, and AddRecord's no-sort
// branch still binary-inserts by name while ignoring CaseSensitive.
var values = new TValueList();
Check(values.Duplicates == TDuplicates.Ignore, "default Duplicates ordinal");
Check(values.AddRecord("m", "middle", 1), "first row");
Check(values.AddRecord("z", "last", 2), "unsorted append point");
Check(values.AddRecord("a", "first", 3), "unsorted binary insert at front");
Check(values.GetName(0) == "a" && values.GetName(1) == "m" && values.GetName(2) == "z", "unsorted AddRecord ordering");
Check(!values.AddRecord("m", "duplicate", 4), "multi-row duplicate reports false");

var one = new TValueList();
Check(one.AddRecord("same", "old", 7), "single row initial add");
Check(one.AddRecord("same", "new", 8), "single-row equal AddRecord legacy true");
Check(one.Count == 1 && one[0] == "old", "single-row equal AddRecord does not insert");

// IndexOf differs from Find when unsorted: it searches FString, Find searches FName.
var lookup = new TValueList { CaseSensitive = true };
lookup.AddObject("alpha", "display-value", new IntPtr(10));
Check(lookup.IndexOf("display-value") == 0, "unsorted IndexOf searches value");
Check(lookup.IndexOf("alpha") == -1, "unsorted IndexOf does not search name");
Check(lookup.Find("alpha", out int foundAt) && foundAt == 0, "Find searches name");

// Find's duplicate result depends on Duplicates exactly as the source's binary search.
var duplicates = new TValueList { Duplicates = TDuplicates.Accept };
duplicates.AddObject("key", "one", null);
duplicates.AddObject("key", "two", null);
duplicates.AddObject("key", "three", null);
Check(duplicates.Find("key", out foundAt) && foundAt == 0, "dupAccept Find gives lower bound");
duplicates.Duplicates = TDuplicates.Ignore;
Check(duplicates.Find("key", out foundAt) && foundAt == 1, "dupIgnore Find leaves midpoint");

// Sorted AddRecord delegates to InsertObject in some non-equal paths, whose source
// explicitly rejects insertion in Sorted mode; don't hide that source behavior.
var sorted = new TValueList();
sorted.AddRecord("b", "b", 1);
sorted.Sorted = true;
bool sortedInsertRejected = false;
try { sorted.AddRecord("a", "a", 2); }
catch (InvalidOperationException) { sortedInsertRejected = true; }
Check(sortedInsertRejected, "sorted AddRecord inherits sorted InsertObject rejection");

// Sort compares values, while Find/GetIndex compare names.
var sortValues = new TValueList();
sortValues.AddObject("z-name", "a-value", null);
sortValues.AddObject("a-name", "z-value", null);
sortValues.Sort();
Check(sortValues[0] == "a-value" && sortValues.GetName(0) == "z-name", "Sort uses value not name");

// Unsorted GetIndex still executes binary search by Name and is case-insensitive.
var indexValues = new TValueList();
indexValues.Add("z", "1");
indexValues.Add("a", "2");
indexValues.Add("m", "3");
Check(indexValues.GetIndex("M") == 2, "unsorted GetIndex binary name lookup ignores case");

// Delphi AddObject's sorted duplicate probe is Find(S), not Find(AName).
var valueProbe = new TValueList();
valueProbe.AddObject("key", "old-value", null);
valueProbe.Sort();
valueProbe.Sorted = true;
Check(valueProbe.AddObject("different-name", "key", null) == 0, "sorted AddObject probes value as Find key");
Check(valueProbe.Count == 1, "sorted AddObject duplicate-value probe suppresses insertion");

// AddRecord intentionally ignores CaseSensitive and uses CompareText in unsorted mode.
var addCase = new TValueList { CaseSensitive = true };
addCase.AddRecord("alpha", "one", 1);
Check(addCase.AddRecord("ALPHA", "two", 2), "single-row AddRecord source reports true on CompareText equality");
Check(addCase.Count == 1, "single-row AddRecord source doesn't insert equality");

var numbers = new TSortStringList { "$10", "2" };
numbers.NumberSort(descending: false);
Check(numbers[0] == "2" && numbers[1] == "$10", "NumberSort parses Delphi hexadecimal strings");

var events = new TValueList();
int changeCount = 0;
events.OnChange = _ => changeCount++;
events.AddObject("c", "c", null);
events.AddObject("b", "b", null);
events.AddObject("a", "a", null);
changeCount = 0;
events.SortString(0, events.Count - 1);
Check(changeCount > 1, "SortString uses Exchange notifications per source swap");

Console.WriteLine("SDK compatibility regression checks passed.");
