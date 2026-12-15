using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new Host { Confirm = false };
Wave7_036_ActiveAddAllToBlock.Execute(host);
Check(host.Events.SequenceEqual(["confirm"]), "cancellation returns before list queries or side effects");

host = new Host();
Wave7_036_ActiveAddAllToBlock.Execute(host);
Check(host.Events[0] == "confirm", "bulk confirmation is first");
Check(host.Events.SequenceEqual([
    "confirm", "count", "text:0", "block-ui:ip-a", "block-global:ip-a", "object:0", "context:136", "compare:ip-a:ip-a", "disconnect:owner-a",
    "text:1", "block-ui:ip-b", "block-global:ip-b", "object:1", "context:136", "compare:different:ip-b", "refresh", "save"]),
    "per-node reads and block appends follow Delphi order: " + string.Join(",", host.Events));
Check(host.Events[^2..].SequenceEqual(["refresh", "save"]), "refresh precedes persistence after the loop");
Check(host.StoredRows.SequenceEqual(["ip-a", "ip-b"]) && host.Permanent.SequenceEqual(["ip-a", "ip-b"]),
    "all visible active addresses are appended preserving duplicates/order");
Check(host.ConfirmMessage == Wave7_036_ActiveAddAllToBlock.ConfirmationMessage && host.ConfirmCaption == "",
    "confirmation text and empty caption match Delphi");

var growth = new Host { GrowCountOnFirstRead = true };
Wave7_036_ActiveAddAllToBlock.Execute(growth);
Check(growth.TextReadCount == 2 && growth.CountReadCount == 1, "loop upper bound reads Count once before the loop");

var failure = new Host { ThrowOn = "global:ip-a" };
try { Wave7_036_ActiveAddAllToBlock.Execute(failure); throw new Exception("expected host failure"); }
catch (InvalidOperationException ex) when (ex.Message == "host failure") { }
Check(!failure.Events.Contains("object:0") && !failure.Events.Contains("refresh") && !failure.Events.Contains("save"),
    "append failure stops later reads/refresh/save without rollback");
Check(failure.StoredRows.SequenceEqual(["ip-a"]) && failure.Permanent.Count == 0,
    "partial UI append remains if permanent-list add fails");

Console.WriteLine("ActiveAddAllToBlock checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Host : ISafeFilterActiveAddAllToBlockHost
{
    public bool Confirm { get; init; } = true;
    public bool GrowCountOnFirstRead { get; init; }
    public string? ThrowOn { get; init; }
    public string ConfirmMessage { get; private set; } = "";
    public string ConfirmCaption { get; private set; } = "";
    public List<string> Events { get; } = [];
    public List<string> StoredRows { get; } = [];
    public List<string> Permanent { get; } = [];
    public int TextReadCount { get; private set; }
    public int CountReadCount { get; private set; }
    private readonly string[] _addresses = ["ip-a", "ip-b"];
    public bool ConfirmPermanentDisconnect(string message, string caption)
    {
        Events.Add("confirm"); ConfirmMessage = message; ConfirmCaption = caption; return Confirm;
    }
    public int ActiveItemCount
    {
        get { Events.Add("count"); CountReadCount++; return _addresses.Length; }
    }
    public string GetActiveItemText(int index)
    {
        Events.Add($"text:{index}");
        TextReadCount++;
        return _addresses[index];
    }
    public object? GetActiveItemObject(int index) { Events.Add($"object:{index}"); return index == 0 ? "owner-a" : "owner-b"; }
    public void AddBlockedItemText(string address)
    {
        Events.Add($"block-ui:{address}");
        StoredRows.Add(address);
    }
    public void AddPermanentBlockedAddress(string address)
    {
        Events.Add($"block-global:{address}");
        if (ThrowOn == $"global:{address}") throw new InvalidOperationException("host failure");
        Permanent.Add(address);
    }
    public string GetContextAddressAtOffset(object? item, int byteOffset)
    {
        Events.Add($"context:{byteOffset}");
        return item is string s && s == "owner-a" ? "ip-a" : "different";
    }
    public int CompareText(string left, string right) { Events.Add($"compare:{left}:{right}"); return string.Compare(left, right, StringComparison.OrdinalIgnoreCase); }
    public void DisconnectContext(object? item) => Events.Add($"disconnect:{item}");
    public void RefreshActiveItems() => Events.Add("refresh");
    public void SavePermanentBlockedList() => Events.Add("save");
}
