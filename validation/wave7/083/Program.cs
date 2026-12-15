using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message) { if (!expected.SequenceEqual(actual)) throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]"); }

var events = new List<string>();
var socket = new FakeSocket("10.0.0.7", events);
var endpoint = new FakeEndpoint("192.0.2.4", "edge.example", 5500, events);
var host = new FakeHost(events) { Endpoint = endpoint };
MirUpdateGateClientConnectPolicy.Handle(socket, host);
Sequence(["remote-ip","lookup-area:10.0.0.7","log:检测到客户端连接,IP地址:10.0.0.7，地区:区域A","find:10.0.0.7","address","address","port","send:192.0.2.4|5500","address","log:成功分配最佳微端IP地址:192.0.2.4","close"], events, "IP assignment source order");
Check(endpoint.AddressReads == 3 && endpoint.HostReads == 0, "IP branch property reads");

var domainEvents = new List<string>();
var domainSocket = new FakeSocket("10.0.0.8", domainEvents);
var domainEndpoint = new FakeEndpoint("", "mirror.example", ushort.MaxValue, domainEvents);
MirUpdateGateClientConnectPolicy.Handle(domainSocket, new FakeHost(domainEvents) { Endpoint = domainEndpoint });
Sequence(["remote-ip","lookup-area:10.0.0.8","log:检测到客户端连接,IP地址:10.0.0.8，地区:区域A","find:10.0.0.8","address","host","port","send:mirror.example|65535","host","log:成功分配最佳微端域名:mirror.example","close"], domainEvents, "host assignment source order");
Check(domainEndpoint.AddressReads == 1 && domainEndpoint.HostReads == 2, "host branch property reads");

var missingEvents = new List<string>();
var missingSocket = new FakeSocket("203.0.113.9", missingEvents);
MirUpdateGateClientConnectPolicy.Handle(missingSocket, new FakeHost(missingEvents));
Check(missingEvents[^1] == "close" && missingSocket.Sent.Count == 0, "missing endpoint closes without sending");

var lookupEvents = new List<string>();
try { MirUpdateGateClientConnectPolicy.Handle(new FakeSocket("192.0.2.8", lookupEvents), new FakeHost(lookupEvents) { ThrowAt = "lookup" }); throw new Exception("expected"); }
catch (InvalidOperationException ex) when (ex.Message == "lookup failure") { }
Check(lookupEvents.SequenceEqual(["remote-ip"]), "lookup failure short circuits before log/close");

var sendEvents = new List<string>();
var sendSocket = new FakeSocket("192.0.2.9", sendEvents) { ThrowOnSend = true };
try { MirUpdateGateClientConnectPolicy.Handle(sendSocket, new FakeHost(sendEvents) { Endpoint = new FakeEndpoint("198.51.100.3", "ignored", 80, sendEvents) }); throw new Exception("expected"); }
catch (InvalidOperationException ex) when (ex.Message == "send failure") { }
Check(sendEvents[^1] == "send:198.51.100.3|80" && !sendEvents.Contains("close"), "send failure skips success log and close");

Console.WriteLine("ServerSocket1ClientConnect differential checks passed.");

sealed class FakeSocket(string? remote, List<string> events) : IMirUpdateGateConnectSocket
{
    public string? RemoteAddress { get { events.Add("remote-ip"); return remote; } }
    public List<string> Sent { get; } = [];
    public bool ThrowOnSend { get; init; }
    public void SendText(string text) { events.Add("send:" + text); Sent.Add(text); if (ThrowOnSend) throw new InvalidOperationException("send failure"); }
    public void Close() => events.Add("close");
}
sealed class FakeEndpoint(string? address, string? host, ushort port, List<string> events) : IMirUpdateGateServerEndpoint
{
    public int AddressReads { get; private set; }
    public int HostReads { get; private set; }
    public string? Address { get { AddressReads++; events.Add("address"); return address; } }
    public string? Host { get { HostReads++; events.Add("host"); return host; } }
    public ushort Port { get { events.Add("port"); return port; } }
}
sealed class FakeHost(List<string> events) : IMirUpdateGateConnectHost
{
    public IMirUpdateGateServerEndpoint? Endpoint { get; init; }
    public string? ThrowAt { get; init; }
    public string? LookupArea(string ip) { if (ThrowAt == "lookup") throw new InvalidOperationException("lookup failure"); events.Add("lookup-area:" + ip); return "区域A"; }
    public void Log(string message) => events.Add("log:" + message);
    public IMirUpdateGateServerEndpoint? FindServerByIp(string ip) { events.Add("find:" + ip); return Endpoint; }
}
