using System.Globalization;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Host services used by the legacy Access data manager. Jet/ADO itself remains a host
/// concern because the Delphi provider is not part of the portable C# layer.
/// </summary>
public interface IAccessDatabaseHost
{
    bool CreateAccessDatabase(string fileName, bool overwrite);
    bool TableExists(string fileName, string tableName);
    void CreateTable(string fileName, string tableName, string fieldDefinition);
    void CreateIndex(string fileName, string tableName, string indexName, string fieldName,
        bool unique, bool primary);
    IReadOnlyList<string> GetTableList(string fileName);
    IAccessDatabaseRuntime CreateRuntime(string connectionString);
    void Log(string message);
}

public interface IAccessDatabaseRuntime : IDisposable
{
    string ConnectionString { get; set; }
    bool LoginPrompt { get; set; }
    bool KeepConnection { get; set; }
    bool Connected { get; }
    void Connect();
    void Disconnect();
    IAccessQuery CreateQuery();
}

public interface IAccessQuery : IDisposable
{
    bool Prepared { get; set; }
    int RecordCount { get; }
    object? NativeQuery { get; }
    object? Parameters { get; }
    object? GetField(string name);
    void ClearSql();
    void AddSql(string sql);
    void Open();
    void Next();
    void Close();
    void Execute();
}

/// <summary>Calls the legacy unit's COM apartment lifetime functions on Windows.</summary>
internal sealed class NativeDataManageComApartment : IDataManageComApartment
{
    public void Initialize()
    {
        if (OperatingSystem.IsWindows())
            _ = CoInitialize(0);
    }

    public void Uninitialize()
    {
        if (OperatingSystem.IsWindows())
            CoUninitialize();
    }

    [DllImport("ole32.dll")]
    private static extern int CoInitialize(nint reserved);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();
}

/// <summary>
/// A behavior-level port of DataManage.pas. Its current connection and query are unit
/// globals, shared by table wrappers from every live engine. Callers must use Lock/Unlock
/// around multi-step query work, as they did in Delphi.
/// </summary>
public sealed class TAccessEngine : IDisposable
{
    public const string ShopItemTable = "TBL_SHOPITEM";
    public const string ShopItemFields =
        "FLD_ITEMTYPE\t\t TINYINT      NOT NULL," +
        "FLD_ITEMNAME\t\t CHAR(14)\t    NOT NULL," +
        "FLD_ITEMPRICE   INT          NOT NULL," +
        "FLD_IMAGEINDEX  INT          NOT NULL," +
        "FLD_IMAGECOUNT  INT          NOT NULL," +
        "FLD_ITEMMEMO1\t CHAR(18)\t    NULL," +
        "FLD_ITEMMEMO2   BINARY(150)  NULL";
    private const string JetConnectionFormat =
        "Provider=Microsoft.Jet.OLEDB.4.0;Data Source={0};Persist Security Info=False";
    private static readonly object SharedStateGate = new();
    private static readonly List<SharedDatabaseState> SharedStates = new();

    private readonly IAccessDatabaseHost _host;
    private readonly IDataManageComApartment _comApartment;
    private readonly object _criticalSection = new();
    private readonly List<TableEntry> _tables = new();
    private readonly SharedDatabaseState _databaseState;
    private int _disposeState;

    public TAccessEngine(string fileName, IAccessDatabaseHost host,
        IDataManageComApartment? comApartment = null)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        _host = host ?? throw new ArgumentNullException(nameof(host));
        FileName = fileName;
        _comApartment = comApartment ?? new NativeDataManageComApartment();
        _comApartment.Initialize();

        IAccessDatabaseRuntime? pendingConnection = null;
        IAccessQuery? pendingQuery = null;
        SharedDatabaseState? pendingState = null;
        try
        {
            // CreateAccessDB's Boolean result was intentionally ignored by the source unit.
            _host.CreateAccessDatabase(fileName, overwrite: false);
            if (!_host.TableExists(fileName, ShopItemTable))
            {
                _host.CreateTable(fileName, ShopItemTable, ShopItemFields);
                _host.CreateIndex(fileName, ShopItemTable, "iFLD_ITEMNAME", "FLD_ITEMNAME",
                    unique: true, primary: true);
            }

            foreach (string table in _host.GetTableList(fileName))
                _tables.Add(new TableEntry(table, new TAccessTable(this, table)));

            string connectionString = FormatConnectionString(fileName);
            pendingConnection = _host.CreateRuntime(connectionString);
            pendingConnection.ConnectionString = connectionString;
            pendingConnection.LoginPrompt = false;
            pendingConnection.KeepConnection = true;
            pendingQuery = pendingConnection.CreateQuery();
            pendingQuery.Prepared = true;
            SharedDatabaseState state = new(pendingConnection, pendingQuery);
            pendingState = state;
            pendingConnection = null;
            pendingQuery = null;
            lock (SharedStateGate)
                SharedStates.Add(state);

            try
            {
                state.Connection.Connect();
            }
            catch
            {
                // The Delphi constructor logs and leaves the engine available for a later Connect.
                _host.Log("[Exception] TAccessEngine ADOConnection:Connected");
            }

            _databaseState = state;
            pendingState = null;
        }
        catch
        {
            try
            {
                foreach (TableEntry entry in _tables)
                    entry.Table?.Dispose();
                _tables.Clear();

                if (pendingState is not null)
                {
                    lock (SharedStateGate)
                        SharedStates.Remove(pendingState);
                    pendingState.Dispose();
                }
                else
                {
                    try
                    {
                        pendingQuery?.Dispose();
                    }
                    finally
                    {
                        pendingConnection?.Dispose();
                    }
                }
            }
            finally
            {
                _comApartment.Uninitialize();
            }
            throw;
        }
    }

    public string FileName { get; }
    public IAccessQuery ADOQuery => CurrentDatabaseState.Query;

    public void Lock()
    {
        ThrowIfDisposed();
        // Monitor has the recursive behavior of a Win32 critical section.
        Monitor.Enter(_criticalSection);
    }

    public void Unlock()
    {
        Monitor.Exit(_criticalSection);
    }

    public bool LoadTable(string tableName)
    {
        ThrowIfDisposed();
        return _host.TableExists(FileName, tableName);
    }

    public void CreateTable(string tableName, string sql)
    {
        ThrowIfDisposed();
        if (!_host.TableExists(FileName, tableName))
            _host.CreateTable(FileName, tableName, sql);
    }

    public bool Connect()
    {
        ThrowIfDisposed();
        SharedDatabaseState state = CurrentDatabaseState;
        if (state.Connection.Connected)
            return true;

        state.Connection.ConnectionString = FormatConnectionString(FileName);
        state.Connection.LoginPrompt = false;
        state.Connection.KeepConnection = true;
        state.Query.Prepared = true;
        try
        {
            state.Connection.Connect();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public void Disconnect()
    {
        ThrowIfDisposed();
        SharedDatabaseState state = CurrentDatabaseState;
        state.Connection.Disconnect();
        state.Connection.KeepConnection = false;
        state.Query.Prepared = false;
    }

    public TAccessTable? GetTable(string tableName)
    {
        ThrowIfDisposed();
        // TStringList lookup in this unit used exact string equality.
        return _tables.FirstOrDefault(entry => string.Equals(entry.Name, tableName,
            StringComparison.Ordinal))?.Table;
    }

    /// <summary>Replaces an existing table wrapper and takes ownership of the new wrapper.</summary>
    public void SetTable(string tableName, TAccessTable? value)
    {
        ThrowIfDisposed();
        for (int i = 0; i < _tables.Count; i++)
        {
            TableEntry entry = _tables[i];
            if (!string.Equals(entry.Name, tableName, StringComparison.Ordinal))
                continue;
            entry.Table?.Dispose();
            entry.Table = value;
            return;
        }
    }

    internal IAccessQuery Query => CurrentDatabaseState.Query;

    private SharedDatabaseState CurrentDatabaseState
    {
        get
        {
            ThrowIfDisposed();
            lock (SharedStateGate)
            {
                if (SharedStates.Count == 0)
                    throw new ObjectDisposedException(nameof(TAccessEngine));
                return SharedStates[^1];
            }
        }
    }

    private static string FormatConnectionString(string fileName) =>
        string.Format(CultureInfo.InvariantCulture, JetConnectionFormat, fileName);

    internal void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposeState) != 0, this);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposeState, 1) != 0)
            return;
        try
        {
            foreach (TableEntry entry in _tables)
                entry.Table?.Dispose();
            _tables.Clear();

            lock (SharedStateGate)
                SharedStates.Remove(_databaseState);

            _databaseState.Dispose();
        }
        finally
        {
            _comApartment.Uninitialize();
        }
    }

    private sealed class SharedDatabaseState(IAccessDatabaseRuntime connection, IAccessQuery query) : IDisposable
    {
        private int _disposeState;

        public IAccessDatabaseRuntime Connection { get; } = connection;
        public IAccessQuery Query { get; } = query;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposeState, 1) != 0)
                return;
            try
            {
                Query.Dispose();
            }
            finally
            {
                Connection.Dispose();
            }
        }
    }

    private sealed class TableEntry(string name, TAccessTable? table)
    {
        public string Name { get; } = name;
        public TAccessTable? Table { get; set; } = table;
    }
}

public sealed class TAccessTable : IDisposable
{
    private readonly TAccessEngine _engine;
    private int _disposeState;

    public TAccessTable(TAccessEngine engine, string tableName)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        TableName = tableName ?? throw new ArgumentNullException(nameof(tableName));
    }

    public string TableName { get; }
    public int Count { get { ThrowIfDisposed(); return _engine.Query.RecordCount; } }
    public object? this[string field] { get { ThrowIfDisposed(); return _engine.Query.GetField(field); } }
    public object? Parameters { get { ThrowIfDisposed(); return _engine.Query.Parameters; } }
    public IAccessQuery ADOQuery { get { ThrowIfDisposed(); return _engine.Query; } }

    public void ClearSQL() { ThrowIfDisposed(); _engine.Query.ClearSql(); }
    public void AddSQL(string sql) { ThrowIfDisposed(); _engine.Query.AddSql(sql); }
    public void OpenSQL() { ThrowIfDisposed(); _engine.Query.Open(); }
    public void NextSQL() { ThrowIfDisposed(); _engine.Query.Next(); }
    public void CloseSQL() { ThrowIfDisposed(); _engine.Query.Close(); }
    public void ExecSQL() { ThrowIfDisposed(); _engine.Query.Execute(); }
    public void Lock() { ThrowIfDisposed(); _engine.Lock(); }
    public void Unlock() => _engine.Unlock();

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposeState) != 0, this);
    public void Dispose() => Interlocked.Exchange(ref _disposeState, 1);
}
