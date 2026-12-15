using System.Text;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding ansi = Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

var rows = Enumerable.Range(0, 4).Select(i => NewNode((byte)i, 83)).ToArray();
var hidden = NewNode(0, 83);
var tree = new FakeTree(rows, hidden);
var host = new FakeHost(tree, ansi, TfrmGUI_mmiOldClick.IDYES);
TfrmGUI_mmiOldClick.Execute(host);

Check(host.ConfirmCalls == 1, "confirmation count");
Check(host.Message == "是否要还原默认旧模式的提示文字？" && host.Caption == "确认信息", "exact confirmation copy");
Check(host.Flags == 0x24, "MB_YESNO | MB_ICONQUESTION flags");
Check(host.Trace.SequenceEqual(new[] { "confirm", "first:visible", "data:0", "next:0:visible", "data:1", "next:1:visible", "data:2", "next:2:visible", "data:3", "next:3:visible", "invalidate", "save:true" }), "visible traversal and side-effect order");

string[] expected = ["重量<$v>", "持久<$v>", "数量<$v>", "品质<$v>"];
for (int i = 0; i < rows.Length; i++)
{
    byte[] node = rows[i];
    Check(node[0] == i, "property index is preserved");
    ReadOnlySpan<byte> shortString = node.AsSpan(2, 80);
    int byteLength = ansi.GetByteCount(expected[i]);
    Check(shortString[0] == byteLength, "ShortString byte length");
    Check(ansi.GetString(shortString.Slice(1, shortString[0])) == expected[i], "old-mode text content");
    Check(node[1] == 0xA1 && node[2 + 1 + byteLength] == 0, "neighboring record bytes preserved and fixed buffer tail cleared");
}
Check(hidden[2] == 0xA1 && hidden[3] == 0xA1, "hidden node is not traversed");
Check(tree.InvalidationCount == 1 && host.SaveHintTextEnabled, "invalidate and enable save");

// No answer must have no tree or save-state side effects.
var declineTree = new FakeTree([NewNode(0, 83)]);
var declineHost = new FakeHost(declineTree, ansi, 7);
TfrmGUI_mmiOldClick.Execute(declineHost);
Check(declineTree.Trace.SequenceEqual(new[] { "confirm" }) && declineTree.InvalidationCount == 0, "decline short-circuits before tree access");
Check(!declineHost.SaveHintTextEnabled, "decline preserves disabled save button");

// Invalid node indexes fail at the same lookup point and do not claim the operation completed.
var invalidTree = new FakeTree([NewNode(4, 83)]);
var invalidHost = new FakeHost(invalidTree, ansi, TfrmGUI_mmiOldClick.IDYES);
bool threw = false;
try { TfrmGUI_mmiOldClick.Execute(invalidHost); }
catch (IndexOutOfRangeException) { threw = true; }
Check(threw && invalidTree.InvalidationCount == 0 && !invalidHost.SaveHintTextEnabled, "invalid index stops before completion side effects");

Console.WriteLine("MakeGameLogin fragment 037 checks passed.");

static byte[] NewNode(byte propertyIndex, int length)
{
    var data = Enumerable.Repeat((byte)0xA1, length).ToArray();
    data[0] = propertyIndex;
    return data;
}

sealed class FakeTree : ITfrmGUIMmiOldHintTree
{
    private readonly byte[][] _visible;
    private int _position;
    public List<string> Trace { get; } = new();
    public int InvalidationCount { get; private set; }
    public FakeTree(byte[][] visible, params byte[][] hidden) { _visible = visible; }
    public object? GetFirst(bool includeHidden) { Trace.Add(includeHidden ? "first:all" : "first:visible"); _position = 0; return _visible.Length == 0 ? null : _visible[0]; }
    public object? GetNext(object node, bool includeHidden)
    {
        int index = Array.IndexOf(_visible, (byte[])node);
        Trace.Add($"next:{index}:{(includeHidden ? "all" : "visible")}");
        _position = index + 1;
        return _position < _visible.Length ? _visible[_position] : null;
    }
    public Memory<byte> GetNodeData(object node) { Trace.Add("data:" + ((byte[])node)[0]); return (byte[])node; }
    public void Invalidate() { Trace.Add("invalidate"); InvalidationCount++; }
}

sealed class FakeHost : ITfrmGUIMmiOldClickHost
{
    private readonly FakeTree _tree;
    private readonly int _answer;
    private bool _saveHintTextEnabled;
    public FakeHost(FakeTree tree, Encoding encoding, int answer) { _tree = tree; AnsiEncoding = encoding; _answer = answer; }
    public Encoding AnsiEncoding { get; }
    public ITfrmGUIMmiOldHintTree ItemHintTextTree => _tree;
    public bool SaveHintTextEnabled { get => _saveHintTextEnabled; set { _saveHintTextEnabled = value; _tree.Trace.Add("save:" + value.ToString().ToLowerInvariant()); } }
    public int ConfirmCalls { get; private set; }
    public string? Message { get; private set; }
    public string? Caption { get; private set; }
    public uint Flags { get; private set; }
    public List<string> Trace => _tree.Trace;
    public int Confirm(string message, string caption, uint flags)
    {
        ConfirmCalls++; Message = message; Caption = caption; Flags = flags; _tree.Trace.Add("confirm"); return _answer;
    }
}
