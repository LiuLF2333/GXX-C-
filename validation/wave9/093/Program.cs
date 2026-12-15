using System.Data;
using System.Data.Common;
using GameOfGeeM2.CSharp.LoginSrv;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MySqlAccountDB.pas"));
foreach (string method in new[] { "DoGetAccount", "DoGetAccountByQuick", "DoGetAccountByPhone" })
{
    int start = delphi.IndexOf("function TMySqlAccountDB." + method, StringComparison.Ordinal);
    Check(start >= 0, $"Delphi declares {method}");
    int end = delphi.IndexOf("\nfunction TMySqlAccountDB.", start + 1, StringComparison.Ordinal);
    if (end < 0) end = delphi.IndexOf("\nprocedure TMySqlAccountDB.", start + 1, StringComparison.Ordinal);
    if (end < 0) end = delphi.Length;
    string body = delphi[start..end];
    int missExit = body.IndexOf("Result := False", StringComparison.Ordinal);
    int fetch = body.IndexOf(".Fetch then", StringComparison.Ordinal);
    Check(missExit >= 0 && fetch > missExit, $"{method} starts false and only maps after a row fetch");
}

var connection = new ProbeConnection();
var config = new MySqlAccountDbConfig("localhost", 3306, "test", "test", "accounts");
using var store = new MySqlAccountDatabase(config, _ => connection);
store.Initialize();

var original = new MySqlAccountInfo { AccountName = "existing", Password = "keep-me" };
MySqlAccountInfo target = original;
Check(!store.TryGetAccount("missing", ref target), "account miss returns false");
Check(ReferenceEquals(original, target) && target.Password == "keep-me", "account miss preserves the caller's instance and contents");
Check(!store.TryGetAccountByPhone("missing", ref target), "phone miss returns false");
Check(ReferenceEquals(original, target), "phone miss preserves the caller's instance");
Check(!store.TryGetAccountByQuick("missing", "id", ref target), "quick-login miss returns false");
Check(ReferenceEquals(original, target), "quick-login miss preserves the caller's instance");

connection.ReturnRow = true;
Check(store.TryGetAccount("found", ref target), "account hit returns true");
Check(!ReferenceEquals(original, target) && target.AccountName == "loaded" && target.Password == "mapped-password",
    "account hit replaces the output with the mapped row");
Check(store.TryGetAccountByPhone("phone", ref target) && target.AccountName == "loaded", "phone hit maps the row");
Check(store.TryGetAccountByQuick("uid", "cid", ref target) && target.Uid == "uid-value" && target.Cid == "cid-value",
    "quick-login hit maps both IDs");

connection.ReturnRow = false;
Check(!store.GetAccount("missing", out MySqlAccountInfo empty) && empty.AccountName == "",
    "existing out API retains its blank-object-on-miss behavior");

using var facade = new AccountDatabase<MySqlAccountInfo>("accounts", new MySqlAccountDatabaseBackend(store));
facade.Init();
target = original;
Check(!facade.TryGetAccount("missing", ref target), "facade miss returns false");
Check(ReferenceEquals(original, target), "facade miss preserves the existing var-style output");

var messages = new List<string>();
facade.ErrorSink = messages.Add;
connection.ThrowOnSelect = true;
Check(!facade.TryGetAccount("failure", ref target), "facade reports a query failure as false");
Check(ReferenceEquals(original, target) && messages.SequenceEqual(new[] { "query failed" }),
    "query failure preserves the output and is reported");

Console.WriteLine("Wave9/093 MySQL account miss-output compatibility checks passed against the production store and facade.");

sealed class ProbeConnection : DbConnection
{
    private ConnectionState _state;
    public bool ReturnRow { get; set; }
    public bool ThrowOnSelect { get; set; }
    [System.Diagnostics.CodeAnalysis.AllowNull] public override string ConnectionString { get; set; } = "";
    public override string Database => "accounts";
    public override string DataSource => "probe";
    public override string ServerVersion => "1";
    public override ConnectionState State => _state;
    public override void ChangeDatabase(string databaseName) { }
    public override void Close() => _state = ConnectionState.Closed;
    public override void Open() => _state = ConnectionState.Open;
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
    protected override DbCommand CreateDbCommand() => new ProbeCommand(this);

    internal DbDataReader ExecuteReader(string sql)
    {
        if (ThrowOnSelect) throw new InvalidOperationException("query failed");
        int count = sql.Contains(", UID, CID", StringComparison.Ordinal) ? 23 : 21;
        var table = new DataTable();
        for (int i = 0; i < count; i++) table.Columns.Add("c" + i, typeof(object));
        if (ReturnRow)
        {
            object[] values = new object[count];
            for (int i = 0; i < count; i++) values[i] = "";
            values[0] = "loaded";
            values[1] = 1;
            values[2] = "mapped-password";
            values[14] = 20260101;
            values[15] = 20261213;
            values[17] = 42;
            values[18] = 123L;
            values[19] = 3;
            if (count == 23) { values[21] = "uid-value"; values[22] = "cid-value"; }
            table.Rows.Add(values);
        }
        return table.CreateDataReader();
    }
}

sealed class ProbeCommand(ProbeConnection connection) : DbCommand
{
    private readonly ProbeParameters _parameters = new();
    [System.Diagnostics.CodeAnalysis.AllowNull] public override string CommandText { get; set; } = "";
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    [System.Diagnostics.CodeAnalysis.AllowNull] protected override DbConnection DbConnection { get => connection; set { } }
    protected override DbParameterCollection DbParameterCollection => _parameters;
    protected override DbTransaction? DbTransaction { get; set; }
    public override void Cancel() { }
    public override int ExecuteNonQuery() => 0;
    public override object? ExecuteScalar() => 1;
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new ProbeParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => connection.ExecuteReader(CommandText);
}

sealed class ProbeParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    [System.Diagnostics.CodeAnalysis.AllowNull] public override string ParameterName { get; set; } = "";
    [System.Diagnostics.CodeAnalysis.AllowNull] public override string SourceColumn { get; set; } = "";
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
    protected override void SetParameter(string parameterName, DbParameter value)
    {
        int index = IndexOf(parameterName);
        if (index < 0) Add(value); else _items[index] = value;
    }
}
