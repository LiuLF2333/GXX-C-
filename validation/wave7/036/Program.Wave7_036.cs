using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new BlockHost { Confirm = false };
Wave7_036_ActiveAddAllToBlock.Execute(host);
Assert.Check(host.Trace.Count == 1 && host.Trace[0] == "confirm", "cancel has no side effects");

host = new BlockHost { Confirm = true };
Wave7_036_ActiveAddAllToBlock.Execute(host);
Assert.Check(host.Trace.SequenceEqual(new[]
{
    "confirm", "text:0", "block-text:ip0", "block:ip0", "object:0", "context:136", "compare:ip0:ip0", "disconnect:0",
    "text:1", "block-text:ip1", "block:ip1", "object:1", "context:136", "compare:ip0:ip1",
    "refresh", "save"
}), "processes entries in order, disconnects matching context, then refreshes and saves: " + string.Join(",", host.Trace));
Console.WriteLine("Wave7/036 bulk-block checks passed.");

sealed class BlockHost : ISafeFilterActiveAddAllToBlockHost
{
    public bool Confirm { get; set; }
    public List<string> Trace { get; } = new();
    public bool ConfirmPermanentDisconnect(string message, string caption)
    {
        Assert.Check(message == Wave7_036_ActiveAddAllToBlock.ConfirmationMessage && caption == string.Empty, "confirmation payload");
        Trace.Add("confirm"); return Confirm;
    }
    public int ActiveItemCount => 2;
    public string GetActiveItemText(int index) { Trace.Add($"text:{index}"); return $"ip{index}"; }
    public object? GetActiveItemObject(int index) { Trace.Add($"object:{index}"); return index; }
    public void AddBlockedItemText(string address) => Trace.Add("block-text:" + address);
    public void AddPermanentBlockedAddress(string address) => Trace.Add("block:" + address);
    public string GetContextAddressAtOffset(object? item, int byteOffset) { Trace.Add("context:" + byteOffset); return "ip0"; }
    public int CompareText(string left, string right) { Trace.Add($"compare:{left}:{right}"); return string.Compare(left, right, StringComparison.OrdinalIgnoreCase); }
    public void DisconnectContext(object? item) => Trace.Add("disconnect:" + item);
    public void RefreshActiveItems() => Trace.Add("refresh");
    public void SavePermanentBlockedList() => Trace.Add("save");
}

static class Assert
{
    public static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
