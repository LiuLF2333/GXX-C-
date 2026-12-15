using System.Globalization;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Host adapters for controls, globals, modal errors, focus, and page control.</summary>
public interface IGameCenterLoginServerWizardHost
{
    string LoginServerGatePortText { get; }
    string LoginServerServerPortText { get; }
    string LoginServerControlPortText { get; }
    int LoginServerGatePort { get; set; }
    int LoginServerServerPort { get; set; }
    int LoginServerControlPort { get; set; }
    int SetupPageIndex { get; set; }
    void ShowPortError(string message, string caption);
    void FocusLoginServerGatePort();
    void FocusLoginServerServerPort();
    void FocusLoginServerControlPort();
}

/// <summary>Validated transition for GMain.ButtonNext5Click.</summary>
public static class GameCenterLoginServerWizardStep
{
    public const int NextPageIndex = 5;
    public const string InvalidGatePortMessage = "网关端口设置错误！！！";
    public const string InvalidCommunicationPortMessage = "通讯端口设置错误！！！";
    public const string ErrorCaption = "错误信息";

    /// <summary>
    /// Mirrors the source sequence: parse all three trimmed edits first, validate
    /// gate, server, then control port (showing the corresponding error and focusing
    /// that edit); only after all checks pass assign the three globals in declaration
    /// order and navigate to PageControl3 index 5.
    /// </summary>
    public static bool ButtonNext5Click(IGameCenterLoginServerWizardHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        int gatePort = ParseDelphiStrToInt32((host.LoginServerGatePortText ?? string.Empty).Trim(), -1);
        int serverPort = ParseDelphiStrToInt32((host.LoginServerServerPortText ?? string.Empty).Trim(), -1);
        int controlPort = ParseDelphiStrToInt32((host.LoginServerControlPortText ?? string.Empty).Trim(), -1);

        if (!IsValidPort(gatePort))
        {
            host.ShowPortError(InvalidGatePortMessage, ErrorCaption);
            host.FocusLoginServerGatePort();
            return false;
        }

        if (!IsValidPort(serverPort))
        {
            host.ShowPortError(InvalidCommunicationPortMessage, ErrorCaption);
            host.FocusLoginServerServerPort();
            return false;
        }

        if (!IsValidPort(controlPort))
        {
            host.ShowPortError(InvalidCommunicationPortMessage, ErrorCaption);
            host.FocusLoginServerControlPort();
            return false;
        }

        host.LoginServerGatePort = gatePort;
        host.LoginServerServerPort = serverPort;
        host.LoginServerControlPort = controlPort;
        host.SetupPageIndex = NextPageIndex;
        return true;
    }

    /// <summary>Matches HUtil32.Str_ToInt after the event's Trim call.</summary>
    public static int ParseDelphiStrToInt32(string value, int defaultValue)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0 || !IsAsciiDigit(value[0]) && value[0] is not ('+' or '-'))
            return defaultValue;
        if (!long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long parsed))
            return defaultValue;
        return unchecked((int)parsed); // Delphi LongInt narrowing with range checks disabled.
    }

    private static bool IsValidPort(int value) => value is >= 0 and <= 65535;
    private static bool IsAsciiDigit(char value) => value is >= '0' and <= '9';
}
