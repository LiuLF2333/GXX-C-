namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Delphi TFrmStorageItemsView.btnSearchClick list matching semantics.</summary>
public static class Wave9_025_StorageUserSearchPolicy
{
    /// <summary>Matches Delphi SysUtils.SameText's locale-independent ASCII case fold.</summary>
    public static bool SameText(string left, string right) =>
        Wave9_083_GroupItemNameComparisonPolicy.NamesEqual(left, right);

    /// <summary>
    /// Returns the first exact SameText match. Delphi SysUtils.SameText uses ordinal
    /// ASCII-only folding; it does not perform partial matching or trim either value.
    /// </summary>
    public static int FindFirst(IReadOnlyList<string> userNames, string searchText)
    {
        ArgumentNullException.ThrowIfNull(userNames);
        ArgumentNullException.ThrowIfNull(searchText);

        if (searchText.Length == 0)
            return -1;

        for (int i = 0; i < userNames.Count; i++)
        {
            if (SameText(userNames[i], searchText))
                return i;
        }

        return -1;
    }
}
