namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// Supplies the human export dialog from the production MySQL role database.
/// The dialog still receives this adapter and its host through the host's
/// composition layer; this type does not assume where that layer lives.
/// </summary>
public sealed class MySqlHumanExportDataSource : IHumanExportDataSource
{
    private readonly MySqlRoleDatabase _database;
    private readonly Action<Exception> _reportError;

    /// <summary>
    /// Creates the export adapter.  Delphi's <c>THumanDB.SearchByLevel</c> and
    /// <c>GetMobileNumbers</c> wrappers swallow backend exceptions, report the
    /// message through <c>MainOutMessage</c>, and return an empty result.  The
    /// repository methods are intentionally lower-level and rethrow, so this
    /// adapter is the composition boundary that restores that UI-facing
    /// behavior.  A reporter can be injected by the DBServer host; by default
    /// it uses the same diagnostics sink as the other RoleDB wrappers.
    /// </summary>
    public MySqlHumanExportDataSource(MySqlRoleDatabase database, Action<Exception>? reportError = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _reportError = reportError ?? RoleDbDiagnostics.Report;
    }

    public IReadOnlyList<HumanExportRole> SearchByLevel(int limitCount, int minimumLevel)
    {
        try
        {
            return _database.Humans.SearchByLevel(limitCount, minimumLevel)
                .Select(role => new HumanExportRole(role.RoleName, role.Account))
                .ToArray();
        }
        catch (Exception error)
        {
            _reportError(error);
            return Array.Empty<HumanExportRole>();
        }
    }

    public IReadOnlyList<string> GetMobileNumbers(bool onlyBoundMobile)
    {
        try
        {
            return _database.Humans.GetMobileNumbers(onlyBoundMobile);
        }
        catch (Exception error)
        {
            _reportError(error);
            return Array.Empty<string>();
        }
    }
}
