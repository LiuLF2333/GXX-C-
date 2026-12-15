namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Matches Delphi's SysUtils.CompareText ASCII case fold and ordinal comparison.</summary>
public static class Wave9_083_GroupItemNameComparisonPolicy
{
    public static bool NamesEqual(string left, string right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if (left.Length != right.Length)
            return false;

        for (var index = 0; index < left.Length; index++)
        {
            if (FoldAscii(left[index]) != FoldAscii(right[index]))
                return false;
        }

        return true;
    }

    private static char FoldAscii(char value) =>
        value is >= 'a' and <= 'z' ? (char)(value - ('a' - 'A')) : value;
}
