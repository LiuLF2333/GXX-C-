using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var names = new TestList("zeta", "ALPHA", "alpha", "Beta", "beta", "Gamma");
QuickNameListSortPolicy.SortString(names, 0, names.Count - 1);
Check(names.Values.SequenceEqual(new[] { "ALPHA", "alpha", "Beta", "beta", "Gamma", "zeta" }, StringComparer.OrdinalIgnoreCase),
    "source quicksort orders names through the injected Delphi CompareText behavior");
Check(names.Values.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(
    new[] { "ALPHA", "Beta", "Gamma", "alpha", "beta", "zeta" }.OrderBy(x => x, StringComparer.Ordinal)),
    "sorting exchanges preserve the original name multiset and case");
Check(names.Exchanges > 0, "sort invokes TStringList.Exchange, including equal case-insensitive keys");

var singleton = new TestList("only");
QuickNameListSortPolicy.SortString(singleton, 0, 0);
Check(singleton.Values.SequenceEqual(new[] { "only" }), "single element is preserved");
Check(singleton.Comparisons == 2 && singleton.Exchanges == 1,
    "single element compares both sides and exchanges even when both indexes match");

var empty = new TestList();
QuickNameListSortPolicy.SortString(empty, 0, -1);
Check(empty.Comparisons == 0 && empty.Exchanges == 0, "empty list exits before reading the supplied bounds");

var throwing = new TestList("b", "a") { ThrowOnCompare = true };
bool propagated = false;
try { QuickNameListSortPolicy.SortString(throwing, 0, 1); }
catch (InvalidOperationException ex) when (ex.Message == "compare failure") { propagated = true; }
Check(propagated, "host comparison failures propagate without being swallowed");

Console.WriteLine("QuickNameListSortPolicy checks passed.");

sealed class TestList(params string[] values) : ILegacyQuickNameSortList
{
    public List<string> Values { get; } = [.. values];
    public int Comparisons { get; private set; }
    public int Exchanges { get; private set; }
    public bool ThrowOnCompare { get; init; }
    public int Count => Values.Count;
    public string GetString(int index) => Values[index];
    public int CompareText(string left, string right)
    {
        Comparisons++;
        if (ThrowOnCompare) throw new InvalidOperationException("compare failure");
        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }
    public void Exchange(int left, int right)
    {
        Exchanges++;
        (Values[left], Values[right]) = (Values[right], Values[left]);
    }
}
