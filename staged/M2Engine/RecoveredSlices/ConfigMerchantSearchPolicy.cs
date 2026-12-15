namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Exact search-loop behavior from ConfigMerchant.btnSearchClick.</summary>
public static class ConfigMerchantSearchPolicy
{
    /// <summary>
    /// Trims and lowercases the search term, then visits every displayed row in order.
    /// Every match sets the selection and invokes the original list-click behavior;
    /// there is deliberately no early exit, so the final match remains selected.
    /// </summary>
    public static void Search(
        string? searchText,
        IReadOnlyList<string?> displayedRows,
        Action<int> selectIndex,
        Action<int> invokeSelectionClick)
    {
        ArgumentNullException.ThrowIfNull(displayedRows);
        ArgumentNullException.ThrowIfNull(selectIndex);
        ArgumentNullException.ThrowIfNull(invokeSelectionClick);

        string term = (searchText ?? string.Empty).Trim().ToLower();
        if (term.Length == 0)
            return;

        for (int i = 0; i < displayedRows.Count; i++)
        {
            string row = (displayedRows[i] ?? string.Empty).ToLower();
            if (row.Contains(term, StringComparison.Ordinal))
            {
                selectIndex(i);
                invokeSelectionClick(i);
            }
        }
    }
}
