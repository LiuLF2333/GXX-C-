using System.Globalization;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>Minimal INI seam used by the RunGate main-form configuration.</summary>
public interface IRunGateCoreConfigIni
{
    string ReadString(string section, string key, string fallback);
    int ReadInteger(string section, string key, int fallback);
    bool ReadBool(string section, string key, bool fallback);
    void WriteString(string section, string key, string value);
    void WriteInteger(string section, string key, int value);
    void WriteBool(string section, string key, bool value);
}

/// <summary>
/// The core GameGate fields loaded by TFrmMain.LoadConfig and persisted by its save
/// handler.  The rest of the large VCL form remains host-owned; keeping this slice
/// pure makes the Delphi defaults and range guards testable without opening a form.
/// </summary>
public sealed record RunGateCoreConfig
{
    public string Title { get; set; } = string.Empty;
    public string ServerAddress { get; set; } = "127.0.0.1";
    public ushort ServerPort { get; set; } = 5000;
    public string GateAddress { get; set; } = "0.0.0.0";
    public ushort GatePort { get; set; } = 7200;
    public ushort DatabasePort { get; set; } = 27201;
    public byte ShowLogLevel { get; set; } = 3;
    public bool Minimize { get; set; }
    public bool CheckClientPassword { get; set; }
    public string ClientPassword { get; set; } = "BmM2";
    public int CheckServerTimeoutSeconds { get; set; } = 300;
    public int ClientSendBlockSize { get; set; } = 5;
    public int MaxPreallocatedMemorySize { get; set; } = 1024;
    public int ClientAccumulateMaxSize { get; set; } = 600;
}

public static class RunGateCoreConfigPolicy
{
    public const string GateSection = "GameGate";

    public static RunGateCoreConfig Load(IRunGateCoreConfigIni ini, RunGateCoreConfig defaults,
        int showLogLevelItemCount = 11)
    {
        ArgumentNullException.ThrowIfNull(ini);
        ArgumentNullException.ThrowIfNull(defaults);
        var result = defaults with
        {
            Title = ini.ReadString(GateSection, "Title", defaults.Title),
            ServerAddress = ini.ReadString(GateSection, "Server1", defaults.ServerAddress),
            ServerPort = ToUShort(ini.ReadInteger(GateSection, "ServerPort", defaults.ServerPort), defaults.ServerPort),
            GateAddress = ini.ReadString(GateSection, "GateAddr", defaults.GateAddress),
            GatePort = ToUShort(ini.ReadInteger(GateSection, "GatePort", defaults.GatePort), defaults.GatePort),
            DatabasePort = ToUShort(ini.ReadInteger(GateSection, "DBPort", defaults.DatabasePort), defaults.DatabasePort),
            ShowLogLevel = ClampDelphiByteLogLevel(
                ini.ReadInteger(GateSection, "ShowLogLevel", defaults.ShowLogLevel), showLogLevelItemCount),
            Minimize = ini.ReadBool(GateSection, "Minimize", defaults.Minimize),
            CheckClientPassword = ini.ReadBool(GateSection, "CheckClientPassWord", defaults.CheckClientPassword),
            ClientPassword = ini.ReadString(GateSection, "ClientPassWord", defaults.ClientPassword),
            CheckServerTimeoutSeconds = Math.Clamp(ini.ReadInteger(GateSection, "CheckM2ServerTimeOut", defaults.CheckServerTimeoutSeconds), 60, 600),
            ClientSendBlockSize = ClampOrDefault(ini.ReadInteger(GateSection, "ClientSendBlockSize", defaults.ClientSendBlockSize), 1, 8, defaults.ClientSendBlockSize),
            MaxPreallocatedMemorySize = ClampOrDefault(ini.ReadInteger(GateSection, "MaxPreallocatedMemorySize", defaults.MaxPreallocatedMemorySize), 256, 102400, defaults.MaxPreallocatedMemorySize),
            ClientAccumulateMaxSize = ini.ReadInteger(GateSection, "ClientAccumulateMaxSize", defaults.ClientAccumulateMaxSize)
        };
        if (string.IsNullOrEmpty(result.ClientPassword)) result.ClientPassword = "BmM2";
        return result;
    }

    public static void Save(IRunGateCoreConfigIni ini, RunGateCoreConfig value)
    {
        ArgumentNullException.ThrowIfNull(ini);
        ArgumentNullException.ThrowIfNull(value);
        ini.WriteString(GateSection, "GateAddr", value.GateAddress);
        ini.WriteInteger(GateSection, "GatePort", value.GatePort);
        ini.WriteString(GateSection, "Server1", value.ServerAddress);
        ini.WriteInteger(GateSection, "ServerPort", value.ServerPort);
        // TIniFile is case-insensitive, and Delphi's save handler spells Password
        // without the capital W used by the load path.
        ini.WriteBool(GateSection, "CheckClientPassword", value.CheckClientPassword);
        ini.WriteString(GateSection, "ClientPassWord", value.ClientPassword);
        ini.WriteString(GateSection, "Title", value.Title);
        ini.WriteInteger(GateSection, "ShowLogLevel", value.ShowLogLevel);
        ini.WriteBool(GateSection, "Minimize", value.Minimize);
        ini.WriteInteger(GateSection, "CheckM2ServerTimeOut", value.CheckServerTimeoutSeconds);
        ini.WriteInteger(GateSection, "ClientSendBlockSize", value.ClientSendBlockSize);
        ini.WriteInteger(GateSection, "MaxPreallocatedMemorySize", value.MaxPreallocatedMemorySize);
        ini.WriteInteger(GateSection, "ClientAccumulateMaxSize", value.ClientAccumulateMaxSize);
        ini.WriteInteger(GateSection, "DBPort", value.DatabasePort);
    }

    // Delphi stores these INI values in Word fields. The original assignments are
    // unchecked narrowing conversions, so out-of-range values wrap modulo 65536.
    private static ushort ToUShort(int value, ushort fallback) => unchecked((ushort)value);
    // The DFM has eleven log-level entries (0..10), and Delphi compares the
    // narrowed Byte against Items.Count, so 11 is also retained. Preserve the
    // Byte assignment's unchecked wrap before applying that guard.
    private static byte ClampDelphiByteLogLevel(int value, int itemCount)
    {
        byte narrowed = unchecked((byte)value);
        if (narrowed <= 0) return 0;
        if (narrowed > Math.Max(0, itemCount)) return unchecked((byte)Math.Max(0, itemCount));
        return narrowed;
    }
    private static int ClampOrDefault(int value, int min, int max, int fallback) => value >= min && value <= max ? value : fallback;
}

