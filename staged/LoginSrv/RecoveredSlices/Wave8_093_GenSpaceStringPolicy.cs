namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Preserves LSShare.GenSpaceString's Delphi string-length behavior.</summary>
public static class Wave8_093_GenSpaceStringPolicy
{
    public static string Format(string value, int minimumWidth)
    {
        ArgumentNullException.ThrowIfNull(value);
        int paddingCount = Math.Max(0, minimumWidth - value.Length) + 1;
        return value + new string(' ', paddingCount);
    }
}
