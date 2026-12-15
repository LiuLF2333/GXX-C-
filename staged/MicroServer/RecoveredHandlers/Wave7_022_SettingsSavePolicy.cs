namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Mutable projection of the globals written by TFrmMain.btnSettingOKClick.</summary>
public sealed class MicroServerSettingsSnapshot
{
    public string ServerAddr { get; set; } = string.Empty;
    public ushort UpdateServerPort { get; set; }
    public ushort UpdateGatePort { get; set; }
    public string Password { get; set; } = string.Empty;
    public string ResourcesDir { get; set; } = string.Empty;
    public int ShowLogLevel { get; set; }
    public bool IsLogIPData { get; set; }
    public string LogDataIP { get; set; } = string.Empty;
    public int F38 { get; set; }
    public byte LogDataFileType { get; set; }
    public byte LogDataImageType { get; set; }
    public byte LogDataIndexType { get; set; }
    public string LogDataFilterFile { get; set; } = string.Empty;
    public bool EnableAllUpdateGateLink { get; set; }
    public bool HideNoRegUpdateGateLinkLog { get; set; }
    public bool EnableProtectFile { get; set; }
    public bool ProtectFileTriggerAttack { get; set; }
}

/// <summary>Required host operations for VCL controls, TIniFile, and globals.</summary>
public interface IMicroServerSettingsSaveHost
{
    MicroServerSettingsSnapshot Config { get; }
    int ClientSendBlockSize { get; set; }
    int MaxPreAllocatedMemoryCount { get; set; }

    string ServerAddressText { get; }
    int UpdateServerPortValue { get; }
    int UpdateGatePortValue { get; }
    string PasswordText { get; }
    string ResourcesDirectoryText { get; }
    int ShowLogLevelPosition { get; }
    int ClientSendBlockSizeValue { get; }
    int PreAllocatedCountValue { get; }
    bool LogIpChecked { get; }
    string LogDataIpText { get; }
    int LogDataFileTypeIndex { get; }
    int LogDataImageTypeIndex { get; }
    int LogDataIndexTypeIndex { get; }
    string LogDataFilterFileText { get; }
    bool EnableAllUpdateGateLinkChecked { get; }
    bool HideNoRegisteredUpdateGateLogChecked { get; }
    bool EnableProtectFileChecked { get; }
    bool ProtectFileTriggerAttackChecked { get; }
    string MirClientPathText { get; }

    int ConvertLogDataAddressToInt32(string pcharAddress);
    int UpdateGateLineCount { get; }
    string GetUpdateGateLine(int index);
    bool IsValidIpv4(string line);
    string ApplicationPath { get; }
    IMicroServerSettingsIni CreateIni(string fileName);
    void ClearUpdateGateGlobalList();
    void AddUpdateGateGlobal(string address);
    string GetUpdateGateGlobalText();
    void SetUpdateGateMemoText(string text);
    void SaveProtectFileList();
    void SetSettingsButtonEnabled(bool enabled);
}

public interface IMicroServerSettingsIni
{
    void WriteString(string section, string key, string value);
    void WriteInteger(string section, string key, int value);
    void WriteBoolean(string section, string key, bool value);
    void EraseSection(string section);
    void Dispose();
}

/// <summary>Source-order port of the recovered btnSettingOKClick handler.</summary>
public static class MicroServerSettingsSavePolicy
{
    public static void Save(IMicroServerSettingsSaveHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        MicroServerSettingsSnapshot config = host.Config;
        ArgumentNullException.ThrowIfNull(config);

        // Keep each control read and global mutation in the exact original order.
        config.ServerAddr = (host.ServerAddressText ?? string.Empty).Trim();
        config.UpdateServerPort = unchecked((ushort)host.UpdateServerPortValue);
        config.UpdateGatePort = unchecked((ushort)host.UpdateGatePortValue);
        config.Password = host.PasswordText ?? string.Empty;
        config.ResourcesDir = host.ResourcesDirectoryText ?? string.Empty;
        config.ShowLogLevel = host.ShowLogLevelPosition;
        host.ClientSendBlockSize = host.ClientSendBlockSizeValue;
        host.MaxPreAllocatedMemoryCount = host.PreAllocatedCountValue;
        config.IsLogIPData = host.LogIpChecked;
        config.LogDataIP = host.LogDataIpText ?? string.Empty;
        config.F38 = host.ConvertLogDataAddressToInt32(config.LogDataIP);
        config.LogDataFileType = unchecked((byte)host.LogDataFileTypeIndex);
        config.LogDataImageType = unchecked((byte)host.LogDataImageTypeIndex);
        config.LogDataIndexType = unchecked((byte)host.LogDataIndexTypeIndex);
        config.LogDataFilterFile = host.LogDataFilterFileText ?? string.Empty;
        config.EnableAllUpdateGateLink = host.EnableAllUpdateGateLinkChecked;
        config.HideNoRegUpdateGateLinkLog = host.HideNoRegisteredUpdateGateLogChecked;
        config.EnableProtectFile = host.EnableProtectFileChecked;
        config.ProtectFileTriggerAttack = host.ProtectFileTriggerAttackChecked;

        string iniName = string.Concat(host.ApplicationPath, "UpdateServer.ini");
        IMicroServerSettingsIni ini = host.CreateIni(iniName);

        ini.WriteString("Setup", "ServerAddr", config.ServerAddr);
        ini.WriteInteger("Setup", "UpdateServerPort", config.UpdateServerPort);
        ini.WriteInteger("Setup", "UpdateGatePort", config.UpdateGatePort);
        ini.WriteString("Setup", "Password", config.Password);
        ini.WriteString("Setup", "ResourcesDir", config.ResourcesDir);
        ini.WriteInteger("Setup", "ShowLogLevel", config.ShowLogLevel);
        ini.WriteInteger("Setup", "ClientSendBlockSize", host.ClientSendBlockSize);
        ini.WriteInteger("Setup", "MaxPreAllocatedMemoryCount", host.MaxPreAllocatedMemoryCount);
        ini.WriteString("Setup", "MirClientPath", host.MirClientPathText ?? string.Empty);

        ini.WriteBoolean("LogData", "IsLogIPData", config.IsLogIPData);
        ini.WriteString("LogData", "LogDataIP", config.LogDataIP);
        ini.WriteInteger("LogData", "LogDataFileType", config.LogDataFileType);
        ini.WriteInteger("LogData", "LogDataImageType", config.LogDataImageType);
        ini.WriteInteger("LogData", "LogDataIndexType", config.LogDataIndexType);
        ini.WriteString("LogData", "LogDataFilterFile", config.LogDataFilterFile);
        ini.WriteBoolean("LogData", "EnableAllUpdateGateLink", config.EnableAllUpdateGateLink);
        ini.WriteBoolean("LogData", "HideNoRegUpdateGateLinkLog", config.HideNoRegUpdateGateLinkLog);
        ini.WriteString("LogData", "LogDataFilterFile", config.LogDataFilterFile);
        ini.WriteBoolean("LogData", "EnableProtectFile", config.EnableProtectFile);
        ini.WriteBoolean("LogData", "ProtectFileTriggerAttack", config.ProtectFileTriggerAttack);

        host.ClearUpdateGateGlobalList();
        ini.EraseSection("UpdateGateList");
        int keyNumber = 1;
        int lastLineIndex = host.UpdateGateLineCount - 1;
        for (int index = 0; index <= lastLineIndex; index++)
        {
            string line = (host.GetUpdateGateLine(index) ?? string.Empty).Trim();
            if (line.Length == 0 || !host.IsValidIpv4(line)) continue;
            host.AddUpdateGateGlobal(line);
            ini.WriteString("UpdateGateList", keyNumber.ToString(System.Globalization.CultureInfo.InvariantCulture), line);
            keyNumber++;
        }

        host.SetUpdateGateMemoText(host.GetUpdateGateGlobalText());
        ini.Dispose();
        host.SaveProtectFileList();
        host.SetSettingsButtonEnabled(false);
    }
}
