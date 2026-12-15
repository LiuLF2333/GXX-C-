using System.Text;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var tree = new TestTree();
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var decoder = new TestAnsiDecoder();
object node = new();
string text = "unchanged";

string[] propertyNames = ["重量", "持久", "数量", "品质"];
string[] propertyTexts = ["重量: <$v>", "持久: <$v>", "数量: <$v>", "品质: <$v>"];
string[] alignments = ["左", "右", "中"];
for (byte property = 0; property < 4; property++)
{
    for (byte alignment = 0; alignment < 3; alignment++)
    {
        tree.Data = MakeNode(property, alignment, "样例<$v>");
        TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 1, textType: 0, decoder, ref text);
        Check(text == propertyNames[property], $"property name {property}/{alignment}");
        TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 2, textType: 2, decoder, ref text);
        Check(text == propertyTexts[property], $"property text {property}/{alignment}");
        TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 4, textType: 1, decoder, ref text);
        Check(text == alignments[alignment], $"alignment {property}/{alignment}");
    }
}

// Column zero is one-based, uses the tree node's index and formats invariantly.
tree.Index = 16;
TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 0, textType: 0, decoder, ref text);
Check(text == "17" && tree.LastIndexNode == node, "one-based node index");

// ShortString starts at byte 2: one byte of length followed by exactly that many ANSI bytes.
tree.Data = MakeNode(3, 2, "品质: <$v>");
TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 3, textType: 0, decoder, ref text);
Check(text == "品质: <$v>", "ShortString payload uses supplied ANSI decoder");
Check(decoder.LastBytes.SequenceEqual(Encoding.GetEncoding(936).GetBytes("品质: <$v>")), "decoder receives exact shortstring payload bytes");

// An 80-byte node ShortString is valid: 1 length byte plus 80 payload bytes at offsets 2..82.
string eighty = new('A', 80);
tree.Data = MakeNode(0, 0, eighty);
TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 3, textType: 0, decoder, ref text);
Check(text == eighty && decoder.LastBytes.Length == 80, "maximum 80-byte ShortString");

tree.Data = MakeNode(1, 1, string.Empty);
TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 3, textType: 3, decoder, ref text);
Check(text == string.Empty && decoder.LastBytes.Length == 0, "empty ShortString");

// The Delphi case statement has no default arm, but GetNodeData occurs before it.
int callsBeforeUnknown = tree.GetDataCalls;
text = "keep me";
TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 99, textType: 255, decoder, ref text);
Check(text == "keep me", "unsupported column leaves CellText untouched");
Check(tree.GetDataCalls == callsBeforeUnknown + 1, "node data is queried even for unsupported column");
Check(tree.IndexCalls == 1, "Node.Index is only read in column zero");

// Array indexing in the source consumes the record byte directly; it does not remap bad values.
tree.Data = MakeNode(4, 0, "x");
Expect<IndexOutOfRangeException>(() => TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 1, 0, decoder, ref text));
tree.Data = MakeNode(0, 3, "x");
Expect<IndexOutOfRangeException>(() => TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 4, 0, decoder, ref text));

// Corrupt ShortString length is rejected rather than reading beyond the 83-byte node record.
byte[] malformed = new byte[TfrmGUI_vstItemHintTextGetText.NodeDataSize];
malformed[2] = byte.MaxValue;
tree.Data = malformed;
Expect<ArgumentException>(() => TfrmGUI_vstItemHintTextGetText.Handle(tree, node, 3, 0, decoder, ref text));
Console.WriteLine("TfrmGUI.vstItemHintTextGetText compatibility checks passed.");

static byte[] MakeNode(byte property, byte alignment, string value)
{
    byte[] bytes = new byte[TfrmGUI_vstItemHintTextGetText.NodeDataSize];
    bytes[0] = property;
    bytes[1] = alignment;
    byte[] encoded = Encoding.GetEncoding(936).GetBytes(value);
    if (encoded.Length > 80) throw new ArgumentOutOfRangeException(nameof(value));
    bytes[2] = (byte)encoded.Length;
    encoded.CopyTo(bytes, 3);
    return bytes;
}

static void Expect<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}

sealed class TestTree : IItemHintTextCellTree
{
    public byte[] Data { get; set; } = new byte[TfrmGUI_vstItemHintTextGetText.NodeDataSize];
    public int Index { get; set; }
    public int GetDataCalls { get; private set; }
    public int IndexCalls { get; private set; }
    public object? LastIndexNode { get; private set; }
    public int GetNodeIndex(object node)
    {
        IndexCalls++;
        LastIndexNode = node;
        return Index;
    }
    public ReadOnlyMemory<byte> GetNodeData(object node)
    {
        GetDataCalls++;
        return Data;
    }
}

sealed class TestAnsiDecoder : IDelphiAnsiTextDecoder
{
    private readonly Encoding _encoding = Encoding.GetEncoding(936);
    public byte[] LastBytes { get; private set; } = [];
    public string Decode(ReadOnlyMemory<byte> bytes)
    {
        LastBytes = bytes.ToArray();
        return _encoding.GetString(LastBytes);
    }
}
