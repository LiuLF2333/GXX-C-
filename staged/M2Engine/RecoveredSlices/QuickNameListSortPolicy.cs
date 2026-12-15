namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>The small TStringList surface used by TQuickNameList.SortString.</summary>
public interface ILegacyQuickNameSortList
{
    int Count { get; }
    string GetString(int index);
    int CompareText(string left, string right);
    void Exchange(int left, int right);
}

/// <summary>
/// Ports UserShopDB_Old.pas TQuickNameList.SortString, including its recursive left
/// partition and iterative right partition. CompareText remains a required host call
/// because Delphi's comparison follows the active Windows locale.
/// </summary>
public static class QuickNameListSortPolicy
{
    public static void SortString(ILegacyQuickNameSortList list, int min, int max)
    {
        ArgumentNullException.ThrowIfNull(list);
        if (list.Count <= 0) return;

        while (true)
        {
            int left = min;
            int right = max;
            string pivot = list.GetString(unchecked(min + max) >> 1);

            while (true)
            {
                while (list.CompareText(list.GetString(left), pivot) < 0)
                    left = unchecked(left + 1);
                while (list.CompareText(list.GetString(right), pivot) > 0)
                    right = unchecked(right - 1);

                if (left <= right)
                {
                    list.Exchange(left, right);
                    left = unchecked(left + 1);
                    right = unchecked(right - 1);
                }

                if (left > right) break;
            }

            if (min < right) SortString(list, min, right);
            min = left;
            if (left >= max) break;
        }
    }
}
