namespace GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

/// <summary>
/// Delphi SysUtils.Trim boundary semantics used by CreateChr.GetInputInfo:
/// remove leading and trailing UTF-16 code units through U+0020 only.
/// </summary>
public static class Wave9_003_CreateChrInputPolicy
{
    public static string Trim(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }
}
