using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

Check(TFilterTexts.TrimAll(" \tA\nB\u0100éÿ \r") == "ABéÿ",
    "TrimAll trims edge whitespace and retains only U+0020 through U+00FF");

var host = new FakeHost();
var filters = new TFilterTexts(host);
Check(filters.Add(" BAD\u0100 ", "x"), "Add normalizes the filter text");
Check(!filters.Add("bad", "later"), "Add rejects case-insensitive duplicates");
Check(filters.Count == 1 && filters.RecordCount == 1, "duplicate Add does not change either count");
Check(filters.Filter("bad", out string exact) && exact == "x", "an exact match uses the replacement verbatim");

var ordered = new TFilterTexts(new FakeHost());
Check(ordered.Add("BAD", "x"), "first ordered filter is added");
Check(ordered.Add("x", "y"), "second ordered filter is added");
Check(ordered.Filter(" BAD is BAD ", out string filtered) && filtered == "y is y",
    "substring replacements run in insertion order and affect the next rule");
Check(ordered.Filter("price $5", out string currency) && currency == "price 5",
    "dollar filtering runs before configured rules");

var loaded = new TFilterTexts(new FakeHost
{
    Exists = true,
    Lines = ["; comment", "Dup\tfirst", "dup\tsecond"]
});
loaded.LoadFromFile();
Check(loaded.Count == 2 && loaded.RecordCount == 2,
    "loading preserves duplicate file rows and increments RecordCount for each");
Check(loaded[0].Replace == "first" && loaded[1].Replace == "second",
    "loading preserves file order and replacement values");
Check(!loaded.Delete(" dup ") && loaded.Delete("dup"),
    "Delete compares the supplied string without Add/Find normalization");
Check(loaded.Count == 1 && loaded.RecordCount == 1, "Delete decrements both counts once");

Console.WriteLine("FilterTexts parity checks passed.");

sealed class FakeHost : IFilterTextsHost
{
    public string FilterListPath => "FilterMsgList.txt";
    public bool Exists { get; init; }
    public IReadOnlyList<string> Lines { get; init; } = [];
    public List<string> WrittenLines { get; } = [];

    public bool FileExists(string path) => Exists;
    public IReadOnlyList<string> ReadAllLines(string path) => Lines;
    public void WriteAllLines(string path, IReadOnlyList<string> lines) => WrittenLines.AddRange(lines);
}
