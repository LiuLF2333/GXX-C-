using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(PakNodeComparisonPolicy.CompareTextOrdinalAscii("Alpha.PAK", "alpha.pak") == 0,
    "ASCII filename comparison folds a-z without culture dependence");
Check(PakNodeComparisonPolicy.CompareTextOrdinalAscii("a", "B") < 0,
    "ASCII mismatch returns folded UTF-16 unit difference");
Check(PakNodeComparisonPolicy.CompareTextOrdinalAscii("A", "AB") == -1,
    "equal prefix returns original UTF-16 length delta");
Check(PakNodeComparisonPolicy.CompareTextOrdinalAscii("AB", "A") == 1,
    "reverse prefix returns positive length delta");
Check(PakNodeComparisonPolicy.CompareTextOrdinalAscii("caf\u00e9", "caf\u00c9") == 32,
    "non-ASCII letters are not culture-folded by this observed comparator");
Check(PakNodeComparisonPolicy.CompareTextOrdinalAscii("x\ud83d\ude00", "x\ud83d\ude01") == -1,
    "supplementary characters compare as Delphi UTF-16 code units");

var host = new RecordingHost("Beta.pak", "alpha.pak");
int result = 73;
PakNodeComparisonPolicy.Compare(host, "n1", "n2", column: 0, ref result);
Check(result == 73, "non-filename columns preserve incoming Result");
Check(host.Events.SequenceEqual(["data:n1", "data:n2"]),
    "both GetNodeData calls occur before the column gate and in source order");
Check(host.FileNameReads == 0, "non-filename columns do not dereference file-name fields");

host.Events.Clear();
result = 73;
PakNodeComparisonPolicy.Compare(host, "n1", "n2", column: 1, ref result);
Check(result > 0, "column 1 compares filename case-insensitively");
Check(host.Events.SequenceEqual(["data:n1", "data:n2", "name:n1", "name:n2"]),
    "column 1 reads data pointers first, then names, in source order");
Check(host.FileNameReads == 2, "column 1 dereferences each node filename once");

var failing = new RecordingHost("a", "b") { FailOnSecondData = true };
result = 91;
bool threw = false;
try { PakNodeComparisonPolicy.Compare(failing, "first", "second", 2, ref result); }
catch (IOException) { threw = true; }
Check(threw && result == 91, "GetNodeData exceptions propagate before modifying Result");
Check(failing.Events.SequenceEqual(["data:first", "data:second"]), "second node access failure propagates in order");

Console.WriteLine("Wave7_010 Pak node comparison checks passed.");

sealed class RecordingHost(string firstName, string secondName) : IPakNodeComparisonHost
{
    public List<string> Events { get; } = [];
    public int FileNameReads { get; private set; }
    public bool FailOnSecondData { get; init; }
    private int _dataReads;

    public object? GetNodeData(object? node)
    {
        Events.Add($"data:{node}");
        _dataReads++;
        if (FailOnSecondData && _dataReads == 2) throw new IOException("get node data failed");
        return node;
    }

    public string ReadFileName(object? nodeData)
    {
        Events.Add($"name:{nodeData}");
        FileNameReads++;
        return nodeData?.ToString() switch
        {
            "n1" or "first" => firstName,
            "n2" or "second" => secondName,
            _ => throw new InvalidOperationException("Unexpected node data")
        };
    }
}
