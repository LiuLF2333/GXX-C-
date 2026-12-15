namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// SysUtils.Trim compatibility for ClientModules input fields. Delphi strips
/// only UTF-16 code units at or below U+0020; .NET Trim also strips wider
/// Unicode whitespace such as NBSP and EM SPACE.
/// </summary>
public static class Wave9_033_ClientModulesTextPolicy
{
    public static string TrimDelphi(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }

    public static (string Md5, string FileName) NormalizeAddInput(string? md5, string? fileName) =>
        (TrimDelphi(md5).ToLowerInvariant(), TrimDelphi(fileName));
}
