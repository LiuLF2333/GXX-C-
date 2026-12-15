namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Host surface for UserShopDB_Old.pas TQuickNameList lookup helpers.</summary>
public interface ILegacyQuickNameLookupList
{
    int Count { get; }
    string GetString(int index);
    object? GetObject(int index);
    int CompareStr(string left, string right);
}

/// <summary>
/// Ports TQuickNameList.GetIndex and GetChrList. The source assumes a sorted
/// TStringList, uses CompareStr (case-sensitive under the active locale), and
/// checks both remaining boundary entries when the search interval is two.
/// </summary>
public static class QuickNameListLookupPolicy
{
    public static int GetIndex(ILegacyQuickNameLookupList list, string name)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(name);
        return Find(list, name, out _);
    }

    public static int GetChrList(
        ILegacyQuickNameLookupList list,
        string name,
        ref object? resultList)
    {
        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(name);
        int index = Find(list, name, out bool found);
        if (found)
            resultList = list.GetObject(index);
        return index;
    }

    private static int Find(ILegacyQuickNameLookupList list, string name, out bool found)
    {
        found = false;
        if (list.Count == 0) return -1;
        if (list.Count == 1)
        {
            if (list.CompareStr(name, list.GetString(0)) == 0)
            {
                found = true;
                return 0;
            }
            return -1;
        }

        int low = 0;
        int high = list.Count - 1;
        int middle = (high - low) / 2 + low;
        int result = -1;
        while (true)
        {
            if (high - low == 1)
            {
                if (list.CompareStr(name, list.GetString(high)) == 0)
                    result = high;
                if (list.CompareStr(name, list.GetString(low)) == 0)
                    result = low;
                break;
            }

            int comparison = list.CompareStr(name, list.GetString(middle));
            if (comparison > 0)
            {
                low = middle;
                middle = (high - low) / 2 + low;
                continue;
            }
            if (comparison < 0)
            {
                high = middle;
                middle = (high - low) / 2 + low;
                continue;
            }
            result = middle;
            break;
        }

        found = result >= 0;
        return result;
    }
}
