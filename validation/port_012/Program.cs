using GameOfGeeM2.CSharp.SelGate;
using System.Runtime.InteropServices;
using System.Text;

var ini = new MemoryIni();
using (var config = new TConfigMgr(ini))
{
    Check(config.GateCount == 1 && TConfigMgr.MaxServerCount == 32, "constructor gate defaults");
    Check(config.GetGameGate(1) == new TGameGateList("127.0.0.1", 5100, 7100), "first default gateway");
    Check(config.GetGameGate(32).GatePort == 7131, "gateway port defaults");
    Check(config.PacketSettings.ClientTimeoutMilliseconds == 180_000, "timeout default in milliseconds");
    Check(config.CheckNewIdOfIpLimit == 5 && config.MaxConnectOfIp == 20, "connection limits");
    Check(((IIpAddrFilterSettings)config).CheckNewIdOfIpThreshold == 5, "filter settings adapter uses the SelGate threshold default");
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    Encoding ansi = Encoding.GetEncoding(checked((int)GetACP()));
    string longAddress = string.Concat(Enumerable.Repeat("中", 20));
    config.SetGameGate(1, new TGameGateList(longAddress, 5100, 7100));
    Check(ansi.GetByteCount(config.GetGameGate(1).ServerAddress) <= 15,
        "Delphi ShortString[15] setter respects active ANSI byte capacity");

    config.LoadConfig();
    Check(config.Title == "" && config.GateCount == 1, "missing configuration defaults");
    Check(config.ClientTimeoutMilliseconds == 180_000, "empty-profile timeout default");
    Check(ini.ReadString("Switch", "CheckNullSession", "") == "1", "missing boolean is written as numeric true");
    Check(ini.ReadString("Integer", "NomClientPacketSize2", "") == "700", "missing integer is inserted");
    Check(config.GetGameGate(1).GatePort == 7100 && config.GetGameGate(32).GatePort == 7131,
        "legacy gateway defaults propagated");

    ini.WriteString("Strings", "Title", "SelGate-A");
    ini.WriteInteger("Integer", "ClientTimeOutTime2", 9999);
    ini.WriteInteger("Integer", "MaxConnectOfIP", 47);
    ini.WriteInteger("Integer", "CheckNewIDOfIP", 9);
    ini.WriteInteger("Switch", "CheckNullSession", 0);
    ini.WriteInteger("Switch", "KickOverPacketSize", 1);
    ini.WriteInteger("Method", "BlockIPMethod", 2);
    ini.WriteInteger("SelGates_iocp", "Count", 2);
    ini.WriteString("SelGates_iocp", "ServerAddr1", "10.0.0.1");
    ini.WriteInteger("SelGates_iocp", "ServerPort1", 5200);
    ini.WriteInteger("SelGates_iocp", "GatePort1", 7200);
    ini.WriteString("SelGates_iocp", "ServerAddr2", "10.0.0.2");
    ini.WriteInteger("SelGates_iocp", "ServerPort2", 5300);
    ini.WriteInteger("SelGates_iocp", "GatePort2", 7300);
    config.LoadConfig();
    Check(config.Title == "SelGate-A", "string loading");
    Check(config.ClientTimeoutMilliseconds == 10_000 && ini.ReadInteger("Integer", "ClientTimeOutTime2", 0) == 10_000,
        "timeout minimum rewrite");
    Check(config.MaxConnectOfIp == 47 && config.CheckNewIdOfIpLimit == 9, "integer loading");
    Check(((IIpAddrFilterSettings)config).CheckNewIdOfIpThreshold == 9, "filter settings adapter sees reloaded config values");
    Check(!config.CheckNullSession && config.KickOverPacketSize, "integer-backed boolean loading");
    Check(config.BlockMethod == BlockIpMethod.PermanentBlock, "block method loading");
    Check(config.GetGate(1) == new SelGateAddress("10.0.0.1", 5200, 7200), "configured gate mapping");
    Check(config.GetGameGate(3) == new TGameGateList("10.0.0.1", 5200, 7202),
        "remaining gates inherit first server and increment first gate port");

    config.Title = "Saved";
    config.GateCount = 2;
    config.SetGameGate(1, new TGameGateList("192.0.2.1", 6100, 8100));
    config.SetGameGate(2, new TGameGateList("192.0.2.2", 6200, 8200));
    config.SaveConfig(0);
    Check(ini.ReadString("Strings", "Title", "") == "Saved", "save section zero title");
    Check(ini.ReadInteger("SelGates_iocp", "Count", 0) == 2, "save gateway count");
    Check(ini.ReadInteger("SelGates_iocp", "GatePort2", 0) == 8200, "save gateway rows");
    config.OverSpeedSendBack = true;
    config.SaveConfig(1);
    Check(ini.ReadInteger("Integer", "MaxConnectOfIP", 0) == 47, "save section one integers");
    Check(ini.ReadInteger("Switch", "OverSpeedSendBack", 0) == 1, "save boolean switch");
    Check(ini.ReadInteger("Method", "BlockIPMethod", 0) == 2, "save block method");
    int writeCount = ini.WriteCount;
    config.SaveConfig(2);
    Check(ini.WriteCount == writeCount, "type two is an empty no-op");
}

var legacy = new MemoryIni();
legacy.WriteString("SelGate", "ServerAddr", "172.16.1.4");
legacy.WriteInteger("SelGate", "ServerPort", 5400);
legacy.WriteInteger("SelGate", "GatePort", 7400);
using (var config = new TConfigMgr(legacy))
{
    config.LoadConfig();
    Check(config.GateCount == 1, "legacy profile count");
    Check(config.GetGameGate(1) == new TGameGateList("172.16.1.4", 5400, 7400), "legacy profile keys");
    Check(config.GetGameGate(2).GatePort == 7401 && config.GetGameGate(32).GatePort == 7431,
        "legacy gateway propagation");
    Expect<ArgumentOutOfRangeException>(() => config.GetGameGate(0), "one-based index lower bound");
    legacy.WriteInteger("SelGates_iocp", "Count", 33);
    Expect<InvalidDataException>(config.LoadConfig, "gateway count upper bound");
}

var shortStringIni = new MemoryIni();
shortStringIni.WriteInteger("SelGates_iocp", "Count", 1);
string wideAddress = string.Concat(Enumerable.Repeat("中", 20));
shortStringIni.WriteString("SelGates_iocp", "ServerAddr1", wideAddress);
using (var config = new TConfigMgr(shortStringIni))
{
    config.LoadConfig();
    Encoding ansi = Encoding.GetEncoding(checked((int)GetACP()));
    string stored = config.GetGameGate(1).ServerAddress;
    int expectedLength = 0;
    int expectedBytes = 0;
    foreach (Rune rune in wideAddress.EnumerateRunes())
    {
        int runeBytes = ansi.GetByteCount(rune.ToString());
        if (expectedBytes + runeBytes > 15) break;
        expectedBytes += runeBytes;
        expectedLength += rune.Utf16SequenceLength;
    }
    Check(stored == wideAddress[..expectedLength], "Delphi string[15] load truncates by ACP bytes without splitting a character");
    Check(ansi.GetByteCount(stored) <= 15, "loaded gateway address fits Delphi ShortString[15]");
}

Console.WriteLine("SelGate ConfigManager compatibility checks passed.");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + name);
}

static void Expect<T>(Action action, string name) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name + ": " + name);
}

sealed class MemoryIni : ISelGateIniFile
{
    private readonly Dictionary<(string Section, string Key), string> _values = new();
    public int WriteCount { get; private set; }
    public string ReadString(string section, string ident, string defaultValue) =>
        _values.TryGetValue((section, ident), out string? value) ? value : defaultValue;
    public void WriteString(string section, string ident, string value)
    {
        _values[(section, ident)] = value;
        WriteCount++;
    }
    public int ReadInteger(string section, string ident, int defaultValue) =>
        int.TryParse(ReadString(section, ident, ""), out int value) ? value : defaultValue;
    public void WriteInteger(string section, string ident, int value) => WriteString(section, ident, value.ToString());
    public bool ReadBool(string section, string ident, bool defaultValue) =>
        int.TryParse(ReadString(section, ident, ""), out int value) ? value != 0 : defaultValue;
    public void WriteBool(string section, string ident, bool value) => WriteString(section, ident, value ? "1" : "0");
    public double ReadFloat(string section, string ident, double defaultValue) =>
        double.TryParse(ReadString(section, ident, ""), out double value) ? value : defaultValue;
    public void WriteFloat(string section, string ident, double value) => WriteString(section, ident, value.ToString());
    public void Dispose() { }
}
