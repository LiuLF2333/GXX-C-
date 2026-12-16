using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string filterSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FilterTexts.pas"));
string tokenizerSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "HUtil32.pas"));
Check(filterSource.Contains("GetValidStr3(sLineText, sMsg, [#9])", StringComparison.Ordinal) &&
      tokenizerSource.Contains("Dest := Str;", StringComparison.Ordinal) &&
      tokenizerSource.Contains("if StartIndex > 1 then", StringComparison.Ordinal),
    "Delphi loader and GetValidStr3 destination initialization are anchored");
Check(filterSource.Contains("AnsiContainsText(sNewMsg, FilterMsg.Msg)", StringComparison.Ordinal),
    "Delphi substring matching uses AnsiContainsText");

var loaded = new TFilterTexts(new FakeHost
{
    Exists = true,
    Lines = ["\t\t", "word\t\t", "word\t\tvalue", "word\t\t\tvalue"]
});
loaded.LoadFromFile();
Check(loaded.Count == 4 && loaded.RecordCount == 4, "all nonempty data rows load");
Check(loaded[0].Msg == "\t\t" && loaded[0].Replace == string.Empty,
    "a field containing only delimiters keeps the original Dest value");
Check(loaded[1].Msg == "word" && loaded[1].Replace == "\t",
    "an all-delimiter replacement suffix is retained by the second GetValidStr3 call");
Check(loaded[2].Msg == "word" && loaded[2].Replace == "value" &&
      loaded[3].Msg == "word" && loaded[3].Replace == "value",
    "leading delimiter runs are skipped when a token follows");

var emptyKeyFilters = new TFilterTexts(new FakeHost());
Check(emptyKeyFilters.Add(string.Empty, "empty replacement"), "empty keys are accepted by Delphi Add");
Check(!emptyKeyFilters.Filter("unrelated", out string unchanged) && unchanged == "unrelated",
    "an empty configured key is not a substring match for nonempty text");
Check(emptyKeyFilters.Filter(string.Empty, out string emptyResult) && emptyResult == "empty replacement",
    "an empty message still matches an empty key exactly");

var ordered = new TFilterTexts(new FakeHost());
Check(ordered.Add(string.Empty, "ignored") && ordered.Add("bad", "safe"), "empty then nonempty rules can be added");
Check(ordered.Filter("BAD", out string replaced) && replaced == "safe",
    "an empty key does not suppress a later configured rule");

Console.WriteLine("Wave 37 / 020 FilterTexts delimiter and empty-match checks passed.");

sealed class FakeHost : IFilterTextsHost
{
    public string FilterListPath => "temporary/FilterMsgList.txt";
    public bool Exists { get; init; }
    public IReadOnlyList<string> Lines { get; init; } = [];
    public bool FileExists(string path) => Exists;
    public IReadOnlyList<string> ReadAllLines(string path) => Lines;
    public void WriteAllLines(string path, IReadOnlyList<string> lines) { }
}
