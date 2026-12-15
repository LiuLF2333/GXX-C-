using GameOfGeeM2.CSharp.LoginGate;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.LoginGate;

// This isolated check keeps its protocol enum local; the production LoginGate project already
// defines this enum in PacketRuleConfig.cs.
public enum BlockIpMethod { Disconnect, TemporaryBlock, PermanentBlock }

internal static class Program
{
    private static void Main()
    {
        ConstructorAndFallbackDefaults();
        NumberedLoginGateConfig();
        SaveConfigModes();
        ReadHelpersAndClamp();
        ShortStringUsesAnsiBytes();
        Console.WriteLine("LoginGate ConfigManager checks passed.");
    }

    private static void ConstructorAndFallbackDefaults()
    {
        var ini = new MemoryIni();
        using var config = new TConfigMgr(ini);
        Equal(1, config.m_nGateCount, "constructor count");
        Equal("127.0.0.1", config.GetGate(1).sServerAdress, "constructor address");
        Equal(5500, config.GetGate(1).nServerPort, "LoginGate server port default differs from SelGate");
        Equal(7000, config.GetGate(1).nGatePort, "LoginGate gateway port default differs from SelGate");
        Equal(32, config.m_xGameGateList.Length - 1, "one-based fixed array");
        True(config.m_fCheckNewIDOfIP && config.m_fCheckNullSession && config.m_fKickOverPacketSize, "switch defaults");
        Equal(180_000, config.m_nClientTimeOutTime, "timeout default");

        config.LoadConfig();
        Equal(1, config.m_nGateCount, "legacy missing count falls back to one");
        Equal(7000, config.GetGate(1).nGatePort, "legacy missing gate port defaults");
        Equal("127.0.0.1", config.GetGate(2).sServerAdress, "remaining gates inherit address");
        Equal(7001, config.GetGate(2).nGatePort, "remaining gate ports increment");
        Equal(0, ini.Int("LoginGate", "Count"), "source ReadInteger seeds missing Count as zero before fallback");
        True(ini.Contains("LoginGate", "ServerAddr"), "legacy fields are seeded");
        False(ini.Contains("SelGates_iocp", "Count"), "must not use SelGate profile section");
    }

    private static void NumberedLoginGateConfig()
    {
        var ini = new MemoryIni();
        ini.SetInt("LoginGate", "Count", 2);
        ini.SetString("LoginGate", "Title", "Login title");
        ini.SetInt("LoginGate", "ShowLogLevel", 7);
        ini.SetInt("LoginGate", "CheckClientSoft", 1);
        ini.SetString("LoginGate", "ClientSoftVer", "3.7.1");
        ini.SetInt("Integer", "ClientTimeOutTime3", 5_000);
        ini.SetString("LoginGate", "ServerAddr1", "10.0.0.1");
        ini.SetInt("LoginGate", "ServerPort1", 5511);
        ini.SetInt("LoginGate", "GatePort1", 7011);
        ini.SetString("LoginGate", "ServerAddr2", "10.0.0.2");
        ini.SetInt("LoginGate", "ServerPort2", 5522);
        ini.SetInt("LoginGate", "GatePort2", 7022);

        using var config = new TConfigMgr(ini);
        config.LoadConfig();
        Equal("Login title", config.m_szTitle, "title profile");
        Equal(7, config.m_nShowLogLevel, "log level");
        True(config.m_boCheckVersion, "version switch");
        Equal("3.7.1", config.m_sClientSoftVer, "client version");
        Equal(10_000, config.m_nClientTimeOutTime, "timeout minimum");
        Equal(10_000, ini.Int("Integer", "ClientTimeOutTime3"), "timeout minimum written back");
        Equal("10.0.0.1", config.GetGate(1).sServerAdress, "first configured gate");
        Equal(7022, config.GetGate(2).nGatePort, "second configured gate");
        Equal("10.0.0.1", config.GetGate(3).sServerAdress, "unused gates copy first address");
        Equal(7013, config.GetGate(3).nGatePort, "unused ports derive from first gate");
    }

    private static void SaveConfigModes()
    {
        var ini = new MemoryIni();
        using var config = new TConfigMgr(ini);
        config.m_nGateCount = 2;
        config.m_szTitle = "saved";
        config.m_nShowLogLevel = 9;
        config.m_boCheckVersion = true;
        config.m_sClientSoftVer = "vX";
        config.m_xGameGateList[1] = new TGameGateList("1.2.3.4", 6001, 7101);
        config.m_xGameGateList[2] = new TGameGateList("5.6.7.8", 6002, 7102);
        config.SaveConfig(0);
        Equal(2, ini.Int("LoginGate", "Count"), "saved count");
        Equal("1.2.3.4", ini.String("LoginGate", "ServerAddr"), "legacy first-gate alias");
        Equal(7102, ini.Int("LoginGate", "GatePort2"), "numbered gate saved");
        Equal(1, ini.Int("LoginGate", "CheckClientSoft"), "version switch saved");

        config.m_nMaxConnectOfIP = 33;
        config.m_nClientTimeOutTime = 12_345;
        config.m_tBlockIPMethod = BlockIpMethod.PermanentBlock;
        config.SaveConfig(1);
        Equal(33, ini.Int("Integer", "MaxConnectOfIP"), "advanced integer settings");
        Equal(12_345, ini.Int("Integer", "ClientTimeOutTime3"), "LoginGate timeout key suffix");
        Equal(2, ini.Int("Method", "BlockIPMethod"), "block method enum ordinal");

        int count = ini.WriteCount;
        config.SaveConfig(2);
        config.SaveConfig(99);
        Equal(count, ini.WriteCount, "empty and unknown save types are no-ops");
    }

    private static void ReadHelpersAndClamp()
    {
        var ini = new MemoryIni();
        using var config = new TConfigMgr(ini);
        Equal("fallback", config.ReadString("s", "empty", "fallback"), "empty strings use and persist default");
        Equal(-7, config.ReadInteger("s", "negative", -7), "negative values are treated as absent by source helper");
        Equal(-7, ini.Int("s", "negative"), "the source helper writes the requested negative default");
        True(config.ReadBool("s", "bool", true), "missing bool default");
        Equal(1, ini.Int("s", "bool"), "missing bool persists numeric bool");
        Equal(2.5, config.ReadFloat("s", "float", 2.5), "float below 0.10 is replaced");
        Equal(2.5, ini.Double("s", "float"), "float default is persisted");
        ini.SetString("LoginGate", "Count", "33");
        // A count beyond the Pascal fixed array would index out of range. The C# port fails at
        // the configuration boundary with a deterministic diagnostic instead of corrupting state.
        Throws<InvalidDataException>(() => config.LoadConfig(), "oversized gate count rejected");
    }

    private static void ShortStringUsesAnsiBytes()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding ansi = Encoding.GetEncoding(checked((int)GetACP()));
        string address = string.Concat(Enumerable.Repeat("中", 20));
        var ini = new MemoryIni();
        ini.SetInt("LoginGate", "Count", 1);
        ini.SetString("LoginGate", "ServerAddr1", address);

        using var config = new TConfigMgr(ini);
        config.LoadConfig();
        string actual = config.GetGate(1).sServerAdress;

        byte[] encoded = ansi.GetBytes(address);
        Equal(ansi.GetString(encoded, 0, 15), actual, "Delphi string[15] truncates its ACP byte buffer");
        True(ansi.GetByteCount(actual) <= 15, "truncated gateway address fits Delphi ShortString storage");
    }

    private static void Equal<T>(T expected, T actual, string label)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
    }

    private static void True(bool value, string label) { if (!value) throw new InvalidOperationException(label); }
    private static void False(bool value, string label) => True(!value, label);
    private static void Throws<T>(Action action, string label) where T : Exception
    {
        try { action(); } catch (T) { return; }
        throw new InvalidOperationException(label + ": expected " + typeof(T).Name);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private sealed class MemoryIni : ILoginGateIniFile
    {
        private readonly Dictionary<(string Section, string Ident), string> _values = new();
        public int WriteCount { get; private set; }
        private static (string Section, string Ident) Key(string section, string ident) => (section.ToUpperInvariant(), ident.ToUpperInvariant());
        public bool Contains(string section, string ident) => _values.ContainsKey(Key(section, ident));
        public void SetString(string section, string ident, string value) => _values[Key(section, ident)] = value;
        public string String(string section, string ident) => _values[Key(section, ident)];
        public int Int(string section, string ident) => int.Parse(String(section, ident), System.Globalization.CultureInfo.InvariantCulture);
        public double Double(string section, string ident) => double.Parse(String(section, ident), System.Globalization.CultureInfo.InvariantCulture);
        public void SetInt(string section, string ident, int value) => SetString(section, ident, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        public string ReadString(string section, string ident, string defaultValue) => _values.TryGetValue(Key(section, ident), out string? v) ? v : defaultValue;
        public void WriteString(string section, string ident, string value) { _values[Key(section, ident)] = value; WriteCount++; }
        public int ReadInteger(string section, string ident, int defaultValue) => int.TryParse(ReadString(section, ident, defaultValue.ToString(System.Globalization.CultureInfo.InvariantCulture)), out int v) ? v : defaultValue;
        public void WriteInteger(string section, string ident, int value) => WriteString(section, ident, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        public bool ReadBool(string section, string ident, bool defaultValue) => ReadInteger(section, ident, defaultValue ? 1 : 0) != 0;
        public void WriteBool(string section, string ident, bool value) => WriteInteger(section, ident, value ? 1 : 0);
        public double ReadFloat(string section, string ident, double defaultValue) => double.TryParse(ReadString(section, ident, defaultValue.ToString(System.Globalization.CultureInfo.InvariantCulture)), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : defaultValue;
        public void WriteFloat(string section, string ident, double value) => WriteString(section, ident, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
        public void Dispose() { }
    }
}
