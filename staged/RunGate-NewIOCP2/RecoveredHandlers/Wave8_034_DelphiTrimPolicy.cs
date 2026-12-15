namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Reproduces the Delphi SysUtils.Trim boundary rule used by
/// TFrmAddProcessBlack.btnOKClick: remove leading/trailing UTF-16 code units
/// whose values are at most U+0020, while preserving wider Unicode whitespace.
/// </summary>
public static class Wave8_034_DelphiTrimPolicy
{
    public static string Trim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }
}
