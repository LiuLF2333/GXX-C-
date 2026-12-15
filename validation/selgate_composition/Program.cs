using GameOfGeeM2.CSharp.SelGate;

using (var client = new TClientThread())
{
    var connectionAdapter = new ManagedSelGateGameServerConnection(client);
    bool connected = false;
    int deliveredBytes = 0;
    bool closed = false;
    connectionAdapter.ConnectedChanged += (_, state) => connected = state;
    connectionAdapter.DataReceived += (_, data) => deliveredBytes = data.Length;
    connectionAdapter.Closed += _ => closed = true;

    client.OnConnectEvent?.Invoke(client, true);
    Require(connected, "adapter forwards upstream connected events");
    byte[] packet = [0x25, 0x41, 0x21];
    int consumed = packet.Length;
    client.OnReadEvent?.Invoke(client, packet, (uint)packet.Length);
    connectionAdapter.ReaderDone(consumed);
    Require(deliveredBytes == packet.Length, "adapter forwards received bytes synchronously");
    client.OnCloseEvent?.Invoke(client);
    Require(closed, "adapter forwards upstream close events");

    client.m_dwSendBytes = 300;
    Require(connectionAdapter.TakeSentBytes() == 300 && client.m_dwSendBytes == 0,
        "adapter reports and clears the interval send-byte counter");
    client.m_dwRecvBytes = 123;
    Require(connectionAdapter.TakeReceivedBytes() == 123 && client.m_dwRecvBytes == 0,
        "adapter reports and clears the interval receive-byte counter");
}

using var composition = new ManagedSelGateServerComposition();
ISelGateGameServerConnection connection = composition.GameServerManager.InitGameServer(5101, "127.0.0.1");
Require(connection is ManagedSelGateGameServerConnection, "game manager returns the managed connection adapter");
Require(connection.ServerIP == "127.0.0.1" && connection.ServerPort == 5101, "adapter exposes upstream endpoint");
Require(!connection.Active && connection.ConnectionStatus == SelGateConnectionStatus.Connecting,
    "new staged worker starts inactive and connecting");

connection.Position = 2;
connection.KeepAliveTick = 1234;
connection.ReaderDone(0);
Require(connection.Position == 2 && connection.KeepAliveTick == 1234, "adapter forwards position, tick, and reader acknowledgement");

ISelGateRunServerManager runServers = composition.RunServerManager;
runServers.InitServer(7101, connection);
ISelGateServerStack stack = composition.ServerStack;
Require(stack.UserManager is not null, "stack exposes its user manager");
Require(stack.Reader.SendSocket == stack.Writer, "reader and writer share the initialized server stack");
Require(stack.Accepter.ServerInfo.Count == 1 && stack.Accepter.ServerInfo[0].Port == 7101,
    "run manager registers the listener on the composed accepter");
Require(!stack.Accepter.ServerInfo[0].Client.Active, "listener retains the managed upstream client without starting it");

try
{
    runServers.InitServer(7102, new ForeignConnection());
    throw new Exception("foreign connection should not be accepted by managed listener adapter");
}
catch (ArgumentException)
{
    // A listener must share the same client worker instance that emits callbacks to TFrmMain.
}

Console.WriteLine("SelGate managed server composition checks passed.");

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
    public SelGateConnectionStatus ConnectionStatus => SelGateConnectionStatus.None;
    public uint KeepAliveTick { get; set; }
    public event Action<ISelGateGameServerConnection, bool>? ConnectedChanged { add { } remove { } }
    public event Action<ISelGateGameServerConnection, ReadOnlyMemory<byte>>? DataReceived { add { } remove { } }
    public event Action<ISelGateGameServerConnection>? Closed { add { } remove { } }
    public void SendBuffer(ReadOnlySpan<byte> bytes) { }
    public void ReaderDone(int consumedBytes) { }
    public long TakeSentBytes() => 0;
    public long TakeReceivedBytes() => 0;
}
