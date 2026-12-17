using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

CheckSourceContract();
ValidateConstructionAndQueryForwarding();
ValidateTableCacheAndOwnership();
ValidateConnectionLifecycle();
ValidateExplicitLockingAndReentrancy();
ValidateSharedStateAndDisposal();
ValidateFailureCleanup();
Console.WriteLine("Wave 39/014 DataManage ownership, cleanup, locking, and lifecycle checks passed.");

static void CheckSourceContract()
{
    string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DataManage.pas"));
    Check(source.Contains("DBQry: TADOQuery;", StringComparison.Ordinal) &&
          source.Contains("ADOConnection: TADOConnection;", StringComparison.Ordinal),
        "Delphi stores the current query and connection in unit globals");
    Check(source.Contains("if not TableExists(m_sFileName, g_sShopItemTable) then begin", StringComparison.Ordinal) &&
          source.Contains("CreateAccessIndex(FileName, g_sShopItemTable, 'iFLD_ITEMNAME'", StringComparison.Ordinal),
        "Delphi creates the missing shop table and its unique primary index");
    Check(source.Contains("DBQry.Connection := ADOConnection;", StringComparison.Ordinal) &&
          source.Contains("DBQry.Prepared := True;", StringComparison.Ordinal),
        "Delphi binds and prepares the current query before connecting");
    Check(source.Contains("if Table = TableList.Strings[I] then begin", StringComparison.Ordinal) &&
          source.Contains("TAccessTable(TableList.Objects[I]).Free;", StringComparison.Ordinal),
        "Delphi uses exact table-name lookup and frees the old wrapper on replacement");
    Check(source.Contains("EnterCriticalSection(m_UserCriticalSection);", StringComparison.Ordinal) &&
          source.Contains("LeaveCriticalSection(m_UserCriticalSection);", StringComparison.Ordinal) &&
          source.Contains("AccessEngine.Lock;", StringComparison.Ordinal) &&
          source.Contains("AccessEngine.UnLock;", StringComparison.Ordinal),
        "Delphi exposes a recursive critical section and forwards table locks");
}

static void ValidateConstructionAndQueryForwarding()
{
    const string expectedShopFields =
        "FLD_ITEMTYPE\t\t TINYINT      NOT NULL," +
        "FLD_ITEMNAME\t\t CHAR(14)\t    NOT NULL," +
        "FLD_ITEMPRICE   INT          NOT NULL," +
        "FLD_IMAGEINDEX  INT          NOT NULL," +
        "FLD_IMAGECOUNT  INT          NOT NULL," +
        "FLD_ITEMMEMO1\t CHAR(18)\t    NULL," +
        "FLD_ITEMMEMO2   BINARY(150)  NULL";

    var host = new FakeHost("Audit");
    var apartment = new FakeApartment();
    {
        using var engine = new TAccessEngine("shop.mdb", host, apartment);
        FakeRuntime runtime = host.Runtime ?? throw new InvalidOperationException("Runtime was not created.");
        FakeQuery query = host.Query ?? throw new InvalidOperationException("Query was not created.");

        Check(host.CreateDatabaseCalls == 1 && host.LastDatabaseFile == "shop.mdb" && !host.LastOverwrite,
            "CreateAccessDatabase receives the source file and overwrite=false");
        Check(TAccessEngine.ShopItemFields == expectedShopFields,
            "shop field definition matches DataManage.pas byte-for-byte");
        Check(host.CreatedTables.Count == 1 && host.CreatedTables[0] ==
              (TAccessEngine.ShopItemTable, expectedShopFields),
            "missing shop table is created with the exact Delphi schema");
        Check(host.CreatedIndexes.Count == 1 &&
              host.CreatedIndexes[0] == ("TBL_SHOPITEM", "iFLD_ITEMNAME", "FLD_ITEMNAME", true, true),
            "shop unique primary index matches Delphi");
        Check(runtime.ConnectionString ==
              "Provider=Microsoft.Jet.OLEDB.4.0;Data Source=shop.mdb;Persist Security Info=False" &&
              !runtime.LoginPrompt && runtime.KeepConnection && runtime.Connected && query.Prepared,
            "Jet connection defaults and the initial connect match Delphi");
        Check(apartment.InitializeCount == 1 && apartment.UninitializeCount == 0,
            "construction initializes the COM apartment once");

        Check(engine.LoadTable("TBL_SHOPITEM") && engine.LoadTable("Audit") && !engine.LoadTable("audit"),
            "LoadTable forwards exact table-existence checks without caching");
        Check(engine.GetTable("TBL_SHOPITEM") is not null && engine.GetTable("Audit") is not null &&
              engine.GetTable("tbl_shopitem") is null,
            "table cache lookup is exact and case-sensitive");

        TAccessTable shop = engine.GetTable("TBL_SHOPITEM")!;
        TAccessTable audit = engine.GetTable("Audit")!;
        Check(ReferenceEquals(shop.ADOQuery, query) && ReferenceEquals(audit.ADOQuery, query) &&
              ReferenceEquals(engine.ADOQuery, query),
            "all wrappers and the engine forward to the current unit-global query");

        shop.ClearSQL();
        shop.AddSQL("select * from items");
        shop.OpenSQL();
        Check(shop.Count == FakeQuery.DefaultRecordCount &&
              Equals(shop["Name"], "field:Name") &&
              ReferenceEquals(shop.Parameters, query),
            "Count, fields, and Parameters forward to the current query");
        shop.NextSQL();
        shop.CloseSQL();
        shop.ClearSQL();
        shop.AddSQL("delete from items");
        shop.ExecSQL();
        Check(query.Sql.SequenceEqual(["delete from items"]) &&
              query.OpenCalls == 1 && query.NextCalls == 1 && query.CloseCalls == 1 &&
              query.ExecuteCalls == 1 && !query.Opened,
            "SQL and record navigation forward in source order");
    }

    Check(apartment.UninitializeCount == 1, "engine disposal pairs the COM apartment");
    Check(host.Runtime is { DisposeAttempts: 1, DisposeCompletions: 1 } &&
          host.Query is { DisposeAttempts: 1, DisposeCompletions: 1 },
        "engine disposal frees the query and then the runtime exactly once");
}

static void ValidateTableCacheAndOwnership()
{
    var host = new FakeHost("Audit");
    var apartment = new FakeApartment();
    {
        using var engine = new TAccessEngine("cache.mdb", host, apartment);
        TAccessTable original = engine.GetTable("Audit")!;
        var replacement = new TAccessTable(engine, "Audit");

        engine.SetTable("Audit", replacement);
        Check(ReferenceEquals(engine.GetTable("Audit"), replacement),
            "SetTable replaces an existing cached wrapper");
        CheckThrows<ObjectDisposedException>(() => _ = original.ADOQuery,
            "SetTable disposes the previous wrapper owned by the engine");
        original.Dispose();
        Check(original.TableName == "Audit", "wrapper disposal is idempotent");

        var stray = new TAccessTable(engine, "Ghost");
        engine.SetTable("Missing", stray);
        Check(engine.GetTable("Missing") is null && ReferenceEquals(stray.ADOQuery, host.Query),
            "SetTable ignores a missing cache slot and does not take ownership");

        engine.SetTable("Audit", stray);
        Check(ReferenceEquals(engine.GetTable("Audit"), stray),
            "a wrapper can be attached to an existing cache slot");
        CheckThrows<ObjectDisposedException>(() => _ = replacement.ADOQuery,
            "attaching a replacement frees the prior wrapper");

        engine.SetTable("Audit", null);
        Check(engine.GetTable("Audit") is null, "nil assignment keeps the cache entry but clears its value");
        CheckThrows<ObjectDisposedException>(() => _ = stray.ADOQuery,
            "nil assignment takes ownership and disposes the replaced wrapper");

        engine.CreateTable("Dynamic", "CREATE TABLE Dynamic (ID INT)");
        Check(host.Tables.Contains("Dynamic", StringComparer.Ordinal) && engine.LoadTable("Dynamic"),
            "CreateTable creates a missing physical table");
        Check(engine.GetTable("Dynamic") is null,
            "CreateTable does not mutate the constructor-time wrapper cache");
        engine.CreateTable("Dynamic", "should not be issued");
        Check(host.CreatedTables.Count(entry => entry.Name == "Dynamic") == 1,
            "CreateTable is a no-op when the physical table already exists");
    }

    Check(apartment.UninitializeCount == 1, "cache fixture disposes its COM apartment once");
}

static void ValidateConnectionLifecycle()
{
    var host = new FakeHost("Audit");
    var apartment = new FakeApartment();
    {
        using var engine = new TAccessEngine("lifecycle.mdb", host, apartment);
        FakeRuntime runtime = host.Runtime!;
        FakeQuery query = host.Query!;

        int connectCalls = runtime.ConnectAttempts;
        Check(engine.Connect() && runtime.ConnectAttempts == connectCalls,
            "Connect returns true immediately when the global connection is already open");

        engine.Disconnect();
        Check(!runtime.Connected && !runtime.KeepConnection && !query.Prepared &&
              runtime.DisconnectCalls == 1,
            "Disconnect clears the same three states as Delphi");

        runtime.ConnectionString = "stale";
        runtime.LoginPrompt = true;
        runtime.KeepConnection = false;
        runtime.FailConnect = true;
        Check(!engine.Connect(),
            "a failed reconnect returns false without escaping");
        Check(runtime.ConnectionString ==
              "Provider=Microsoft.Jet.OLEDB.4.0;Data Source=lifecycle.mdb;Persist Security Info=False" &&
              !runtime.LoginPrompt && runtime.KeepConnection && query.Prepared && !runtime.Connected,
            "reconnect restores connection defaults and prepares the query before attempting connect");

        runtime.FailConnect = false;
        Check(engine.Connect() && runtime.Connected && query.Prepared,
            "a later reconnect succeeds with the restored global state");
    }

    var failedHost = new FakeHost("Audit") { FailInitialConnect = true };
    var failedApartment = new FakeApartment();
    {
        using var failedEngine = new TAccessEngine("offline.mdb", failedHost, failedApartment);
        Check(!failedHost.Runtime!.Connected && failedHost.Query!.Prepared,
            "initial connect failure leaves the engine available for a later connect");
        Check(failedHost.Logs.SequenceEqual(["[Exception] TAccessEngine ADOConnection:Connected"]),
            "initial connect failure logs the exact Delphi message");
        Check(!failedEngine.Connect() && failedHost.Logs.Count == 1,
            "the empty catch in reconnect does not add another log entry");
    }
    Check(failedApartment.UninitializeCount == 1, "failed-connect engine still pairs COM teardown");
}

static void ValidateExplicitLockingAndReentrancy()
{
    var host = new FakeHost("Audit");
    var apartment = new FakeApartment();
    using var engine = new TAccessEngine("locks.mdb", host, apartment);
    TAccessTable table = engine.GetTable("Audit")!;
    FakeQuery query = host.Query!;

    engine.Lock();
    try
    {
        engine.Lock();
        try
        {
            table.Lock();
            table.Unlock();
        }
        finally
        {
            engine.Unlock();
        }
    }
    finally
    {
        engine.Unlock();
    }

    using var started = new ManualResetEventSlim(false);
    using var entered = new ManualResetEventSlim(false);
    engine.Lock();
    Task contender = Task.Run(() =>
    {
        started.Set();
        engine.Lock();
        try
        {
            entered.Set();
        }
        finally
        {
            engine.Unlock();
        }
    });
    bool contenderStarted = started.Wait(TimeSpan.FromSeconds(3));
    bool stayedBlocked = !entered.Wait(TimeSpan.FromMilliseconds(200));
    engine.Unlock();
    bool eventuallyEntered = entered.Wait(TimeSpan.FromSeconds(3));
    contender.GetAwaiter().GetResult();
    Check(contenderStarted && stayedBlocked && eventuallyEntered,
        "the engine lock provides mutual exclusion across threads");

    query.OnOpen = () =>
    {
        engine.Lock();
        try
        {
            query.AddSql("nested");
        }
        finally
        {
            engine.Unlock();
        }
    };
    query.ClearSql();
    query.AddSql("outer");
    engine.Lock();
    try
    {
        table.OpenSQL();
    }
    finally
    {
        engine.Unlock();
    }
    Check(query.Sql.SequenceEqual(["outer", "nested"]),
        "a same-thread query callback can re-enter the recursive critical section");

    engine.Dispose();
    CheckThrows<ObjectDisposedException>(() => engine.Lock(),
        "a disposed engine rejects a new lock");
    engine.Dispose();
    Check(apartment.UninitializeCount == 1, "reentrant and repeated disposal still uninitializes COM once");
}

static void ValidateSharedStateAndDisposal()
{
    var hostA = new FakeHost("Audit");
    var hostB = new FakeHost("Audit");
    var apartmentA = new FakeApartment();
    var apartmentB = new FakeApartment();
    var engineA = new TAccessEngine("a.mdb", hostA, apartmentA);
    var engineB = new TAccessEngine("b.mdb", hostB, apartmentB);
    TAccessTable tableA = engineA.GetTable("Audit")!;
    FakeRuntime runtimeA = hostA.Runtime ?? throw new InvalidOperationException("hostA runtime missing");
    FakeQuery queryA = hostA.Query ?? throw new InvalidOperationException("hostA query missing");
    FakeRuntime runtimeB = hostB.Runtime ?? throw new InvalidOperationException("hostB runtime missing");
    FakeQuery queryB = hostB.Query ?? throw new InvalidOperationException("hostB query missing");

    Check(ReferenceEquals(tableA.ADOQuery, queryB) &&
          ReferenceEquals(engineA.ADOQuery, queryB) &&
          ReferenceEquals(engineB.ADOQuery, queryB),
        "a newer engine becomes the current unit-global database state");
    engineA.Disconnect();
    Check(!runtimeB.Connected && !runtimeB.KeepConnection && !queryB.Prepared &&
          runtimeA.Connected && queryA.Prepared,
        "an older engine's Disconnect mutates only the current global database state");
    Check(engineA.Connect() && runtimeB.Connected && queryB.Prepared &&
          runtimeB.ConnectionString ==
          "Provider=Microsoft.Jet.OLEDB.4.0;Data Source=a.mdb;Persist Security Info=False" &&
          runtimeA.Connected && queryA.Prepared,
        "an older engine's Connect reconnects the current global state with the calling engine's file name");
    engineB.Dispose();
    Check(ReferenceEquals(tableA.ADOQuery, queryA) && runtimeA.Connected,
        "disposing the newest engine restores the prior live state instead of leaving a dangling global");
    Check(queryB.DisposeAttempts == 1 && runtimeB.DisposeAttempts == 1 &&
          queryA.DisposeAttempts == 0,
        "only the disposed engine's runtime and query are released");
    engineA.Dispose();
    engineA.Dispose();
    engineB.Dispose();
    Check(apartmentA.UninitializeCount == 1 && apartmentB.UninitializeCount == 1 &&
          queryA.DisposeAttempts == 1 && runtimeA.DisposeAttempts == 1,
        "repeated engine disposal is idempotent");

    var olderHost = new FakeHost("Audit");
    var newerHost = new FakeHost("Audit");
    var older = new TAccessEngine("older.mdb", olderHost, new FakeApartment());
    var newer = new TAccessEngine("newer.mdb", newerHost, new FakeApartment());
    TAccessTable newerTable = newer.GetTable("Audit")!;
    FakeRuntime olderRuntime = olderHost.Runtime ?? throw new InvalidOperationException("older runtime missing");
    FakeQuery olderQuery = olderHost.Query ?? throw new InvalidOperationException("older query missing");
    FakeRuntime newerRuntime = newerHost.Runtime ?? throw new InvalidOperationException("newer runtime missing");
    FakeQuery newerQuery = newerHost.Query ?? throw new InvalidOperationException("newer query missing");
    older.Dispose();
    Check(ReferenceEquals(newerTable.ADOQuery, newerQuery) && newerRuntime.Connected,
        "disposing an older engine does not disturb the current newer global state");
    newer.Dispose();
    Check(olderRuntime.DisposeAttempts == 1 && olderQuery.DisposeAttempts == 1 &&
          newerRuntime.DisposeAttempts == 1 && newerQuery.DisposeAttempts == 1,
        "all retained shared states are released when their owners dispose");

    var reentrantHost = new FakeHost("Audit");
    var reentrantApartment = new FakeApartment();
    var reentrant = new TAccessEngine("reentrant.mdb", reentrantHost, reentrantApartment);
    reentrantHost.Query!.OnDispose = () => reentrant.Dispose();
    reentrant.Dispose();
    Check(reentrantHost.Query.DisposeAttempts == 1 &&
          reentrantHost.Runtime!.DisposeAttempts == 1 &&
          reentrantApartment.UninitializeCount == 1,
        "re-entering Dispose from a query teardown callback is safely idempotent");

    var outerHost = new FakeHost("Audit");
    var nestedHost = new FakeHost("Audit");
    var outerApartment = new FakeApartment();
    var nestedApartment = new FakeApartment();
    TAccessEngine? nestedEngine = null;
    outerHost.OnConnect = _ =>
    {
        nestedEngine ??= new TAccessEngine("nested.mdb", nestedHost, nestedApartment);
    };
    var outerEngine = new TAccessEngine("outer.mdb", outerHost, outerApartment);
    TAccessEngine createdNested =
        nestedEngine ?? throw new InvalidOperationException("Connect callback did not create a nested engine");
    Check(ReferenceEquals(outerEngine.ADOQuery, nestedHost.Query) &&
          ReferenceEquals(createdNested.ADOQuery, nestedHost.Query),
        "an engine created during initial Connect remains the current global state, as in Delphi");
    outerEngine.Dispose();
    Check(ReferenceEquals(createdNested.ADOQuery, nestedHost.Query),
        "disposing the outer engine does not disturb the re-entrantly created current state");
    createdNested.Dispose();

    var throwingHost = new FakeHost("Audit");
    var throwingApartment = new FakeApartment();
    var throwingEngine = new TAccessEngine("throw-dispose.mdb", throwingHost, throwingApartment);
    throwingHost.Query!.ThrowOnDispose = true;
    CheckThrows<InvalidOperationException>(() => throwingEngine.Dispose(),
        "a query disposal exception propagates");
    Check(throwingHost.Runtime!.DisposeAttempts == 1 &&
          throwingHost.Runtime.DisposeCompletions == 1 &&
          throwingApartment.UninitializeCount == 1,
        "connection disposal and COM teardown still run when query disposal throws");
    throwingEngine.Dispose();
    Check(throwingHost.Query.DisposeAttempts == 1 && throwingHost.Runtime.DisposeAttempts == 1,
        "a failed teardown is not repeated by a later Dispose call");
}

static void ValidateFailureCleanup()
{
    var preparedHost = new FakeHost("Audit") { ThrowOnPreparedSet = true };
    var preparedApartment = new FakeApartment();
    CheckThrows<InvalidOperationException>(
        () => _ = new TAccessEngine("bad-prepared.mdb", preparedHost, preparedApartment),
        "Prepared setter failure aborts construction");
    Check(preparedHost.Query is { DisposeAttempts: 1, DisposeCompletions: 1 } &&
          preparedHost.Runtime is { DisposeAttempts: 1, DisposeCompletions: 1 } &&
          preparedApartment.InitializeCount == 1 && preparedApartment.UninitializeCount == 1,
        "partial construction after query creation releases the query, runtime, and COM apartment");

    var queryHost = new FakeHost("Audit") { ThrowOnCreateQuery = true };
    var queryApartment = new FakeApartment();
    CheckThrows<InvalidOperationException>(
        () => _ = new TAccessEngine("bad-query.mdb", queryHost, queryApartment),
        "CreateQuery failure aborts construction");
    Check(queryHost.Query is null &&
          queryHost.Runtime is { DisposeAttempts: 1, DisposeCompletions: 1 } &&
          queryApartment.UninitializeCount == 1,
        "a runtime whose query creation failed is still disposed");

    var logHost = new FakeHost("Audit") { FailInitialConnect = true, ThrowOnLog = true };
    var logApartment = new FakeApartment();
    CheckThrows<InvalidOperationException>(
        () => _ = new TAccessEngine("bad-log.mdb", logHost, logApartment),
        "a throwing connection-error logger aborts construction");
    Check(logHost.Logs.Count == 1 &&
          logHost.Query is { DisposeAttempts: 1, DisposeCompletions: 1 } &&
          logHost.Runtime is { DisposeAttempts: 1, DisposeCompletions: 1 } &&
          logApartment.UninitializeCount == 1,
        "failure inside the initial-connect catch still releases the created shared state");

    var databaseHost = new FakeHost("Audit") { ThrowOnCreateDatabase = true };
    var databaseApartment = new FakeApartment();
    CheckThrows<InvalidOperationException>(
        () => _ = new TAccessEngine("bad-db.mdb", databaseHost, databaseApartment),
        "CreateAccessDatabase failure aborts construction");
    Check(databaseHost.Runtime is null && databaseHost.Query is null &&
          databaseApartment.InitializeCount == 1 && databaseApartment.UninitializeCount == 1,
        "early host failure only needs to pair COM initialization");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

static void CheckThrows<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }
    catch (Exception ex)
    {
        throw new InvalidOperationException(
            "FAILED: " + message + " (unexpected " + ex.GetType().Name + ")", ex);
    }
    throw new InvalidOperationException("FAILED: " + message + " (no exception)");
}

sealed class FakeHost : IAccessDatabaseHost
{
    public FakeHost(params string[] tables)
    {
        Tables.AddRange(tables);
    }

    public List<string> Tables { get; } = [];
    public List<(string Name, string Sql)> CreatedTables { get; } = [];
    public List<(string Table, string Index, string Field, bool Unique, bool Primary)> CreatedIndexes { get; } = [];
    public List<string> Logs { get; } = [];
    public bool FailInitialConnect { get; init; }
    public bool ThrowOnCreateDatabase { get; init; }
    public bool ThrowOnCreateQuery { get; init; }
    public bool ThrowOnPreparedSet { get; init; }
    public bool ThrowOnLog { get; init; }
    public bool ThrowOnCreateTable { get; init; }
    public Action<FakeRuntime>? OnConnect { get; set; }
    public int CreateDatabaseCalls { get; private set; }
    public string LastDatabaseFile { get; private set; } = string.Empty;
    public bool LastOverwrite { get; private set; }
    public FakeRuntime? Runtime { get; private set; }
    public FakeQuery? Query { get; set; }

    public bool CreateAccessDatabase(string fileName, bool overwrite)
    {
        CreateDatabaseCalls++;
        LastDatabaseFile = fileName;
        LastOverwrite = overwrite;
        if (ThrowOnCreateDatabase)
            throw new InvalidOperationException("create-database");
        return false;
    }

    public bool TableExists(string fileName, string tableName) =>
        Tables.Contains(tableName, StringComparer.Ordinal);

    public void CreateTable(string fileName, string tableName, string fieldDefinition)
    {
        if (ThrowOnCreateTable)
            throw new InvalidOperationException("create-table");
        Tables.Add(tableName);
        CreatedTables.Add((tableName, fieldDefinition));
    }

    public void CreateIndex(string fileName, string tableName, string indexName, string fieldName,
        bool unique, bool primary) =>
        CreatedIndexes.Add((tableName, indexName, fieldName, unique, primary));

    public IReadOnlyList<string> GetTableList(string fileName) => Tables.ToArray();

    public IAccessDatabaseRuntime CreateRuntime(string connectionString)
    {
        Runtime = new FakeRuntime(this, connectionString) { FailConnect = FailInitialConnect };
        return Runtime;
    }

    public void Log(string message)
    {
        Logs.Add(message);
        if (ThrowOnLog)
            throw new InvalidOperationException("log");
    }

    internal void NotifyConnect(FakeRuntime runtime) => OnConnect?.Invoke(runtime);
}

sealed class FakeApartment : IDataManageComApartment
{
    public int InitializeCount { get; private set; }
    public int UninitializeCount { get; private set; }
    public void Initialize() => InitializeCount++;
    public void Uninitialize() => UninitializeCount++;
}

sealed class FakeRuntime : IAccessDatabaseRuntime
{
    private readonly FakeHost _host;
    private string _connectionString;
    private int _disposeAttempts;
    private int _disposeCompletions;

    public FakeRuntime(FakeHost host, string connectionString)
    {
        _host = host;
        _connectionString = connectionString;
    }

    public string ConnectionString
    {
        get => _connectionString;
        set
        {
            ConnectionStringSetCount++;
            _connectionString = value;
        }
    }

    public int ConnectionStringSetCount { get; private set; }
    public bool LoginPrompt { get; set; }
    public bool KeepConnection { get; set; }
    public bool Connected { get; private set; }
    public bool FailConnect { get; set; }
    public Action? OnDispose { get; set; }
    public int ConnectAttempts { get; private set; }
    public int DisconnectCalls { get; private set; }
    public int DisposeAttempts => Volatile.Read(ref _disposeAttempts);
    public int DisposeCompletions => Volatile.Read(ref _disposeCompletions);

    public void Connect()
    {
        ConnectAttempts++;
        if (FailConnect)
            throw new InvalidOperationException("connect");
        _host.NotifyConnect(this);
        Connected = true;
    }

    public void Disconnect()
    {
        DisconnectCalls++;
        Connected = false;
    }

    public IAccessQuery CreateQuery()
    {
        if (_host.ThrowOnCreateQuery)
            throw new InvalidOperationException("create-query");
        var query = new FakeQuery(_host.ThrowOnPreparedSet);
        _host.Query = query;
        return query;
    }

    public void Dispose()
    {
        Interlocked.Increment(ref _disposeAttempts);
        OnDispose?.Invoke();
        Interlocked.Increment(ref _disposeCompletions);
    }
}

sealed class FakeQuery : IAccessQuery
{
    public const int DefaultRecordCount = 17;

    private readonly bool _throwOnPreparedSet;
    private bool _prepared;
    private int _openCalls;
    private int _nextCalls;
    private int _closeCalls;
    private int _executeCalls;
    private int _disposeAttempts;
    private int _disposeCompletions;

    public FakeQuery(bool throwOnPreparedSet)
    {
        _throwOnPreparedSet = throwOnPreparedSet;
    }

    public bool Prepared
    {
        get => _prepared;
        set
        {
            PreparedSetCount++;
            if (_throwOnPreparedSet)
                throw new InvalidOperationException("prepared");
            _prepared = value;
        }
    }

    public int PreparedSetCount { get; private set; }
    public int RecordCount => DefaultRecordCount;
    public object? NativeQuery => this;
    public object? Parameters => this;
    public List<string> Sql { get; } = [];
    public bool Opened { get; private set; }
    public bool ThrowOnDispose { get; set; }
    public Action? OnOpen { get; set; }
    public Action? OnDispose { get; set; }
    public int OpenCalls => Volatile.Read(ref _openCalls);
    public int NextCalls => Volatile.Read(ref _nextCalls);
    public int CloseCalls => Volatile.Read(ref _closeCalls);
    public int ExecuteCalls => Volatile.Read(ref _executeCalls);
    public int DisposeAttempts => Volatile.Read(ref _disposeAttempts);
    public int DisposeCompletions => Volatile.Read(ref _disposeCompletions);

    public object? GetField(string name) => "field:" + name;
    public void ClearSql() => Sql.Clear();
    public void AddSql(string sql) => Sql.Add(sql);

    public void Open()
    {
        Interlocked.Increment(ref _openCalls);
        OnOpen?.Invoke();
        Opened = true;
    }

    public void Next() => Interlocked.Increment(ref _nextCalls);

    public void Close()
    {
        Interlocked.Increment(ref _closeCalls);
        Opened = false;
    }

    public void Execute() => Interlocked.Increment(ref _executeCalls);

    public void Dispose()
    {
        Interlocked.Increment(ref _disposeAttempts);
        OnDispose?.Invoke();
        if (ThrowOnDispose)
            throw new InvalidOperationException("query-dispose");
        Interlocked.Increment(ref _disposeCompletions);
    }
}
