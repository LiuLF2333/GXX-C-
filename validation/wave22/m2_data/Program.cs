using System.Text;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", ".."));
string staged = Path.Combine(root, "staged", "M2Engine");
string source = Path.GetFullPath(Path.Combine(root, "..", "M2Engine"));

string ReadStaged(string name) => File.ReadAllText(Path.Combine(staged, name), Encoding.UTF8);
string ReadPascal(string name) => File.ReadAllText(Path.Combine(source, name), Encoding.UTF8);

string sqlite = ReadStaged("SqliteM2DataDB.cs");
string sqliteSource = ReadPascal("SqliteM2DataDB.pas");
Check(sqlite.Contains("RunSchemaMigration", StringComparison.Ordinal), "SQLite migration entry remains explicit");
Check(sqlite.Contains("LoadChildren(row.Item, parentId, itemType, row.ItemIndex, fluteItemType: 0)", StringComparison.Ordinal), "bulk load preserves Delphi hard-coded flute item type");
Check(sqlite.Contains("property.Values[0] > 0 || property.Values[1] > 0 || property.Values[2] > 0", StringComparison.Ordinal), "property persistence keeps Delphi positive-value gate");
Check(sqliteSource.Contains("OrderBindInt(0)", StringComparison.Ordinal), "Pascal source contains bulk child type behavior");

foreach (string name in new[] { "SqliteStorageDB.cs", "SqliteUserShopDB.cs", "MySqlStorageDB.cs", "MySqlUserShopDB.cs", "MySqlAuctionDB.cs", "SqliteAuctionDB.cs", "MySqlM2DataDB.cs" })
    Check(File.Exists(Path.Combine(staged, name)), $"staged persistence unit exists: {name}");

string mysql = ReadStaged("MySqlM2DataDB.cs");
Check(mysql.Contains("KeepAliveIsDue", StringComparison.Ordinal), "MySQL ten-minute keepalive remains present");
Check(mysql.Contains("SELECT 1", StringComparison.OrdinalIgnoreCase), "MySQL keepalive uses a lightweight probe");
string auction = ReadStaged("SqliteAuctionDB.cs");
Check(auction.Contains("minPrice > maxPrice", StringComparison.Ordinal), "auction price bounds normalization remains explicit");

string[] focused = {
    Path.Combine(root, "validation", "wave13", "manifest_056", "Manifest056.Check.csproj"),
    Path.Combine(root, "validation", "wave13", "manifest_058", "Manifest058.Check.csproj"),
    Path.Combine(root, "validation", "wave13", "manifest_059", "Manifest059.Check.csproj"),
    Path.Combine(root, "validation", "wave13", "manifest_066", "Manifest066.Check.csproj")
};
foreach (var project in focused) Check(File.Exists(project), "focused persistence validator exists: " + project);

Console.WriteLine("Wave22 M2 persistence boundary checks passed.");



