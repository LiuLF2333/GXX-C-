using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var list = new FindList(new[] { "192.0.2.1", "192.0.2.2", "192.0.2.2" });
var host = new FindHost(list);
ushort key = 0x46;
ListBoxFindIpPolicy.OnKeyDown(new object(), ref key, 1 << 2, host);
Assert.Check(list.ItemIndex == 1 && key == 0x46, "Ctrl+F selects the first case-insensitive match and leaves Key unchanged");

host.QueryAccepted = false;
list.ItemIndex = -1;
ListBoxFindIpPolicy.OnKeyDown(new object(), ref key, 1 << 2, host);
Assert.Check(list.ItemIndex == -1, "cancel leaves selection unchanged");

int queries = host.QueryCalls;
ListBoxFindIpPolicy.OnKeyDown(new object(), ref key, 0, host);
Assert.Check(host.QueryCalls == queries, "without Ctrl it does not prompt");

host.IsListBox = false;
ListBoxFindIpPolicy.OnKeyDown(new object(), ref key, 1 << 2, host);
Assert.Check(host.QueryCalls == queries, "non-list sender is ignored");
Console.WriteLine("Wave7/035 key-search checks passed.");

sealed class FindList(string[] items) : IListBoxFindIpList
{
    public int ItemIndex { get; set; } = -1;
    public int ItemsCount => items.Length;
    public string GetItem(int index) => items[index];
    public void SetItemIndex(int index) => ItemIndex = index;
}

sealed class FindHost(FindList list) : IListBoxFindIpHost
{
    public bool IsListBox { get; set; } = true;
    public bool QueryAccepted { get; set; } = true;
    public int QueryCalls { get; private set; }
    public bool SenderIsListBox(object? sender) => IsListBox;
    public IListBoxFindIpList AsListBox(object sender) => list;
    public bool InputQuery(string caption, string prompt, ref string value)
    {
        QueryCalls++;
        Assert.Check(caption == "输入IP" && prompt == "请输入要查找的IP地址", "query strings");
        value = "192.0.2.2";
        return QueryAccepted;
    }
    public int CompareText(string left, string right) => StringComparer.OrdinalIgnoreCase.Compare(left, right);
}

static class Assert
{
    public static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
