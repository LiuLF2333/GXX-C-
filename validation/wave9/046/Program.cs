using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

using var empty = new CList();
int emptyCalls = 0;
empty.Sort((a, b) => { emptyCalls++; return a.CompareTo(b); });
Check(emptyCalls == 0, "empty list sorting does not invoke the comparator");

using var singleton = new CList();
singleton.Add(7);
int singletonCalls = 0;
singleton.Sort((a, b) =>
{
    singletonCalls++;
    Check(a == 7 && b == 7, "single-item quicksort compares the pivot with itself");
    return 0;
});
Check(singletonCalls == 2, "production CList preserves Delphi's two singleton comparator calls");

using var throwingSingleton = new CList();
throwingSingleton.Add(9);
int call = 0;
try
{
    throwingSingleton.Sort((_, _) =>
    {
        if (++call == 2) throw new InvalidOperationException("second comparison");
        return 0;
    });
    throw new InvalidOperationException("Expected the comparator exception");
}
catch (InvalidOperationException ex) when (ex.Message == "second comparison") { }
Check(call == 2 && throwingSingleton.Count == 1 && throwingSingleton[0] == 9,
    "production CList propagates the second comparator exception before the singleton swap");

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "JClasses.pas"));
string cs = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "JClasses.cs"));
Check(pas.Contains("if (FList <> nil) and (Count > 0) then", StringComparison.Ordinal),
    "Delphi enters QuickSort for every non-empty list");
Check(cs.Contains("if (Count == 0) return;", StringComparison.Ordinal)
      && cs.Contains("QuickSort(0, Count - 1, compare);", StringComparison.Ordinal),
    "managed CList enters QuickSort for every non-empty list");

Console.WriteLine("Wave9/046 JClasses singleton-sort checks passed.");
