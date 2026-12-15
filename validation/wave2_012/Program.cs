using System.Data;
using GameOfGeeM2.CSharp.GameCenter;

var host = new FakeHost();
var result = BdeToSqliteConverter.Convert("src", "dest.db", host, host.BusyStates.Add);
Check(result == BdeConversionResult.Completed, "conversion result");
Check(host.Events.SequenceEqual(new[]
{
    "sqlite:dest.db:False:utf8", "sql:PRAGMA synchronous = OFF;",
    "access-open:src\\HeroDB.MDB", "source-table:StdItems", "drop-create:StdItems", "statement-clear",
    "source-table:Magic", "source-table:Monster"
}), "Access source and table order: " + string.Join(" | ", host.Events));
Check(host.BusyStates.SequenceEqual(new[] { true, false }), "busy UI state finally reset");
Check(host.Sql[1].Contains("CREATE TABLE \"StdItems\" ( \"Name\" TEXT(12),\"Count\" INTEGER,\"Damage\" INTEGER);"),
    "source field type to SQLite affinity mapping");
Check(host.BoundRows.SequenceEqual(new[] { "text:Alpha", "int:3", "int64:2", "text:Beta", "int:4", "int64:-2" }),
    "record binding and rounded float data");
Check(host.Sql.Any(sql => sql == "insert into StdItems(Name,Count,Damage) values(?,?,?);"), "ordered insert statement");

host.Events.Clear();
host.BusyStates.Clear();
host.MakeAccessMissing = true;
host.ParadoxTables = new[] { "StdItems", "Magic", "Monster" };
BdeToSqliteConverter.AccessModeLatched = false;
result = BdeToSqliteConverter.Convert("src", "dest.db", host);
Check(result == BdeConversionResult.Completed, "Paradox conversion");
Check(host.Events.Any(x => x == "paradox-open"), "Paradox source path chosen");
Check(host.Events.IndexOf("source-table:Monster.DB") > host.Events.IndexOf("source-table:Magic.DB"),
    "Paradox table order");

TestValidation("", "dest", BdeConversionResult.SourceDirectoryRequired, "focus-source");
TestValidation("missing", "dest", BdeConversionResult.SourceDirectoryMissing, "focus-source");
TestValidation("src", "", BdeConversionResult.DestinationRequired, "focus-destination");

var failingHost = new FakeHost { FailOpenTable = "Magic" };
Expect<InvalidOperationException>(() => BdeToSqliteConverter.Convert("src", "dest.db", failingHost), "source open failure");
Check(failingHost.Events.IndexOf("drop-create:StdItems") < failingHost.Events.IndexOf("source-table:Magic"),
    "prior table remains converted before next open fails");
Check(!failingHost.Events.Any(x => x == "drop-create:Magic"), "failed source open does not drop destination table");

var unsupported = new FakeDataSet(new[] { new BdeField("Blob", BdeFieldKind.Other, 0, "TBlobField") }, Array.Empty<object?[]>());
var unsupportedDb = new FakeDb(host);
Expect<InvalidOperationException>(() => BdeToSqliteConverter.ConvertDataSet("StdItems", unsupported, unsupportedDb), "unsupported data type");
Check(!host.Events.Any(x => x == "drop-create:StdItems"), "unsupported field detected before dropping table");

Console.WriteLine("BDE-to-SQLite compatibility checks passed.");

static void TestValidation(string source, string destination, BdeConversionResult expected, string expectedEvent)
{
    var testHost = new FakeHost();
    var actual = BdeToSqliteConverter.Convert(source, destination, testHost);
    Check(actual == expected, "validation result " + expected);
    Check(testHost.Events.SequenceEqual(new[] { expectedEvent == "focus-source" && expected == BdeConversionResult.SourceDirectoryMissing ? "message:源数据库目录不存在" :
        expected == BdeConversionResult.SourceDirectoryRequired ? "message:源数据库目录不能为空" :
        expected == BdeConversionResult.SourceDirectoryMissing ? "message:源数据库目录不存在" : "message:目标数据库不能为空", expectedEvent }),
        "validation error ordering " + expected);
}

static void Check(bool ok, string label)
{
    if (!ok) throw new InvalidOperationException("Check failed: " + label);
}

static void Expect<T>(Action action, string label) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name + ": " + label);
}

sealed class FakeHost : IBdeToSqliteHost
{
    public readonly List<string> Events = new();
    public readonly List<string> Sql = new();
    public readonly List<string> BoundRows = new();
    public readonly List<bool> BusyStates = new();
    public bool MakeAccessMissing;
    public string? FailOpenTable;
    public string[] ParadoxTables = Array.Empty<string>();
    public bool DirectoryExists(string path) => path == "src";
    public bool FileExists(string path) => !MakeAccessMissing && path.EndsWith("HeroDB.MDB", StringComparison.OrdinalIgnoreCase);
    public string? ChooseSourceDirectory(string currentPath, string title) => null;
    public string? ChooseDestinationFile(string currentPath, string filter, string title) => null;
    public IBdeMigrationDatabase OpenSqlite(string fileName, bool mustExist, string characterEncoding)
    {
        Events.Add($"sqlite:{fileName}:{mustExist}:{characterEncoding}");
        return new FakeDb(this);
    }
    public IAccessMigrationSource OpenAccessSource(string fileName)
    {
        Events.Add("access-open:" + fileName);
        return new FakeAccessSource(this);
    }
    public IParadoxMigrationSource OpenParadoxSource()
    {
        Events.Add("paradox-open");
        return new FakeParadoxSource(this);
    }
    public void ShowMessage(string message) => Events.Add("message:" + message);
    public void FocusSource() => Events.Add("focus-source");
    public void FocusDestination() => Events.Add("focus-destination");
}

sealed class FakeAccessSource(FakeHost host) : IAccessMigrationSource
{
    public IBdeMigrationDataSet OpenTable(string tableName)
    {
        host.Events.Add("source-table:" + tableName);
        if (host.FailOpenTable == tableName) throw new InvalidOperationException("open failed: " + tableName);
        if (tableName != "StdItems") return Empty();
        return new FakeDataSet(new[]
        {
            new BdeField("Name", BdeFieldKind.String, 12, "TStringField"),
            new BdeField("Count", BdeFieldKind.Integer, 0, "TIntegerField"),
            new BdeField("Damage", BdeFieldKind.Float, 0, "TFloatField")
        }, new object?[][] { new object?[] { "Alpha", 3, 1.5 }, new object?[] { "Beta", 4, -1.5 } });
    }
    private static FakeDataSet Empty() => new(Array.Empty<BdeField>(), Array.Empty<object?[]>());
    public void Dispose() { }
}

sealed class FakeParadoxSource(FakeHost host) : IParadoxMigrationSource
{
    public IBdeMigrationDataSet OpenTable(string databaseFile)
    {
        string name = Path.GetFileName(databaseFile);
        host.Events.Add("source-table:" + name);
        return new FakeDataSet(Array.Empty<BdeField>(), Array.Empty<object?[]>());
    }
    public void Dispose() { }
}

sealed class FakeDataSet(IReadOnlyList<BdeField> fields, IReadOnlyList<object?[]> rows) : IBdeMigrationDataSet
{
    private int _index;
    public IReadOnlyList<BdeField> Fields => fields;
    public bool Eof => _index >= rows.Count;
    public string AsString(int fieldIndex) => (string)rows[_index][fieldIndex]!;
    public int AsInteger(int fieldIndex) => (int)rows[_index][fieldIndex]!;
    public double AsFloat(int fieldIndex) => (double)rows[_index][fieldIndex]!;
    public void First() => _index = 0;
    public void Next() => _index++;
    public void Dispose() { }
}

sealed class FakeDb(FakeHost host) : IBdeMigrationDatabase
{
    public void Execute(string sql)
    {
        host.Sql.Add(sql);
        if (sql.StartsWith("DROP TABLE", StringComparison.Ordinal))
        {
            string table = sql.Contains("\"StdItems\"", StringComparison.Ordinal) ? "StdItems" :
                sql.Contains("\"Magic\"", StringComparison.Ordinal) ? "Magic" : "Monster";
            host.Events.Add("drop-create:" + table);
        }
        else host.Events.Add("sql:" + sql);
    }
    public IBdeMigrationStatement AddStatement(string name) => new FakeStatement(host);
    public void ClearStatements() => host.Events.Add("statement-clear");
    public void Dispose() { }
}

sealed class FakeStatement(FakeHost host) : IBdeMigrationStatement
{
    private readonly List<string> _values = new();
    private string _sql = "";
    public string Sql
    {
        get => _sql;
        set { _sql = value; host.Sql.Add(value); }
    }
    public void Prepare() { }
    public void Reset() => _values.Clear();
    public void BindText(string value) => _values.Add("text:" + value);
    public void BindInt(int value) => _values.Add("int:" + value);
    public void BindInt64(long value) => _values.Add("int64:" + value);
    public void Step() => host.BoundRows.AddRange(_values);
}
