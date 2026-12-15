using System;
using System.Data.Common;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>
/// Builds the account store selected by LMain.StartTimerTimer. Provider-specific ADO.NET
/// connections remain supplied by the application composition root.
/// </summary>
public sealed class LoginSrvAccountDatabaseFactory
{
    private readonly Func<string, DbConnection> _sqliteConnectionFactory;
    private readonly Func<MySqlAccountDbConfig, DbConnection> _mySqlConnectionFactory;

    public LoginSrvAccountDatabaseFactory(
        Func<string, DbConnection> sqliteConnectionFactory,
        Func<MySqlAccountDbConfig, DbConnection> mySqlConnectionFactory)
    {
        _sqliteConnectionFactory = sqliteConnectionFactory ?? throw new ArgumentNullException(nameof(sqliteConnectionFactory));
        _mySqlConnectionFactory = mySqlConnectionFactory ?? throw new ArgumentNullException(nameof(mySqlConnectionFactory));
    }

    public ILoginSrvAccountDatabase Create(LoginSrvDatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.ProviderType == 0)
            return new SqliteLoginSrvAccountDatabase(new SqliteAccountDB(options.SqliteFile, _sqliteConnectionFactory));

        var config = new MySqlAccountDbConfig(
            options.Server,
            options.Port,
            options.User,
            options.Password,
            options.Database);
        return new MySqlLoginSrvAccountDatabase(new MySqlAccountDatabase(config, _mySqlConnectionFactory));
    }
}

/// <summary>Adapts the existing SQLite account store to LMain's startup/timer lifetime.</summary>
public sealed class SqliteLoginSrvAccountDatabase : ILoginSrvAccountDatabase
{
    public SqliteLoginSrvAccountDatabase(SqliteAccountDB store) =>
        Store = store ?? throw new ArgumentNullException(nameof(store));

    public SqliteAccountDB Store { get; }

    public void Initialize() => Store.Init();

    // SQLite has no periodic idle-connection maintenance in the Delphi implementation.
    public void Run() { }

    public void Dispose() => Store.Dispose();
}

/// <summary>Adapts the existing MySQL account store to LMain's startup/timer lifetime.</summary>
public sealed class MySqlLoginSrvAccountDatabase : ILoginSrvAccountDatabase
{
    public MySqlLoginSrvAccountDatabase(MySqlAccountDatabase store) =>
        Store = store ?? throw new ArgumentNullException(nameof(store));

    public MySqlAccountDatabase Store { get; }

    public void Initialize() => Store.Initialize();

    public void Run() => Store.Run();

    public void Dispose() => Store.Dispose();
}
