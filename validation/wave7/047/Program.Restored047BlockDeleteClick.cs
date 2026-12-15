using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new DeleteHost();
Wave7_047_BlockDeleteClick.OnClick(null, host);
Check(host.Events.SequenceEqual(new[] { "index", "index", "count", "index", "get:0", "index", "delete:0", "lock", "copy", "remove:1.2.3.4", "unlock" }), "delete order");
host = new DeleteHost { Index = -1 };
Wave7_047_BlockDeleteClick.OnClick(null, host);
Check(host.Events.SequenceEqual(new[] { "index" }), "no selection exits immediately");
Console.WriteLine("Wave7/047 block delete checks passed.");

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class DeleteHost : IWave7BlockDeleteHost
{
    public readonly List<string> Events = new();
    public int Index;
    public int ItemIndex { get { Events.Add("index"); return Index; } }
    public int ItemCount { get { Events.Add("count"); return 1; } }
    public string GetItemText(int index) { Events.Add($"get:{index}"); return "1.2.3.4"; }
    public void DeleteItem(int index) => Events.Add($"delete:{index}");
    public void LockAddressList() => Events.Add("lock");
    public string CopyAddressText(string selectedText) { Events.Add("copy"); return selectedText; }
    public void DeleteAddressByText(string addressText) => Events.Add($"remove:{addressText}");
    public void UnlockAddressList() => Events.Add("unlock");
}
