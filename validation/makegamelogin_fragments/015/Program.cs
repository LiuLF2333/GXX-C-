using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var journal = new List<string>();
var itemHint = new FakeTree("item", journal, new byte[] { 1, 2, 3, 4, 5, 6, 7 }, new byte[] { 8, 9, 10, 11, 12, 13 });
var itemHintText = new FakeTree("text", journal, new byte[] { 21, 22, 23 }, new byte[] { 31, 32, 33 });
var form = new FakeForm(258, 0, itemHint, itemHintText, journal);

TfrmGUI_btn1Click.Execute(form);
Check(itemHint.Data[0][5] == 2 && itemHint.Data[1][5] == 2, "page 0 writes wrapped alignment to offset 5 of each node");
Check(itemHint.Data[0][4] == 5 && itemHint.Data[0][6] == 7, "page 0 leaves adjacent item-hint bytes unchanged");
Check(itemHintText.Data[0][1] == 22 && itemHintText.Data[1][1] == 32, "inactive text tree must remain untouched");
Check(itemHint.InvalidateCount == 1 && itemHintText.InvalidateCount == 0, "only active tree invalidated");
Check(form.SaveHintTextEnabled, "save button enabled");
Check(journal.SequenceEqual(new[]
{
    "item.first:hidden=False", "item.data:0", "item.next:0:hidden=False", "item.data:1", "item.next:1:hidden=False",
    "item.invalidate", "save.enabled=True"
}), "page 0 operation order");

form.AlignmentAdjustItemIndex = -1;
form.ActivePageIndex = 3;
form.SaveHintTextEnabled = false;
journal.Clear();
TfrmGUI_btn1Click.Execute(form);
Check(itemHintText.Data[0][1] == 255 && itemHintText.Data[1][1] == 255, "nonzero page writes byte-cast alignment to offset 1");
Check(itemHint.Data[0][5] == 2 && itemHint.InvalidateCount == 1, "nonactive item-hint tree untouched on text page");
Check(itemHintText.InvalidateCount == 1 && form.SaveHintTextEnabled, "text tree invalidated before save enabled");
Check(journal.SequenceEqual(new[]
{
    "text.first:hidden=False", "text.data:0", "text.next:0:hidden=False", "text.data:1", "text.next:1:hidden=False",
    "text.invalidate", "save.enabled=True"
}), "nonzero page operation order");

var emptyTree = new FakeTree("empty", journal);
form.ActivePageIndex = 0;
form.ItemHintTree = emptyTree;
form.SaveHintTextEnabled = false;
journal.Clear();
TfrmGUI_btn1Click.Execute(form);
Check(emptyTree.InvalidateCount == 1 && form.SaveHintTextEnabled, "empty tree still invalidates then enables save");
Check(journal.SequenceEqual(new[] { "empty.first:hidden=False", "empty.invalidate", "save.enabled=True" }), "empty tree order");

Console.WriteLine("MakeGameLogin fragment 015 checks passed.");

sealed class FakeForm(int alignmentAdjustItemIndex, int activePageIndex, ITfrmGUIHintTree itemHintTree,
    ITfrmGUIHintTree itemHintTextTree, List<string> journal) : ITfrmGUIBtn1Host
{
    public int AlignmentAdjustItemIndex { get; set; } = alignmentAdjustItemIndex;
    public int ActivePageIndex { get; set; } = activePageIndex;
    public ITfrmGUIHintTree ItemHintTree { get; set; } = itemHintTree;
    public ITfrmGUIHintTree ItemHintTextTree { get; } = itemHintTextTree;
    private bool _saveHintTextEnabled;
    public bool SaveHintTextEnabled
    {
        get => _saveHintTextEnabled;
        set
        {
            _saveHintTextEnabled = value;
            journal.Add($"save.enabled={value}");
        }
    }
}

sealed class FakeTree : ITfrmGUIHintTree
{
    private readonly string _name;
    private readonly List<string> _journal;
    public List<byte[]> Data { get; } = new();
    public int InvalidateCount { get; private set; }

    public FakeTree(string name, List<string> journal, params byte[][] data)
    {
        _name = name;
        _journal = journal;
        Data.AddRange(data);
    }

    public object? GetFirst(bool includeHidden)
    {
        _journal.Add($"{_name}.first:hidden={includeHidden}");
        return Data.Count > 0 ? 0 : null;
    }

    public object? GetNext(object node, bool includeHidden)
    {
        int index = (int)node;
        _journal.Add($"{_name}.next:{index}:hidden={includeHidden}");
        return index + 1 < Data.Count ? index + 1 : null;
    }

    public Memory<byte> GetNodeData(object node)
    {
        int index = (int)node;
        _journal.Add($"{_name}.data:{index}");
        return Data[index];
    }

    public void Invalidate()
    {
        InvalidateCount++;
        _journal.Add($"{_name}.invalidate");
    }
}
