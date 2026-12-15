using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new MemoryHost
{
    Exists = true,
    Lines = [";comment", "  bad\tgood", "bad\tnew", "x\t", "\tblank\tignored", "\t\t", "word\t\t", "\t\tleading\tvalue", "" ]
};
var filters = new TFilterTexts(host);

Check(TFilterTexts.TrimAll("  a\r\n中éÿ  ") == "aéÿ", "TrimAll must retain only code units 32..255 after Trim");
Check(filters.Add("  Foo\t中 ", "Bar"), "Add should normalize the key");
Check(filters.Find(" foo "), "Find should normalize and ignore case");
Check(!filters.Add("FOO", "duplicate"), "Add should reject case-insensitive duplicates");
Check(filters.Add("bad", "safe"), "Add bad");
Check(filters.Filter("A BAD message", out string filtered) && filtered == "A safe message", "substring replacement");
Check(filters.Filter("foo", out filtered) && filtered == "Bar", "whole-message replacement");
Check(filters.Filter("cost $10", out filtered) && filtered == "cost 10", "dollar token removal");
Check(filters.Filter("$", out filtered) && filtered == string.Empty, "single-dollar message removal");
Check(filters.Delete("bad") && !filters.Delete("bad"), "delete first case-insensitive match");

filters.LoadFromFile();
Check(filters.Count == 8 && filters.RecordCount == 8, "load appends valid rows and skips comments/empty lines");
Check(filters[2].Msg == "bad" && filters[2].Replace == "new", "load retains duplicate keys and parses first two tab fields");
Check(filters[3].Msg == "x" && filters[3].Replace == string.Empty, "load accepts empty replacement");
Check(filters[4].Msg == "blank" && filters[4].Replace == "ignored", "GetValidStr3 skips leading tabs");
Check(filters[5].Msg == string.Empty && filters[5].Replace == string.Empty,
    "GetValidStr3 removes a field consisting only of leading delimiters");
Check(filters[6].Msg == "word" && filters[6].Replace == string.Empty,
    "GetValidStr3 removes an all-delimiter replacement field");
Check(filters[7].Msg == "leading" && filters[7].Replace == "value",
    "GetValidStr3 skips a run of leading delimiters before the first token");

filters.SaveToFile();
Check(host.Written!.Count == filters.Count && host.Written[0] == "Foo\tBar", "save writes ordered tab-separated records");

var throwingHost = new MemoryHost { ThrowOnWrite = true };
new TFilterTexts(throwingHost).SaveToFile(); // Delphi swallows write exceptions.

Console.WriteLine("FilterTexts compatibility checks passed.");

sealed class MemoryHost : IFilterTextsHost
{
    public string FilterListPath => "memory/FilterMsgList.txt";
    public bool Exists { get; init; }
    public IReadOnlyList<string> Lines { get; init; } = [];
    public List<string>? Written { get; private set; }
    public bool ThrowOnWrite { get; init; }
    public bool FileExists(string path) => Exists;
    public IReadOnlyList<string> ReadAllLines(string path) => Lines;
    public void WriteAllLines(string path, IReadOnlyList<string> lines)
    {
        if (ThrowOnWrite) throw new IOException("expected");
        Written = lines.ToList();
    }
}
