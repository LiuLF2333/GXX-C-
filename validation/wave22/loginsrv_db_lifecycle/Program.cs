#nullable disable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.IO;
using GameOfGeeM2.CSharp.LoginSrv;

sealed class FailingConnection : DbConnection
{
    private ConnectionState _state = ConnectionState.Closed;
    public bool WasDisposed { get; private set; }
    public override string ConnectionString { get; set; } = "";
    public override string Database => "";
    public override string DataSource => "";
    public override string ServerVersion => "";
    public override ConnectionState State => _state;
    public override void Open() => _state = ConnectionState.Open;
    public override void Close() => _state = ConnectionState.Closed;
    public override void ChangeDatabase(string databaseName) { }
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
    protected override DbCommand CreateDbCommand() => new FailingCommand(this);
    protected override void Dispose(bool disposing) { WasDisposed = true; _state = ConnectionState.Closed; base.Dispose(disposing); }
}

sealed class FailingCommand : DbCommand
{
    private readonly DbConnection _connection;
    public FailingCommand(DbConnection connection) => _connection = connection;
    public override string CommandText { get; set; } = "";
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    protected override DbConnection DbConnection { get => _connection; set { } }
    protected override DbParameterCollection DbParameterCollection { get; } = new EmptyParameters();
    protected override DbTransaction DbTransaction { get; set; }
    public override bool DesignTimeVisible { get; set; }
    public override void Cancel() { }
    public override int ExecuteNonQuery() => throw new InvalidOperationException("schema failure");
    public override object ExecuteScalar() => throw new InvalidOperationException("schema failure");
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new DummyParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new InvalidOperationException("schema failure");
    sealed class EmptyParameters : DbParameterCollection
    {
        private readonly List<DbParameter> _items = new();
        public override int Count => _items.Count; public override object SyncRoot => this;
        public override int Add(object value) { _items.Add((DbParameter)value); return _items.Count - 1; }
        public override void AddRange(Array values) { foreach (object v in values) Add(v); }
        public override void Clear() => _items.Clear(); public override bool Contains(object value) => _items.Contains((DbParameter)value);
        public override bool Contains(string value) => false; public override void CopyTo(Array array, int index) => _items.ToArray().CopyTo(array, index);
        public override IEnumerator GetEnumerator() => _items.GetEnumerator(); public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
        public override int IndexOf(string parameterName) => -1; public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
        public override void Remove(object value) => _items.Remove((DbParameter)value); public override void RemoveAt(int index) => _items.RemoveAt(index);
        public override void RemoveAt(string parameterName) => throw new IndexOutOfRangeException();
        protected override DbParameter GetParameter(int index) => _items[index]; protected override DbParameter GetParameter(string parameterName) => throw new IndexOutOfRangeException();
        protected override void SetParameter(int index, DbParameter value) => _items[index] = value; protected override void SetParameter(string parameterName, DbParameter value) => throw new IndexOutOfRangeException();
    }
    sealed class DummyParameter : DbParameter
    {
        public override DbType DbType { get; set; } public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
        public override bool IsNullable { get; set; } public override string ParameterName { get; set; } = "";
        public override string SourceColumn { get; set; } = ""; public override DataRowVersion SourceVersion { get; set; }
        public override object Value { get; set; } public override bool SourceColumnNullMapping { get; set; } public override int Size { get; set; }
        public override void ResetDbType() { }
    }
}

static class Program
{
    static void Main()
    {
        string path = Path.Combine(Path.GetTempPath(), "login-srv-init-failure-" + Guid.NewGuid().ToString("N") + ".db");
        FailingConnection captured = null;
        using var store = new SqliteAccountDB(path, _ => captured = new FailingConnection());
        bool threw = false;
        try { store.Init(); } catch (Exception) { threw = true; }
        Check(threw, "schema failure propagates");
        Check(captured is { WasDisposed: true }, "failed initialization disposes connection");
        bool retryThrew = false;
        try { store.Init(); } catch (Exception) { retryThrew = true; }
        Check(retryThrew, "retry obtains a fresh connection after failure");
        Console.WriteLine("LoginSrv account DB lifecycle checks passed");
    }
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
}
