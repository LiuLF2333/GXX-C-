using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

object sender = new();
var host = new TempClickHost(sender) { Indices = new Queue<int>(new[] { -1 }) };
ActiveAddToTempPolicy.Handle(sender, host);
Assert.Check(host.Trace.Count == 0 && host.Indices.Count == 0, "no selection exits after first read");

host = new TempClickHost(sender) { Indices = new Queue<int>(new[] { 0, 0, 0, 0 }) };
ActiveAddToTempPolicy.Handle(sender, host);
Assert.Check(host.Trace.SequenceEqual(new[]
{
    "count", "text:0", "message", "row:ip0", "global:ip0", "object:0", "context:136", "compare:ip0:ip0",
    "disconnect", "refresh-sender"
}), "keeps confirmation and side-effect order: " + string.Join(",", host.Trace));
Assert.Check(host.Indices.Count == 0, "reads ItemIndex four times across the source expressions");
Console.WriteLine("Wave7/039 temporary-block click checks passed.");

sealed class TempClickHost(object expectedSender) : IActiveAddToTempHost
{
    public Queue<int> Indices { get; set; } = new();
    public List<string> Trace { get; } = new();
    public int ActiveItemIndex => Indices.Dequeue();
    public int ActiveItemCount { get { Trace.Add("count"); return 1; } }
    public string GetActiveItemText(int index) { Trace.Add("text:" + index); return "ip0"; }
    public object? GetActiveItemObject(int index) { Trace.Add("object:" + index); return new(); }
    public int ShowPCharMessageBox(string text, string caption, int flags)
    {
        Assert.Check(text == ActiveAddToTempPolicy.ConfirmationText && caption == "确认信息 - ip0" && flags == 0x21, "message box arguments");
        Trace.Add("message"); return ActiveAddToTempPolicy.IdOk;
    }
    public void AddTemporaryListItem(string ip) => Trace.Add("row:" + ip);
    public void AddGlobalTemporaryAddress(string ip) => Trace.Add("global:" + ip);
    public string ReadContextString(object? item, int offset) { Trace.Add("context:" + offset); return "ip0"; }
    public int CompareText(string left, string right) { Trace.Add($"compare:{left}:{right}"); return string.Compare(left, right, StringComparison.OrdinalIgnoreCase); }
    public void DisconnectContext(object? item) => Trace.Add("disconnect");
    public void RefreshActiveList(object? receivedSender) => Trace.Add(ReferenceEquals(receivedSender, expectedSender) ? "refresh-sender" : "refresh-other");
}

static class Assert
{
    public static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
