using GameOfGeeM2.CSharp.DBServer;

string originalDirectory = Environment.CurrentDirectory;
string root = Path.Combine(Path.GetTempPath(), "dbshare-config-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    Environment.CurrentDirectory = root;
    DBShare.g_sFilePath = root + Path.DirectorySeparatorChar;
    DBShare.g_sConfFileName = Path.Combine(root, "Dbsrc.ini");
    DBShare.g_sGateConfFileName = Path.Combine(root, "!ServerInfo.txt");
    DBShare.g_sGateListFileName = Path.Combine(root, "!GateList.ini");
    DBShare.g_sServerIPConfFileNmae = Path.Combine(root, "!AddrTable.txt");
    DBShare.g_sGateIDConfFileName = Path.Combine(root, "SelectID.txt");
    DBShare.g_sMapFile = Path.Combine(root, "MapInfo.txt");

    DBShare.g_boSqliteFastSave = true;
    DBShare.LoadConfig();
    Check(DBShare.g_boSqliteFastSave, "Missing key preserves the current Delphi default value.");
    Check(ReadValue(DBShare.g_sConfFileName, "SqliteFastSave") == "True",
        "Missing key is written to the Setup section as a boolean.");

    File.WriteAllText(DBShare.g_sConfFileName, "[Setup]\nSqliteFastSave=0\n");
    DBShare.LoadConfig();
    Check(!DBShare.g_boSqliteFastSave, "An existing zero setting is honored.");
    Check(ReadValue(DBShare.g_sConfFileName, "SqliteFastSave") == "0",
        "An existing setting is preserved without rewriting its value.");

    File.WriteAllText(DBShare.g_sConfFileName, "[Setup]\nSqliteFastSave=1\n");
    DBShare.LoadConfig();
    Check(DBShare.g_boSqliteFastSave, "An existing one setting is honored.");
    Check(ReadValue(DBShare.g_sConfFileName, "SqliteFastSave") == "1",
        "An existing setting is preserved without rewriting its value.");

    Console.WriteLine("DBShare SqliteFastSave configuration checks passed.");
}
finally
{
    Environment.CurrentDirectory = originalDirectory;
    Directory.Delete(root, recursive: true);
}

static string ReadValue(string path, string key)
{
    string line = File.ReadAllLines(path).Single(value => value.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase));
    return line[(line.IndexOf('=') + 1)..];
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
