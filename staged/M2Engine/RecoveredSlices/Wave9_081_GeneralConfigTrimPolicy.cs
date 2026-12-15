namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Matches SysUtils.Trim at the GeneralConfig save handlers: Delphi removes
/// only UTF-16 code units U+0000 through U+0020, preserving wider Unicode
/// whitespace such as NBSP and EM SPACE.
/// </summary>
public static class Wave9_081_GeneralConfigTrimPolicy
{
    public static string Trim(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return start == 0 && end == value.Length ? value : value.Substring(start, end - start);
    }
}
