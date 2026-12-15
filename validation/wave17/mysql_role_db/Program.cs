using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using GameOfGeeM2.CSharp.DBServer;
using System.Windows.Forms;

var options = new MySqlRoleDatabaseOptions("db", "user", "secret", "role", 3306);
using var db = new MySqlRoleDatabase(options, _ => new ProbeConnection());
using (DbCommand command = db.CreateCommand("select '?' as literal, \"?\" as double_literal, ? as first, '?' as another_literal, ? as second -- ? stays a comment", "a", true))
{
    Assert(command.CommandText == "select '?' as literal, \"?\" as double_literal, @p0 as first, '?' as another_literal, @p1 as second -- ? stays a comment", "placeholder rewrite keeps SQL literal/comment question marks");
    Assert(command.Parameters.Count == 2, "parameter count");
    Assert(Convert.ToInt32(command.Parameters[1].Value) == 1, "bool maps to Delphi integer bool");
}
AssertThrows<ArgumentException>(() => db.CreateCommand("select ?", "one", "two"), "placeholder count is checked");
bool insertedRawFields = db.Humans.Add("acct", "RawRole", isSelect: true, sex: 7, job: 9, hair: 2);
var addCommand = ((ProbeConnection)db.Connection).ExecutedCommands.Last();
Assert(insertedRawFields && addCommand.Sql.StartsWith("insert into Human", StringComparison.OrdinalIgnoreCase), "human add writes a row");
Assert(Convert.ToInt32(addCommand.Values[5]) == 7 && Convert.ToInt32(addCommand.Values[6]) == 9,
    "DoAdd passes Sex and Job through unchanged, matching Delphi's raw bind parameters");
db.BeginTransaction();
Assert(db.HasActiveTransaction, "transaction started");
db.RollBack();
Assert(!db.HasActiveTransaction, "rollback clears transaction");
Assert(db.Humans.GetId("A") == 42, "scalar query mapped");
var activeHumans = db.Humans.Query("acct");
Assert(activeHumans.Count == 1 && activeHumans[0].Sex == 0 && activeHumans[0].Job == 0,
    "active human query normalizes out-of-range sex/job like DoQueryHumans");
var deletedHumans = db.Humans.Query("acct", deleted: true);
Assert(deletedHumans.Count == 1 && deletedHumans[0].Sex == 7 && deletedHumans[0].Job == 9,
    "deleted human query preserves raw sex/job like DoQueryDeleteHumans");
Assert(Convert.ToInt32(((ProbeConnection)db.Connection).LastCommand?.Parameters[1].Value) == 1,
    "deleted human query binds IsDelete=1");
var found = db.Humans.SearchByName("A%", TSearchMatchType.smtFuzzy);
Assert(found.Count == 1 && found[0].RoleName == "HeroLike", "parameterized fuzzy search maps ordered row fields");
Assert(((ProbeConnection)db.Connection).LastCommand?.Parameters[0].Value as string == "%A%%", "fuzzy query keeps wildcard compatibility");
IHumanExportDataSource exportSource = new MySqlHumanExportDataSource(db);
var exportRoles = exportSource.SearchByLevel(limitCount: 25, minimumLevel: 60);
Assert(exportRoles.SequenceEqual([new HumanExportRole("HeroLike", "acct")]), "MySQL human export adapter maps role name and account");
var levelCommand = ((ProbeConnection)db.Connection).LastCommand!;
Assert(levelCommand.CommandText.Contains("a.Level >= @p0", StringComparison.Ordinal) && levelCommand.CommandText.Contains("LIMIT @p1", StringComparison.Ordinal),
    "level search uses parameterized threshold and limit");
Assert(levelCommand.Parameters[0].Value is int level && level == 60 && levelCommand.Parameters[1].Value is int limit && limit == 25,
    "level search binds threshold before limit like Delphi");
Assert(exportSource.GetMobileNumbers(onlyBoundMobile: false).SequenceEqual(["13800138000", "13900139000"]),
    "MySQL human export adapter returns distinct nonempty mobile rows");
var allMobilesCommand = ((ProbeConnection)db.Connection).LastCommand!;
Assert(allMobilesCommand.CommandText.Contains("DISTINCT MobileNumber", StringComparison.OrdinalIgnoreCase) &&
    allMobilesCommand.CommandText.Contains("Length(MobileNumber) > 0", StringComparison.Ordinal) &&
    !allMobilesCommand.CommandText.Contains("IsMobileBind", StringComparison.Ordinal), "all-mobile query matches Delphi filter");
Assert(exportSource.GetMobileNumbers(onlyBoundMobile: true).SequenceEqual(["13800138000"]),
    "bound mobile query filters rows");
var boundMobilesCommand = ((ProbeConnection)db.Connection).LastCommand!;
Assert(boundMobilesCommand.CommandText.Contains("IsMobileBind = 1", StringComparison.Ordinal), "bound-mobile query matches Delphi filter");
var exportHost = new RecordingHumanExportHost { SelectedPath = "people.csv" };
using (var exportForm = new TFrmHumanExport(exportSource, exportHost))
{
    exportForm.ExportHumans();
    Assert(exportHost.SavedPath == "people.txt" && exportHost.SavedLines.SequenceEqual(["HeroLike\tacct"]),
        "human export dialog uses the MySQL adapter and writes mapped TSV");
    exportHost.SelectedPath = "phones.txt";
    exportForm.ExportMobileNumbers();
    Assert(exportHost.SavedLines.SequenceEqual(["13800138000"]),
        "mobile export dialog passes its bound-only default through the MySQL adapter");
}
Assert(db.Humans.Erase("ignored", "A"), "role erase returns success");
Assert(!db.HasActiveTransaction, "erase commits transaction");
var deleteCommands = ((ProbeConnection)db.Connection).ExecutedCommands.Where(x => x.Sql.StartsWith("delete from ", StringComparison.OrdinalIgnoreCase)).ToArray();
Assert(deleteCommands.Length == 44, "erase clears 19 hero tables and 25 human tables in one transaction");
Assert(deleteCommands[0].Sql.Contains("HeroID in (@p0,@p1)", StringComparison.Ordinal), "hero IDs use positional parameters");
Assert(deleteCommands[0].Values.SequenceEqual(new object?[] { 7, 8 }), "hero ID list is parameterized");
AssertThrows<InvalidOperationException>(() => db.InTransaction<int>(_ => throw new InvalidOperationException("expected")), "transaction failure is rethrown");
Assert(!db.HasActiveTransaction, "failed transaction is rolled back");
var migrationConnection = new ProbeConnection { DbConstantVersion = 20220105 };
using (var migrationDb = new MySqlRoleDatabase(options, _ => migrationConnection))
{
    migrationDb.Initialize();
    var migration = migrationConnection.ExecutedCommands.Single(x => x.Sql.Contains("CREATE TABLE `HumanMoney`", StringComparison.Ordinal));
    Assert(migration.Sql.Contains("FOREIGN KEY", StringComparison.Ordinal), "version 10 schema migration");
    var versionWrite = migrationConnection.ExecutedCommands.Single(x => x.Sql.Contains("REPLACE INTO db_constant", StringComparison.Ordinal));
    Assert(versionWrite.Values.SequenceEqual(new object?[] { "role_version", 20220219 }), "migration version is parameterized");
    Assert(migrationDb.MigrationErrors.Count == 0, "supported schema upgrade has no errors");
}
Console.WriteLine("MySQL role database provider-neutral adapter checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void AssertThrows<T>(Action action, string message) where T : Exception
{
    try { action(); } catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class RecordingHumanExportHost : IHumanExportHost
{
    public string? SelectedPath { get; set; }
    public string? SavedPath { get; private set; }
    public IReadOnlyList<string> SavedLines { get; private set; } = Array.Empty<string>();
    public string? SelectSaveFile(HumanExportSaveDialogOptions options) => SelectedPath;
    public void SaveLines(string path, IReadOnlyList<string> lines) { SavedPath = path; SavedLines = lines.ToArray(); }
    public void ShowMessage(string message, string caption, HumanExportMessageKind kind) { }
    public DialogResult ShowModal(Form form) => DialogResult.Cancel;
}

#pragma warning disable WFO1000 // ProbeConnection is a test double, not a designer-serialized WinForms component.
sealed class ProbeConnection : DbConnection
{
    private ConnectionState _state;
    public DbCommand? LastCommand { get; set; }
    public List<(string Sql, object?[] Values)> ExecutedCommands { get; } = new();
    public int DbConstantVersion { get; init; } = 1;
    public int CommitCount { get; set; }
    public int RollbackCount { get; set; }
    [AllowNull] public override string ConnectionString { get; set; } = "";
    public override string Database => "test";
    public override string DataSource => "probe";
    public override string ServerVersion => "1";
    public override ConnectionState State => _state;
    public override void ChangeDatabase(string databaseName) { }
    public override void Close() => _state = ConnectionState.Closed;
    public override void Open() => _state = ConnectionState.Open;
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => new ProbeTransaction(this, isolationLevel);
    protected override DbCommand CreateDbCommand() => LastCommand = new ProbeCommand(this);
}
#pragma warning restore WFO1000

sealed class ProbeTransaction(ProbeConnection connection, IsolationLevel isolationLevel) : DbTransaction
{
    public override IsolationLevel IsolationLevel => isolationLevel;
    protected override DbConnection DbConnection => connection;
    public override void Commit() => connection.CommitCount++;
    public override void Rollback() => connection.RollbackCount++;
}

sealed class ProbeCommand(ProbeConnection connection) : DbCommand
{
    private readonly ProbeParameters _parameters = new();
    [AllowNull] public override string CommandText { get; set; } = "";
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    [AllowNull] protected override DbConnection DbConnection { get => connection; set { } }
    protected override DbParameterCollection DbParameterCollection => _parameters;
    protected override DbTransaction? DbTransaction { get; set; }
    public override void Cancel() { }
    public override int ExecuteNonQuery() { connection.ExecutedCommands.Add((CommandText, _parameters.Cast<DbParameter>().Select(p => p.Value).ToArray())); return 1; }
    public override object ExecuteScalar()
    {
        if (CommandText.Contains("db_constant", StringComparison.OrdinalIgnoreCase)) return connection.DbConstantVersion;
        if (CommandText.Contains("HumanID", StringComparison.OrdinalIgnoreCase) && CommandText.Contains("HumanName", StringComparison.OrdinalIgnoreCase)) return 42;
        return 1;
    }
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new ProbeParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        if (CommandText.Contains("DISTINCT MobileNumber", StringComparison.OrdinalIgnoreCase))
            return CommandText.Contains("IsMobileBind = 1", StringComparison.Ordinal)
                ? new ProbeReader(new object?[][] { ["13800138000"] })
                : new ProbeReader(new object?[][] { ["13800138000"], ["13900139000"] });
        if (CommandText.Contains("select a.HumanName", StringComparison.OrdinalIgnoreCase))
            return new ProbeReader(new object?[][] { ["InvalidRole", 1, 7, 9, 2, 3] });
        if (CommandText.Contains("HumanMoney", StringComparison.OrdinalIgnoreCase)) return new ProbeReader(Array.Empty<object?[]>());
        if (CommandText.Contains("select HeroID from Hero", StringComparison.OrdinalIgnoreCase))
            return new ProbeReader(new object?[][] { [7], [8] });
        if (CommandText.Contains("select a.Account, a.HumanName", StringComparison.OrdinalIgnoreCase))
            return new ProbeReader(new object?[][] { ["acct", "HeroLike", 0, 1, 2, 88] });
        return new ProbeReader(Array.Empty<object?[]>());
    }
}

sealed class ProbeParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    [AllowNull] public override string ParameterName { get; set; } = "";
    [AllowNull] public override string SourceColumn { get; set; } = "";
    public override object? Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override void ResetDbType() { }
}

sealed class ProbeParameters : DbParameterCollection
{
    private readonly List<DbParameter> _items = new();
    public override int Count => _items.Count;
    public override object SyncRoot => this;
    public override int Add(object value) { _items.Add((DbParameter)value); return _items.Count - 1; }
    public override void AddRange(Array values) { foreach (object value in values) Add(value); }
    public override void Clear() => _items.Clear();
    public override bool Contains(object value) => _items.Contains((DbParameter)value);
    public override bool Contains(string value) => IndexOf(value) >= 0;
    public override void CopyTo(Array array, int index) => ((System.Collections.ICollection)_items).CopyTo(array, index);
    public override System.Collections.IEnumerator GetEnumerator() => _items.GetEnumerator();
    protected override DbParameter GetParameter(int index) => _items[index];
    protected override DbParameter GetParameter(string parameterName) => _items.Single(p => p.ParameterName == parameterName);
    public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
    public override int IndexOf(string parameterName) => _items.FindIndex(p => p.ParameterName == parameterName);
    public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
    public override void Remove(object value) => _items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => _items.RemoveAt(index);
    public override void RemoveAt(string parameterName) => _items.RemoveAt(IndexOf(parameterName));
    protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value) { int index = IndexOf(parameterName); if (index < 0) Add(value); else _items[index] = value; }
}

sealed class ProbeReader(object?[][] rows) : DbDataReader
{
    private int _row = -1;
    public override int FieldCount => rows.Length == 0 ? 0 : rows[0].Length;
    public override bool HasRows => rows.Length > 0;
    public override bool IsClosed => false;
    public override int RecordsAffected => 0;
    public override int Depth => 0;
    public override object this[int ordinal] => GetValue(ordinal);
    public override object this[string name] => throw new NotSupportedException();
    public override bool Read() => ++_row < rows.Length;
    public override bool NextResult() => false;
    public override bool GetBoolean(int ordinal) => Convert.ToBoolean(GetValue(ordinal));
    public override byte GetByte(int ordinal) => Convert.ToByte(GetValue(ordinal));
    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();
    public override char GetChar(int ordinal) => Convert.ToChar(GetValue(ordinal));
    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) => throw new NotSupportedException();
    public override string GetDataTypeName(int ordinal) => GetFieldType(ordinal).Name;
    public override DateTime GetDateTime(int ordinal) => Convert.ToDateTime(GetValue(ordinal));
    public override decimal GetDecimal(int ordinal) => Convert.ToDecimal(GetValue(ordinal));
    public override double GetDouble(int ordinal) => Convert.ToDouble(GetValue(ordinal));
    public override Type GetFieldType(int ordinal) => GetValue(ordinal).GetType();
    public override float GetFloat(int ordinal) => Convert.ToSingle(GetValue(ordinal));
    public override Guid GetGuid(int ordinal) => (Guid)GetValue(ordinal);
    public override short GetInt16(int ordinal) => Convert.ToInt16(GetValue(ordinal));
    public override int GetInt32(int ordinal) => Convert.ToInt32(GetValue(ordinal));
    public override long GetInt64(int ordinal) => Convert.ToInt64(GetValue(ordinal));
    public override string GetName(int ordinal) => "c" + ordinal;
    public override int GetOrdinal(string name) => int.Parse(name[1..]);
    public override string GetString(int ordinal) => Convert.ToString(GetValue(ordinal))!;
    public override object GetValue(int ordinal) => rows[_row][ordinal] ?? DBNull.Value;
    public override int GetValues(object[] values) { int count = Math.Min(values.Length, FieldCount); for (int i=0;i<count;i++) values[i]=GetValue(i); return count; }
    public override bool IsDBNull(int ordinal) => GetValue(ordinal) is DBNull;
    public override System.Collections.IEnumerator GetEnumerator() => rows.GetEnumerator();
    public override void Close() { }
}
