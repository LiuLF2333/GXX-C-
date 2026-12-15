using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var empty = new TestList();
Check(QuickNameListLookupPolicy.GetIndex(empty, "x") == -1, "empty list returns -1");

var one = new TestList(("Alpha", "one"));
Check(QuickNameListLookupPolicy.GetIndex(one, "Alpha") == 0, "single exact entry matches");
Check(QuickNameListLookupPolicy.GetIndex(one, "alpha") == -1, "CompareStr remains case-sensitive");

var names = new TestList(("Alpha", "first"), ("Beta", "second"), ("Gamma", "third"), ("Omega", "last"));
Check(QuickNameListLookupPolicy.GetIndex(names, "Gamma") == 2, "binary search finds middle entry");
object? retained = "sentinel";
Check(QuickNameListLookupPolicy.GetChrList(names, "missing", ref retained) == -1,
    "missing GetChrList returns -1");
Check((string)retained! == "sentinel", "missing lookup leaves caller result untouched");
Check(QuickNameListLookupPolicy.GetChrList(names, "Beta", ref retained) == 1 &&
      ReferenceEquals(retained, "second"), "GetChrList returns the source object by identity");

// The Delphi two-element boundary checks high first and then low; with duplicate
// keys this makes the low index win. It is observable with a caller-provided list.
var duplicates = new TestList(("Same", "low"), ("Same", "high"));
Check(QuickNameListLookupPolicy.GetIndex(duplicates, "Same") == 0,
    "two-entry boundary search preserves low-overwrites-high behavior");

var throwing = new TestList(("a", "a"), ("b", "b")) { ThrowOnCompare = true };
bool propagated = false;
try { _ = QuickNameListLookupPolicy.GetIndex(throwing, "a"); }
catch (InvalidOperationException ex) when (ex.Message == "compare failure") { propagated = true; }
Check(propagated, "CompareStr failures propagate");

Console.WriteLine("QuickNameListLookupPolicy checks passed.");

sealed class TestList(params (string Name, object Value)[] entries) : ILegacyQuickNameLookupList
{
    private readonly List<(string Name, object Value)> _entries = [.. entries];
    public bool ThrowOnCompare { get; init; }
    public int Count => _entries.Count;
    public string GetString(int index) => _entries[index].Name;
    public object? GetObject(int index) => _entries[index].Value;
    public int CompareStr(string left, string right)
    {
        if (ThrowOnCompare) throw new InvalidOperationException("compare failure");
        return string.CompareOrdinal(left, right);
    }
}
