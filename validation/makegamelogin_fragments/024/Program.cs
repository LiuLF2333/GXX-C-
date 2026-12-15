using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new Host();
host.TextTree.Nodes.Add(new Node(BuildTextNode(7, 0x21)));
host.TextTree.Nodes.Add(new Node(BuildTextNode(2, 0x42)));
host.HintTree.Nodes.Add(new Node(BuildHintNode(0x10)));
host.HintTree.Nodes.Add(new Node(BuildHintNode(0x70)));

TfrmGUI_btnSaveHintTextClick.Execute(host);

Check(host.TextTable.AsSpan(7 * 82, 82).ToArray().All(b => b == 0x21), "text node 1 copied to indexed row");
Check(host.TextTable.AsSpan(2 * 82, 82).ToArray().All(b => b == 0x42), "text node 2 copied to indexed row");
Check(host.HintTable.AsSpan(0, 6).ToArray().All(b => b == 0x10), "hint row 1 copies bytes 0..5");
Check(host.HintTable[6] == 0xCC && host.HintTable[7] == 0xCC, "hint row reserved bytes 6..7 preserved");
Check(host.HintTable.AsSpan(8, 4).ToArray().All(b => b == 0x10), "hint row copies bytes 8..11");
Check(host.HintTable.AsSpan(12, 80).ToArray().All(b => b == 0x10), "hint row copies bytes 12..91");
Check(host.HintTable.AsSpan(96, 6).ToArray().All(b => b == 0x70), "hint rows follow tree order");
Check(host.TextTree.PreEditCount == 1 && host.HintTree.PreEditCount == 1, "both trees pre-edited once");
Check(host.TextTree.IncludeHiddenArguments.All(x => !x) && host.HintTree.IncludeHiddenArguments.All(x => !x), "hidden nodes excluded");
Check(host.Events.SequenceEqual(["text.pre", "text.first", "text.save", "hint.pre", "hint.first", "hint.save", "button:false"]), "save event order");
Check(!host.SaveHintTextEnabled, "save button disabled only after both files save");

var firstSaveFailure = new Host { FailOnSave = 1, SaveHintTextEnabled = true };
firstSaveFailure.Events.Clear();
firstSaveFailure.TextTree.Nodes.Add(new Node(BuildTextNode(0, 0x5A)));
bool firstThrew = false;
try { TfrmGUI_btnSaveHintTextClick.Execute(firstSaveFailure); }
catch (ApplicationException) { firstThrew = true; }
Check(firstThrew, "first save exception propagated");
Check(firstSaveFailure.Events.SequenceEqual(["text.pre", "text.first", "text.save.throw"]), "first save failure stops before second tree");
Check(firstSaveFailure.SaveHintTextEnabled, "first save failure leaves button enabled");

var secondSaveFailure = new Host { FailOnSave = 2, SaveHintTextEnabled = true };
secondSaveFailure.Events.Clear();
secondSaveFailure.TextTree.Nodes.Add(new Node(BuildTextNode(0, 0x5A)));
secondSaveFailure.HintTree.Nodes.Add(new Node(BuildHintNode(0x33)));
bool secondThrew = false;
try { TfrmGUI_btnSaveHintTextClick.Execute(secondSaveFailure); }
catch (ApplicationException) { secondThrew = true; }
Check(secondThrew, "second save exception propagated");
Check(secondSaveFailure.Events.SequenceEqual(["text.pre", "text.first", "text.save", "hint.pre", "hint.first", "hint.save.throw"]), "second save failure ordering");
Check(secondSaveFailure.TextTable.AsSpan(0, 82).ToArray().All(b => b == 0x5A), "first table stays changed after second save failure");
Check(secondSaveFailure.SaveHintTextEnabled, "second save failure leaves button enabled");

var badIndex = new Host();
badIndex.TextTree.Nodes.Add(new Node(BuildTextNode(255, 0x11)));
bool rangeThrew = false;
try { TfrmGUI_btnSaveHintTextClick.Execute(badIndex); }
catch (ArgumentOutOfRangeException) { rangeThrew = true; }
Check(rangeThrew, "invalid record index fails at copy boundary");
Check(!badIndex.Events.Contains("text.save"), "invalid text record prevents persistence");

Console.WriteLine("fragment 024 checks passed");

static byte[] BuildTextNode(byte index, byte value)
{
    byte[] node = new byte[83];
    node[0] = index;
    node.AsSpan(1).Fill(value);
    return node;
}

static byte[] BuildHintNode(byte value)
{
    byte[] node = new byte[96];
    node.AsSpan().Fill(value);
    return node;
}

sealed record Node(byte[] Data);

sealed class Tree(string name, List<string> events) : IHintTextSaveTree
{
    public List<Node> Nodes { get; } = new();
    public int PreEditCount { get; private set; }
    public List<bool> IncludeHiddenArguments { get; } = new();

    public void TreePreEdit()
    {
        PreEditCount++;
        events.Add($"{name}.pre");
    }

    public object? GetFirst(bool includeHidden)
    {
        IncludeHiddenArguments.Add(includeHidden);
        events.Add($"{name}.first");
        return Nodes.Count == 0 ? null : Nodes[0];
    }

    public object? GetNext(object node, bool includeHidden)
    {
        IncludeHiddenArguments.Add(includeHidden);
        int index = Nodes.IndexOf((Node)node);
        return index + 1 < Nodes.Count ? Nodes[index + 1] : null;
    }

    public ReadOnlyMemory<byte> GetNodeData(object node) => ((Node)node).Data;
}

sealed class Host : ITfrmGUISaveHintTextHost
{
    public List<string> Events { get; } = new();
    public Tree TextTree { get; }
    public Tree HintTree { get; }
    public byte[] TextTable { get; } = new byte[208 * 82];
    public byte[] HintTable { get; } = Enumerable.Repeat((byte)0xCC, 14 * 96).ToArray();
    public int FailOnSave { get; init; }
    private bool _saveHintTextEnabled;
    public bool SaveHintTextEnabled
    {
        get => _saveHintTextEnabled;
        set
        {
            _saveHintTextEnabled = value;
            Events.Add($"button:{value.ToString().ToLowerInvariant()}");
        }
    }

    public Host()
    {
        TextTree = new Tree("text", Events);
        HintTree = new Tree("hint", Events);
    }

    IHintTextSaveTree ITfrmGUISaveHintTextHost.ItemHintTextTree => TextTree;
    IHintTextSaveTree ITfrmGUISaveHintTextHost.ItemHintTree => HintTree;
    Memory<byte> ITfrmGUISaveHintTextHost.HintTextTable => TextTable;
    Memory<byte> ITfrmGUISaveHintTextHost.HintTable => HintTable;

    public void SaveItemHintTextIni()
    {
        Events.Add(FailOnSave == 1 ? "text.save.throw" : "text.save");
        if (FailOnSave == 1) throw new ApplicationException("text save failed");
    }

    public void SaveItemHintIni()
    {
        Events.Add(FailOnSave == 2 ? "hint.save.throw" : "hint.save");
        if (FailOnSave == 2) throw new ApplicationException("hint save failed");
    }
}
