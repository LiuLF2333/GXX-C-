using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

const string prompt = "全部加入到过态过滤列表后，所有IP建立的所有连接将被强行中断，是否继续？";
var declined = new FakeHost(false, ["ip-a"], [new Context("ip-a")]);
ActiveAddAllToTempPolicy.Handle("S", declined);
Check(declined.Events.SequenceEqual(["confirm"]), "decline short-circuits list access");
Check(declined.Prompt == prompt && declined.Caption == "", "exact confirmation and nil caption");

var host = new FakeHost(true, ["A", "B"], [new Context("a"), new Context("other")])
{
    Compare = static (a, b) => StringComparer.OrdinalIgnoreCase.Compare(a, b)
};
ActiveAddAllToTempPolicy.Handle("sender", host);
Check(host.Events.SequenceEqual([
    "confirm", "count:2",
    "text:0", "ui:A", "global:A", "object:0", "field:0", "compare:a:A", "disconnect:0",
    "text:1", "ui:B", "global:B", "object:1", "field:1", "compare:other:B",
    "refresh:sender"]), "batch operation order and match-only disconnect");
Check(host.CountReads == 1, "loop count read once");
Check(host.Ui.SequenceEqual(["A", "B"]) && host.Global.SequenceEqual(["A", "B"]), "both temp lists receive items");

var empty = new FakeHost(true, [], []);
ActiveAddAllToTempPolicy.Handle(null, empty);
Check(empty.Events.SequenceEqual(["confirm", "count:0", "refresh:nil"]), "empty confirmed list refreshes once");

var failure = new FakeHost(true, ["first", "second"], [new Context("first"), new Context("second")])
{ ThrowOn = "global:first" };
bool threw = false;
try { ActiveAddAllToTempPolicy.Handle(null, failure); }
catch (InvalidOperationException ex) when (ex.Message == "global:first") { threw = true; }
Check(threw, "mutation failure propagates");
Check(failure.Events.SequenceEqual(["confirm", "count:2", "text:0", "ui:first", "global:first"]),
    "failure stops later operations and no finally refresh is invented");
Check(failure.Ui.SequenceEqual(["first"]), "completed mutation remains after failure");
Console.WriteLine("ActiveAddAllToTemp exact-method differential checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}
sealed record Context(string Ip);
sealed class FakeHost(bool confirmed, IReadOnlyList<string> ips, IReadOnlyList<object?> contexts) : IActiveAddAllToTempHost
{
    public List<string> Events { get; } = [];
    public List<string> Ui { get; } = [];
    public List<string> Global { get; } = [];
    public int CountReads { get; private set; }
    public string? Prompt { get; private set; }
    public string? Caption { get; private set; }
    public string? ThrowOn { get; set; }
    public Func<string, string, int> Compare { get; set; } = static (a, b) => string.Compare(a, b, StringComparison.Ordinal);
    public bool Confirm(string message, string caption) { Prompt=message; Caption=caption; Add("confirm"); return confirmed; }
    public int ActiveItemCount { get { CountReads++; Add($"count:{ips.Count}"); return ips.Count; } }
    public string GetActiveItemText(int index) { Add($"text:{index}"); return ips[index]; }
    public void AddTemporaryListItem(string ip) { Add($"ui:{ip}"); Ui.Add(ip); }
    public void AppendTemporaryAddress(string ip) { Add($"global:{ip}"); Global.Add(ip); }
    public object? GetActiveItemObject(int index) { Add($"object:{index}"); return contexts[index]; }
    public string ReadContextIpField(object context) { int index=Events.Count(e=>e.StartsWith("object:"))-1; Add($"field:{index}"); return ((Context)context).Ip; }
    public int CompareText(string left, string right) { Add($"compare:{left}:{right}"); return Compare(left,right); }
    public void DisconnectContext(object context) { int index=Events.Count(e=>e.StartsWith("object:"))-1; Add($"disconnect:{index}"); }
    public void RefreshActiveList(object? sender) => Add(sender is null ? "refresh:nil" : $"refresh:{sender}");
    private void Add(string e) { Events.Add(e); if (ThrowOn==e) throw new InvalidOperationException(e); }
}
