using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var sender = new object();
var focused = new object();
var odd = new object();
var even = new object();
var host = new RecordingHost(focused, node => ReferenceEquals(node, odd) ? 1 : 2);
int color = 0x00112233;
int action = 7;
WzlBeforeItemErasePolicy.Apply(sender, focused, host, ref color, ref action);
Check(color == 0x00112233 && action == 7, "focused row leaves both by-ref outputs unchanged");
Check(host.Events.SequenceEqual(["focused"]), "focused row returns before reading Node.Index");

host.Events.Clear();
color = 0x00112233;
action = 7;
WzlBeforeItemErasePolicy.Apply(sender, odd, host, ref color, ref action);
Check(color == 0x00112233 && action == 7, "odd row leaves outputs unchanged");
Check(host.Events.SequenceEqual(["focused", "index"]), "odd row reads focused node before index");

host.Events.Clear();
color = 1;
action = 9;
WzlBeforeItemErasePolicy.Apply(sender, even, host, ref color, ref action);
Check(color == 0x00FAFAFA && action == 0, "non-focused even row requests alternate color erase");
Check(host.Events.SequenceEqual(["focused", "index"]), "even row host read order");

var nullFocusedHost = new RecordingHost(null, _ => throw new InvalidOperationException("must not read index"));
color = 2;
action = 3;
WzlBeforeItemErasePolicy.Apply(sender, null, nullFocusedHost, ref color, ref action);
Check(color == 2 && action == 3 && nullFocusedHost.Events.SequenceEqual(["focused"]),
    "null node equals null focused pointer and exits before index read");

var indexFailure = new RecordingHost(focused, _ => throw new InvalidOperationException("index"));
color = 4;
action = 5;
bool propagated = false;
try { WzlBeforeItemErasePolicy.Apply(sender, odd, indexFailure, ref color, ref action); }
catch (InvalidOperationException ex) when (ex.Message == "index") { propagated = true; }
Check(propagated && color == 4 && action == 5, "index exception propagates before output mutation");

Console.WriteLine("Wave7 WZL BeforeItemErase checks passed.");

sealed class RecordingHost(object? focusedNode, Func<object?, int> indexResolver) : IWzlBeforeItemEraseHost
{
    public List<string> Events { get; } = [];
    public object? GetFocusedNode(object? sender) { Events.Add("focused"); return focusedNode; }
    public int GetNodeIndex(object? node)
    {
        Events.Add("index");
        return indexResolver(node);
    }
}
