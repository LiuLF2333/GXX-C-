using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new Host();
var edit = new Edit("WoRlD", 0);
Wave7WzlFilterChange.Handle(edit, host);
Check(host.Wzl.Visible.SequenceEqual(new[] { false, true, false }), "nonempty filter hides first, then reveals case-insensitive substring matches");
Check(host.Wzl.Events.Take(1).SequenceEqual(new[] { "begin" }) && host.Wzl.Events[^1] == "end", "update bracket wraps filtering");
Check(host.Map.Events.Count == 0, "Tag 0 selects Wzl tree and does not touch other trees");

host.Wzl.Events.Clear();
Wave7WzlFilterChange.Handle(new Edit("", 0), host);
Check(host.Wzl.Visible.All(v => v), "empty filter makes every node visible");
Check(!host.Wzl.Events.Contains("data"), "empty filter does not query node data or names");

host.Wav.Visible.Clear(); host.Wav.Visible.AddRange(new[] { true, true, true });
host.Wav.Events.Clear();
Wave7WzlFilterChange.Handle(new Edit(".WZL", 2), host);
Check(host.Wav.Visible.SequenceEqual(new[] { false, true, false }), "Tag 2 selects Wav and filename-only matches extension case-insensitively");
Check(host.Wav.Events[^1] == "end", "nonempty Wav filtering ends update after traversal");

host.Wzl.Events.Clear(); host.Map.Events.Clear(); host.Wav.Events.Clear(); host.Other.Events.Clear();
int oldTextReads = Edit.TextReads;
Wave7WzlFilterChange.Handle(new Edit("ignored", 4), host);
Check(Edit.TextReads == oldTextReads + 1, "invalid tag still reads Edit.Text before returning");
Check(host.Wzl.Events.Count == 0 && host.Map.Events.Count == 0 && host.Wav.Events.Count == 0 && host.Other.Events.Count == 0, "invalid tag performs no tree operations");

Check(Wave7WzlFilterChange.LowerAscii("ÄBC-XY") == "Äbc-xy", "LowerCase only folds ASCII code units in this recovered unit");

var throwingHost = new Host { ThrowOnVisible = true };
bool propagated = false;
try { Wave7WzlFilterChange.Handle(new Edit("x", 0), throwingHost); }
catch (InvalidOperationException ex) when (ex.Message == "visible") { propagated = true; }
Check(propagated && !throwingHost.Wzl.Events.Contains("end"), "source propagates traversal errors without a finally EndUpdate");

Console.WriteLine("Wave7 Wzl filter handler checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Edit(string text, int tag) : IWave7FileFilterEdit
{
    public static int TextReads;
    public string Text { get { TextReads++; return text; } }
    public int Tag => tag;
}

sealed class Node(int data) : IWave7FileFilterNode { public int Data { get; } = data; }

sealed class Tree : IWave7FileFilterTree
{
    private readonly List<Node> _nodes = [new(0), new(1), new(2)];
    public List<bool> Visible { get; } = [true, true, true];
    public List<string> Events { get; } = [];
    public bool ThrowOnVisible { get; set; }
    public void BeginUpdate() { Events.Add("begin"); }
    public IWave7FileFilterNode? GetFirst(bool includeHidden) { Events.Add("first"); return _nodes[0]; }
    public IWave7FileFilterNode? GetNext(IWave7FileFilterNode node, bool includeHidden)
    {
        Events.Add("next");
        int index = _nodes.IndexOf((Node)node);
        return index + 1 < _nodes.Count ? _nodes[index + 1] : null;
    }
    public int? GetNodeDataIndex(IWave7FileFilterNode node) { Events.Add("data"); return ((Node)node).Data; }
    public void SetVisible(IWave7FileFilterNode node, bool visible)
    {
        Events.Add(visible ? "show" : "hide");
        if (ThrowOnVisible) throw new InvalidOperationException("visible");
        Visible[_nodes.IndexOf((Node)node)] = visible;
    }
    public void EndUpdate() => Events.Add("end");
}

sealed class Host : IWave7FileFilterHost
{
    public Tree Wzl { get; } = new();
    public Tree Map { get; } = new();
    public Tree Wav { get; } = new();
    public Tree Other { get; } = new();
    public IWave7FileFilterTree? WzlTree => Wzl;
    public IWave7FileFilterTree? MapTree => Map;
    public IWave7FileFilterTree? WavTree => Wav;
    public IWave7FileFilterTree? OtherTree => Other;
    public bool WzlFileNameOnly { get; set; }
    public bool MapFileNameOnly { get; set; }
    public bool WavFileNameOnly { get; set; } = true;
    public bool OtherFileNameOnly { get; set; }
    public IReadOnlyList<string?> FileNames { get; } = ["Data\\Hello.dat", "Data\\World.wzl", "Other.map"];
    public bool ThrowOnVisible { set => Wzl.ThrowOnVisible = value; }
}





