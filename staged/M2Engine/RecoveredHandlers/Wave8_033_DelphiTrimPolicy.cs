namespace GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

/// <summary>Delphi SysUtils.Trim semantics: remove only leading/trailing UTF-16 code units <= U+0020.</summary>
public static class Wave8_033_DelphiTrimPolicy
{
    public static string Trim(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020') start++;
        while (end >= start && value[end] <= '\u0020') end--;
        return value.Substring(start, end - start + 1);
    }
}
