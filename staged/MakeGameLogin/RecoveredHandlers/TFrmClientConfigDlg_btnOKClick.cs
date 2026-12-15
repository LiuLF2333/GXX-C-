// Focused behavior slice translated from
// MakeGameLogin/ports/ClientConfigDlg/TFrmClientConfigDlg.btnOKClick.pas.
// Delphi's form/global state and TIniFile are explicit host boundaries here.

using System.Globalization;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

public interface IClientConfigDlgIniFile : IDisposable
{
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
}

/// <summary>Host view of the exact state and side effects referenced by btnOKClick.</summary>
public interface IClientConfigDlgBtnOkHost
{
    string ExecutableName { get; }
    bool[] ClientConfig { get; }
    bool[] ClientConfigEx { get; }
    int[] HumManuallyCustomHits { get; }

    IClientConfigDlgIniFile CreateIniFile(string fileName);
    int ModalResult { set; }
}

/// <summary>
/// Executes the recovered OK-click handler. It deliberately writes every fixed
/// legacy key without validation or exception swallowing, disposes the INI file,
/// then assigns Delphi mrOk (1), in that order.
/// </summary>
public static class TFrmClientConfigDlgBtnOkClick
{
    public const int MrOk = 1;
    public const int ClientConfigCount = 96;
    public const int ClientConfigExCount = 1;
    public const int ManualHitCount = 5;
    public const string SetupSection = "Setup";

    public static void Execute(IClientConfigDlgBtnOkHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        string iniPath = GetExecutableDirectory(host.ExecutableName) + "Config.ini";
        var ini = host.CreateIniFile(iniPath);
        try
        {
            for (int i = 0; i <= 95; i++)
                ini.WriteBool(SetupSection, "Checked" + i.ToString(CultureInfo.InvariantCulture), host.ClientConfig[i]);

            for (int i = 0; i <= 0; i++)
                ini.WriteBool(SetupSection, "CheckedEx" + i.ToString(CultureInfo.InvariantCulture), host.ClientConfigEx[i]);

            for (int i = 0; i <= 4; i++)
                ini.WriteInteger(SetupSection, "HumManuallyCustomHits" + i.ToString(CultureInfo.InvariantCulture), host.HumManuallyCustomHits[i]);
        }
        finally
        {
            ini.Dispose();
        }

        host.ModalResult = MrOk;
    }

    /// <summary>Delphi ExtractFilePath-style prefix, retaining the final separator.</summary>
    public static string GetExecutableDirectory(string executableName)
    {
        ArgumentNullException.ThrowIfNull(executableName);
        int separator = Math.Max(executableName.LastIndexOf('\\'), executableName.LastIndexOf('/'));
        if (separator >= 0)
            return executableName[..(separator + 1)];

        // ExtractFilePath also retains a drive designator when there is no directory.
        if (executableName.Length >= 2 && executableName[1] == ':')
            return executableName[..2];

        return string.Empty;
    }
}
