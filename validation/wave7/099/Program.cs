using GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

var events = new List<string>();
var ipSocket = new FakeSocket("10.0.0.7", events);
var ipEndpoint = new FakeEndpoint("192.0.2.4", "edge.example", 5500, events);
var ipHost = new FakeHost(events) { Endpoint = ipEndpoint };
MirUpdateGateClientConnectPolicy.Handle(ipSocket, ipHost);
Sequence([
    "remote-ip", "lookup-area:10.0.0.7", "log:检测到客户端连接,IP地址:10.0.0.7，地区:区域A",
    "find:10.0.0.7", "address", "address", "port", "send:192.0.2.4|5500",
    "address", "log:成功分配最佳微端IP地址:192.0.2.4", "close"
], events, "IP route preserves lookup, logging, send, and close order");
Check(ipEndpoint.AddressReads == 3, "IP branch reads Address at the source comparison/send/log points");
Check(ipEndpoint.HostReads == 0, "IP branch does not read Host");

var hostEvents = new List<string>();
var hostSocket = new FakeSocket("10.0.0.8", hostEvents);
var hostEndpoint = new FakeEndpoint("", "mirror.example", 65535, hostEvents);
var hostLookup = new FakeHost(hostEvents) { Endpoint = hostEndpoint };
MirUpdateGateClientConnectPolicy.Handle(hostSocket, hostLookup);
Sequence([
    "remote-ip", "lookup-area:10.0.0.8", "log:检测到客户端连接,IP地址:10.0.0.8，地区:区域A",
    "find:10.0.0.8", "address", "host", "port", "send:mirror.example|65535",
    "host", "log:成功分配最佳微端域名:mirror.example", "close"
], hostEvents, "domain route preserves Host branch order and Word port formatting");
Check(hostEndpoint.AddressReads == 1 && hostEndpoint.HostReads == 2, "domain branch reads only the source-selected properties");

var missingEvents = new List<string>();
var missingSocket = new FakeSocket("203.0.113.9", missingEvents);
var missingHost = new FakeHost(missingEvents) { Endpoint = null };
MirUpdateGateClientConnectPolicy.Handle(missingSocket, missingHost);
Sequence([
    "remote-ip", "lookup-area:203.0.113.9", "log:检测到客户端连接,IP地址:203.0.113.9，地区:区域A",
    "find:203.0.113.9", "close"
], missingEvents, "missing server still logs the peer and closes the incoming socket");
Check(missingSocket.Sent.Count == 0, "missing server sends no assignment");

var lookupFailureEvents = new List<string>();
var lookupFailureSocket = new FakeSocket("192.0.2.8", lookupFailureEvents);
var lookupFailureHost = new FakeHost(lookupFailureEvents) { ThrowAt = "lookup" };
try { MirUpdateGateClientConnectPolicy.Handle(lookupFailureSocket, lookupFailureHost); throw new Exception("expected lookup failure"); }
catch (InvalidOperationException ex) when (ex.Message == "lookup failure") { }
Check(!lookupFailureEvents.Contains("close"), "source has no finally close when lookup throws");
Check(lookupFailureEvents.SequenceEqual(["remote-ip"]), "lookup failure precedes form logging");

var sendFailureEvents = new List<string>();
var sendFailureSocket = new FakeSocket("192.0.2.9", sendFailureEvents) { ThrowOnSend = true };
var sendFailureHost = new FakeHost(sendFailureEvents) { Endpoint = new FakeEndpoint("198.51.100.3", "ignored", 80, sendFailureEvents) };
try { MirUpdateGateClientConnectPolicy.Handle(sendFailureSocket, sendFailureHost); throw new Exception("expected send failure"); }
catch (InvalidOperationException ex) when (ex.Message == "send failure") { }
Check(!sendFailureEvents.Contains("close"), "send failure propagates before success log and close");
Check(sendFailureEvents[^1] == "send:198.51.100.3|80",
    "send failure skips the success log");

Console.WriteLine("MirUpdateGateClientConnectPolicy checks passed.");

sealed class FakeSocket(string? remoteAddress, List<string> events) : IMirUpdateGateConnectSocket
{
    public string? RemoteAddress { get { events.Add("remote-ip"); return remoteAddress; } }
    public List<string> Sent { get; } = [];
    public bool ThrowOnSend { get; init; }
    public void SendText(string text)
    {
        events.Add("send:" + text);
        Sent.Add(text);
        if (ThrowOnSend) throw new InvalidOperationException("send failure");
    }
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
    public string? LookupArea(string ip)
    {
        if (ThrowAt == "lookup") throw new InvalidOperationException("lookup failure");
        events.Add("lookup-area:" + ip);
        return "区域A";
    }
    public void Log(string message) => events.Add("log:" + message);
    public IMirUpdateGateServerEndpoint? FindServerByIp(string ip)
    {
        events.Add("find:" + ip);
        return Endpoint;
    }
}


