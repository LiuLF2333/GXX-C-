using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var sqlite = M2DataPersistenceComposition.CreateSqlite(new SqliteM2DataHost
{
    ConnectionFactory = _ => throw new InvalidOperationException("sqlite probe"),
    DatabasePath = Path.Combine(Path.GetTempPath(), "m2-composition-check.db"),
    CreateSchemaSql = ""
});
Check(sqlite.Provider == M2DataProvider.Sqlite, "SQLite provider is selected explicitly");
Check(!sqlite.IsInitialized && !sqlite.RunKeepAlive(), "SQLite starts uninitialized and has no keepalive");
var sqliteFailed = false;
try { sqlite.Initialize(); } catch (InvalidOperationException) { sqliteFailed = true; }
Check(sqliteFailed && !sqlite.IsInitialized, "failed SQLite initialization does not publish a live state");
sqlite.Dispose();
var sqliteDisposed = false;
try { sqlite.Initialize(); } catch (ObjectDisposedException) { sqliteDisposed = true; }
Check(sqliteDisposed, "disposed SQLite composition rejects restart");

var mysql = M2DataPersistenceComposition.CreateMySql(new MySqlM2DataHost
{
    ConnectionFactory = () => throw new InvalidOperationException("mysql probe")
});
Check(mysql.Provider == M2DataProvider.MySql, "MySQL provider is selected explicitly");
Check(!mysql.IsInitialized && !mysql.RunKeepAlive(), "MySQL starts uninitialized and does not probe early");
var mysqlFailed = false;
try { mysql.Initialize(); } catch (InvalidOperationException) { mysqlFailed = true; }
Check(mysqlFailed && !mysql.IsInitialized, "failed MySQL initialization does not publish a live state");
mysql.Dispose();

var nullSqlite = false;
try { M2DataPersistenceComposition.CreateSqlite(null!); } catch (ArgumentNullException) { nullSqlite = true; }
Check(nullSqlite, "SQLite host is required at composition boundary");
var nullMysql = false;
try { M2DataPersistenceComposition.CreateMySql(null!); } catch (ArgumentNullException) { nullMysql = true; }
Check(nullMysql, "MySQL host is required at composition boundary");

Console.WriteLine("M2 data composition checks passed.");
