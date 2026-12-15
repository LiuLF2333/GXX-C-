using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new BlockClickHost { Indices = new Queue<int>(new[] { -1 }) };
Wave7_038_ActiveAddToPermanentBlock.OnClick(null, host);
Assert.Check(host.Trace.Count == 0 && host.Indices.Count == 0, "negative index exits after one ItemIndex read");

host = new BlockClickHost { Indices = new Queue<int>(new[] { 0, 0, 0, 0 }) };
Wave7_038_ActiveAddToPermanentBlock.OnClick("sender", host);
Assert.Check(host.Trace.SequenceEqual(new[]
{
    "count", "ip:0", "confirm", "append:ip0", "global:ip0", "object:0", "read-object-ip", "compare:ip0:ip0",
    "disconnect", "refresh:sender", "persist"
}), "preserves repeated index reads and mutation order");
Assert.Check(host.Indices.Count == 0, "reads the selected index four separate times");
Console.WriteLine("Wave7/038 permanent-block click checks passed.");

sealed class BlockClickHost : IWave7PermanentBlockHost
{
    public Queue<int> Indices { get; set; } = new();
    public List<string> Trace { get; } = new();
    public int ReadActiveItemIndex() => Indices.Dequeue();
    public int ReadActiveCount() { Trace.Add("count"); return 1; }
    public string ReadActiveIp(int index) { Trace.Add("ip:" + index); return "ip0"; }
    public bool ConfirmPermanentBlock(string message, string title)
    {
        Assert.Check(message == Wave7_038_ActiveAddToPermanentBlock.ConfirmationMessage && title == "确认信息 - ip0", "confirmation payload");
        Trace.Add("confirm"); return true;
    }
    public void AppendBlockList(string ip) => Trace.Add("append:" + ip);
    public void AddPermanentAddress(string ip) => Trace.Add("global:" + ip);
    public object? ReadActiveObject(int index) { Trace.Add("object:" + index); return new(); }
    public string ReadObjectIp(object? item) { Trace.Add("read-object-ip"); return "ip0"; }
    public int CompareText(string left, string right) { Trace.Add("compare:" + left + ":" + right); return 0; }
    public void Disconnect(object? item) => Trace.Add("disconnect");
    public void RefreshActiveList(object? sender) => Trace.Add("refresh:" + sender);
    public void PersistPermanentBlockList() => Trace.Add("persist");
}

static class Assert
{
    public static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
