namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Delphi SysUtils.Trim removes only leading and trailing UTF-16 code units at or below U+0020.</summary>
public static class Wave8_077_DelphiSysUtilsTrimPolicy
{
    public static string Trim(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        int first = 0;
        int last = value.Length - 1;
        while (first <= last && value[first] <= '\u0020') first++;
        while (last >= first && value[last] <= '\u0020') last--;
        return first == 0 && last == value.Length - 1
            ? value
            : value.Substring(first, last - first + 1);
    }
}
