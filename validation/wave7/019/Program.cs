using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost(index: 1, ["alpha.wzl", "beta.wzl"]);
string text = "old";
Wave7_019_WzlGetText.Execute(0, 0, host, ref text);
Check(text == "1", "column zero displays a one-based node index");
Check(host.Events.Count == 0, "column zero does not read node data or global names");

text = "keep";
Wave7_019_WzlGetText.Execute(4, 2, host, ref text);
Check(text == "keep" && host.Events.Count == 0, "other columns leave the output untouched and do not read host data");

text = "prior";
Wave7_019_WzlGetText.Execute(4, 1, host, ref text);
Check(text == "beta.wzl", "column one resolves the indexed global filename");
Check(host.Events.SequenceEqual(["node-index", "count", "name:1"]), "node data is read before list count and indexed text");

host = new RecordingHost(index: -1, ["only.wzl"]);
text = "untouched";
Wave7_019_WzlGetText.Execute(0, 1, host, ref text);
Check(text == "untouched", "negative data index leaves the caller text unchanged");
Check(host.Events.SequenceEqual(["node-index"]), "negative index exits before reading Count");

host = new RecordingHost(index: 1, ["only.wzl"]);
text = "untouched";
Wave7_019_WzlGetText.Execute(0, 1, host, ref text);
Check(text == "untouched", "past-end data index leaves the caller text unchanged");
Check(host.Events.SequenceEqual(["node-index", "count"]), "past-end exits before indexed string retrieval");

host = new RecordingHost(index: 0, ["only.wzl"]);
text = "";
Wave7_019_WzlGetText.Execute(0, 1, host, ref text);
Check(text == "only.wzl", "last valid list index is accepted");

host = new RecordingHost(index: 0, []);
text = "untouched";
Wave7_019_WzlGetText.Execute(0, 1, host, ref text);
Check(text == "untouched", "empty list with index zero is out of bounds");

host = new RecordingHost(index: 7, ["unused"]){ CountOverride = -1 };
text = "unchanged";
Wave7_019_WzlGetText.Execute(0, 1, host, ref text);
Check(text == "unchanged", "negative Count has no valid index");
Check(host.Events.SequenceEqual(["node-index", "count"]), "negative Count exits before indexed lookup");

host = new RecordingHost(index: 0, ["unused"]){ ReadFailure = new IOException("node-data") };
text = "unchanged";
bool readFailure = false;
try { Wave7_019_WzlGetText.Execute(0, 1, host, ref text); }
catch (IOException ex) when (ex.Message == "node-data") { readFailure = true; }
Check(readFailure && host.Events.SequenceEqual(["node-index"]), "node-data exception propagates before list access");

host = new RecordingHost(index: 0, ["unused"]){ CountFailure = new IOException("count") };
bool countFailure = false;
try { Wave7_019_WzlGetText.Execute(0, 1, host, ref text); }
catch (IOException ex) when (ex.Message == "count") { countFailure = true; }
Check(countFailure && host.Events.SequenceEqual(["node-index", "count"]), "Count exception propagates in source order");

host = new RecordingHost(index: 0, ["unused"]){ GetFailure = new IOException("get") };
bool getFailure = false;
try { Wave7_019_WzlGetText.Execute(0, 1, host, ref text); }
catch (IOException ex) when (ex.Message == "get") { getFailure = true; }
Check(getFailure && host.Events.SequenceEqual(["node-index", "count", "name:0"]), "indexed lookup exception propagates after bounds check");

text = "";
Wave7_019_WzlGetText.Execute(uint.MaxValue, 0, host, ref text);
Check(text == "0", "Cardinal index addition wraps at UInt32.MaxValue");

Console.WriteLine("Wave7_019 vstWzlGetText checks passed.");

sealed class RecordingHost(int index, IReadOnlyList<string> names) : IWzlGetTextHost
{
    public List<string> Events { get; } = [];
    public Exception? ReadFailure { get; init; }
    public Exception? CountFailure { get; init; }
    public Exception? GetFailure { get; init; }
    public int? CountOverride { get; init; }

    public int ReadNodeFileNameIndex()
    {
        Events.Add("node-index");
        if (ReadFailure is not null) throw ReadFailure;
        return index;
    }

    public int SharedFileNameCount
    {
        get
        {
            Events.Add("count");
            if (CountFailure is not null) throw CountFailure;
            return CountOverride ?? names.Count;
        }
    }

    public string GetSharedFileName(int itemIndex)
    {
        Events.Add($"name:{itemIndex}");
        if (GetFailure is not null) throw GetFailure;
        return names[itemIndex];
    }
}
