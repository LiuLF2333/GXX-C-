using GameOfGeeM2.CSharp.LoginGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var host = new PacketRulesHost();
_ = PacketRuleConfig.TryParseInetAddress("192.0.2.15", out int nativeIp)
    ? nativeIp
    : throw new InvalidOperationException("IPv4 setup failed");
host.Users.Add(new PacketRuleSession("192.0.2.15", nativeIp, true, true, false, 2, new object()));
_ = PacketRuleConfig.TryParseInetAddress("192.0.2.16", out int secondIp);
host.Users.Add(new PacketRuleSession("192.0.2.16 Hero", secondIp, true, true, false, 2, new object()));
var rules = new PacketRuleConfig(host);
rules.Open([], [new PacketRuleListItem("192.0.2.15", nativeIp)], []);
Check(rules.RefreshActiveList(), "active list refresh succeeds while service runs");
Check(rules.ActiveList.Count == 2, "both active users are listed before bulk block action");
int added = rules.MoveAllActiveToPermanent();
Check(added == 1 && rules.PermanentList.Count == 2 && rules.PermanentList[^1].Text == "192.0.2.16",
    "bulk block stores only the parsed IP token and avoids duplicating an already-blocked address");
Check(host.ClosedIps.SequenceEqual([nativeIp, secondIp]),
    "bulk permanent block closes every active IP, including one already listed, matching Delphi");

// Delphi's TStringList.IndexOf is case-insensitive by default. The bulk menu
// handlers also clear the source list without changing btnSave.Enabled.
var transferHost = new PacketRulesHost();
var transferRules = new PacketRuleConfig(transferHost);
transferRules.Open(
    [new PacketRuleListItem("0xC0.0x0.0x2.0x1", 0x010200C0)],
    [new PacketRuleListItem("0xC0.0X0.0X2.0X1", 0x010200C0)], []);
Check(transferRules.MoveAllPermanentToTemporary() == 1 &&
      transferRules.TemporaryList.Count == 1 && transferRules.PermanentList.Count == 0 &&
      !transferRules.SaveEnabled,
    "permanent-to-temporary bulk transfer preserves TStringList duplicate and dirty-state behavior");
Check(transferRules.MoveAllTemporaryToPermanent() == 1 &&
      transferRules.TemporaryList.Count == 0 && transferRules.PermanentList.Count == 1 &&
      !transferRules.SaveEnabled,
    "temporary-to-permanent bulk transfer mirrors the Delphi handler");
Console.WriteLine("LoginGate packet-rule focused checks passed.");

sealed class PacketRulesHost : IPacketRuleConfigHost
{
    public List<PacketRuleSession?> Users { get; } = [];
    public List<int> ClosedIps { get; } = [];
    public bool ServiceStarted => true;
    public int UserArrayCount => Users.Count;
    public PacketRuleSession? GetUser(int index) => Users[index];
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
    public void CloseIpConnections(int ipAddress) => ClosedIps.Add(ipAddress);
    public void SendOutOfConnection(PacketRuleSession session) { }
    public void FreeUserSocket(PacketRuleSession session) { }
    public bool Confirm(string prompt) => true;
    public void SaveConfig(int type) { }
    public void SavePermanentIpList(IReadOnlyList<PacketRuleListItem> items) { }
    public void SaveIpAreaList(IReadOnlyList<(string Text, IpArea Area)> items) { }
    public void ReplaceTemporaryIpList(IReadOnlyList<PacketRuleListItem> items) { }
    public void ReplacePermanentIpList(IReadOnlyList<PacketRuleListItem> items) { }
    public void ReplaceIpAreaList(IReadOnlyList<(string Text, IpArea Area)> items) { }
}
