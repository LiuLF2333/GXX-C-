using System.Globalization;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The INI operations used by the recovered TFrmClientSetting OK handler.</summary>
public interface IClientSettingBtnOkIniFile : IDisposable
{
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
    void WriteString(string section, string key, string value);
}

/// <summary>
/// Exact form/global state boundary for MakeGameLogin/ports/uFrmClientSetting/
/// TFrmClientSetting.btnOKClick.pas. Implementations should connect the two list
/// text setters to the same shared TStringList instances created by Main.
/// </summary>
public interface IClientSettingBtnOkHost
{
    string ExecutableName { get; }

    bool WindowBiMaximize { get; }
    bool ShowHealthNotice { get; }
    bool Show1024 { get; }
    bool ShowOpenDoor { get; }
    bool ShowVersion { get; }
    bool ShowLoadResProgress { get; }
    bool ShowProgressOnRun { get; }
    bool ChangeSrceenBitCount { get; }
    int MaxClientCount { get; }
    bool WaitStart { get; }
    bool EnableCtrlZ { get; }
    bool PlayOldVerSound { get; }
    int UpdateThreadCount { get; }
    int UpdateQueueCount { get; }

    IReadOnlyList<string> ProtectItemLines { get; }
    IReadOnlyList<string> BossLines { get; }
    string ProtectItemsText { get; }
    string BossListText { get; }

    IClientSettingBtnOkIniFile CreateIniFile(string fileName);

    void SetWindowBiMaximize(bool value);
    void SetShowHealthNotice(bool value);
    void SetShow1024(bool value);
    void SetShowOpenDoor(bool value);
    void SetShowVersion(bool value);
    void SetShowLoadResProgress(bool value);
    void SetShowProgressOnRun(bool value);
    void SetChangeSrceenBitCount(bool value);
    void SetMaxClientCount(int value);
    void SetWaitStart(bool value);
    void SetEnableCtrlZ(bool value);
    void SetPlayOldVerSound(bool value);
    void SetUpdateThreadCount(int value);
    void SetUpdateQueueCount(int value);
    void SetGJUseItemsListText(string text);
    void SetBossListText(string text);
    void SetModalResult(int value);
}

/// <summary>
/// Recovered OK-click handler. It copies form values to shared globals before opening
/// Config.ini, writes all legacy keys and both indexed lists in source order, updates the
/// shared list objects while the INI remains open, disposes it, and only then sets mrOk.
/// Exceptions propagate; the INI is disposed if any operation inside its try block fails.
/// </summary>
public static class TFrmClientSettingBtnOkClick
{
    public const string SetupSection = "Setup";
    public const string ProtectItemsSection = "GJUseItems";
    public const string BossListSection = "BossList";
    public const string MultiClientCountKey = "多开数量";
    public const int MrOk = 1;

    public static void Execute(IClientSettingBtnOkHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // Interface-global assignments precede INI creation in the Delphi body.
        host.SetWindowBiMaximize(host.WindowBiMaximize);
        host.SetShowHealthNotice(host.ShowHealthNotice);
        host.SetShow1024(host.Show1024);
        host.SetShowOpenDoor(host.ShowOpenDoor);
        host.SetShowVersion(host.ShowVersion);
        host.SetShowLoadResProgress(host.ShowLoadResProgress);
        host.SetShowProgressOnRun(host.ShowProgressOnRun);
        host.SetChangeSrceenBitCount(host.ChangeSrceenBitCount);
        host.SetMaxClientCount(host.MaxClientCount);
        host.SetWaitStart(host.WaitStart);
        host.SetEnableCtrlZ(host.EnableCtrlZ);
        host.SetPlayOldVerSound(host.PlayOldVerSound);
        host.SetUpdateThreadCount(host.UpdateThreadCount);
        host.SetUpdateQueueCount(host.UpdateQueueCount);

        string iniPath = GetExecutableDirectory(host.ExecutableName) + "Config.ini";
        IClientSettingBtnOkIniFile ini = host.CreateIniFile(iniPath);
        try
        {
            ini.WriteBool(SetupSection, "WindowBiMaximize", host.WindowBiMaximize);
            ini.WriteBool(SetupSection, "ShowHealthNotice", host.ShowHealthNotice);
            ini.WriteBool(SetupSection, "Show1024", host.Show1024);
            ini.WriteBool(SetupSection, "ShowOpenDoor", host.ShowOpenDoor);
            ini.WriteBool(SetupSection, "ShowVersion", host.ShowVersion);
            ini.WriteBool(SetupSection, "ShowLoadResProgress", host.ShowLoadResProgress);
            ini.WriteBool(SetupSection, "ShowProgressOnRun", host.ShowProgressOnRun);
            ini.WriteBool(SetupSection, "ChangeSrceenBitCount", host.ChangeSrceenBitCount);
            ini.WriteInteger(SetupSection, MultiClientCountKey, host.MaxClientCount);
            ini.WriteBool(SetupSection, "WaitStart", host.WaitStart);
            ini.WriteBool(SetupSection, "EnableCtrlZ", host.EnableCtrlZ);
            ini.WriteBool(SetupSection, "PlayOldVerSound", host.PlayOldVerSound);
            ini.WriteInteger(SetupSection, "UpdateThreadCount", host.UpdateThreadCount);
            ini.WriteInteger(SetupSection, "UpdateQueueCount", host.UpdateQueueCount);

            WriteLines(ini, ProtectItemsSection, host.ProtectItemLines);
            WriteLines(ini, BossListSection, host.BossLines);

            host.SetGJUseItemsListText(host.ProtectItemsText);
            host.SetBossListText(host.BossListText);
        }
        finally
        {
            ini.Dispose();
        }

        host.SetModalResult(MrOk);
    }

    /// <summary>Delphi ExtractFilePath-style prefix, including the final separator.</summary>
    public static string GetExecutableDirectory(string executableName)
    {
        ArgumentNullException.ThrowIfNull(executableName);
        int separator = Math.Max(executableName.LastIndexOf('\\'), executableName.LastIndexOf('/'));
        if (separator >= 0)
            return executableName[..(separator + 1)];

        if (executableName.Length >= 2 && executableName[1] == ':')
            return executableName[..2];

        return string.Empty;
    }

    private static void WriteLines(IClientSettingBtnOkIniFile ini, string section, IReadOnlyList<string> lines)
    {
        ini.WriteInteger(section, "Count", lines.Count);
        for (int i = 0; i < lines.Count; i++)
            ini.WriteString(section, "Item" + i.ToString(CultureInfo.InvariantCulture), lines[i]);
    }
}
