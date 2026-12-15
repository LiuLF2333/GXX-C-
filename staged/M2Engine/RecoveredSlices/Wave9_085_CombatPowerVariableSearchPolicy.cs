using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Mirrors TCombatPowerVarMgr.DoSearch's complete binary-search loop. In
/// particular, a successful comparison still moves the high bound left, so
/// Index is the first matching slot rather than the first midpoint hit.
/// </summary>
public static class Wave9_085_CombatPowerVariableSearchPolicy
{
    public static bool Search(
        IReadOnlyList<string> sortedNames,
        string name,
        out int index,
        StringComparer? comparer = null)
    {
        ArgumentNullException.ThrowIfNull(sortedNames);
        ArgumentNullException.ThrowIfNull(name);

        comparer ??= StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);
        bool found = false;
        int low = 0;
        int high = sortedNames.Count - 1;
        while (low <= high)
        {
            int middle = (low + high) >> 1;
            int comparison = comparer.Compare(sortedNames[middle], name);
            if (comparison < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
                if (comparison == 0)
                    found = true;
            }
        }

        index = low;
        return found;
    }
}
