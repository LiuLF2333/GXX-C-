namespace GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

/// <summary>
/// Models Delphi var-parameter output semantics for TMySqlAccountDB's single-row
/// lookups: a miss leaves the caller's existing AccountInfo untouched, while a
/// fetched row replaces it only after the source has started mapping that row.
/// </summary>
public static class Wave9_093_MySqlAccountMissOutputPolicy
{
    public static bool AssignIfFetched<T>(bool querySucceeded, bool rowFetched, ref T target, T mappedRow)
    {
        if (!querySucceeded || !rowFetched)
            return false;

        target = mappedRow;
        return true;
    }
}
