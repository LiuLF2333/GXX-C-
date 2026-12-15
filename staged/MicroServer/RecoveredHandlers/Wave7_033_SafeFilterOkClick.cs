namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Managed projection of the fields written by TFrmSafeFilter.btnOKClick.</summary>
public sealed class SafeFilterSettings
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

public interface ISafeFilterIni : IDisposable
{
    void WriteInteger(string section, string key, int value);
    void WriteBool(string section, string key, bool value);
}

/// <summary>Only the controls and VCL operations touched by btnOKClick.</summary>
public interface ISafeFilterSettingsHost
{
    SafeFilterSettings Settings { get; }
    string AppPath { get; }
    bool DisconnectChecked { get; }
    bool AddTempListChecked { get; }
    int IpMaxContext { get; }
    int IpCountLimitTime01 { get; }
    int IpCountLimit01 { get; }
    int IpCountLimitTime02 { get; }
    int IpCountLimit02 { get; }
    bool CheckClientChecked { get; }
    int CheckClientFailModeIndex { get; }
    ISafeFilterIni CreateIni(string fileName);
    void Close();
}

/// <summary>
/// Exact behavioral slice of TFrmSafeFilter.btnOKClick from the recovered Delphi handler.
/// Persistence and VCL controls are explicit host operations so their order and failures
/// remain observable. There is intentionally no finally: the Delphi handler frees the INI
/// object and closes the form only after all prior writes succeed.
/// </summary>
public static class Wave7_033_SafeFilterOkClick
{
    public static void Execute(ISafeFilterSettingsHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        SafeFilterSettings settings = host.Settings;

        // Radio priority is Disconnect, then AddTempList, with Block as the fallback.
        if (host.DisconnectChecked)
            settings.F14 = 0;
        else if (host.AddTempListChecked)
            settings.F14 = 1;
        else
            settings.F14 = 2;

        settings.F00 = host.IpMaxContext;
        settings.F04 = host.IpCountLimitTime01;
        settings.F08 = host.IpCountLimit01;
        settings.F0C = host.IpCountLimitTime02;
        settings.F10 = host.IpCountLimit02;
        settings.F15 = host.CheckClientChecked ? (byte)1 : (byte)0;
        settings.F16 = unchecked((byte)host.CheckClientFailModeIndex);

        string iniName = string.Concat(host.AppPath, "UpdateServer.ini");
        ISafeFilterIni ini = host.CreateIni(iniName);
        ini.WriteInteger("Safe", "IPMaxContext", settings.F00);
        ini.WriteInteger("Safe", "IPCountLimitTime01", settings.F04);
        ini.WriteInteger("Safe", "IPCountLimit01", settings.F08);
        ini.WriteInteger("Safe", "IPCountLimitTime02", settings.F0C);
        ini.WriteInteger("Safe", "IPCountLimit02", settings.F10);
        ini.WriteInteger("Safe", "BlockMethod", settings.F14);
        ini.WriteBool("Safe", "IsCheckClient", settings.F15 != 0);
        ini.WriteInteger("Safe", "CheckClientFailMode", settings.F16);
        ini.Dispose();
        host.Close();
    }
}
