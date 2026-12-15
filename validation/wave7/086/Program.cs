using System.Text;
using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var events = new List<string>();
var host = new TestHost(events);
var socket = new TestSocket(events, "10.0.0.4", 65535);
var serverRecord = new UpdateGateServerInfoRecord
{
    Socket = socket,
    KeywordShortString = ShortString("GEEM2", Encoding.ASCII),
    Group = 0
};
var node = new TestNode(events, serverRecord);
host.Selected = node;
Wave7_086_TvServerInfoClick.Handle(host);
Sequence(events, ["selected", "data", "data", "address", "ip:10.0.0.4", "port", "port-text:65535", "encoding", "keyword:GEEM2", "group:0"], "read/write order");

// The group branch is binary: all nonzero group values project to index 1.
events.Clear();
serverRecord = new UpdateGateServerInfoRecord { Socket = socket, KeywordShortString = ShortString("x", Encoding.ASCII), Group = -7 };
host.Selected = new TestNode(events, serverRecord);
Wave7_086_TvServerInfoClick.Handle(host);
Check(events.Last() == "group:1", "all nonzero groups map to one");

// Nil selection/data short-circuit without touching controls.
events.Clear();
host.Selected = null;
Wave7_086_TvServerInfoClick.Handle(host);
Sequence(events, ["selected"], "nil selected node short-circuits");
events.Clear();
host.Selected = new TestNode(events, (object?)null);
Wave7_086_TvServerInfoClick.Handle(host);
Sequence(events, ["selected", "data"], "nil node data short-circuits");

// The length byte is an ANSI-byte count (CP932 multibyte conversion remains intact).
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var cp932 = Encoding.GetEncoding(932);
var japanese = "猫";
Check(Wave7_086_TvServerInfoClick.DecodeShortString(ShortString(japanese, cp932), cp932) == japanese,
    "shortstring decodes through the supplied legacy ANSI code page");
byte[] oversizedShortString = new byte[21];
oversizedShortString[0] = 21;
"ABCDEFGHIJKLMNOPQRST"u8.CopyTo(oversizedShortString.AsSpan(1));
Check(Wave7_086_TvServerInfoClick.DecodeShortString(oversizedShortString, Encoding.ASCII) == "ABCDEFGHIJKLMNOPQRST",
    "ShortString[20] length byte is clamped to its declared maximum");

// Exceptions stop later stores, retaining earlier side effects.
events.Clear();
socket.AddressException = new InvalidOperationException("address");
host.Selected = new TestNode(events, serverRecord);
Expect<InvalidOperationException>(() => Wave7_086_TvServerInfoClick.Handle(host), ex => ex.Message == "address");
Check(!events.Any(e => e.StartsWith("ip:", StringComparison.Ordinal)) && !events.Any(e => e.StartsWith("port-text:", StringComparison.Ordinal)),
    "address failure prevents subsequent setters");
socket.AddressException = null;

// Repeated Data getter can change; the second value is the one cast and consumed.
events.Clear();
var changing = new TestNode(events, new UpdateGateServerInfoRecord { Socket = socket, KeywordShortString = ShortString("first", Encoding.ASCII), Group = 1 }, serverRecord);
host.Selected = changing;
Wave7_086_TvServerInfoClick.Handle(host);
Check(events.Count(e => e == "data") == 2 && events.Contains("keyword:x"), "second Data read supplies the record");

Console.WriteLine("Wave7_086 tvServerInfoClick checks passed.");

static byte[] ShortString(string value, Encoding encoding)
{
    byte[] bytes = encoding.GetBytes(value);
    var result = new byte[bytes.Length + 1];
    result[0] = checked((byte)bytes.Length);
    bytes.CopyTo(result, 1);
    return result;
}
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Sequence(IEnumerable<string> actual, IEnumerable<string> expected, string message)
{
    if (!actual.SequenceEqual(expected)) throw new InvalidOperationException($"{message}: {string.Join(",", actual)}");
}
static void Expect<T>(Action action, Func<T, bool> predicate) where T : Exception
{
    try { action(); }
    catch (T ex) when (predicate(ex)) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}");
}

sealed class TestHost(List<string> events) : IUpdateGateServerInfoForm
{
    private IUpdateGateServerInfoNode? _selected;
    public IUpdateGateServerInfoNode? Selected
    {
        get { events.Add("selected"); return _selected; }
        set => _selected = value;
    }
    public Encoding LegacyAnsiEncoding { get { events.Add("encoding"); return Encoding.ASCII; } }
    public void SetIpText(string value) => events.Add("ip:" + value);
    public void SetPortText(string value) => events.Add("port-text:" + value);
    public void SetKeywordText(string value) => events.Add("keyword:" + value);
    public void SetGroupItemIndex(int value) => events.Add("group:" + value);
}
sealed class TestNode(List<string> events, params object?[] values) : IUpdateGateServerInfoNode
{
    private int _read;
    public object? Data
    {
        get
        {
            events.Add("data");
            int index = Math.Min(_read++, values.Length - 1);
            return index < 0 ? null : values[index];
        }
    }
}
sealed class TestSocket(List<string> events, string address, int port) : IUpdateGateServerSocket
{
    public Exception? AddressException { get; set; }
    public string Address
    {
        get { events.Add("address"); if (AddressException is not null) throw AddressException; return address; }
    }
    public int Port { get { events.Add("port"); return port; } }
}
