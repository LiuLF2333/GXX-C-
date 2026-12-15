using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new RecordingHost { Flag = 0 };
var sender = new object();
var canvas = new object();
var node = new object();
Wave7_017_PakPaintTextPolicy.Paint(host, sender, canvas, node, column: 99, textType: 123);
Check(host.Events.SequenceEqual(new[] { "get-data", "read:24", "set:red" }), "unverified node sets red after the data read");
Check(ReferenceEquals(host.LastSender, sender) && ReferenceEquals(host.LastNode, node), "sender and node identities pass through unchanged");
Check(ReferenceEquals(host.LastCanvas, canvas) && host.LastColor == 0x0000FF, "Delphi clRed and target canvas are passed through");

host.Events.Clear();
host.Flag = 1;
host.LastColor = 0x123456;
Wave7_017_PakPaintTextPolicy.Paint(host, sender, canvas, node, column: 0, textType: 0);
Check(host.Events.SequenceEqual(new[] { "get-data", "read:24" }), "verified node leaves canvas color untouched and column/text type are ignored");
Check(host.LastColor == 0x123456, "successful rows retain the existing font color");

host.Events.Clear();
host.DataFailure = new InvalidOperationException("GetNodeData");
Expect<InvalidOperationException>(() => Wave7_017_PakPaintTextPolicy.Paint(host, sender, canvas, node, 3, 0), "node-data errors propagate");
Check(host.Events.SequenceEqual(new[] { "get-data" }), "node-data exception prevents byte access and painting");
host.DataFailure = null;

host.Events.Clear();
host.ReadFailure = new InvalidOperationException("read-byte");
Expect<InvalidOperationException>(() => Wave7_017_PakPaintTextPolicy.Paint(host, sender, canvas, node, 1, 2), "node-data byte errors propagate");
Check(host.Events.SequenceEqual(new[] { "get-data", "read:24" }), "byte-read exception prevents color mutation");
host.ReadFailure = null;

host.Events.Clear();
host.Flag = 0;
host.ColorFailure = new InvalidOperationException("font-color");
Expect<InvalidOperationException>(() => Wave7_017_PakPaintTextPolicy.Paint(host, sender, canvas, node, 2, 1), "font setter errors propagate");
Check(host.Events.SequenceEqual(new[] { "get-data", "read:24", "set:red" }), "font setter is last operation");

Console.WriteLine("Wave7_017 paint-text checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}: {message}");
}

sealed class RecordingHost : IPakPaintTextHost
{
    public List<string> Events { get; } = [];
    public byte Flag { get; set; }
    public object? LastSender { get; private set; }
    public object? LastNode { get; private set; }
    public object? LastCanvas { get; private set; }
    public int LastColor { get; set; }
    public Exception? DataFailure { get; set; }
    public Exception? ReadFailure { get; set; }
    public Exception? ColorFailure { get; set; }

    public object? GetNodeData(object? sender, object? node)
    {
        Events.Add("get-data");
        if (DataFailure is not null) throw DataFailure;
        LastSender = sender;
        LastNode = node;
        return node;
    }

    public byte ReadNodeDataByte(object? nodeData, int offset)
    {
        Events.Add($"read:{offset}");
        if (ReadFailure is not null) throw ReadFailure;
        return Flag;
    }

    public void SetCanvasFontColor(object? targetCanvas, int delphiColor)
    {
        Events.Add("set:red");
        if (ColorFailure is not null) throw ColorFailure;
        LastCanvas = targetCanvas;
        LastColor = delphiColor;
    }
}
