namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public interface IUserShopBusinessFlagHost
{
    void Reset();
    void BindBool(bool value);
    void BindText(string humanName);
    int Step();
}

/// <summary>Ports TSqliteUserShopDB.DoUpdateHumanBusiness exactly.</summary>
public static class UserShopBusinessFlagPolicy
{
    public const int SqliteRow = 100;

    public static bool Update(string humanName, bool isBusiness, IUserShopBusinessFlagHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.Reset();
        try
        {
            // The Delphi statement binds the Boolean before the HumanName text.
            host.BindBool(isBusiness);
            host.BindText(humanName);
            // Source deliberately checks SQLITE_ROW (rather than SQLITE_DONE).
            return host.Step() == SqliteRow;
        }
        finally
        {
            host.Reset();
        }
    }
}
