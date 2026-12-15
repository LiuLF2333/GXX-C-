namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Preserves TSqliteUserShopDB.DoUpdateHumanBusiness result semantics. The Delphi
/// method returns whether Step equals SQLITE_ROW (100), rather than whether an
/// UPDATE changed rows; statement reset always runs, including when Step throws.
/// </summary>
public static class SqliteBusinessUpdateResultPolicy
{
    public const int SqliteRow = 100;

    public static bool Complete(Func<int> step, Action reset)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(reset);

        try
        {
            return step() == SqliteRow;
        }
        finally
        {
            reset();
        }
    }
}
