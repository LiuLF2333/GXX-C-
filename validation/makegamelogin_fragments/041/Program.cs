using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new EditorHost();
var node = new object();
IVirtualTreeEditLink? result = new SentinelLink("old output");

TfrmGUI_vstItemHintCreateEditor.Execute(host, host.ItemHintTree, node, 3, out result);
Check(result is SentinelLink { Name: "item" }, "item-hint tree selects item editor");
Check(host.ItemCreates == 1 && host.TextCreates == 0, "only item editor factory called");

// The original code branches solely on Sender identity; all other senders use the text editor.
TfrmGUI_vstItemHintCreateEditor.Execute(host, new object(), node, 99, out result);
Check(result is SentinelLink { Name: "text" }, "non-item tree selects text editor");
Check(host.ItemCreates == 1 && host.TextCreates == 1, "only text editor factory called");

// Nil Sender is also on the else path. Node/column do not change class selection.
TfrmGUI_vstItemHintCreateEditor.Execute(host, null, null, -1, out result);
Check(result is SentinelLink { Name: "text" }, "nil sender selects text editor");
Check(host.TextCreates == 2, "nil sender constructs text editor again");

// Each invocation replaces its output with the new interface, rather than retaining the old link.
var previous = result;
TfrmGUI_vstItemHintCreateEditor.Execute(host, host.ItemHintTree, null, 0, out result);
Check(!ReferenceEquals(result, previous) && result is SentinelLink { Name: "item" }, "out link is freshly assigned");

Console.WriteLine("GuiEdit fragment 041 editor selection checks passed.");

sealed class EditorHost : IItemHintEditorHost
{
    public object ItemHintTree { get; } = new();
    public int ItemCreates { get; private set; }
    public int TextCreates { get; private set; }

    public IVirtualTreeEditLink CreateItemHintEditLink()
    {
        ItemCreates++;
        return new SentinelLink("item");
    }

    public IVirtualTreeEditLink CreateItemHintTextEditLink()
    {
        TextCreates++;
        return new SentinelLink("text");
    }
}

sealed class SentinelLink(string name) : IVirtualTreeEditLink
{
    public string Name { get; } = name;
}
