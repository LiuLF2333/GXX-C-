using System.Globalization;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Adapter for the controls and globals used by GMain.ButtonNext2Click.</summary>
public interface ILoginGatePortWizardHost
{
    string LoginGatePortText { get; }
    int LoginGatePort { get; set; }
    int SetupPageIndex { get; set; }
    void ShowPortError(string message, string caption);
    void FocusLoginGatePort();
}

/// <summary>One complete validated page transition recovered from GameCenter/GMain.pas.</summary>
public static class GameCenterWizardTransition
{
    public const int LoginGatePageIndex = 2;
    public const string InvalidPortMessage = "网关端口设置错误！！！";
    public const string ErrorCaption = "错误信息";

    /// <summary>
    /// Port of TfrmMain.ButtonNext2Click: parse EditLoginGate_GatePort via Trim + Str_ToInt
    /// with -1 fallback; reject values outside 0..65535; on error show message then focus the
    /// edit and leave config/page unchanged; on success assign global port before selecting page 2.
    /// </summary>
    public static bool ButtonNext2Click(ILoginGatePortWizardHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        string trimmed = (host.LoginGatePortText ?? string.Empty).Trim();
        int port = ParseDelphiStrToInt32(trimmed, -1);
        if (port is < 0 or > 65535)
        {
            host.ShowPortError(InvalidPortMessage, ErrorCaption);
            host.FocusLoginGatePort();
            return false;
        }

        host.LoginGatePort = port;
        host.SetupPageIndex = LoginGatePageIndex;
        return true;
    }

    /// <summary>
    /// Reproduces HUtil32.Str_ToInt after the caller's Trim: it accepts only a leading
    /// ASCII digit or sign, parses a signed Int64, then assigns into a Delphi LongInt.
    /// Under the source project's unchecked integer setting, that final assignment keeps
    /// the low 32 bits. Malformed input and Int64 overflow return the supplied default.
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
