namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

/// <summary>Managed projection of the Delphi uFrmMain TUpdateConfig globals mutated at startup.</summary>
public sealed class UpdateServerStartupConfig
{
    public string MirClientPath { get; set; } = string.Empty;
    public string ServerAddr { get; set; } = string.Empty;
    public ushort UpdateServerPort { get; set; }
    public ushort UpdateGatePort { get; set; }
    public string Password { get; set; } = string.Empty;
    public string ResourcesDir { get; set; } = string.Empty;
    public int ShowLogLevel { get; set; }
    public bool IsLogIPData { get; set; }
    public string LogDataIP { get; set; } = string.Empty;
    public byte LogDataFileType { get; set; }
    public byte LogDataImageType { get; set; }
    public byte LogDataIndexType { get; set; }
    public string LogDataFilterFile { get; set; } = string.Empty;
    public bool EnableAllUpdateGateLink { get; set; }
    public bool HideNoRegUpdateGateLinkLog { get; set; }
    public bool EnableProtectFile { get; set; }
    public bool ProtectFileTriggerAttack { get; set; }
}

/// <summary>Offset-ordered byte fields from the separate Delphi g_SafeConfig record.</summary>
public sealed class UpdateServerSafeConfig
{
    public int F00 { get; set; }
    public int F04 { get; set; }
    public int F08 { get; set; }
    public int F0C { get; set; }
    public int F10 { get; set; }
    public byte F14 { get; set; }
    public byte F15 { get; set; }
    public byte F16 { get; set; }
}

public interface IUpdateServerStartupIni : IDisposable
{
    string ReadString(string section, string key, string defaultValue);
    int ReadInteger(string section, string key, int defaultValue);
    bool ReadBoolean(string section, string key, bool defaultValue);
}

/// <summary>VCL/global state required by the exact FormCreate startup INI loader.</summary>
public interface IUpdateServerStartupHost
{
    string AppPath { get; }
    UpdateServerStartupConfig Config { get; }
    UpdateServerSafeConfig SafeConfig { get; }
    IList<string> UpdateGateList { get; }
    IUpdateServerStartupIni CreateIni(string fileName);

    string ServerAddressText { get; }
    string PasswordText { get; }
    string ResourcesDirectoryText { get; }
    string LogDataIpText { get; }
    string LogDataFilterFileText { get; }

    int UpdateServerPortMin { get; }
    int UpdateServerPortMax { get; }
    int UpdateGatePortMin { get; }
    int UpdateGatePortMax { get; }
    int ClientSendBlockSize { get; set; }
    int ClientSendBlockSizeMin { get; }
    int ClientSendBlockSizeMax { get; }
    int MaxPreAllocatedMemoryCount { get; set; }
    int PreAllocatedCountMin { get; }
    int PreAllocatedCountMax { get; }
}

/// <summary>Behavior port of Delphi uFrmMain.TFrmMain.Method_7EAF10 (FormCreate INI load).</summary>
public static class UpdateServerStartupIniLoader
{
    public static void Load(IUpdateServerStartupHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        string iniName = string.Concat(host.AppPath, "UpdateServer.ini");
        IUpdateServerStartupIni ini = host.CreateIni(iniName);
        try
        {
            UpdateServerStartupConfig config = host.Config;
            UpdateServerSafeConfig safe = host.SafeConfig;

            config.MirClientPath = ini.ReadString("Setup", "MirClientPath", config.MirClientPath);
            if (config.MirClientPath.Length != 0)
                config.MirClientPath = IncludeTrailingBackslash(config.MirClientPath);

            config.ServerAddr = ini.ReadString("Setup", "ServerAddr", host.ServerAddressText);
            int value = ini.ReadInteger("Setup", "UpdateServerPort", config.UpdateServerPort);
            if (value >= host.UpdateServerPortMin && value < host.UpdateServerPortMax)
                config.UpdateServerPort = unchecked((ushort)value);

            value = ini.ReadInteger("Setup", "UpdateGatePort", config.UpdateGatePort);
            if (value >= host.UpdateGatePortMin && value < host.UpdateGatePortMax)
                config.UpdateGatePort = unchecked((ushort)value);

            config.Password = ini.ReadString("Setup", "Password", host.PasswordText);
            config.ResourcesDir = ini.ReadString("Setup", "ResourcesDir", host.ResourcesDirectoryText);
            config.ShowLogLevel = ini.ReadInteger("Setup", "ShowLogLevel", config.ShowLogLevel);

            value = ini.ReadInteger("Setup", "ClientSendBlockSize", host.ClientSendBlockSize);
            if (value >= host.ClientSendBlockSizeMin && value < host.ClientSendBlockSizeMax)
                host.ClientSendBlockSize = value;

            value = ini.ReadInteger("Setup", "MaxPreAllocatedMemoryCount", host.MaxPreAllocatedMemoryCount);
            if (value >= host.PreAllocatedCountMin && value < host.PreAllocatedCountMax)
                host.MaxPreAllocatedMemoryCount = value;

            config.IsLogIPData = ini.ReadBoolean("LogData", "IsLogIPData", config.IsLogIPData);
            config.LogDataIP = ini.ReadString("LogData", "LogDataIP", host.LogDataIpText);
            config.LogDataFileType = unchecked((byte)ini.ReadInteger("LogData", "LogDataFileType", config.LogDataFileType));
            config.LogDataImageType = unchecked((byte)ini.ReadInteger("LogData", "LogDataImageType", config.LogDataImageType));
            config.LogDataIndexType = unchecked((byte)ini.ReadInteger("LogData", "LogDataIndexType", config.LogDataIndexType));
            config.LogDataFilterFile = ini.ReadString("LogData", "LogDataFilterFile", host.LogDataFilterFileText);
            config.EnableAllUpdateGateLink = ini.ReadBoolean("LogData", "EnableAllUpdateGateLink", config.EnableAllUpdateGateLink);
            config.HideNoRegUpdateGateLinkLog = ini.ReadBoolean("LogData", "HideNoRegUpdateGateLinkLog", config.HideNoRegUpdateGateLinkLog);
            config.EnableProtectFile = ini.ReadBoolean("LogData", "EnableProtectFile", config.EnableProtectFile);
            config.ProtectFileTriggerAttack = ini.ReadBoolean("LogData", "ProtectFileTriggerAttack", config.ProtectFileTriggerAttack);

            safe.F00 = ini.ReadInteger("Safe", "IPMaxContext", safe.F00);
            safe.F04 = ini.ReadInteger("Safe", "IPCountLimitTime01", safe.F04);
            safe.F08 = ini.ReadInteger("Safe", "IPCountLimit01", safe.F08);
            safe.F0C = ini.ReadInteger("Safe", "IPCountLimitTime02", safe.F0C);
            safe.F10 = ini.ReadInteger("Safe", "IPCountLimit02", safe.F10);
            value = ini.ReadInteger("Safe", "BlockMethod", safe.F14);
            if (value >= 0 && value <= 2)
                safe.F14 = unchecked((byte)value);
            safe.F15 = ini.ReadBoolean("Safe", "IsCheckClient", safe.F15 != 0) ? (byte)1 : (byte)0;
            safe.F16 = unchecked((byte)ini.ReadInteger("Safe", "CheckClientFailMode", safe.F16));

            host.UpdateGateList.Clear();
            for (int index = 1; index <= 1024; index++)
            {
                string gate = ini.ReadString("UpdateGateList", index.ToString(System.Globalization.CultureInfo.InvariantCulture), string.Empty).Trim();
                if (gate.Length == 0)
                    break;
                host.UpdateGateList.Add(gate);
            }
        }
        finally
        {
            ini.Dispose();
        }
    }

    private static string IncludeTrailingBackslash(string path) =>
        path.EndsWith('\\') || path.EndsWith('/') ? path : path + "\\";
}
