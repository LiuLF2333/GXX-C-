using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var form = new FakeFilesForm(
    wil: ["Data\\Hum.wil", "Data\\Objects.wil", "DATA\\HUM.WIL", "Loose.wil", "Data\\Objects.wil"],
    wzl: ["data\\hum.WIL", "data\\objects.WIL"]);
TFrmFilesDlg_ButtonDelWilClick.Execute(form, StringComparer.CurrentCultureIgnoreCase);

Check(form.WilLines.SequenceEqual(["Loose.wil"]), "all Wil duplicates matching Wzl are removed, preserving unmatched order");
Check(form.WzlLines.SequenceEqual(["data\\hum.WIL", "data\\objects.WIL"]), "Wzl memo remains unchanged");
Check(form.GlobalWil.SequenceEqual(["GlobalOnly.wil"]) && form.GlobalWzl.SequenceEqual(["GlobalOnly.wzl"]), "separate global lists remain untouched");
Check(form.AssignCalls == 1, "filtered list assigned once");

var emptyCase = new FakeFilesForm(wil: ["", "still.wil"], wzl: [""]);
TFrmFilesDlg_ButtonDelWilClick.Execute(emptyCase, StringComparer.CurrentCultureIgnoreCase);
Check(emptyCase.WilLines.SequenceEqual(["still.wil"]), "empty strings compare and remove like SameText");

var noOverlap = new FakeFilesForm(wil: ["A.wil", "A.wil"], wzl: ["B.wzl"]);
TFrmFilesDlg_ButtonDelWilClick.Execute(noOverlap, StringComparer.CurrentCultureIgnoreCase);
Check(noOverlap.WilLines.SequenceEqual(["A.wil", "A.wil"]), "duplicate Wil entries remain when no Wzl match exists");

var failedCompare = new FakeFilesForm(wil: ["A.wil"], wzl: ["a.wil"]);
bool threw = false;
try
{
    TFrmFilesDlg_ButtonDelWilClick.Execute(failedCompare, new ThrowingComparer());
}
catch (InvalidOperationException)
{
    threw = true;
}
Check(threw && failedCompare.AssignCalls == 0 && failedCompare.WilLines.SequenceEqual(["A.wil"]),
    "comparer failure leaves MemoWil unassigned");

Console.WriteLine("MakeGameLogin fragment 009 checks passed.");

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException($"Failed: {description}");
}

sealed class FakeFilesForm(IEnumerable<string> wil, IEnumerable<string> wzl) : ITFrmFilesDlgWilDedupForm
{
    private readonly List<string> _wil = wil.ToList();
    private readonly List<string> _wzl = wzl.ToList();
    public IReadOnlyList<string> WilLines => _wil.ToArray();
    public IReadOnlyList<string> WzlLines => _wzl.ToArray();
    public string[] GlobalWil { get; } = ["GlobalOnly.wil"];
    public string[] GlobalWzl { get; } = ["GlobalOnly.wzl"];
    public int AssignCalls { get; private set; }
    public void AssignWilLines(IReadOnlyList<string> lines)
    {
        AssignCalls++;
        _wil.Clear();
        _wil.AddRange(lines);
    }
}

sealed class ThrowingComparer : IEqualityComparer<string>
{
    public bool Equals(string? x, string? y) => throw new InvalidOperationException("comparison failure");
    public int GetHashCode(string obj) => StringComparer.Ordinal.GetHashCode(obj);
}
