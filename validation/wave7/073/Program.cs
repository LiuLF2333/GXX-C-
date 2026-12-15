using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}
static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected [{string.Join(",", expected)}], got [{string.Join(",", actual)}]");
}

// No selected node and nil node data are silent; the source only reads Data once in the guard.
var noNode = new FakeHost { Node = null };
UpdateGateServerModifyPolicy.Click(noNode);
Sequence(["selected"], noNode.Events, "nil selected node short-circuits before Data");
var nilData = new FakeHost { GuardDataIsNull = true };
UpdateGateServerModifyPolicy.Click(nilData);
Sequence(["selected", "data:1"], nilData.Events, "nil Data short-circuits without success prompt");

// Full IPv4 path, second Data read, repeated GroupIndex read, shortstring byte cap,
// socket reset/reconnect order, persistence before tree move, and final message.
var node = new object();
var host = new FakeHost
{
    Node = node,
    Ip = "192.168.1.9",
    Port = "8080",
    Keyword = "abcdefghijklmnopqrstuvw",
    Roots = true,
    GroupReads = new Queue<int>([1, 0])
};
UpdateGateServerModifyPolicy.Click(host);
Check(host.DataReads == 2, "Node.Data is independently read in guard and assignment");
Check(host.IpReads == 2, "Delphi reads edtIP.Text once for classification and again for assignment");
Check(host.GroupWrites.Single() == 1 && host.Events.Contains("move:normal"),
    "record group and tree destination use separate ItemIndex reads");
Check(host.MoveModes.Single() == UpdateGateNodeAttachMode.AddChild, "tree node is moved with naAddChild");
Check(host.SocketAddresses.SequenceEqual(["", "192.168.1.9"]) && host.SocketHosts.SequenceEqual([""]),
    "IPv4 selection clears both endpoints then populates Address only");
Check(host.SocketStates.SequenceEqual([false, true]), "socket is disabled before changes and re-enabled before record update");
Check(host.SocketPorts.SequenceEqual([8080]), "StrToInt port is written");
byte[] keyword = host.KeywordBytes.Single();
Check(keyword.Length == 21 && keyword[0] == 20 && Encoding.Latin1.GetString(keyword, 1, 20) == "abcdefghijklmnopqrst",
    "string[20] uses a byte length prefix and truncates after twenty encoded bytes");
int reconnect = host.Events.IndexOf("socket-active:true");
int group = host.Events.IndexOf("record-group:1");
int rewrite = host.Events.IndexOf("rewrite");
int move = host.Events.IndexOf("move:normal");
int success = host.Events.IndexOf("message:修改成功");
Check(reconnect < group && group < rewrite && rewrite < move && move < success,
    "reconnect, record assignment, persistence, reparenting, and success message order");
Check(host.Events.Count(e => e.StartsWith("parse:", StringComparison.Ordinal)) == 5,
    "IPv4 classification parses four octets, then StrToInt parses the port");

// Host name path routes only to Host. Malformed dotted quads and out-of-range octets do not route to Address.
var hostName = new FakeHost { Node = new object(), Ip = "server.example", Port = "80", Roots = false };
UpdateGateServerModifyPolicy.Click(hostName);
Check(hostName.SocketAddresses.SequenceEqual([""]) && hostName.SocketHosts.SequenceEqual(["", "server.example"]),
    "host name clears both endpoints then writes Host");
Check(hostName.HighRootReads == 0, "nil first group root short-circuits second root lookup");

var badQuad = new FakeHost { Node = new object(), Ip = "192.168.256.1", Port = "80", Roots = false };
UpdateGateServerModifyPolicy.Click(badQuad);
Check(badQuad.SocketAddresses.SequenceEqual([""]) && badQuad.SocketHosts[^1] == "192.168.256.1",
    "octet outside byte range is treated as a host name");

Check(!UpdateGateServerModifyPolicy.IsIpv4Literal("1.2.3", TryParse) &&
      !UpdateGateServerModifyPolicy.IsIpv4Literal("1.2.3.4.5", TryParse) &&
      UpdateGateServerModifyPolicy.IsIpv4Literal("0.0.0.255", TryParse) &&
      !UpdateGateServerModifyPolicy.IsIpv4Literal("-1.0.0.1", TryParse),
    "IPv4 detector requires exactly four decimal octets in 0..255");

// StrToInt failure occurs after socket has been reset and endpoint chosen, but before port/keyword/reconnect.
var badPort = new FakeHost { Node = new object(), Ip = "server", Port = "bad", Roots = false };
bool parseFailed = false;
try { UpdateGateServerModifyPolicy.Click(badPort); }
catch (FormatException) { parseFailed = true; }
Check(parseFailed && badPort.SocketStates.SequenceEqual([false]) && badPort.KeywordBytes.Count == 0 &&
      !badPort.Events.Contains("socket-active:true"), "invalid port propagates and stops later writes/reconnect");

// Exceptions are not swallowed; no later operation runs.
var rewriteFailure = new FakeHost { Node = new object(), Ip = "server", Port = "90", Roots = true,
    ThrowAt = "rewrite" };
bool rewriteThrown = false;
try { UpdateGateServerModifyPolicy.Click(rewriteFailure); }
catch (InvalidOperationException ex) when (ex.Message == "rewrite failed") { rewriteThrown = true; }
Check(rewriteThrown && !rewriteFailure.Events.Any(e => e.StartsWith("move:", StringComparison.Ordinal)) &&
      !rewriteFailure.Events.Contains("message:修改成功"), "rewrite error prevents reparent and success notice");

Console.WriteLine("UpdateGate server modification checks passed.");

static bool TryParse(string text, out int value) =>
    int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

sealed class FakeHost : IUpdateGateServerModifyHost
{
    public object? Node { get; set; } = new();
    public bool GuardDataIsNull { get; set; }
    public string Ip { get; set; } = "127.0.0.1";
    public string Port { get; set; } = "80";
    public string Keyword { get; set; } = "keyword";
    public bool Roots { get; set; } = true;
    public Queue<int> GroupReads { get; set; } = new([1, 1]);
    public string? ThrowAt { get; set; }
    public List<string> Events { get; } = [];
    public int DataReads { get; private set; }
    public int IpReads { get; private set; }
    public int HighRootReads { get; private set; }
    public List<bool> SocketStates { get; } = [];
    public List<string> SocketAddresses { get; } = [];
    public List<string> SocketHosts { get; } = [];
    public List<int> SocketPorts { get; } = [];
    public List<int> GroupWrites { get; } = [];
    public List<byte[]> KeywordBytes { get; } = [];
    public List<object> MoveParents { get; } = [];
    public List<UpdateGateNodeAttachMode> MoveModes { get; } = [];
    private readonly object _record = new();
    private readonly object _socket = new();
    private readonly object _normal = new();
    private readonly object _high = new();

    public object? SelectedNode { get { Events.Add("selected"); return Node; } }
    public object? GetNodeData(object node)
    {
        DataReads++;
        Events.Add($"data:{DataReads}");
        return GuardDataIsNull ? null : _record;
    }
    public object GetSocket(object serverRecord) { Events.Add("get-socket"); return _socket; }
    public string IpText { get { IpReads++; Events.Add($"ip:{IpReads}"); return Ip; } }
    public string PortText { get { Events.Add("port-text"); return Port; } }
    public string KeywordText { get { Events.Add("keyword-text"); return Keyword; } }
    public int GroupIndex { get { int value = GroupReads.Count > 0 ? GroupReads.Dequeue() : 1; Events.Add($"group-read:{value}"); return value; } }
    public Encoding AnsiEncoding { get { Events.Add("encoding"); return Encoding.Latin1; } }
    public bool TryStrToInt(string value, out int result)
    {
        Events.Add("parse:" + value);
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result);
    }
    public void SetSocketActive(object socket, bool active) { Events.Add($"socket-active:{active.ToString().ToLowerInvariant()}"); SocketStates.Add(active); MaybeThrow("active"); }
    public void SetSocketAddress(object socket, string address) { Events.Add("address:" + address); SocketAddresses.Add(address); MaybeThrow("address"); }
    public void SetSocketHost(object socket, string host) { Events.Add("host:" + host); SocketHosts.Add(host); MaybeThrow("host"); }
    public void SetSocketPort(object socket, int port) { Events.Add("socket-port:" + port); SocketPorts.Add(port); MaybeThrow("port"); }
    public void SetKeywordShortString(object serverRecord, ReadOnlyMemory<byte> shortString21Bytes)
    { Events.Add("keyword-write"); KeywordBytes.Add(shortString21Bytes.ToArray()); MaybeThrow("keyword"); }
    public void SetRecordGroup(object serverRecord, int groupIndex) { Events.Add("record-group:" + groupIndex); GroupWrites.Add(groupIndex); MaybeThrow("group"); }
    public void RewriteServerInfo() { Events.Add("rewrite"); MaybeThrow("rewrite"); }
    public object? NormalGroupRoot { get { Events.Add("normal-root"); return Roots ? _normal : null; } }
    public object? HighDefenseGroupRoot { get { HighRootReads++; Events.Add("high-root"); return Roots ? _high : null; } }
    public void MoveNode(object node, object parent, UpdateGateNodeAttachMode mode)
    { Events.Add(ReferenceEquals(parent, _normal) ? "move:normal" : "move:high"); MoveParents.Add(parent); MoveModes.Add(mode); MaybeThrow("move"); }
    public void ShowMessage(string message) { Events.Add("message:" + message); MaybeThrow("message"); }
    private void MaybeThrow(string location)
    { if (ThrowAt == location || ThrowAt == "rewrite" && location == "rewrite") throw new InvalidOperationException(location + " failed"); }
}




