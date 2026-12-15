using System.Text;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void CheckThat(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + description);
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding ansi = Encoding.GetEncoding(936);

var host = new FakeHintTextHost(TfrmGUI_mmiDefaultClick.IdYes, ansi);
host.AddNode(0, align: 2, trailing: 0xA5);
host.AddNode(1, align: 1, trailing: 0xA5, priorText: "old long text that must be completely cleared");
host.AddNode(2, align: 0, trailing: 0xA5);
host.AddNode(3, align: 2, trailing: 0xA5);

TfrmGUI_mmiDefaultClick.Execute(host);

CheckThat(host.MessageCalls == 1, "prompt once");
CheckThat(host.Message == "是否要还原默认的提示文字？" && host.Caption == "确认信息", "exact Chinese message and caption");
CheckThat(host.Flags == 0x24, "MB_YESNO | MB_ICONQUESTION flags");
CheckThat(host.TreeCalls.SequenceEqual(new[] { "first:hidden=False", "next:hidden=False", "next:hidden=False", "next:hidden=False", "next:hidden=False" }),
    "walks each node in order with includeHidden false");
CheckThat(host.Invalidations == 1 && host.SaveEnabled, "invalidate and enable save after successful traversal");

string[] defaults = ["重量: <$v>", "持久: <$v>", "数量: <$v>", "品质: <$v>"];
for (int i = 0; i < defaults.Length; i++)
{
    byte[] data = host.Nodes[i];
    CheckThat(data[0] == i, $"row {i} property index is preserved");
    CheckThat(data[1] == (i % 3 == 0 ? 2 : i == 1 ? 1 : 0), $"row {i} alignment byte is preserved");
    byte[] expectedBytes = ansi.GetBytes(defaults[i]);
    int expectedLength = expectedBytes.Length;
    CheckThat(data[2] == expectedLength, $"row {i} ShortString length byte");
    CheckThat(data.AsSpan(3, expectedLength).SequenceEqual(expectedBytes), $"row {i} default content in process ANSI code page");
    CheckThat(data.AsSpan(3 + expectedLength, 79 - expectedLength).IndexOfAnyExcept((byte)0) < 0,
        $"row {i} old text and ShortString padding are overwritten");
    CheckThat(data[82] == 0xA5, $"row {i} final byte outside 80-byte text buffer is preserved");
}

var cancelHost = new FakeHintTextHost(7, ansi);
cancelHost.AddNode(0, align: 1, trailing: 0xCC, priorText: "leave this as-is");
byte[] beforeCancel = (byte[])cancelHost.Nodes[0].Clone();
TfrmGUI_mmiDefaultClick.Execute(cancelHost);
CheckThat(cancelHost.TreeCalls.Count == 0 && cancelHost.Invalidations == 0 && !cancelHost.SaveEnabled,
    "non-yes answer performs no tree/UI mutation");
CheckThat(cancelHost.Nodes[0].SequenceEqual(beforeCancel), "cancel preserves node bytes");

var invalidIndexHost = new FakeHintTextHost(TfrmGUI_mmiDefaultClick.IdYes, ansi);
invalidIndexHost.AddNode(0, align: 0, trailing: 0xDD);
invalidIndexHost.AddNode(4, align: 0, trailing: 0xDD);
bool threw = false;
try { TfrmGUI_mmiDefaultClick.Execute(invalidIndexHost); }
catch (IndexOutOfRangeException) { threw = true; }
CheckThat(threw, "out-of-range property index fails instead of silently mapping to another property");
CheckThat(invalidIndexHost.Invalidations == 0 && !invalidIndexHost.SaveEnabled,
    "failure before completing traversal skips final invalidate and save enable");
CheckThat(ReadShortString(invalidIndexHost.Nodes[0], ansi) == defaults[0], "earlier nodes remain changed when a later node fails");

Console.WriteLine("TfrmGUI.mmiDefaultClick behavior checks passed.");

static string ReadShortString(byte[] node, Encoding encoding)
{
    int count = node[2];
    return encoding.GetString(node, 3, count);
}

sealed class FakeHintTextHost : ITfrmGUIMmiDefaultClickHost
{
    private readonly List<byte[]> _nodes = new();
    private readonly int _answer;
    private int _next;
    public FakeHintTextHost(int answer, Encoding ansiEncoding)
    {
        _answer = answer;
        LegacyEncoding = ansiEncoding;
    }
    public Encoding LegacyEncoding { get; }
    public IReadOnlyList<byte[]> Nodes => _nodes;
    public List<string> TreeCalls { get; } = new();
    public int MessageCalls { get; private set; }
    public string Message { get; private set; } = string.Empty;
    public string Caption { get; private set; } = string.Empty;
    public uint Flags { get; private set; }
    public int Invalidations { get; private set; }
    public bool SaveEnabled { get; private set; }

    public void AddNode(byte propertyIndex, byte align, byte trailing, string priorText = "")
    {
        byte[] data = new byte[83];
        data[0] = propertyIndex;
        data[1] = align;
        byte[] oldText = LegacyEncoding.GetBytes(priorText);
        data[2] = checked((byte)oldText.Length);
        oldText.CopyTo(data, 3);
        data[82] = trailing;
        _nodes.Add(data);
    }

    public int MessageBox(string message, string caption, uint flags)
    {
        MessageCalls++;
        Message = message;
        Caption = caption;
        Flags = flags;
        return _answer;
    }

    public object? GetFirstHintTextNode(bool includeHidden)
    {
        TreeCalls.Add($"first:hidden={includeHidden}");
        _next = 0;
        return _nodes.Count == 0 ? null : _next++;
    }

    public object? GetNextHintTextNode(object node, bool includeHidden)
    {
        TreeCalls.Add($"next:hidden={includeHidden}");
        return _next < _nodes.Count ? _next++ : null;
    }

    public Memory<byte> GetHintTextNodeData(object node) => _nodes[(int)node];
    public void InvalidateHintTextTree() => Invalidations++;
    public bool SaveHintTextEnabled { set => SaveEnabled = value; }
}
