using System.Net;
using System.Net.Sockets;
using GameOfGeeM2.CSharp.LoginGate;

var host = new FakeSessionHost();
using var users = new TUserManager(1);
var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
var user = users.AddUser(socket) ?? throw new InvalidOperationException("user allocation failed");
var session = new TSessionObj(host);
var bridge = new LoginGateSessionAdapter(session, user);

Check(ReferenceEquals(bridge.Session.m_pUserOBJ, user), "adapter binds the concrete user pointer");
Check(ReferenceEquals(((ILoginGateUser)bridge).Session, bridge), "user contract points back to adapter");
Check(bridge.IpAddress == user.pszIPAddr, "IP address is sourced from TUserObj");
bridge.CanSetSecondPassword = true;
bridge.CanCheckSecondPassword = true;
Check(session.m_IsCanSetL2Password && session.m_IsCanCheckL2Password, "password capability flags map both ways");
bridge.DelayClose(250);
Check(session.m_IsDelayClose, "delay close updates concrete session state");
bridge.Recreate();
Check(!session.m_IsCanSetL2Password && !session.m_IsCanCheckL2Password && !session.m_IsDelayClose,
    "recreate resets Delphi session flags");

var server = new FakeServer { Active = true, ServerIp = "127.0.0.1", ServerPort = 7000 };
var sent = new List<byte[]>();
bridge.GameServer = new LoginGateSessionAdapter.LoginGateServerAdapter(server, bytes => sent.Add(bytes.ToArray()));
Check(bridge.Session.m_tLastGameSvr is LoginGateSessionAdapter.LoginGateServerAdapter,
    "game-server assignment installs relay adapter");
Check(bridge.GameServer!.ServerIp == server.ServerIp && bridge.GameServer.ServerPort == server.ServerPort,
    "game-server metadata is preserved");
bridge.GameServer.KeepAliveTick = 42;
Check(server.KeepAliveTick == 42, "keep-alive writes through adapter");

Console.WriteLine("LoginGate session adapter checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class FakeSessionHost : ILoginGateSessionHost
{
    public int MaxClientPacketSize => 8192;
    public bool DefenceAgainstHttpPackets => true;
    public bool DenyAllClients => false;
    public bool CheckClientVersion => false;
    public string ClientSoftVersion => string.Empty;
    public uint ProtocolKey1 => 1;
    public uint ProtocolKey2 => 2;
    public uint ProtocolKey3 => 3;
    public bool IsVersionOneBuild => false;
    public ILoginGateLogger Logger { get; } = new NullLogger();
    public int Kicks;
    public void KickUser(int address) => Kicks++;
    public void DeleteConnectOfIP(int address) { }
    public byte[] DecryptClientBody(ReadOnlySpan<byte> ciphertext, string password) => ciphertext.ToArray();
    public void AddSession(TSessionObj session) { }
    public void DeleteSession(TSessionObj session) { }
    public void ClearPendingSends(TSessionObj session) { }
    public void DelayClose(TSessionObj session, uint delayMilliseconds) { }
    private sealed class NullLogger : ILoginGateLogger
    {
        public bool CheckLevel(int level) => false;
        public void Add(string message) { }
    }
}

sealed class FakeServer : IGameServerConnection
{
    public bool Active { get; set; }
    public string ServerIp { get; set; } = string.Empty;
    public int ServerPort { get; set; }
    public uint KeepAliveTick { get; set; }
}
