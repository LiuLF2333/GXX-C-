using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

nint sender = (nint)0x1111;
nint node = (nint)0x2222;
nint entry = (nint)0x3333;

var liveHost = new FakeHost(entry);
TFrmJSYDesign_vstObjectListFreeNode.Execute(liveHost, sender, node);
Check(liveHost.Calls.SequenceEqual(new[] { "get:1111:2222", "clear:3333:0" }), "GetNodeData precedes clearing Name at +0");
Check(liveHost.LastEntryAddress == entry && liveHost.LastFieldOffset == 0, "only the Delphi AnsiString field is released");
Check(liveHost.ControlFieldValue == (nint)0x4444, "adjacent Control pointer remains untouched");

var nullHost = new FakeHost(0);
TFrmJSYDesign_vstObjectListFreeNode.Execute(nullHost, sender, node);
Check(nullHost.Calls.SequenceEqual(new[] { "get:1111:2222" }), "nil node data exits without cleanup");

var throwingHost = new FakeHost(entry) { ThrowOnGet = true };
bool propagated = false;
try { TFrmJSYDesign_vstObjectListFreeNode.Execute(throwingHost, sender, node); }
catch (InvalidOperationException ex) when (ex.Message == "host get failure") { propagated = true; }
Check(propagated && throwingHost.Calls.SequenceEqual(new[] { "get:1111:2222" }), "GetNodeData failure propagates and prevents later cleanup");

Console.WriteLine("vstObjectListFreeNode cleanup checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + message);
}

sealed class FakeHost(nint data) : IJSYDesignFreeNodeHost
{
    public List<string> Calls { get; } = new();
    public nint LastEntryAddress { get; private set; }
    public int LastFieldOffset { get; private set; } = -1;
    public nint ControlFieldValue { get; } = (nint)0x4444;
    public bool ThrowOnGet { get; init; }

    public nint GetNodeData(nint sender, nint node)
    {
        Calls.Add($"get:{sender.ToInt64():x}:{node.ToInt64():x}");
        if (ThrowOnGet) throw new InvalidOperationException("host get failure");
        return data;
    }

    public void ClearDelphiAnsiStringField(nint entryAddress, int fieldOffset)
    {
        Calls.Add($"clear:{entryAddress.ToInt64():x}:{fieldOffset}");
        LastEntryAddress = entryAddress;
        LastFieldOffset = fieldOffset;
    }
}

