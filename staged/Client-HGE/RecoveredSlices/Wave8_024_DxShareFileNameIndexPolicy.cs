namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.RecoveredSlices;

using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Models the unsorted default TStringList.IndexOf lookup used by
/// DxComponent/Share.pas for g_FileNameList. TStringList defaults to a
/// case-insensitive comparison. The shared filename list uses the same
/// ASCII-only Delphi CompareText behavior as GroupItems.
/// </summary>
public static class DxShareFileNameIndexPolicy
{
    public static int IndexOfDefaultTStringList(IReadOnlyList<string> items, string value)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(value);

        for (int index = 0; index < items.Count; index++)
        {
            if (Wave9_083_GroupItemNameComparisonPolicy.NamesEqual(items[index], value))
                return index;
        }

        return -1;
    }
}
