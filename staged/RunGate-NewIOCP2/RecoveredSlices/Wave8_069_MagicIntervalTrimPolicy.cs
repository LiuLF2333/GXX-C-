namespace GameOfGeeM2.CSharp.RunGate;

/// <summary>
/// Delphi SysUtils.Trim behavior used by TMagicIntervalList.LoadFromFile.
/// The RTL removes only UTF-16 code units at or below U+0020; Unicode
/// whitespace such as NBSP remains part of the INI key/value.
/// </summary>
public static class Wave8_069_MagicIntervalTrimPolicy
{
    public static string TrimDelphi(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020')
            start++;
        while (end >= start && value[end] <= '\u0020')
            end--;

        return start == 0 && end == value.Length - 1
            ? value
            : value.Substring(start, end - start + 1);
    }
}
