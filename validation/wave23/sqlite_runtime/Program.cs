using Microsoft.Data.Sqlite;
using GameOfGeeM2.CSharp.DBServer;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var root = Path.Combine(Path.GetTempPath(), "wave23-sqlite-runtime-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var path = Path.Combine(root, "role.db");
try
{
    using var runtime = DbServerSqliteRuntimeFactory.Create(
        path,
        file => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString()));
    Check(runtime.UsesSqliteDatabase, "SQLite composition must mark the runtime as SQLite-backed");
    Check(string.Equals(runtime.DataDatabaseFilePath, path, StringComparison.Ordinal), "SQLite path must flow to runtime options");
    runtime.InitializeRoleDatabase();
    Check(runtime.HumanDatabaseReady, "SQLite factory must initialize role storage through runtime composition");
    using var command = runtime.CreateHumanExportForm(new ProbeHost());
    Check(command is not null, "SQLite composition must expose HumanExport form creation");
    Console.WriteLine("SQLite runtime composition checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

sealed class ProbeHost : IHumanExportHost
{
    public string? SelectSaveFile(HumanExportSaveDialogOptions options) => null;
    public void SaveLines(string path, IReadOnlyList<string> lines) { }
    public void ShowMessage(string message, string caption, HumanExportMessageKind kind) { }
    public DialogResult ShowModal(Form form) => DialogResult.Cancel;
}
