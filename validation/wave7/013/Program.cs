using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost(new Wave7PakNodeTextData("client.pak", "plain", "cipher"), uint.MaxValue);
object sender = new();
object node = new();
string cell = "old";
foreach (int column in Enumerable.Range(0, 4))
{
    cell = "old";
    Wave7_013_PakGetTextHandler.Handle(host, sender, node, column, ref cell);
    Check(cell == new[] { "0", "client.pak", "cipher", "plain" }[column], $"column {column} projection");
}
Check(host.Calls.SequenceEqual(new[] { "data", "index", "data", "data", "data" }),
    "GetNodeData precedes the case for each call; Node.Index is read only for column zero");
Check(ReferenceEquals(host.LastSender, sender) && ReferenceEquals(host.LastNode, node), "sender/node are forwarded unchanged");

host.Calls.Clear();
host.Data = null;
cell = "untouched";
Wave7_013_PakGetTextHandler.Handle(host, sender, node, 0, ref cell);
Check(cell == "untouched" && host.Calls.SequenceEqual(new[] { "data" }), "nil data exits before index access and output mutation");

host.Data = new Wave7PakNodeTextData(null, null, null);
host.Calls.Clear();
cell = "before";
Wave7_013_PakGetTextHandler.Handle(host, sender, node, 1, ref cell);
Check(cell == string.Empty, "a Delphi empty string field renders as empty text");

host.Calls.Clear();
cell = "unchanged";
Wave7_013_PakGetTextHandler.Handle(host, sender, node, -1, ref cell);
Check(cell == "unchanged" && host.Calls.SequenceEqual(new[] { "data" }), "unsupported columns keep CellText and do not read Node.Index");

host.Data = new Wave7PakNodeTextData("x", "p", "c");
host.ThrowOnData = new IOException("node data");
cell = "preserved";
bool propagated = false;
try { Wave7_013_PakGetTextHandler.Handle(host, sender, node, 1, ref cell); }
catch (IOException ex) when (ex.Message == "node data") { propagated = true; }
Check(propagated && cell == "preserved", "GetNodeData exception propagates before CellText changes");

Console.WriteLine("Wave7 013 vstPakGetText checks passed.");

sealed class RecordingHost(Wave7PakNodeTextData? data, uint index) : IWave7PakGetTextHost
{
    public Wave7PakNodeTextData? Data { get; set; } = data;
    public uint Index { get; set; } = index;
    public Exception? ThrowOnData { get; set; }
    public List<string> Calls { get; } = [];
    public object? LastSender { get; private set; }
    public object? LastNode { get; private set; }

    public Wave7PakNodeTextData? GetNodeData(object sender, object node)
    {
        Calls.Add("data"); LastSender = sender; LastNode = node;
        if (ThrowOnData is not null) throw ThrowOnData;
        return Data;
    }

    public uint GetNodeIndex(object node) { Calls.Add("index"); return Index; }
}
