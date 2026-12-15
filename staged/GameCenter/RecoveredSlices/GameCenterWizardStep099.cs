using System.Globalization;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Controls, globals, validation dialog, focus, and page state for GMain.ButtonNext6Click.</summary>
public interface IDbServerWizardStepHost
{
    string DbServerGatePortText { get; }
    string DbServerServerPortText { get; }
    int DbServerGatePort { get; set; }
    int DbServerServerPort { get; set; }
    int SetupPageIndex { get; set; }
    void ShowPortError(string message, string caption);
    void FocusDbServerGatePort();
    void FocusDbServerServerPort();
}

/// <summary>Port of the validated DBServer page transition in TfrmMain.ButtonNext6Click.</summary>
public static class GameCenterWizardStep099
{
    public const int NextPageIndex = 6;
    public const string InvalidGatePortMessage = "网关端口设置错误！！！";
    public const string InvalidCommunicationPortMessage = "通讯端口设置错误！！！";
    public const string ErrorCaption = "错误信息";

    /// <summary>
    /// Parses both trimmed fields before validating either one. The source commits neither
    /// global until both values are valid, then writes gate, server, and page in that order.
    /// </summary>
    public static bool ButtonNext6Click(IDbServerWizardStepHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        int gatePort = ParseDelphiStrToInt32((host.DbServerGatePortText ?? string.Empty).Trim(), -1);
        int serverPort = ParseDelphiStrToInt32((host.DbServerServerPortText ?? string.Empty).Trim(), -1);

        if (!IsValidPort(gatePort))
        {
            host.ShowPortError(InvalidGatePortMessage, ErrorCaption);
            host.FocusDbServerGatePort();
            return false;
        }

        if (!IsValidPort(serverPort))
        {
            host.ShowPortError(InvalidCommunicationPortMessage, ErrorCaption);
            host.FocusDbServerServerPort();
            return false;
        }

        host.DbServerGatePort = gatePort;
        host.DbServerServerPort = serverPort;
        host.SetupPageIndex = NextPageIndex;
        return true;
    }

    /// <summary>Matches the sibling wizard pages' HUtil32.Str_ToInt compatibility behavior.</summary>
    public static int ParseDelphiStrToInt32(string value, int defaultValue)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0 || !IsAsciiDigit(value[0]) && value[0] is not ('+' or '-'))
            return defaultValue;
        if (!long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long parsed))
            return defaultValue;
        return unchecked((int)parsed);
    }

    private static bool IsValidPort(int value) => value is >= 0 and <= 65535;
    private static bool IsAsciiDigit(char value) => value is >= '0' and <= '9';
}
