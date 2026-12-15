using GameOfGeeM2.CSharp.M2Engine.Forms;

var host = new TestHost();
var socket = new TestSocket();
var client = new InterMsgClient(host, socket);

client.ConnectMsgServer();
Check(!socket.Active && socket.Address == "10.2.3.4" && socket.Port == 4900 && client.LastConnectTick == 0, "connect setup");

socket.Connected = true;
client.OnRead("(200/60");
client.Run();
Check(client.PendingText == "(200/60", "incomplete frame retained");
client.OnRead("/ignored)(201/61/ignored)");
client.Run();
Check(client.PendingText.Length == 0, "complete frames consumed");
Check(host.DecodeCalls.SequenceEqual(new[] { "60", "61" }), "encoded fields decoded");
Check(host.Logs.Count == 0, "valid messages do not log");

socket.Connected = false;
host.Tick = 20_000;
client.Run();
Check(!socket.Active, "retry is strict greater than 20 seconds");
host.Tick = 20_001;
client.Run();
Check(socket.Active && client.LastConnectTick == 20_001, "retry after 20 seconds");

socket.Active = false;
host.Tick = 30_000;
client.ConnectMsgServer();
host.TickReads.Enqueue(50_001); // threshold sample
host.TickReads.Enqueue(50_002); // timestamp sample from the second Delphi call
client.Run();
Check(socket.Active && client.LastConnectTick == 50_002,
    "reconnect timestamp uses the source's second tick sample");

socket.Active = false;
host.Tick = uint.MaxValue - 20_000;
client.ConnectMsgServer();
host.Tick = 5;
client.Run();
Check(socket.Active, "unsigned tick wrap reconnect");

int error = 10054;
client.OnError(ref error);
Check(socket.CloseCount == 1 && error == 0, "socket error closes and suppresses error");
client.OnConnect();
Check(client.PendingText.Length == 0, "connect clears receive buffer");
client.OnRead("(broken) trailing");
client.DecodeSocStr();
Check(client.PendingText.Length == 0 && host.Logs.Count == 0, "unknown/malformed frame discarded without side effect");

host.Debugger = true;
client.Run();
Check(host.TerminateCount == 1, "debugger terminates app");

var parsed = InterMsgClient.ParseCompleteFrames("noise(202/x/filed)(214/60)tail", value =>
    value == "x" ? "not-an-integer" : value, out var remainder);
Check(parsed.Count == 2, "multiple frames parsed");
Check(parsed[0] == new InterMsgDecodedFrame(202, "x", -1, "filed"), "decoded field and remainder");
Check(parsed[1].MessageType == 214 && parsed[1].DecodedValue == 60, "leading delimiter handling");
Check(remainder == "tail", "trailing partial data retained by parser helper");

Console.WriteLine("InterMsgClient compatibility checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}

sealed class TestHost : IInterMsgClientHost
{
    public string MessageServerAddress => "10.2.3.4";
    public int MessageServerPort => 4900;
    public uint Tick { get; set; }
    public Queue<uint> TickReads { get; } = new();
    public bool Debugger { get; set; }
    public int TerminateCount { get; private set; }
    public List<string> Logs { get; } = new();
    public List<string> DecodeCalls { get; } = new();
    public uint GetTickCount() => TickReads.Count > 0 ? TickReads.Dequeue() : Tick;
    public bool IsDebuggerPresent => Debugger;
    public void TerminateApplication() => TerminateCount++;
    public string DecodeString(string encoded) { DecodeCalls.Add(encoded); return encoded; }
    public void WriteLog(string message) => Logs.Add(message);
}

sealed class TestSocket : IInterMsgClientTransport
{
    public bool Connected { get; set; }
    public string Address { get; set; } = string.Empty;
    public int Port { get; set; }
    public bool Active { get; set; }
    public int CloseCount { get; private set; }
    public List<string> Sent { get; } = new();
    public void SendText(string text) => Sent.Add(text);
    public void Close() { CloseCount++; Connected = false; }
}
