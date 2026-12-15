namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Exact binary-search boundary policy from ItemRules.pas. The Delphi implementation
/// uses a subtracting Compare method and returns the middle matching slot rather than
/// continuing left to the first duplicate.
/// </summary>
public static class ItemRulesSearchPolicy
{
    /// <summary>Delphi Compare(Key1, Key2): a 32-bit subtracting comparison.</summary>
    public static int Compare(int key1, int key2) => unchecked(key1 - key2);

    /// <summary>
    /// Searches an ascending item-index list and returns the source insertion index.
    /// Duplicate matches intentionally return the first midpoint selected by the loop.
    /// </summary>
    public static bool Search(IReadOnlyList<int> sortedItemIndices, int itemIndex, out int index)
    {
        ArgumentNullException.ThrowIfNull(sortedItemIndices);
        bool found = false;
        int low = 0;
        int high = sortedItemIndices.Count - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int comparison = Compare(sortedItemIndices[middle], itemIndex);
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
                    low = middle;
                }
            }
        }

        index = low;
        return found;
    }
}
