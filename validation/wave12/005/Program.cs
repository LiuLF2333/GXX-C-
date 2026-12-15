using GameOfGeeM2.CSharp.LoginGate;

var session = new PacketRuleSession(
    "192.0.2.15",
    0x0f0200c0,
    HasGameServer: true,
    GameServerActive: true,
    KickFlag: false,
    HandleLogin: 2,
    UserSocket: new object());
var host = new FakeHost(session);
var rules = new PacketRuleConfig(host);

Require(rules.RefreshActiveList(), "active list refresh succeeds while the service is started");
Require(rules.ActiveList.Count == 1, "connected non-kicked session appears in active list");
Require(rules.KickActive(0), "confirmed kick action is accepted");
Require(host.SentSessions.SequenceEqual([session]), "out-of-connection is sent to the selected session");
Require(session.KickFlag, "session is marked kicked after sending out-of-connection");
Require(rules.ActiveList.Count == 0, "post-kick refresh removes the session from the active list");

var pendingSession = new PacketRuleSession(
    "192.0.2.16", 0x100200c0, true, true, false, 1, new object());
var pendingHost = new FakeHost(pendingSession);
var pendingRules = new PacketRuleConfig(pendingHost);
pendingRules.RefreshActiveList();
Require(pendingRules.KickActive(0), "low-handle kick action is accepted");
Require(pendingHost.FreedSessions.SequenceEqual([pendingSession]), "low-handle session socket is freed");
Require(!pendingSession.KickFlag, "low-handle free path does not set kick flag");

Console.WriteLine("Wave12/005 LoginGate KickActive production checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost(PacketRuleSession session) : IPacketRuleConfigHost
{
    public List<PacketRuleSession> SentSessions { get; } = [];
    public List<PacketRuleSession> FreedSessions { get; } = [];
    public bool ServiceStarted => true;
    public int UserArrayCount => 1;
    public PacketRuleSession? GetUser(int index) => index == 0 ? session : null;
    public int MaxConnectOfIp => 0;
    public int ClientTimeoutMilliseconds => 0;
    public int NormalPacketSize => 0;
    public int MaxClientPacketCount => 0;
    public int NewIdLimitLevel => 0;
    public bool CheckNewIdOfIp => false;
    public bool CheckNullSession => false;
    public bool KickOverPacketSize => false;
    public bool DefenceCcPacket => false;
    public BlockIpMethod BlockMethod => BlockIpMethod.Disconnect;
    public void ExchangeMaxConnectOfIp(int value) { }
    public void ExchangeClientTimeoutMilliseconds(int value) { }
    public void ExchangeNormalPacketSize(int value) { }
    public void ExchangeMaxClientPacketCount(int value) { }
    public void ExchangeNewIdLimitLevel(int value) { }
    public void ExchangeCheckNewIdOfIp(bool value) { }
    public void ExchangeCheckNullSession(bool value) { }
    public void ExchangeKickOverPacketSize(bool value) { }
    public void ExchangeDefenceCcPacket(bool value) { }
    public void SetBlockMethod(BlockIpMethod value) { }
    public void CloseIpConnections(int ipAddress) { }
    public void SendOutOfConnection(PacketRuleSession target) => SentSessions.Add(target);
    public void FreeUserSocket(PacketRuleSession target) => FreedSessions.Add(target);
    public bool Confirm(string prompt) => true;
    public void SaveConfig(int type) { }
    public void SavePermanentIpList(IReadOnlyList<PacketRuleListItem> items) { }
    public void SaveIpAreaList(IReadOnlyList<(string Text, IpArea Area)> items) { }
    public void ReplaceTemporaryIpList(IReadOnlyList<PacketRuleListItem> items) { }
    public void ReplacePermanentIpList(IReadOnlyList<PacketRuleListItem> items) { }
    public void ReplaceIpAreaList(IReadOnlyList<(string Text, IpArea Area)> items) { }
}
