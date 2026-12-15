namespace GameOfGeeM2.CSharp.DBServer.RecoveredHandlers;

/// <summary>Matches Delphi SysUtils.Trim for entries read from PlugList.txt.</summary>
public static class PluginEntryTrimPolicy
{
    public static string TrimLikeDelphi(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        int first = 0;
        int last = value.Length - 1;
        while (first <= last && value[first] <= '\u0020') first++;
        while (last >= first && value[last] <= '\u0020') last--;
        return value.Substring(first, last - first + 1);
    }
}
