using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

// The Delphi handler reads ItemIndex during the bounds gate, again to fetch the IP,
// and again after the modal prompt to fetch the object. A selection change during the
// prompt therefore changes which context is disconnected.
var sender = new object();
var host = new FakeHost([1, 1, 1, 3]) { Confirm = true };
Wave7_040_ActiveKickClick.Execute(host, sender);
Sequence(["index:1", "index:1", "count", "index:1", "item:1", "confirm:是否确认将此连接断开？:确认信息 - 10.0.0.2",
    "index:3", "object:3", "disconnect:ctx-3", "refresh"], host.Events,
    "source call sequence and post-modal index re-read");
if (!ReferenceEquals(sender, host.RefreshedSender)) throw new InvalidOperationException("sender forwarded to refresh");

var declined = new FakeHost([0, 0, 0]) { Confirm = false };
Wave7_040_ActiveKickClick.Execute(declined, sender);
Sequence(["index:0", "index:0", "count", "index:0", "item:0", "confirm:是否确认将此连接断开？:确认信息 - 10.0.0.1"],
    declined.Events, "decline does not fetch object, disconnect, or refresh");

var negative = new FakeHost([-1]);
Wave7_040_ActiveKickClick.Execute(negative, sender);
Sequence(["index:-1"], negative.Events, "negative index short-circuits before Count");

var tooLarge = new FakeHost([3, 3]) { CountValue = 3 };
Wave7_040_ActiveKickClick.Execute(tooLarge, sender);
Sequence(["index:3", "index:3", "count"], tooLarge.Events, "index at Count is rejected");

var nullIp = new FakeHost([0, 0, 0]) { Confirm = false, IpAt = _ => null };
Wave7_040_ActiveKickClick.Execute(nullIp, sender);
if (!nullIp.Events.Contains("confirm:是否确认将此连接断开？:确认信息 - "))
    throw new InvalidOperationException("nil IP concatenates as an empty caption suffix");

Console.WriteLine("ActiveKick exact-method differential checks passed.");

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    string[] found = actual.ToArray();
    if (!expected.SequenceEqual(found))
        throw new InvalidOperationException($"{message}: [{string.Join(",", found)}]");
}

sealed class FakeHost(IEnumerable<int> indexes) : IActiveKickHost
{
    private readonly Queue<int> _indexes = new(indexes);
    public int CountValue { get; set; } = 4;
    public bool Confirm { get; set; }
    public Func<int, string?> IpAt { get; set; } = i => $"10.0.0.{i + 1}";
    public List<string> Events { get; } = [];
    public object? RefreshedSender { get; private set; }
    public IActiveKickList ActiveList => new FakeList(this);
    public bool ConfirmDisconnect(string message, string caption)
    {
        Events.Add($"confirm:{message}:{caption}");
        return Confirm;
    }
    public void DisconnectContext(object? context) => Events.Add($"disconnect:{context}");
    public void RefreshActiveList(object? sender)
    {
        Events.Add("refresh");
        RefreshedSender = sender;
    }

    private sealed class FakeList(FakeHost owner) : IActiveKickList
    {
        public int ItemIndex
        {
            get
            {
                int index = owner._indexes.Count > 1 ? owner._indexes.Dequeue() : owner._indexes.Peek();
                owner.Events.Add($"index:{index}");
                return index;
            }
        }
        public int Count { get { owner.Events.Add("count"); return owner.CountValue; } }
        public string? GetItem(int index)
        {
            owner.Events.Add($"item:{index}");
            return owner.IpAt(index);
        }
        public object? GetObject(int index)
        {
            owner.Events.Add($"object:{index}");
            return $"ctx-{index}";
        }
    }
}
