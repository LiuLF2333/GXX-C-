using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

foreach (int checkState in new[] { 0, 1, 3, 4, 5 })
{
    var data = new byte[] { 0xA1, 0xB2, 0xC3, 0xD4, 0xE5 };
    var trace = new List<string>();
    var tree = new FakeTree(data, trace);
    var node = new FakeNode(checkState, trace);
    var button = new FakeButton(data, trace, initiallyEnabled: false, expectedByte: 0);

    TfrmGUI_vstItemHintChecked.Execute(tree, node, button);

    Check(data[2] == 0, $"state {checkState} clears the checkbox byte");
    Check(data[0] == 0xA1 && data[1] == 0xB2 && data[3] == 0xD4 && data[4] == 0xE5,
        $"state {checkState} mutates no adjacent bytes");
    Check(button.Enabled, $"state {checkState} enables save");
    Check(trace.SequenceEqual(new[] { "get-node-data", "read-check-state", "set-enabled" }),
        $"state {checkState} event order");
    Check(button.WasByteUpdatedBeforeEnable, $"state {checkState} writes data before enabling save");
}

{
    var data = new byte[] { 0, 0, 0x7F, 0, 0 };
    var trace = new List<string>();
    var tree = new FakeTree(data, trace);
    var node = new FakeNode(ItemHintVirtualTreeCheckState.CheckedNormal, trace);
    var button = new FakeButton(data, trace, initiallyEnabled: false, expectedByte: 1);
    TfrmGUI_vstItemHintChecked.Execute(tree, node, button);
    Check(data[2] == 1, "csCheckedNormal writes exactly 1");
    Check(button.Enabled && button.WasByteUpdatedBeforeEnable, "checked mutation precedes save enable");
}

// Setting Enabled to true is still part of the handler even when already true.
{
    var data = new byte[] { 0, 0, 1 };
    var trace = new List<string>();
    var tree = new FakeTree(data, trace);
    var node = new FakeNode(0, trace);
    var button = new FakeButton(data, trace, initiallyEnabled: true, expectedByte: 0);
    TfrmGUI_vstItemHintChecked.Execute(tree, node, button);
    Check(trace[^1] == "set-enabled" && data[2] == 0, "enabled setter still invoked for an enabled button");
}

// Invalid node data faults before touching the save button, as dereferencing byte +2 did in Delphi.
{
    var trace = new List<string>();
    var tree = new FakeTree(new byte[] { 1, 2 }, trace);
    var node = new FakeNode(ItemHintVirtualTreeCheckState.CheckedNormal, trace);
    var button = new FakeButton(new byte[] { 1, 2 }, trace, initiallyEnabled: false, expectedByte: 1);
    bool threw = false;
    try { TfrmGUI_vstItemHintChecked.Execute(tree, node, button); }
    catch (ArgumentException) { threw = true; }
    Check(threw && !button.Enabled, "short node data fails before enabling save");
    Check(trace.SequenceEqual(new[] { "get-node-data" }), "short data fails before reading checkbox or touching button");
}

Console.WriteLine("MGL recovered fragment 040 checks passed.");

sealed class FakeNode(int checkState, List<string> trace) : IItemHintCheckedNode
{
    public int CheckState
    {
        get { trace.Add("read-check-state"); return checkState; }
    }
}

sealed class FakeTree(byte[] data, List<string> trace) : IItemHintCheckedTree
{
    public Memory<byte> GetNodeData(IItemHintCheckedNode node)
    {
        trace.Add("get-node-data");
        return data;
    }
}

sealed class FakeButton(byte[] data, List<string> trace, bool initiallyEnabled, byte expectedByte) : IItemHintSaveButton
{
    private bool enabled = initiallyEnabled;
    public bool WasByteUpdatedBeforeEnable { get; private set; }
    public bool Enabled
    {
        get => enabled;
        set
        {
            trace.Add("set-enabled");
            WasByteUpdatedBeforeEnable = data.Length > 2 && data[2] == expectedByte;
            enabled = value;
        }
    }
}
