using System.Globalization;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Controls and global state read or written by GMain.ButtonNext3Click.</summary>
public interface ISelectGateWizardHost
{
    string SelectGatePortText { get; }
    string SelectGatePort1Text { get; }
    int SelectGatePort { get; set; }
    int SelectGatePort1 { get; set; }
    int SetupPageIndex { get; set; }
    void ShowPortError(string message, string caption);
    void FocusSelectGatePort();
    void FocusSelectGatePort1();
}

/// <summary>Exact validated transition for GMain.ButtonNext3Click.</summary>
public static class GameCenterSelectGateWizardValidation
{
    public const int NextPageIndex = 3;
    public const string InvalidPortMessage = "网关端口设置错误！！！";
    public const string ErrorCaption = "错误信息";

    /// <summary>
    /// The source validates the main port, commits it immediately, then validates and
    /// commits the secondary port. Therefore a bad secondary port leaves the main port
    /// updated while page navigation and the second global assignment do not occur.
    /// Dialog, focus, assignment, and page changes are performed in source order.
    /// </summary>
    public static bool ButtonNext3Click(ISelectGateWizardHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        int port = ParseDelphiStrToInt32((host.SelectGatePortText ?? string.Empty).Trim(), -1);
        if (port is < 0 or > 65535)
        {
            host.ShowPortError(InvalidPortMessage, ErrorCaption);
            host.FocusSelectGatePort();
            return false;
        }
        host.SelectGatePort = port;

        port = ParseDelphiStrToInt32((host.SelectGatePort1Text ?? string.Empty).Trim(), -1);
        if (port is < 0 or > 65535)
        {
            host.ShowPortError(InvalidPortMessage, ErrorCaption);
            host.FocusSelectGatePort1();
            return false;
        }
        host.SelectGatePort1 = port;
        host.SetupPageIndex = NextPageIndex;
        return true;
    }

    /// <summary>
    /// Mirrors HUtil32.Str_ToInt: only an initial ASCII digit/sign is accepted,
    /// StrToInt64 parsing failures use the default, and assignment to Delphi LongInt
    /// preserves the low 32 bits when the project runs with range checking disabled.
    /// </summary>
    public static int ParseDelphiStrToInt32(string value, int defaultValue)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0 || !IsAsciiDigit(value[0]) && value[0] is not ('+' or '-'))
            return defaultValue;
        if (!long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long parsed))
            return defaultValue;
        return unchecked((int)parsed);
    }

    private static bool IsAsciiDigit(char value) => value is >= '0' and <= '9';
}
