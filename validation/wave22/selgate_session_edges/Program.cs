using GameOfGeeM2.CSharp.SelGate;
using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

var sourcePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
    "../../../../../../staged/SelGate/RecoveredSlices/SelGateSessionAdapter.cs"));
var source = File.ReadAllText(sourcePath);
Require(source.Contains("LastGameServer = user.GameServ as ISelGateGameServerConnection", StringComparison.Ordinal),
    "Attach must map Delphi UserOBJ.GameServ into m_tLastGameSvr");
Require(!source.Contains("LastGameServer = null;", StringComparison.Ordinal),
    "Recreate must not clear m_tLastGameSvr; Delphi clears it in the form's leave/close path");

var session = new SelGateSessionAdapter(() => 42);
var server = new ProbeServer();
session.LastGameServer = server;
session.State.KickFlag = true;
session.State.ServerObject = 9;
session.Recreate();
Require(ReferenceEquals(session.LastGameServer, server), "Recreate preserves the last game server");
Require(!session.State.KickFlag && session.State.ServerObject == 0, "Recreate resets only Delphi-owned fields");

Console.WriteLine("SelGate session edge checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class ProbeServer : ISelGateGameServerConnection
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
