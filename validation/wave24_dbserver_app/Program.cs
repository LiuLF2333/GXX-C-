using System;
using System.IO;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "apps", "DBServer", "Program.cs"));
Check(source.Contains("GXX_DBSERVER_SQLITE", StringComparison.Ordinal), "app requires an explicit SQLite deployment path");
Check(source.Contains("CreateSqlite", StringComparison.Ordinal), "app composes the SQLite runtime factory");
Check(source.Contains("MessageBox.Show", StringComparison.Ordinal), "missing configuration is visible to the operator");
Check(source.Contains("Application.Run", StringComparison.Ordinal), "app has a WinForms message loop");
Check(!source.Contains("Data Source=:memory:", StringComparison.OrdinalIgnoreCase), "app must not silently use an in-memory database");
Console.WriteLine("DBServer WinExe composition checks passed");
