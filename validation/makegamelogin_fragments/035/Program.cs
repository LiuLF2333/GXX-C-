using System.Text;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var ansi = Encoding.GetEncoding(936);
VerifyConfirmationAndAllAskRows(ansi);
VerifyNoDoesNothing(ansi);
VerifyUnexpectedAnswerDoesNothing(ansi);
VerifyInvalidPropertyIndexFailsAtArrayLookup(ansi);
Console.WriteLine("MakeGameLogin fragment 035 checks passed.");

static void VerifyConfirmationAndAllAskRows(Encoding ansi)
{
    var nodes = Enumerable.Range(0, 4).Select(i => new FakeNode((byte)i, dataSize: 84)).ToArray();
    foreach (var node in nodes)
    {
        node.Data[1] = 0x7B;
        node.Data[82] = 0xD2;
        node.Data[83] = 0xE3;
    }
    var tree = new FakeTree(nodes);
    var host = new FakeHost(tree) { Answer = TfrmGUI_mmiAskClick.IdYes, SaveEnabled = false };

    TfrmGUI_mmiAskClick.Execute(host, ansi);

    Check(host.MessageBoxCalls == 1, "confirmation is shown once");
    Check(host.LastMessage == TfrmGUI_mmiAskClick.ConfirmationMessage, "exact localized question text");
    Check(host.LastCaption == TfrmGUI_mmiAskClick.ConfirmationCaption, "exact caption");
    Check(host.LastFlags == TfrmGUI_mmiAskClick.MbYesNoIconQuestion, "yes/no question icon flags");
    Check(tree.FirstCalls == 1 && tree.NextCalls == 4 && tree.HiddenArgumentWasAlwaysFalse, "visible nodes are traversed in order");
    Check(tree.InvalidateCalls == 1, "tree is invalidated exactly once after traversal");
    Check(host.SaveEnabled, "successful restore enables save button");

    for (int i = 0; i < nodes.Length; i++)
    {
        byte[] expectedText = ansi.GetBytes(TfrmGUI_mmiAskClick.AskHintTexts[i]);
        byte[] actualBuffer = nodes[i].Data.AsSpan(2, 80).ToArray();
        Check(actualBuffer[0] == expectedText.Length, $"row {i} ShortString byte length");
        Check(actualBuffer.AsSpan(1, expectedText.Length).SequenceEqual(expectedText), $"row {i} exact ASK text bytes");
        Check(actualBuffer.AsSpan(1 + expectedText.Length).ToArray().All(b => b == 0), $"row {i} fixed ShortString tail is padded");
        Check(nodes[i].Data[0] == i && nodes[i].Data[1] == 0x7B, $"row {i} index and alignment bytes are untouched");
        Check(nodes[i].Data[82] == 0xD2 && nodes[i].Data[83] == 0xE3, $"row {i} bytes outside the 80-byte destination are untouched");
    }
}

static void VerifyNoDoesNothing(Encoding ansi)
{
    var node = new FakeNode(2, 84);
    Array.Fill(node.Data, (byte)0xA5);
    var before = node.Data.ToArray();
    var tree = new FakeTree(node);
    var host = new FakeHost(tree) { Answer = 7, SaveEnabled = false };
    TfrmGUI_mmiAskClick.Execute(host, ansi);
    Check(node.Data.SequenceEqual(before), "IDNO preserves node bytes");
    Check(tree.FirstCalls == 0 && tree.InvalidateCalls == 0, "IDNO skips tree traversal and invalidation");
    Check(!host.SaveEnabled, "IDNO leaves save button state untouched");
}

static void VerifyUnexpectedAnswerDoesNothing(Encoding ansi)
{
    var tree = new FakeTree(new FakeNode(0, 84));
    var host = new FakeHost(tree) { Answer = 0, SaveEnabled = true };
    TfrmGUI_mmiAskClick.Execute(host, ansi);
    Check(tree.FirstCalls == 0 && tree.InvalidateCalls == 0 && host.SaveEnabled, "non-IDYES results do not mutate UI state");
}

static void VerifyInvalidPropertyIndexFailsAtArrayLookup(Encoding ansi)
{
    var tree = new FakeTree(new FakeNode(4, 84));
    var host = new FakeHost(tree) { Answer = TfrmGUI_mmiAskClick.IdYes };
    bool threw = false;
    try { TfrmGUI_mmiAskClick.Execute(host, ansi); }
    catch (IndexOutOfRangeException) { threw = true; }
    Check(threw, "invalid property ordinal fails at the default-text table lookup");
    Check(tree.InvalidateCalls == 0 && !host.SaveEnabled, "failure before end leaves invalidate/save side effects undone");
}

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class FakeNode(byte index, int dataSize)
{
    public byte[] Data { get; } = MakeData(index, dataSize);
    private static byte[] MakeData(byte index, int size)
    {
        var data = new byte[size];
        data[0] = index;
        return data;
    }
}

sealed class FakeTree(params FakeNode[] nodes) : ITfrmGUIAskHintTree
{
    private int position = -1;
    public int FirstCalls { get; private set; }
    public int NextCalls { get; private set; }
    public int InvalidateCalls { get; private set; }
    public bool HiddenArgumentWasAlwaysFalse { get; private set; } = true;
    public object? GetFirst(bool includeHidden)
    {
        FirstCalls++;
        HiddenArgumentWasAlwaysFalse &= !includeHidden;
        position = 0;
        return nodes.Length == 0 ? null : nodes[0];
    }
    public object? GetNext(object node, bool includeHidden)
    {
        NextCalls++;
        HiddenArgumentWasAlwaysFalse &= !includeHidden;
        position++;
        return position < nodes.Length ? nodes[position] : null;
    }
    public Memory<byte> GetNodeData(object node) => ((FakeNode)node).Data;
    public void Invalidate() => InvalidateCalls++;
}

sealed class FakeHost(ITfrmGUIAskHintTree tree) : ITfrmGUIAskClickHost
{
    public int Answer { get; set; }
    public bool SaveEnabled { get; set; }
    public int MessageBoxCalls { get; private set; }
    public string? LastMessage { get; private set; }
    public string? LastCaption { get; private set; }
    public uint LastFlags { get; private set; }
    public ITfrmGUIAskHintTree ItemHintTextTree => tree;
    public bool SaveHintTextEnabled { get => SaveEnabled; set => SaveEnabled = value; }
    public int MessageBox(string message, string caption, uint flags)
    {
        MessageBoxCalls++;
        LastMessage = message;
        LastCaption = caption;
        LastFlags = flags;
        return Answer;
    }
}
