using System.Data;
using System.Data.Common;
using System.Globalization;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// HumanExport adapter for the SQLite role store.  The Delphi implementation
/// prepares these two statements in <c>TSqliteHumanDB.InitStatement</c>; this
/// adapter keeps the same SQL and lets the host continue to own the provider
/// and connection lifetime.
/// </summary>
public sealed class SqliteHumanExportDataSource : IHumanExportDataSource
{
    private readonly SqliteRoleDatabase _database;
    private readonly Action<Exception> _reportError;

    public SqliteHumanExportDataSource(SqliteRoleDatabase database, Action<Exception>? reportError = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _reportError = reportError ?? RoleDbDiagnostics.Report;
    }

    public IReadOnlyList<HumanExportRole> SearchByLevel(int limitCount, int minimumLevel)
    {
        try
        {
            return _database.WithConnection(connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText =
                    "select a.Account, a.HumanName, a.IsDelete, a.Sex, a.Job, a.Level " +
                    "from Human a where (a.Level >= @minimumLevel) LIMIT @limitCount;";
                AddParameter(command, "@minimumLevel", minimumLevel);
                AddParameter(command, "@limitCount", limitCount);
                using var reader = command.ExecuteReader();
                var rows = new List<HumanExportRole>();
                while (reader.Read())
                {
                    var account = ReadText(reader, 0);
                    var roleName = ReadText(reader, 1);
                    rows.Add(new HumanExportRole(roleName, account));
                }
                return (IReadOnlyList<HumanExportRole>)rows;
            });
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
            return _database.WithConnection(connection =>
            {
                using var command = connection.CreateCommand();
                command.CommandText = onlyBoundMobile
                    ? "SELECT DISTINCT MobileNumber FROM human WHERE Length(MobileNumber) > 0 and (IsMobileBind = 1);"
                    : "SELECT DISTINCT MobileNumber FROM human WHERE Length(MobileNumber) > 0;";
                using var reader = command.ExecuteReader();
                var rows = new List<string>();
                while (reader.Read())
                {
                    var number = ReadText(reader, 0);
                    if (number.Length > 0) rows.Add(number);
                }
                return (IReadOnlyList<string>)rows;
            });
        }
        catch (Exception error)
        {
            _reportError(error);
            return Array.Empty<string>();
        }
    }

    private static string ReadText(DbDataReader reader, int ordinal)
    {
        if (reader.IsDBNull(ordinal)) return string.Empty;
        return Convert.ToString(reader.GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
