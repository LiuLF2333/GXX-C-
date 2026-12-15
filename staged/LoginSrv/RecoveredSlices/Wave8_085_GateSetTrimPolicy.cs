namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Delphi SysUtils.Trim behavior used by the GateSet dialog.</summary>
public static class GateSetTrimPolicy
{
    public static string Trim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int first = 0;
        int last = value.Length - 1;
        while (first <= last && value[first] <= '\u0020') first++;
        while (last >= first && value[last] <= '\u0020') last--;
        return value.Substring(first, last - first + 1);
    }
}
