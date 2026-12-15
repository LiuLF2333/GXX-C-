namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Delphi SysUtils.SameText compatibility for DxImageButtonEx markup names:
/// ordinal comparison with ASCII-only case folding.
/// </summary>
public static class Wave9_097_DxImageButtonMarkupComparisonPolicy
{
    public static bool SameText(string? left, string? right)
    {
        if (left is null || right is null)
            return left is null && right is null;

        if (left.Length != right.Length)
            return false;

        for (int index = 0; index < left.Length; index++)
        {
            if (FoldAscii(left[index]) != FoldAscii(right[index]))
                return false;
        }

        return true;
    }

    private static char FoldAscii(char value) =>
        value is >= 'a' and <= 'z' ? (char)(value - ('a' - 'A')) : value;
}
