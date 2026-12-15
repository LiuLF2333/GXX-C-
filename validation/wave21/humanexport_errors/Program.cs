using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using GameOfGeeM2.CSharp.DBServer;

var errors = new List<string>();
RoleDbDiagnostics.MainOutMessage = message => errors.Add(message);
using var db = new MySqlRoleDatabase(
    new MySqlRoleDatabaseOptions("db", "user", "secret", "role", 3306),
    _ => new ThrowingConnection());
var source = new MySqlHumanExportDataSource(db);

Assert(source.SearchByLevel(10, 1).Count == 0, "SearchByLevel backend failures return an empty result");
Assert(source.GetMobileNumbers(false).Count == 0, "GetMobileNumbers backend failures return an empty result");
Assert(errors.Count == 2, "both backend failures are reported");
Assert(errors.All(message => message == "database unavailable"), "reported message preserves the backend exception text");

var injected = new List<Exception>();
var injectedSource = new MySqlHumanExportDataSource(db, injected.Add);
Assert(injectedSource.SearchByLevel(1, 1).Count == 0 && injected.Count == 1,
    "custom error reporter is invoked at the adapter boundary");
Console.WriteLine("HumanExport error semantics checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

#pragma warning disable WFO1000
sealed class ThrowingConnection : DbConnection
{
    private ConnectionState _state;
    [AllowNull] public override string ConnectionString { get; set; } = "";
    public override string Database => "role";
    public override string DataSource => "throwing";
    public override string ServerVersion => "1";
    public override ConnectionState State => _state;
    public override void ChangeDatabase(string databaseName) { }
    public override void Close() => _state = ConnectionState.Closed;
    public override void Open() => _state = ConnectionState.Open;
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
    protected override DbCommand CreateDbCommand() => new ThrowingCommand(this);
}
#pragma warning restore WFO1000

sealed class ThrowingCommand(DbConnection connection) : DbCommand
{
    private readonly ThrowingParameters _parameters = new();
    [AllowNull] public override string CommandText { get; set; } = "";
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    [AllowNull] protected override DbConnection DbConnection { get => connection; set { } }
    protected override DbParameterCollection DbParameterCollection => _parameters;
    protected override DbTransaction? DbTransaction { get; set; }
    public override void Cancel() { }
    public override int ExecuteNonQuery() => throw new InvalidOperationException("database unavailable");
    public override object ExecuteScalar() => throw new InvalidOperationException("database unavailable");
    public override void Prepare() { }
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new InvalidOperationException("database unavailable");
    protected override DbParameter CreateDbParameter() => new ThrowingParameter();
}

sealed class ThrowingParameter : DbParameter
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

sealed class ThrowingParameters : DbParameterCollection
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
    public override void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));
    protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value) { int index = IndexOf(parameterName); if (index < 0) Add(value); else _items[index] = value; }
}
