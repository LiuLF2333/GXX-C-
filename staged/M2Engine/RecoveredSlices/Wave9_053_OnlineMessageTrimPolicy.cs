namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Delphi SysUtils.Trim semantics used by the OnlineMsg text handlers.</summary>
public static class Wave9_053_OnlineMessageTrimPolicy
{
    /// <summary>Removes only leading and trailing UTF-16 code units through U+0020.</summary>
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

    public static bool HasContent(string? value) => Trim(value).Length != 0;
}
