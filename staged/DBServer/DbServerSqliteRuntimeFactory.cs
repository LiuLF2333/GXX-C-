using System.Data.Common;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// Provider-neutral SQLite composition root for DBServer.  The application
/// supplies the ADO.NET provider factory; this adapter owns the role database,
/// HumanExport source, and their disposal through <see cref="DbServerRuntimeComposition"/>.
/// </summary>
public static class DbServerSqliteRuntimeFactory
{
    public static DbServerRuntimeComposition Create(
        string databaseFile,
        Func<string, DbConnection> connectionFactory,
        Func<IWin32Window, IHumanExportHost>? hostFactory = null,
        Action<Exception>? reportError = null,
        bool fastSave = false,
        Action<string>? logMessage = null,
        Action<DbConnection>? initializeRoleStores = null,
        Action<DbConnection>? finalizeRoleStores = null,
        DbServerRuntimeOptions? runtimeOptions = null,
        DbServerRuntimeHooks? hooks = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseFile);
        ArgumentNullException.ThrowIfNull(connectionFactory);

        var roleDatabase = new SqliteRoleDatabase(databaseFile, new SqliteRoleDatabaseOptions
        {
            ConnectionFactory = connectionFactory,
            FastSave = fastSave,
            LogMessage = logMessage,
            InitializeRoleStores = initializeRoleStores,
            FinalizeRoleStores = finalizeRoleStores
        });
        var source = new SqliteHumanExportDataSource(roleDatabase, reportError);
        var menu = hostFactory is null
            ? HumanExportMenuAdapter.CreateWinForms(source)
            : new HumanExportMenuAdapter(source, hostFactory);

        var effectiveOptions = runtimeOptions is null
            ? new DbServerRuntimeOptions
            {
                UsesSqliteDatabase = true,
                DataDatabaseFilePath = databaseFile
            }
            : runtimeOptions with
            {
                UsesSqliteDatabase = true,
                DataDatabaseFilePath = string.IsNullOrWhiteSpace(runtimeOptions.DataDatabaseFilePath)
                    ? databaseFile
                    : runtimeOptions.DataDatabaseFilePath
            };

        return new DbServerRuntimeComposition(
            menu,
            effectiveOptions,
            hooks,
            roleDatabase,
            roleDatabase.Initialize);
    }
}
