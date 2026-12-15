namespace GameOfGeeM2.CSharp.LogDataServer.RecoveredSlices;

/// <summary>Port of TSearchManager.GetActionChecked from FileSearchPool.pas.</summary>
public static class SearchActionPolicy
{
    /// <summary>
    /// Log action values currently use only the low Word. Delphi checks both
    /// bytes of that Word against the 256-entry SearchActions array.
    /// </summary>
    public static bool IsActionChecked(uint action, IReadOnlyList<bool> searchActions)
    {
        ArgumentNullException.ThrowIfNull(searchActions);
        if (searchActions.Count < 256)
            throw new ArgumentException("SearchActions must contain 256 entries.", nameof(searchActions));

        ushort word = unchecked((ushort)action);
        byte low = unchecked((byte)word);
        byte high = unchecked((byte)(word >> 8));
        return searchActions[low] || searchActions[high];
    }
}
