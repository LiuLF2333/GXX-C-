using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new TransferHost("one", "two");
Wave7_043_BlockAddAllToTemp.Execute(host);
Check(host.Events.SequenceEqual(new[] { "count", "get:0", "temp:one", "register:one", "get:1", "temp:two", "register:two", "clear-global", "clear-ui", "save" }), "transfer and cleanup order");
host = new TransferHost();
Wave7_043_BlockAddAllToTemp.Execute(host);
Check(host.Events.SequenceEqual(new[] { "count", "clear-global", "clear-ui", "save" }), "empty transfer still clears and saves");
Console.WriteLine("Wave7/043 block-to-temp checks passed.");

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
sealed class TransferHost(params string[] values) : IBlockToTempHost
{
    public readonly List<string> Events = new();
    public int BlockCount { get { Events.Add("count"); return values.Length; } }
    public string GetBlockItem(int index) { Events.Add($"get:{index}"); return values[index]; }
    public void AddTempItem(string value) => Events.Add($"temp:{value}");
    public void RegisterTemporaryAddress(string value) => Events.Add($"register:{value}");
    public void ClearGlobalBlockAddressList() => Events.Add("clear-global");
    public void ClearBlockItems() => Events.Add("clear-ui");
    public void SavePermanentFilter() => Events.Add("save");
}
