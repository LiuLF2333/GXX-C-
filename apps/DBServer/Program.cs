using System.Globalization;
using System.Net;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;
using Microsoft.Data.Sqlite;

namespace GameOfGeeM2.CSharp.DBServer.App;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        ApplicationConfiguration.Initialize();

        // The provider and database path are deployment inputs. Do not create
        // a guessed connection string or silently fall back to an in-memory DB.
        string? databasePath = Environment.GetEnvironmentVariable("GXX_DBSERVER_SQLITE");
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            MessageBox.Show(
                "请设置 GXX_DBSERVER_SQLITE 环境变量，指定角色数据库文件路径后再启动 DBServer。",
                "DBServer 配置缺失", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return 2;
        }

        databasePath = Path.GetFullPath(databasePath);
        string? directory = Path.GetDirectoryName(databasePath);
        if (directory is not null) Directory.CreateDirectory(directory);

        int serverPort = ReadPort("GXX_DBSERVER_PORT", 6000);
        int gatePort = ReadPort("GXX_DBSERVER_GATE_PORT", 5100);
        using var runtime = DbServerRuntimeComposition.CreateSqlite(
            databasePath,
            new SqliteRoleDatabaseOptions
            {
                ConnectionFactory = file => new SqliteConnection(
                    new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString())
            },
            runtimeOptions: new DbServerRuntimeOptions
            {
                ProgramName = "DBServer",
                ExecutableDirectory = AppContext.BaseDirectory,
                ServerPort = serverPort,
                GatePort = gatePort,
                UsesSqliteDatabase = true,
                DataDatabaseFilePath = databasePath
            },
            hooks: new DbServerRuntimeHooks
            {
                // This standalone target owns the SQLite data store. A real
                // deployment can replace this with its DataSaveDB loader.
                LoadDataSaveDatabaseConfiguration = static () => { },
                // This test shell is local-only. A deployment host must supply
                // its actual IP allow-list and service authorization policy.
                IsAuthorizedServerAddress = static address => IPAddress.IsLoopback(address)
            });

        try
        {
            using var form = new DbServerMainForm(runtime);
            Application.Run(form);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.ToString(), "DBServer 启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static int ReadPort(string name, int fallback)
    {
        string? raw = Environment.GetEnvironmentVariable(name);
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            && value is >= 0 and <= ushort.MaxValue ? value : fallback;
    }
}
