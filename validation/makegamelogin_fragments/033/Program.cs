using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new Host();
TfrmGUIFormCreate.Initialize(host);

Check(host.Events[0] == "dll-register", "DLL must load/register first");
Check(host.Events[1] == "ini-open:E:\\Game\\GUI_Config.ini", "INI path is literal app-dir concatenation");
Check(host.Events[2] == "ini-read:Setup/ImageLibrary", "image library read first");
Check(host.Events[3] == "find:edtUI1" && host.Events[4] == "ini-read:NewUI1_PAK/FileName" && host.Events[5] == "find:edtUI1:set:UI1.PAK", "UI file name assignment ordering/default");
Check(host.Events[6] == "find:edtUIPW1" && host.Events[7] == "ini-read:NewUI1_PAK/Password" && host.Events[8] == "find:edtUIPW1:set:GEEM2", "UI password assignment ordering/default");
Check(host.Events.Contains("ini-dispose"), "INI is disposed before tree creation");
Check(IndexOf(host.Events, "ini-dispose") < IndexOf(host.Events, "itemhint-size:96"), "INI lifetime ends before tree setup");
Check(host.MirEdit.Text == "D:\\热血传奇", "default image library path");
for (int i = 1; i <= 5; i++)
{
    Check(host.Edits[$"edtUI{i}"].Text == $"UI{i}.PAK", $"file default {i}");
    Check(host.Edits[$"edtUIPW{i}"].Text == "GEEM2", $"password default {i}");
}

Check(host.ItemHint.NodeDataSize == 96 && host.ItemHint.Nodes.Count == 14, "hint tree size/count");
for (int k = 0; k < 14; k++)
{
    HintNode node = host.ItemHint.Nodes[k];
    Check(node.CheckType == HintCheckType.CheckBox, $"hint node {k} checkbox");
    Check(node.CheckState == (k % 2 == 0 ? HintCheckState.UncheckedNormal : HintCheckState.CheckedNormal), $"hint node {k} state");
    Check(node.Data.SequenceEqual(host.HintTable.Skip(k * 96).Take(96)), $"hint node {k} byte copy");
}

Check(host.ItemHintText.NodeDataSize == 83 && host.ItemHintText.Nodes.Count == 208, "hint-text tree size/count");
for (int k = 0; k < 208; k++)
{
    HintNode node = host.ItemHintText.Nodes[k];
    Check(node.Data[0] == unchecked((byte)k), $"hint-text ordinal {k}");
    Check(node.Data.AsSpan(1).SequenceEqual(host.HintTextTable.AsSpan(k * 82, 82)), $"hint-text row copy {k}");
}

Check(!host.SaveHintEnabled, "save hint text starts disabled");
string[] expected = ["左", "右", "中"];
Check(host.Alignment.List.Items.SequenceEqual(expected), "alignment combo values");
Check(host.OtherAlignment.Items.SequenceEqual(expected), "other alignment values");
Check(host.Alignment.ItemIndex == 0 && host.Page1 == 0 && host.Page2 == 0, "initial selected alignment and pages");
Check(host.Events[^3..].SequenceEqual(["alignment-index:0", "page1:0", "page2:0"]), "finalization order");
Check(host.Events.TakeLast(9).SequenceEqual([
    "alignment-add:左", "other-add:左", "alignment-add:右", "other-add:右", "alignment-add:中", "other-add:中",
    "alignment-index:0", "page1:0", "page2:0"]), "interleaved combo-add and page initialization order");
Console.WriteLine("MGL fragment 033 FormCreate checks passed.");

static int IndexOf(List<string> list, string value) => list.IndexOf(value);
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Host : ITfrmGuiFormCreateHost
{
    public Host()
    {
        ItemHint = new Tree("itemhint", this);
        ItemHintText = new Tree("itemhinttext", this);
        Alignment = new Combo("alignment", this, this);
        OtherAlignment = new TextList("other", this);
    }

    public List<string> Events { get; } = [];
    public byte[] HintTable { get; } = Enumerable.Range(0, 14 * 96).Select(i => (byte)(i / 96 % 2 == 0 ? 0 : i)).ToArray();
    public byte[] HintTextTable { get; } = Enumerable.Range(0, 208 * 82).Select(i => (byte)(i * 31 + 7)).ToArray();
    public string AppDirectory => "E:\\Game\\";
    public Edit MirEdit { get; } = new();
    public Dictionary<string, Edit> Edits { get; } = Enumerable.Range(1, 5)
        .SelectMany(i => new[] { $"edtUI{i}", $"edtUIPW{i}" })
        .ToDictionary(name => name, _ => new Edit());
    public Tree ItemHint { get; }
    public Tree ItemHintText { get; }
    public bool SaveHintEnabled { get; private set; } = true;
    public Combo Alignment { get; }
    public TextList OtherAlignment { get; }
    public int Page1 { get; private set; } = -1;
    public int Page2 { get; private set; } = -1;

    public ITextEdit MirDirectoryEdit => MirEdit;
    public IHintTree ItemHintTree => ItemHint;
    public IHintTree ItemHintTextTree => ItemHintText;
    IAlignmentCombo ITfrmGuiFormCreateHost.AlignmentAdjustCombo => Alignment;
    IHintTextList ITfrmGuiFormCreateHost.OtherHintAlignmentItems => OtherAlignment;

    public void LoadGuiEditDllAndRegisterMainForm() => Events.Add("dll-register");
    public IIniReader OpenIni(string path)
    {
        Events.Add("ini-open:" + path);
        return new Ini(this);
    }
    public ITextEdit FindEdit(string componentName)
    {
        Events.Add("find:" + componentName);
        return new TracedEdit(this, componentName, Edits[componentName]);
    }
    public void SetSaveHintTextEnabled(bool enabled) { SaveHintEnabled = enabled; Events.Add("save-enabled:" + enabled); }
    public void SetPageOneActiveIndex(int index) { Page1 = index; Events.Add("page1:" + index); }
    public void SetPageTwoActiveIndex(int index) { Page2 = index; Events.Add("page2:" + index); }

    private sealed class Ini(Host host) : IIniReader
    {
        public string ReadString(string section, string key, string defaultValue)
        {
            host.Events.Add($"ini-read:{section}/{key}");
            if (section == "Setup") return "D:\\热血传奇";
            if (key == "FileName") return $"UI{section[5]}.PAK";
            return defaultValue;
        }
        public void Dispose() => host.Events.Add("ini-dispose");
    }

    private sealed class TracedEdit(Host host, string name, Edit edit) : ITextEdit
    {
        public string Text
        {
            get => edit.Text;
            set { edit.Text = value; host.Events.Add($"find:{name}:set:{value}"); }
        }
    }

    public sealed class Edit : ITextEdit { public string Text { get; set; } = string.Empty; }

    public sealed class Tree(string name, Host host) : IHintTree
    {
        private int _nodeDataSize;
        public List<HintNode> Nodes { get; } = [];
        public int NodeDataSize
        {
            get => _nodeDataSize;
            set { _nodeDataSize = value; host.Events.Add($"{name}-size:{value}"); }
        }
        public HintNode AddChild()
        {
            var node = new HintNode(NodeDataSize);
            Nodes.Add(node);
            host.Events.Add(name + "-add");
            return node;
        }
    }

    public sealed class TextList(string name, Host host) : IHintTextList
    {
        public List<string> Items { get; } = [];
        public void Add(string text) { Items.Add(text); host.Events.Add($"{name}-add:{text}"); }
    }

    public sealed class Combo(string name, Host host, Host eventHost) : IAlignmentCombo
    {
        public TextList List { get; } = new(name, host);
        public IHintTextList Items => List;
        private int _itemIndex = -1;
        public int ItemIndex
        {
            get => _itemIndex;
            set { _itemIndex = value; eventHost.Events.Add($"alignment-index:{value}"); }
        }
    }
}
