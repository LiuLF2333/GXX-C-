using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new TempHost { ConfirmResult = false };
ActiveAddAllToTempPolicy.Handle(null, host);
Check(host.Trace.SequenceEqual(new[] { "confirm" }), "cancel stops before reading or mutating items");

host = new TempHost { ConfirmResult = true };
object sender = new();
ActiveAddAllToTempPolicy.Handle(sender, host);
Assert.Check(host.Trace.SequenceEqual(new[]
{
    "confirm", "text:0", "row:a", "address:a", "object:0", "context:0", "disconnect:0",
    "text:1", "row:b", "address:b", "object:1", "context:1", "disconnect:1", "refresh-same-sender"
}), "captures count and processes/refreshes in source order: " + string.Join(",", host.Trace));
Console.WriteLine("Wave7/037 bulk-temporary checks passed.");

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

sealed class TempHost : IActiveAddAllToTempHost
{
    public bool ConfirmResult { get; set; }
    public List<string> Trace { get; } = new();
    public bool Confirm(string message, string caption)
    {
        Assert.Check(message == ActiveAddAllToTempPolicy.ConfirmationMessage && caption == string.Empty, "confirmation payload");
        Trace.Add("confirm"); return ConfirmResult;
    }
    public int ActiveItemCount => 2;
    public string GetActiveItemText(int index) { Trace.Add($"text:{index}"); return index == 0 ? "a" : "b"; }
    public void AddTemporaryListItem(string ip) => Trace.Add("row:" + ip);
    public void AppendTemporaryAddress(string ip) => Trace.Add("address:" + ip);
    public object? GetActiveItemObject(int index) { Trace.Add($"object:{index}"); return index; }
    public string ReadContextIpField(object context) { Trace.Add("context:" + context); return Convert.ToInt32(context) == 0 ? "a" : "b"; }
    public int CompareText(string left, string right) => string.Compare(left, right, StringComparison.OrdinalIgnoreCase);
    public void DisconnectContext(object context) => Trace.Add("disconnect:" + context);
    public void RefreshActiveList(object? sender) => Trace.Add(sender is not null ? "refresh-same-sender" : "refresh-null");
}

static class Assert
{
    public static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
