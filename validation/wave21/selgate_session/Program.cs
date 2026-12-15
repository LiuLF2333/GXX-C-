using GameOfGeeM2.CSharp.SelGate;
using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

uint tick = 100;
var seenClient = new List<byte[]>();
var seenServer = new List<byte[]>();
var session = new SelGateSessionAdapter(
    () => tick,
    (ReadOnlySpan<byte> data, ref bool ok) => { seenClient.Add(data.ToArray()); ok = data.Length > 0; },
    (ISelGateGameServerConnection _, ReadOnlySpan<byte> data) => seenServer.Add(data.ToArray()));

Require(!session.State.KickFlag && session.State.ServerObject == 0, "new session state uses Delphi defaults");
Require(session.State.ClientTimeoutTick == 100 && session.State.ClientConnectTick == 100,
    "ReCreate samples the tick once for timeout and connect fields");

tick = 200;
session.State.KickFlag = true;
session.State.ServerObject = 7;
session.State.HandleLogin = 3;
session.State.SessionId = 99;
session.LastGameServer = null;
session.Recreate();
Require(!session.State.KickFlag && session.State.ServerObject == 0 && session.State.HandleLogin == 0,
    "Recreate resets SelGate fields");
Require(session.State.ClientTimeoutTick == 200 && session.State.ClientConnectTick == 200,
    "Recreate samples current tick once");
Require(session.State.SessionId == 99, "Recreate preserves fields untouched by SelGate Delphi code");

bool success = false;
session.ProcessClientData(new byte[] { 1, 2 }, ref success);
Require(success && seenClient.Single().SequenceEqual(new byte[] { 1, 2 }), "client callback receives packet and can set success");

var foreign = new ForeignConnection();
session.ProcessServerData(foreign, new byte[] { 3, 4 });
Require(seenServer.Single().SequenceEqual(new byte[] { 3, 4 }), "server callback receives packet");

Console.WriteLine("SelGate session adapter checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class ForeignConnection : ISelGateGameServerConnection
{
    public bool Active { get; set; }
    public int Position { get; set; }
    public string ServerIP => "127.0.0.1";
    public int ServerPort => 0;
    public SelGateConnectionStatus ConnectionStatus => SelGateConnectionStatus.Connected;
    public uint KeepAliveTick { get; set; }
    public event Action<ISelGateGameServerConnection, bool>? ConnectedChanged { add { } remove { } }
    public event Action<ISelGateGameServerConnection, ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
    public event Action<ISelGateGameServerConnection>? Closed { add { } remove { } }
    public void SendBuffer(ReadOnlySpan<byte> bytes) { }
    public void ReaderDone(int consumedBytes) { }
    public long TakeSentBytes() => 0;
    public long TakeReceivedBytes() => 0;
}
