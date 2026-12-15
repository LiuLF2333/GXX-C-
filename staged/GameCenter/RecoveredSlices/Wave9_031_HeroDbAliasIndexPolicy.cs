using System.Globalization;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>
/// Models unsorted, case-insensitive Delphi TStringList.IndexOf as used by
/// THeroDB. The comparison follows the supplied Delphi locale and returns the
/// first matching entry, unlike StringComparison.OrdinalIgnoreCase.
/// </summary>
public static class Wave9_031_HeroDbAliasIndexPolicy
{
    public static int IndexOf<T>(
        IReadOnlyList<T> values,
        string value,
        Func<T, string> valueSelector,
        CompareInfo compareInfo)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(valueSelector);
        ArgumentNullException.ThrowIfNull(compareInfo);

        for (int index = 0; index < values.Count; index++)
        {
            if (compareInfo.Compare(valueSelector(values[index]), value, CompareOptions.IgnoreCase) == 0)
                return index;
        }

        return -1;
    }

    public static int IndexOf(IReadOnlyList<string> values, string value, CompareInfo compareInfo)
    {
        return IndexOf(values, value, static item => item, compareInfo);
    }
}
