namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Exact binary-search index semantics from M2Engine/MagicIntervalUtils.pas.
/// When duplicates are disabled, Delphi stops on the first midpoint match;
/// when enabled, it keeps moving left and returns the first duplicate.
/// </summary>
public static class Wave9_010_MagicIntervalSearchPolicy
{
    public static bool Search(ReadOnlySpan<ushort> sortedMagicIds, ushort magicId,
        bool duplicates, out int index)
    {
        int low = 0;
        int high = sortedMagicIds.Length - 1;
        bool found = false;

        while (low <= high)
        {
            int middle = (low + high) >> 1;
            int comparison = sortedMagicIds[middle] - magicId;
            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
                if (comparison == 0)
                {
                    found = true;
                    if (!duplicates)
                        low = middle;
                }
            }
        }

        index = low;
        return found;
    }
}
