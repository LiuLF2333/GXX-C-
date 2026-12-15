namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.RecoveredSlices;

/// <summary>
/// Reproduces SysUtils.Trim as used when TFrmLogin commits the selected client
/// path. Delphi removes only UTF-16 code units U+0000 through U+0020.
/// </summary>
public static class Wave9_019_LoginDlgPathTrimPolicy
{
    public static string Trim(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }
}
