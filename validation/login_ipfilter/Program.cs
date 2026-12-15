using GameOfGeeM2.CSharp.LoginGate;
using System.Net;

var settings = new Settings { CheckNullSession = true, MaxConnectOfIp = 2, CheckNewIdOfIp = true, CheckNewIdOfIpThreshold = 2 };
var storage = new MemoryStorage();
uint tick = 100;
var filter = new LoginGateIpAddrFilter(settings, storage, () => tick, "block", "ranges");
const int ip = 0x04030201; // Winsock sockaddr value for 1.2.3.4.

Check(LoginGateIpAddrFilter.TryParseIpv4("1.2.3.4", out int parsed) && parsed == ip, "IPv4 native byte order");
Check(LoginGateIpAddrFilter.TryParseIpv4("127.1", out int shortForm) && shortForm == unchecked((int)0x0100007F), "inet_addr short form");
Check(LoginGateIpAddrFilter.TryParseIpv4("0x7f.1", out int hexForm) && hexForm == unchecked((int)0x0100007F), "inet_addr hex form");
Check(!LoginGateIpAddrFilter.TryParseIpv4("255.255.255.255", out _), "INADDR_NONE rejection");

storage.Files["block"] = ["1.2.3.4", "invalid", "", "1.2.3.4"];
filter.LoadBlockIpList();
Check(filter.IsBlockIP(IPAddress.Parse("1.2.3.4")), "acceptor contract checks permanent IPv4 blocks");
Check(filter.BlockIpList.SequenceEqual(["1.2.3.4", "1.2.3.4"]), "load retains valid duplicate lines");
Check(filter.IsBlockIp(ip), "permanent block lookup");
filter.AddToTempBlockIpList("1.2.3.4");
Check(filter.IsBlockIP(IPAddress.Parse("1.2.3.4")), "acceptor contract checks temporary IPv4 blocks");
Check(filter.IsBlockIp(ip), "temporary block lookup");
filter.AddToBlockIpList(ip);
filter.AddToBlockIpList("0xC0.0xA8.0x01.0x01");
filter.AddToBlockIpList("0xc0.0xa8.0x01.0x01");
Check(filter.BlockIpList.Count == 3, "TStringList string IndexOf is case-insensitive while numeric overload deduplicates by address");
Check(filter.BlockIpList.Count == 3, "numeric addition deduplicates by native address");
filter.SaveBlockIpList();
Check(storage.Files["block"].SequenceEqual(["1.2.3.4", "1.2.3.4", "0xC0.0xA8.0x01.0x01"]), "save stores original text");

storage.Files["ranges"] = ["1.2.3.9-1.2.3.4", "bad-range", "255.255.255.255-1.1.1.1"];
filter.LoadBlockIpAreaList();
Check(filter.BlockIpAreaList.Count == 1, "invalid ranges ignored");
Check(filter.IsBlockIpArea(ip), "reversed range endpoints normalized");
Check(filter.IsBlockIpArea(0x09030201), "range upper endpoint inclusive");
Check(!filter.IsBlockIpArea(0x0A030201), "range outside rejected");

Check(!filter.OverConnectOfIP(IPAddress.Parse("9.8.7.6")), "acceptor contract tracks the first connection");
Check(!filter.OverConnectOfIp(ip), "first connection accepted");
Check(!filter.OverConnectOfIp(ip), "connection at limit accepted");
Check(filter.OverConnectOfIp(ip), "connection above limit rejected without increment");
filter.DeleteConnectOfIp(ip);
Check(!filter.OverConnectOfIp(ip), "disconnect decrements count");
settings.CheckNullSession = false;
filter.ClearConnectOfIp();
settings.CheckNullSession = true;
Check(filter.OverConnectOfIp(ip), "disabled clear is a no-op");
filter.ClearConnectOfIp();
Check(!filter.OverConnectOfIp(ip), "enabled clear releases tracked connections");

Check(!filter.CheckNewIDOfIP(IPAddress.Parse("9.8.7.7")), "acceptor contract checks new-ID throttling");
Check(!filter.CheckNewIdOfIp(ip), "first new ID attempt");
tick += 100;
Check(!filter.CheckNewIdOfIp(ip), "second attempt below threshold");
tick += 100;
Check(filter.CheckNewIdOfIp(ip), "third attempt exceeds threshold");
tick += 4_000;
Check(!filter.CheckNewIdOfIp(ip), "expired window decays instead of counting attempt");
Check(filter.CheckNewIdOfIp(ip), "next in-window attempt increments the decayed count");

var clockSettings = new Settings { CheckNewIdOfIp = true, CheckNewIdOfIpThreshold = 1 };
var clockSamples = new Queue<uint>([100, 101]);
var clockFilter = new LoginGateIpAddrFilter(clockSettings, storage, () => clockSamples.Dequeue(), "clock-block", "clock-ranges");
Check(!clockFilter.CheckNewIdOfIp(ip) && clockFilter.CheckNewIdOfIp(ip),
    "new ID clock test sets up a live counter");
clockSamples = new Queue<uint>([4_100, 4_200]);
Check(!clockFilter.CheckNewIdOfIp(ip) && clockSamples.Count == 0,
    "expired branch reads a fresh tick for the new baseline");
clockSamples = new Queue<uint>([8_199]);
Check(clockFilter.CheckNewIdOfIp(ip) && clockSamples.Count == 0,
    "fresh baseline keeps a 3999ms follow-up attempt in-window");

Console.WriteLine("IPAddrFilter behavior checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}

sealed class Settings : ILoginGateIpAddrFilterSettings
{
    public bool CheckNullSession { get; set; }
    public int MaxConnectOfIp { get; set; }
    public bool CheckNewIdOfIp { get; set; }
    public int CheckNewIdOfIpThreshold { get; set; }
}

sealed class MemoryStorage : ILoginGateIpAddrFilterStorage
{
    public Dictionary<string, string[]> Files { get; } = new(StringComparer.Ordinal);
    public bool Exists(string fileName) => Files.ContainsKey(fileName);
    public IReadOnlyList<string> ReadLines(string fileName) => Files[fileName];
    public void WriteLines(string fileName, IReadOnlyList<string> lines) => Files[fileName] = lines.ToArray();
}
