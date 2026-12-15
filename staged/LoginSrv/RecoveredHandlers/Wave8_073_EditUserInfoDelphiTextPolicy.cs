namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Text rules used by TFrmUserInfoEdit's SysUtils.Trim calls.</summary>
public static class Wave8_073_EditUserInfoDelphiTextPolicy
{
    /// <summary>Removes edge UTF-16 code units at or below U+0020, as Delphi SysUtils.Trim does.</summary>
    public static string Trim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var start = 0;
        var end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    /// <summary>Returns true when Delphi's trimmed account name passes Button1Click's boundary.</summary>
    public static bool IsAccountNameAccepted(string value, bool accountNameEnabled, int minimumLength = 4)
    {
        ArgumentNullException.ThrowIfNull(value);
        return !accountNameEnabled || Trim(value).Length > minimumLength;
    }

    /// <summary>Copies a Delphi-trimmed edit value into the account record after modal acceptance.</summary>
    public static string CommitEditValue(string value)
    {
        return Trim(value);
    }
}
