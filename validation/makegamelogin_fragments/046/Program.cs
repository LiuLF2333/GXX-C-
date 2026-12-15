using System.Text;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException($"Validation failed: {label}");
}

var nodeData = new byte[TfrmGUI_vstItemHintGetText.RequiredNodeDataSize];
nodeData[1] = 4;
nodeData[3] = 207;
nodeData[5] = 2;
byte[] payload = Encoding.UTF8.GetBytes("耐久: <$v>");
nodeData[TfrmGUI_vstItemHintGetText.ShortStringOffset] = checked((byte)payload.Length);
payload.CopyTo(nodeData, TfrmGUI_vstItemHintGetText.ShortStringOffset + 1);

var source = new FakeTree(nodeData);
var node = new ItemHintTreeNode(8, new object());
var encoding = Encoding.UTF8;

string text = "unchanged";
TfrmGUI_vstItemHintGetText.GetText(source, node, 0, encoding, ref text);
Check(text == "9", "one-based node index");
Check(source.ReadCount == 1, "Delphi eagerly retrieves node data for index column");

TfrmGUI_vstItemHintGetText.GetText(source, node, 1, encoding, ref text);
Check(text == " ", "column one is a single-space placeholder");
TfrmGUI_vstItemHintGetText.GetText(source, node, 2, encoding, ref text);
Check(text == "自定义进度条", "line-kind lookup at byte 1");
TfrmGUI_vstItemHintGetText.GetText(source, node, 3, encoding, ref text);
Check(text == "耐久: <$v>", "ShortString at offset 12 with byte length and explicit encoding");
TfrmGUI_vstItemHintGetText.GetText(source, node, 4, encoding, ref text);
Check(text == " ", "column four is a single-space placeholder");
TfrmGUI_vstItemHintGetText.GetText(source, node, 5, encoding, ref text);
Check(text == "207", "numeric byte at offset 3");
TfrmGUI_vstItemHintGetText.GetText(source, node, 7, encoding, ref text);
Check(text == "中", "alignment lookup at byte 5");

text = "caller-value";
int lookupsBeforeUnassignedColumns = source.ReadCount;
TfrmGUI_vstItemHintGetText.GetText(source, node, 6, encoding, ref text);
TfrmGUI_vstItemHintGetText.GetText(source, node, 9, encoding, ref text);
Check(text == "caller-value", "unhandled columns preserve existing var CellText");
Check(source.ReadCount == lookupsBeforeUnassignedColumns + 2, "Delphi eagerly retrieves node data for checkbox and unknown columns");

nodeData[1] = 6;
Expect<ArgumentOutOfRangeException>(() => TfrmGUI_vstItemHintGetText.GetText(source, node, 2, encoding, ref text), "invalid kind ordinal");
nodeData[1] = 0;
nodeData[5] = 3;
Expect<ArgumentOutOfRangeException>(() => TfrmGUI_vstItemHintGetText.GetText(source, node, 7, encoding, ref text), "invalid alignment ordinal");
nodeData[5] = 0;
nodeData[TfrmGUI_vstItemHintGetText.ShortStringOffset] = 250;
Expect<FormatException>(() => TfrmGUI_vstItemHintGetText.GetText(source, node, 3, encoding, ref text), "ShortString cannot overrun its node buffer");
Expect<ArgumentException>(() => TfrmGUI_vstItemHintGetText.GetText(new FakeTree(new byte[95]), node, 5, encoding, ref text), "short node data rejected");

Console.WriteLine("Fragment 046 behavior checks passed.");

static void Expect<TException>(Action action, string label) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Validation failed: expected {typeof(TException).Name} for {label}");
}

sealed class FakeTree(byte[] data) : IItemHintTreeNodeDataSource
{
    public int ReadCount { get; private set; }

    public ReadOnlyMemory<byte> GetNodeData(ItemHintTreeNode node)
    {
        ReadCount++;
        return data;
    }
}
