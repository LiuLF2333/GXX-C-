namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Grid coordinate mapping from HumanInfo.pas string-grid edit notifications.</summary>
public static class HumanInfoVariableEditPolicy
{
    public const int ChangedVariableCount = 500;

    /// <summary>
    /// Delphi's handler accepts only value column 1 and maps grid row ARow to
    /// zero-based variable index ARow - 1. Header row 0 and rows beyond the
    /// 500-element flag array do not mark anything dirty.
    /// </summary>
    public static bool TryGetChangedIndex(int column, int row, out int index)
    {
        index = row - 1;
        if (column != 1 || index < 0 || index >= ChangedVariableCount)
        {
            index = -1;
            return false;
        }
        return true;
    }
}
