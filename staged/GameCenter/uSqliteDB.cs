// Port of GameOfGeeM2/GameCenter/uSqliteDB.pas.
// The source uses SQLite3DataBase/TSQLite3Database and SQLiteCli. This port depends only on
// ADO.NET abstractions; the host injects the SQLite provider/connection factory and UI message
// callback. The provider must open the existing database (the Delphi code sets MustExist=true).
using System;
using System.Data;
using System.Data.Common;
using System.IO;
using System.Linq;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Provider and UI boundary for the legacy SQLite schema check.</summary>
public interface ISqliteDbRuntime
{
    bool FileExists(string fileName);

    /// <summary>Creates and opens an existing database. Configure the provider to fail rather than create.</summary>
    DbConnection OpenExistingDatabase(string fileName);

    void ShowMessage(string message);
}

/// <summary>Convenient adapter for any ADO.NET SQLite provider, such as Microsoft.Data.Sqlite.</summary>
public sealed class AdoSqliteDbRuntime : ISqliteDbRuntime
{
    private readonly Func<string, DbConnection> _connectionFactory;
    private readonly Action<string> _showMessage;

    public AdoSqliteDbRuntime(Func<string, DbConnection> connectionFactory, Action<string>? showMessage = null)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _showMessage = showMessage ?? (_ => { });
    }

    public bool FileExists(string fileName) => File.Exists(fileName);

    public DbConnection OpenExistingDatabase(string fileName)
    {
        var connection = _connectionFactory(fileName);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public void ShowMessage(string message) => _showMessage(message);
}

/// <summary>Compatibility entry point matching ProcessSqliteDB(FileName): Boolean.</summary>
public static class USqliteDB
{
    private static readonly string[] StdItemColumns = { "Element21", "Element22", "Element23", "Element24" };

    public static bool ProcessSqliteDB(string fileName, ISqliteDbRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(runtime);

        if (!runtime.FileExists(fileName))
        {
            runtime.ShowMessage("Sqlite数据库: " + fileName + " 不存在");
            return false;
        }

        // All statements are deliberately issued in source order and without a transaction:
        // the Delphi routine leaves earlier ALTER TABLE operations in place if a later table
        // check fails.
        using var database = runtime.OpenExistingDatabase(fileName);

        if (!TableExists(database, "stditems"))
        {
            runtime.ShowMessage("数据库中的表: StdItems 不存在");
            return false;
        }

        var stdItemColumns = ReadColumns(database, "StdItems");
        foreach (var column in StdItemColumns)
        {
            if (!ContainsColumn(stdItemColumns, column))
                Execute(database, $"ALTER TABLE StdItems ADD COLUMN {column} INTEGER;");
        }

        if (!TableExists(database, "monster"))
        {
            runtime.ShowMessage("数据库中的表: Monster 不存在");
            return false;
        }

        var monsterColumns = ReadColumns(database, "Monster");
        if (!ContainsColumn(monsterColumns, "ExploreItem"))
            Execute(database, "ALTER TABLE Monster ADD COLUMN ExploreItem INTEGER default 0;");

        if (!ContainsColumn(monsterColumns, "DisableSimpleActor"))
            Execute(database, "ALTER TABLE Monster ADD COLUMN DisableSimpleActor INTEGER default 0;");

        if (!TableExists(database, "magic"))
        {
            runtime.ShowMessage("数据库中的表: Magic 不存在");
            return false;
        }

        return true;
    }

    private static bool TableExists(DbConnection database, string tableName)
    {
        using var command = database.CreateCommand();
        command.CommandText = "select 1 from sqlite_master where type = 'table' and lower(name) = @name;";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@name";
        parameter.DbType = DbType.String;
        parameter.Value = tableName;
        command.Parameters.Add(parameter);
        using var reader = command.ExecuteReader(CommandBehavior.SingleRow);
        return reader.Read();
    }

    private static string[] ReadColumns(DbConnection database, string tableName)
    {
        // TableName is an internal constant at both call sites, never caller-controlled.
        using var command = database.CreateCommand();
        command.CommandText = $"select * from {tableName} LIMIT 0;";
        using var reader = command.ExecuteReader();
        // LIMIT 0 produces SQLITE_DONE on the Delphi SQLite wrapper while exposing the result
        // metadata. ADO.NET exposes FieldCount/GetName before any row is read.
        if (reader.Read())
            throw new DataException("SELECT ... LIMIT 0 unexpectedly returned a row.");

        return Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
    }

    private static bool ContainsColumn(string[] columns, string requested) =>
        columns.Any(column => string.Equals(column, requested, StringComparison.OrdinalIgnoreCase));

    private static void Execute(DbConnection database, string sql)
    {
        using var command = database.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
