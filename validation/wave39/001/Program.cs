using System.Reflection;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

Action<string> previousOutput = M2Diagnostics.Output;
var diagnostics = new List<string>();
M2Diagnostics.Output = diagnostics.Add;
try
{
    CheckSourceContracts();
    CheckLegacyBackwardCompatibility(diagnostics);
    CheckStructuredProjection(diagnostics);
    CheckNullAndEmptyBoundaries(diagnostics);
    CheckExceptionBoundaries(diagnostics);
    CheckPolicyProviderInteraction(diagnostics);
    CheckDirectProviderSlices(diagnostics);
    CheckProductionProviderAdapter(diagnostics);
}
finally
{
    M2Diagnostics.Output = previousOutput;
}

Console.WriteLine("Wave 39/001 TStorageDB.GetAllHumans structured projection checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static void CheckNoDiagnostics(List<string> diagnostics, string message)
{
    Check(diagnostics.Count == 0, message + ": " + string.Join(" | ", diagnostics));
    diagnostics.Clear();
}

static void CheckWrapperDiagnostic(List<string> diagnostics, string expectedSubstring, string message)
{
    const string prefix = "[Exception] TStorageDB:GetAllHumans;";
    Check(diagnostics.Count == 1 &&
          diagnostics[0].StartsWith(prefix, StringComparison.Ordinal) &&
          diagnostics[0].Length > prefix.Length &&
          diagnostics[0].Contains(expectedSubstring, StringComparison.Ordinal),
        message + ": " + string.Join(" | ", diagnostics));
    diagnostics.Clear();
}

static void CheckSourceContracts()
{
    string root = AppContext.BaseDirectory;
    string delphiData = Normalize(File.ReadAllText(Path.Combine(root, "M2DataCommon.pas")));
    string delphiMysql = Normalize(File.ReadAllText(Path.Combine(root, "MySqlStorageDB.pas")));
    string delphiSqlite = Normalize(File.ReadAllText(Path.Combine(root, "SqliteStorageDB.pas")));
    string delphiView = Normalize(File.ReadAllText(Path.Combine(root, "uFrmStorageItemsView.pas")));
    string managed = Normalize(File.ReadAllText(Path.Combine(root, "M2DataCommon.cs")));
    string providerManaged = Normalize(File.ReadAllText(Path.Combine(root, "StorageDbProvider.cs")));
    string mysqlManaged = Normalize(File.ReadAllText(Path.Combine(root, "MySqlStorageDB.cs")));
    string sqliteManaged = Normalize(File.ReadAllText(Path.Combine(root, "SqliteStorageDB.cs")));
    string mysqlDatabaseManaged = Normalize(File.ReadAllText(Path.Combine(root, "MySqlStorageDatabase.cs")));
    string policyManaged = Normalize(File.ReadAllText(Path.Combine(root, "StorageHumanEnumerationPolicy.cs")));

    Check(delphiData.Contains("procedure DoGetAllHumans(var SL: TStringList); virtual; abstract;", StringComparison.Ordinal) &&
          delphiData.Contains("procedure GetAllHumans(var SL: TStringList);", StringComparison.Ordinal) &&
          delphiData.Contains("MainOutMessage('[Exception] TStorageDB:GetAllHumans;' + E.Message);", StringComparison.Ordinal),
        "Delphi TStorageDB declares the virtual hook and exception-reporting wrapper");
    Check(delphiMysql.Contains("SL.Clear;", StringComparison.Ordinal) &&
          delphiMysql.Contains("SL.AddObject(HumanName, TObject(StorageID));", StringComparison.Ordinal) &&
          delphiSqlite.Contains("SL.Clear;", StringComparison.Ordinal) &&
          delphiSqlite.Contains("SL.AddObject(HumanName, TObject(StorageID));", StringComparison.Ordinal),
        "Delphi MySQL and SQLite providers carry StorageID in TStringList.Objects");
    Check(delphiView.Contains("g_M2DataDB.StorageDB.GetAllHumans(SL);", StringComparison.Ordinal) &&
          delphiView.Contains("Form.lstUsers.Items.Add(SL[I]);", StringComparison.Ordinal),
        "existing Delphi view caller remains compatible with the name-only overload");

    Check(providerManaged.Contains("public readonly record struct TStorageHuman(int StorageId, string HumanName)", StringComparison.Ordinal) &&
          managed.Contains("protected abstract void DoGetAllHumans(IList<string> names);", StringComparison.Ordinal) &&
          managed.Contains("protected virtual void DoGetAllHumans(IList<TStorageHuman> humans)", StringComparison.Ordinal) &&
          managed.Contains("public void GetAllHumans(IList<string> names)", StringComparison.Ordinal) &&
          managed.Contains("public void GetAllHumans(IList<TStorageHuman> humans)", StringComparison.Ordinal),
        "C# exposes the legacy contract and the backward-compatible structured hook/overload");
    Check(mysqlManaged.Contains("public sealed record MySqlStorageHuman(int StorageId, string HumanName);", StringComparison.Ordinal) &&
          sqliteManaged.Contains("public sealed record SqliteStorageHuman(int StorageId, string HumanName);", StringComparison.Ordinal) &&
          mysqlDatabaseManaged.Contains("public sealed record StorageHuman(string HumanName, int StorageId);", StringComparison.Ordinal),
        "direct provider slices already expose structured StorageId/HumanName rows");
    Check(policyManaged.Contains("destination.AddObject(humanName, storageId);", StringComparison.Ordinal),
        "recovered storage row policy feeds provider row pairs into the destination list");
}

static void CheckLegacyBackwardCompatibility(List<string> diagnostics)
{
    using var db = new LegacyDatabase();
    LegacyNameOnlyStorageDB storage = db.Storage;
    storage.Names.AddRange(["Zed", "Alice", "Bob"]);
    diagnostics.Clear();

    var legacyNames = new List<string> { "stale" };
    storage.GetAllHumans(legacyNames);
    Check(legacyNames.SequenceEqual(["Zed", "Alice", "Bob"]),
        "legacy string overload keeps provider name order");
    Check(storage.LegacyCalls == 1 && storage.AllCallsLocked && !db.IsLockHeld,
        "legacy wrapper holds and releases the owner lock");
    CheckNoDiagnostics(diagnostics, "legacy string overload reports no exception");

    var structured = new List<TStorageHuman> { new(77, "stale") };
    storage.GetAllHumans(structured);
    Check(structured.Select(row => row.HumanName).SequenceEqual(["Zed", "Alice", "Bob"]),
        "structured fallback preserves names and order from a legacy-only provider");
    Check(structured.All(row => row.StorageId == TStorageHuman.UnknownStorageId),
        "structured fallback uses UnknownStorageId when the provider has no ID channel");
    Check(storage.LegacyCalls == 2 && storage.AllCallsLocked && !db.IsLockHeld,
        "structured fallback reuses the legacy hook under the owner lock");
    CheckNoDiagnostics(diagnostics, "structured fallback reports no exception");
}

static void CheckStructuredProjection(List<string> diagnostics)
{
    using var db = new StructuredDatabase();
    StructuredStorageDB storage = db.Storage;
    storage.Rows.AddRange(
    [
        new TStorageHuman(501, "Zed"),
        new TStorageHuman(12, "Alice"),
        new TStorageHuman(77, "Bob")
    ]);
    diagnostics.Clear();

    var destination = new List<TStorageHuman> { new(999, "stale") };
    storage.GetAllHumans(destination);
    TStorageHuman[] expected =
    [
        new TStorageHuman(501, "Zed"),
        new TStorageHuman(12, "Alice"),
        new TStorageHuman(77, "Bob")
    ];
    Check(destination.SequenceEqual(expected),
        "structured overload preserves exact query order and StorageID values");
    Check(storage.StructuredCalls == 1 && storage.LegacyCalls == 0,
        "structured overload dispatches the structured provider hook");
    Check(storage.AllCallsLocked && !db.IsLockHeld,
        "structured wrapper holds and releases the owner lock");
    CheckNoDiagnostics(diagnostics, "structured projection reports no exception");

    var legacyNames = new List<string> { "stale" };
    storage.GetAllHumans(legacyNames);
    Check(legacyNames.SequenceEqual(["Zed", "Alice", "Bob"]),
        "legacy overload still works for a structured-capable provider");
    Check(storage.LegacyCalls == 1 && storage.StructuredCalls == 2 &&
          storage.AllCallsLocked && !db.IsLockHeld,
        "legacy override delegates through the structured provider under lock");
    CheckNoDiagnostics(diagnostics, "structured provider legacy overload reports no exception");
}

static void CheckNullAndEmptyBoundaries(List<string> diagnostics)
{
    using var legacyDb = new LegacyDatabase();
    LegacyNameOnlyStorageDB legacy = legacyDb.Storage;
    legacy.Names.Add("Alice");
    diagnostics.Clear();

    legacy.GetAllHumans((IList<string>)null!);
    Check(legacy.LegacyCalls == 1 && !legacyDb.IsLockHeld,
        "legacy null list reaches the provider and unlocks through the wrapper");
    CheckWrapperDiagnostic(diagnostics, string.Empty,
        "legacy null list is caught and reported under TStorageDB:GetAllHumans");

    legacy.GetAllHumans((IList<TStorageHuman>)null!);
    Check(legacy.LegacyCalls == 1 && !legacyDb.IsLockHeld,
        "structured null guard rejects before legacy fallback dispatch");
    CheckWrapperDiagnostic(diagnostics, "humans",
        "structured null list reports the argument guard through the wrapper");

    using var structuredDb = new StructuredDatabase();
    StructuredStorageDB structured = structuredDb.Storage;
    structured.Rows.Add(new TStorageHuman(5, "Alice"));
    diagnostics.Clear();

    structured.GetAllHumans((IList<TStorageHuman>)null!);
    Check(structured.StructuredCalls == 0 && structured.LegacyCalls == 0 && !structuredDb.IsLockHeld,
        "structured null guard rejects before structured provider dispatch");
    CheckWrapperDiagnostic(diagnostics, "humans",
        "structured null guard reports the argument guard through the wrapper");

    structured.Rows.Clear();
    var emptyStructured = new List<TStorageHuman> { new(99, "stale") };
    structured.GetAllHumans(emptyStructured);
    Check(emptyStructured.Count == 0,
        "empty structured provider result clears stale caller contents");
    Check(structured.AllCallsLocked && !structuredDb.IsLockHeld,
        "empty structured result holds and releases the owner lock");
    CheckNoDiagnostics(diagnostics, "empty structured result reports no exception");

    legacy.Names.Clear();
    int legacyCallsBeforeEmpty = legacy.LegacyCalls;
    var emptyFallback = new List<TStorageHuman> { new(99, "stale") };
    legacy.GetAllHumans(emptyFallback);
    Check(emptyFallback.Count == 0 && legacy.LegacyCalls == legacyCallsBeforeEmpty + 1,
        "empty legacy-only result clears the structured destination through the bridge");
    Check(legacy.AllCallsLocked && !legacyDb.IsLockHeld,
        "empty legacy fallback holds and releases the owner lock");
    CheckNoDiagnostics(diagnostics, "empty legacy fallback reports no exception");
}

static void CheckExceptionBoundaries(List<string> diagnostics)
{
    using var structuredDb = new StructuredDatabase();
    StructuredStorageDB structured = structuredDb.Storage;
    structured.Rows.AddRange(
    [
        new TStorageHuman(8, "Alice"),
        new TStorageHuman(3, "Bob")
    ]);
    structured.FailAfterAdds = 1;
    structured.FailureMessage = "structured-boom";
    diagnostics.Clear();

    var partialStructured = new List<TStorageHuman> { new(99, "stale") };
    structured.GetAllHumans(partialStructured);
    Check(partialStructured.SequenceEqual([new TStorageHuman(8, "Alice")]),
        "structured provider exception preserves rows written before the failure");
    Check(structured.AllCallsLocked && !structuredDb.IsLockHeld,
        "structured provider exception releases the owner lock");
    CheckWrapperDiagnostic(diagnostics, "structured-boom",
        "structured provider exception keeps the Delphi wrapper context");

    using var legacyDb = new LegacyDatabase();
    LegacyNameOnlyStorageDB legacy = legacyDb.Storage;
    legacy.Names.AddRange(["Alice", "Bob"]);
    legacy.FailAfterAdds = 1;
    legacy.FailureMessage = "legacy-boom";
    diagnostics.Clear();

    var partialLegacy = new List<TStorageHuman> { new(99, "stale") };
    legacy.GetAllHumans(partialLegacy);
    Check(partialLegacy.SequenceEqual([new TStorageHuman(TStorageHuman.UnknownStorageId, "Alice")]),
        "legacy fallback bridge forwards partial rows before an exception");
    Check(legacy.AllCallsLocked && !legacyDb.IsLockHeld,
        "legacy fallback exception releases the owner lock");
    CheckWrapperDiagnostic(diagnostics, "legacy-boom",
        "legacy fallback exception keeps the Delphi wrapper context");
}

static void CheckPolicyProviderInteraction(List<string> diagnostics)
{
    using var db = new PolicyDatabase();
    PolicyStorageDB storage = db.Storage;
    storage.Statement = new SequenceStatement
    {
        Rows = [(41, "Carol"), (7, "Alice"), (23, "Bob")]
    };
    diagnostics.Clear();

    var destination = new List<TStorageHuman> { new(99, "stale") };
    storage.GetAllHumans(destination);
    TStorageHuman[] expected =
    [
        new TStorageHuman(41, "Carol"),
        new TStorageHuman(7, "Alice"),
        new TStorageHuman(23, "Bob")
    ];
    Check(destination.SequenceEqual(expected),
        "StorageHumanEnumerationPolicy rows retain order and StorageID through TStorageDB");
    Check(storage.AllCallsLocked && !db.IsLockHeld,
        "policy provider runs under the owner lock and unlocks afterward");
    Check(storage.Statement.Events.Count(evt => evt.StartsWith("reset:", StringComparison.Ordinal)) == 2 &&
          storage.Statement.Events[0] == "reset:1" &&
          storage.Statement.Events[^1] == "reset:2",
        "policy provider resets the statement before and after a complete scan");
    string[] rowEvents = storage.Statement.Events
        .Where(evt => evt.StartsWith("id:", StringComparison.Ordinal) ||
                      evt.StartsWith("name:", StringComparison.Ordinal))
        .ToArray();
    Check(rowEvents.SequenceEqual(["id:0", "name:0", "id:1", "name:1", "id:2", "name:2"]),
        "policy provider reads each row's ID and name in query order");
    CheckNoDiagnostics(diagnostics, "policy provider scan reports no exception");

    storage.Statement = new SequenceStatement();
    diagnostics.Clear();
    var empty = new List<TStorageHuman> { new(99, "stale") };
    storage.GetAllHumans(empty);
    Check(empty.Count == 0, "empty policy scan clears stale structured rows");
    Check(storage.Statement.Events.SequenceEqual(["reset:1", "step:0", "reset:2"]),
        "empty policy scan preserves the source reset/step/reset order");
    CheckNoDiagnostics(diagnostics, "empty policy scan reports no exception");

    storage.Statement = new SequenceStatement
    {
        Rows = [(5, "Alice"), (6, "Bob")],
        ThrowOnStep = 1
    };
    diagnostics.Clear();
    var partial = new List<TStorageHuman> { new(99, "stale") };
    storage.GetAllHumans(partial);
    Check(partial.SequenceEqual([new TStorageHuman(5, "Alice")]),
        "policy scan exception preserves rows read before the failing step");
    Check(!storage.Statement.Events.Contains("reset:2") &&
          storage.Statement.Events[^1] == "step:1",
        "policy scan exception leaves final reset out, matching the Delphi policy");
    Check(storage.AllCallsLocked && !db.IsLockHeld,
        "policy scan exception releases the owner lock");
    CheckWrapperDiagnostic(diagnostics, "policy-step-boom",
        "policy scan exception is caught under TStorageDB:GetAllHumans");
}

static void CheckDirectProviderSlices(List<string> diagnostics)
{
    using var db = new StructuredDatabase();
    StructuredStorageDB storage = db.Storage;
    var sqliteRow = new SqliteStorageHuman(17, "SqliteBeth");
    var mysqlRow = new MySqlStorageHuman(4, "MySqlZed");
    var databaseRow = new StorageHuman("DatabaseCara", 29);
    TStorageHuman[] expected =
    [
        new(sqliteRow.StorageId, sqliteRow.HumanName),
        new(mysqlRow.StorageId, mysqlRow.HumanName),
        new(databaseRow.StorageId, databaseRow.HumanName)
    ];
    storage.Rows.AddRange(expected);
    diagnostics.Clear();

    var destination = new List<TStorageHuman>();
    storage.GetAllHumans(destination);
    Check(destination.SequenceEqual(expected),
        "direct MySQL/SQLite/database provider row shapes adapt without losing StorageID or order");
    Check(destination.Select(row => row.StorageId).SequenceEqual([17, 4, 29]),
        "direct provider StorageId values remain distinct after projection");
    Check(!db.IsLockHeld, "direct provider slice projection unlocks the owner");
    CheckNoDiagnostics(diagnostics, "direct provider slice projection reports no exception");
}

static void CheckProductionProviderAdapter(List<string> diagnostics)
{
    var provider = new FakeStorageProvider();
    using var db = new ProviderDatabase(provider);
    TStorageDB storage = db.StorageDB;

    storage.Init();
    Check(provider.InitializeCalls == 1, "TStorageDB.Init initializes the selected provider");

    var structured = new List<TStorageHuman> { new(99, "stale") };
    storage.GetAllHumans(structured);
    Check(structured.SequenceEqual([new TStorageHuman(41, "Alice"), new TStorageHuman(7, "Bob")]),
        "production TStorageDbProviderAdapter preserves provider IDs and query order");

    var names = new List<string> { "stale" };
    storage.GetAllHumans(names);
    Check(names.SequenceEqual(["Alice", "Bob"]),
        "production TStorageDbProviderAdapter keeps the legacy name-only overload");

    int storageId = 0;
    storage.LoadStorageItems("Alice", [], ref storageId);
    storage.SaveStorageItems("Alice", [], 41);
    Check(storage.AddStorageItem(41, "Alice", new PTUserItem(new TUserItem())),
        "production adapter routes AddStorageItem to the selected provider");
    Check(storage.DeleteStorageItem(41, "Alice", 1, 2) && storage.ClearStorageItem(41, "Alice"),
        "production adapter routes delete and clear operations");
    storage.RenameHumanName("Alice", "Alicia");
    Check(provider.LoadCalls == 1 && provider.SaveCalls == 1 && provider.AddCalls == 1 &&
          provider.DeleteCalls == 1 && provider.ClearCalls == 1 && provider.RenameCalls == 1,
        "production adapter forwards the complete storage operation set");

    provider.FailAfterAdds = 1;
    structured.Clear();
    storage.GetAllHumans(structured);
    Check(structured.SequenceEqual([new TStorageHuman(41, "Alice")]),
        "production adapter keeps structured rows written before a provider failure");
    CheckWrapperDiagnostic(diagnostics, "provider-enumeration-boom",
        "structured provider failure uses the TStorageDB wrapper diagnostic");

    var partialNames = new List<string> { "stale" };
    storage.GetAllHumans(partialNames);
    Check(partialNames.SequenceEqual(["Alice"]),
        "production adapter projects partial provider writes into the legacy list");
    CheckWrapperDiagnostic(diagnostics, "provider-enumeration-boom",
        "legacy provider failure uses the TStorageDB wrapper diagnostic");
    provider.FailAfterAdds = null;

    storage.Final();
    Check(provider.ShutdownCalls == 1, "TStorageDB.Final shuts down the selected provider");
    db.Dispose();
    Check(provider.ShutdownCalls == 1,
        "TM2DataDB.Dispose can dispose the adapter after Final without shutting the provider twice");

    var retryProvider = new FakeStorageProvider { ThrowOnShutdown = true };
    using var retryDb = new ProviderDatabase(retryProvider);
    retryDb.StorageDB.Init();
    try
    {
        retryDb.StorageDB.Final();
        throw new InvalidOperationException("FAILED: shutdown failure should reach the lifecycle owner");
    }
    catch (InvalidOperationException ex) when (ex.Message == retryProvider.FailureMessage)
    {
        // The failed shutdown remains retryable and propagates through the host lifecycle.
    }
    retryProvider.ThrowOnShutdown = false;
    retryDb.Dispose();
    Check(retryProvider.ShutdownCalls == 2,
        "provider shutdown retries after a failure and still completes through Dispose");

    var reinitializeProvider = new FakeStorageProvider();
    using var reinitializeDb = new ProviderDatabase(reinitializeProvider);
    reinitializeDb.StorageDB.Init();
    reinitializeDb.StorageDB.Final();
    reinitializeDb.StorageDB.Init();
    reinitializeDb.StorageDB.Final();
    Check(reinitializeProvider.InitializeCalls == 2 && reinitializeProvider.ShutdownCalls == 2,
        "provider lifecycle supports a completed Final followed by reinitialization");
    CheckNoDiagnostics(diagnostics, "production provider adapter reports no exceptions");
}

abstract class TestDatabase : TM2DataDB
{
    private readonly object gate;

    protected TestDatabase()
    {
        gate = typeof(TM2DataDB)
            .GetField("criticalSection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(this)!;
    }

    public bool IsLockHeld => Monitor.IsEntered(gate);
    public override object? DataBase => null;
    protected override TAuctionDB CreateAuctionDB() => new StubAuctionDB(this);
    protected override TUserShopDB CreateUserShopDB() => new StubUserShopDB(this);
    protected override void DoInit() { }
    protected override void DoFinal() { }
    protected override void DoLoadItemsFromDB(int parentId, int itemType, bool isSort, IList<object> list) { }
    protected override void DoLoadItemFromDB(PTUserItem userItem, int parentId, int itemType, int itemIndex) { }
    protected override void DoSaveItemToDB(PTUserItem userItem, int parentId, int itemType, int itemIndex) { }
}

sealed class LegacyDatabase : TestDatabase
{
    protected override TStorageDB CreateStorageDB() => new LegacyNameOnlyStorageDB(this);
    public LegacyNameOnlyStorageDB Storage => (LegacyNameOnlyStorageDB)StorageDB;
}

sealed class StructuredDatabase : TestDatabase
{
    protected override TStorageDB CreateStorageDB() => new StructuredStorageDB(this);
    public StructuredStorageDB Storage => (StructuredStorageDB)StorageDB;
}

sealed class PolicyDatabase : TestDatabase
{
    protected override TStorageDB CreateStorageDB() => new PolicyStorageDB(this);
    public PolicyStorageDB Storage => (PolicyStorageDB)StorageDB;
}

sealed class ProviderDatabase(IStorageDbProvider provider) : TestDatabase
{
    protected override TStorageDB CreateStorageDB() => new TStorageDbProviderAdapter(this, provider);
}

sealed class FakeStorageProvider : IStorageDbProvider
{
    private static readonly TStorageHuman[] Rows = [new(41, "Alice"), new(7, "Bob")];
    public int InitializeCalls { get; private set; }
    public int ShutdownCalls { get; private set; }
    public int LoadCalls { get; private set; }
    public int SaveCalls { get; private set; }
    public int AddCalls { get; private set; }
    public int DeleteCalls { get; private set; }
    public int ClearCalls { get; private set; }
    public int RenameCalls { get; private set; }
    public int? FailAfterAdds { get; set; }
    public string FailureMessage { get; set; } = "provider-enumeration-boom";
    public bool ThrowOnShutdown { get; set; }
    public void Initialize() => InitializeCalls++;
    public void Shutdown()
    {
        ShutdownCalls++;
        if (ThrowOnShutdown) throw new InvalidOperationException(FailureMessage);
    }
    public void LoadStorageItems(string humanName, IList<object> destination, ref int storageId)
    {
        LoadCalls++;
        storageId = 41;
    }
    public void SaveStorageItems(string humanName, IList<object> source, int storageId) => SaveCalls++;
    public bool AddStorageItem(int storageId, string humanName, object userItem) { AddCalls++; return true; }
    public bool DeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex) { DeleteCalls++; return true; }
    public bool ClearStorageItem(int storageId, string humanName) { ClearCalls++; return true; }
    public void RenameHumanName(string oldName, string newName) => RenameCalls++;
    public void GetAllHumans(IList<TStorageHuman> destination)
    {
        destination.Clear();
        for (int i = 0; i < Rows.Length; i++)
        {
            destination.Add(Rows[i]);
            if (FailAfterAdds == i + 1)
                throw new InvalidOperationException(FailureMessage);
        }
    }
}

abstract class StubStorageDB(TM2DataDB owner) : TStorageDB(owner)
{
    protected override void DoInit() { }
    protected override void DoFinal() { }
    protected override void DoLoadStorageItems(string humanName, IList<object> list, ref int storageId) { }
    protected override void DoSaveStorageItems(string humanName, IList<object> list, int storageId) { }
    protected override bool DoDeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex) => false;
    protected override bool DoAddStorageItem(int storageId, string humanName, PTUserItem userItem) => false;
    protected override bool DoClearStorageItem(int storageId, string humanName) => false;
    protected override void DoRenameHumanName(string oldName, string newName) { }
}

sealed class LegacyNameOnlyStorageDB(TM2DataDB owner) : StubStorageDB(owner)
{
    public List<string> Names { get; } = [];
    public int? FailAfterAdds { get; set; }
    public string FailureMessage { get; set; } = "legacy-boom";
    public int LegacyCalls { get; private set; }
    public bool AllCallsLocked { get; private set; } = true;

    protected override void DoGetAllHumans(IList<string> names)
    {
        LegacyCalls++;
        AllCallsLocked &= ((TestDatabase)Owner).IsLockHeld;
        names.Clear();
        if (FailAfterAdds == 0) throw new InvalidOperationException(FailureMessage);
        for (int i = 0; i < Names.Count; i++)
        {
            names.Add(Names[i]);
            if (FailAfterAdds == i + 1) throw new InvalidOperationException(FailureMessage);
        }
    }
}

sealed class StructuredStorageDB(TM2DataDB owner) : StubStorageDB(owner)
{
    public List<TStorageHuman> Rows { get; } = [];
    public int? FailAfterAdds { get; set; }
    public string FailureMessage { get; set; } = "structured-boom";
    public int StructuredCalls { get; private set; }
    public int LegacyCalls { get; private set; }
    public bool AllCallsLocked { get; private set; } = true;

    protected override void DoGetAllHumans(IList<TStorageHuman> humans)
    {
        StructuredCalls++;
        AllCallsLocked &= ((TestDatabase)Owner).IsLockHeld;
        humans.Clear();
        if (FailAfterAdds == 0) throw new InvalidOperationException(FailureMessage);
        for (int i = 0; i < Rows.Count; i++)
        {
            humans.Add(Rows[i]);
            if (FailAfterAdds == i + 1) throw new InvalidOperationException(FailureMessage);
        }
    }

    protected override void DoGetAllHumans(IList<string> names)
    {
        LegacyCalls++;
        var projected = new List<TStorageHuman>();
        DoGetAllHumans(projected);
        names.Clear();
        foreach (TStorageHuman row in projected) names.Add(row.HumanName);
    }
}

sealed class PolicyStorageDB(TM2DataDB owner) : StubStorageDB(owner)
{
    public SequenceStatement Statement { get; set; } = new();
    public bool AllCallsLocked { get; private set; } = true;

    protected override void DoGetAllHumans(IList<TStorageHuman> humans)
    {
        AllCallsLocked &= ((TestDatabase)Owner).IsLockHeld;
        StorageHumanEnumerationPolicy.ReadAll(Statement, new StructuredHumanListAdapter(humans));
    }

    protected override void DoGetAllHumans(IList<string> names)
    {
        var projected = new List<TStorageHuman>();
        DoGetAllHumans(projected);
        names.Clear();
        foreach (TStorageHuman row in projected) names.Add(row.HumanName);
    }

    private sealed class StructuredHumanListAdapter(IList<TStorageHuman> destination) : IStorageHumanList
    {
        public void Clear() => destination.Clear();
        public void AddObject(string humanName, object storageId) =>
            destination.Add(new TStorageHuman((int)storageId, humanName));
    }
}

sealed class SequenceStatement : IStorageHumanStatement
{
    private int cursor;
    private int resetCount;
    private (int StorageId, string HumanName) current;

    public (int StorageId, string HumanName)[] Rows { get; set; } = [];
    public int? ThrowOnStep { get; set; }
    public List<string> Events { get; } = [];

    public void Reset()
    {
        Events.Add($"reset:{++resetCount}");
        cursor = 0;
    }

    public int Step()
    {
        Events.Add($"step:{cursor}");
        if (ThrowOnStep == cursor) throw new InvalidOperationException("policy-step-boom");
        if (cursor >= Rows.Length) return 101;
        current = Rows[cursor];
        return StorageHumanEnumerationPolicy.SqliteRow;
    }

    public int GetStorageId()
    {
        Events.Add($"id:{cursor}");
        return current.StorageId;
    }

    public string GetHumanName()
    {
        Events.Add($"name:{cursor}");
        cursor++;
        return current.HumanName;
    }
}

sealed class StubAuctionDB(TM2DataDB owner) : TAuctionDB(owner)
{
    protected override void DoInit() { }
    protected override void DoFinal() { }
    protected override int DoQueryAllItems(string itemName, TItemGroup itemGroup, string humanName, int page, int topmostAuctionId, int itemColors, int sortField, bool sortAscending, int moneyType, uint minPrices, uint maxPrices, TAuctionItemList items) => 0;
    protected override int DoQueryMyItems(string humanName, int page, TAuctionItemList items) => 0;
    protected override int DoQueryMyAttentionItems(string humanName, int page, TAuctionItemList items) => 0;
    protected override int DoGetAllItemsPageCount(string itemName, TItemGroup itemGroup, int itemColors, int moneyType, uint minPrices, uint maxPrices) => 0;
    protected override int DoGetMyItemsPageCount(string humanName) => 0;
    protected override int DoGetMyAttentionPageCount(string humanName) => 0;
    protected override int DoGetMyAuctioningItemsCount(string humanName) => 0;
    protected override int DoGetMySellFailItemsCount(string humanName) => 0;
    protected override int DoGetMyBuyOKItemsCount(string humanName) => 0;
    protected override int DoAddAuctionItem(string humanName, int auctionTime, int startingPrice, int sellingPrice, int currencyType, PTUserItem userItem, PTStdItem stdItem) => 0;
    protected override bool DoCancelAuctionItem(string humanName, int auctionId) => false;
    protected override bool DoRetrieveAuctionItem(int auctionId) => false;
    protected override bool DoDeleteAuctionItem(string humanName, int auctionId) => false;
    protected override bool DoAddAttentionItem(string humanName, int index) => false;
    protected override bool DoDeleteAttentionItem(string humanName, int index) => false;
    protected override bool DoJoinItemBid(string humanName, int index, int prices, bool isSell) => false;
    protected override bool DoGetAuctionInfo(int index, ref TAuctionInfo info) => false;
    protected override bool DoGetAuctionRecord(int index, ref TAuctionRecord record) => false;
    protected override bool DoHumanRename(string oldName, string newName) => false;
    protected override void DoRun() { }
}

sealed class StubUserShopDB(TM2DataDB owner) : TUserShopDB(owner)
{
    protected override void DoInit() { }
    protected override void DoFinal() { }
    protected override int DoGetAllShop(int startIndex, string keyword, bool isKeywordHumanName, int sortType, TUserShopList shops) => 0;
    protected override int DoGetAllShopCount(string keyword, bool isKeywordHumanName) => 0;
    protected override int DoGetAllShopEx(TUserShopList shops) => 0;
    protected override int DoGetSellItems(bool isMyShop, int startIndex, string humanName, string keyword, int itemType, int moneyType, int minPrice, int maxPrice, int sortType, TUserShopItemList items, TShopItemType shopItemType) => 0;
    protected override int DoGetSellItemsCount(bool isMyShop, string humanName, string keyword, int itemType, int moneyType, int minPrice, int maxPrice, TShopItemType shopItemType) => 0;
    protected override bool DoGetHumanItemWithMakeIndex(bool isMyShop, string humanName, TShopItemType shopItemType, int itemMakeIndex, ref TSimpleUserShopItem item) => false;
    protected override int DoGetSelledAndNoGetMoneyTotal(IList<object> items) => 0;
    protected override bool DoGetUserShopInfo(string humanName, ref TUserShop shop) => false;
    protected override void DoIncUserShopCareValue(string humanName) { }
    protected override bool DoHumanNameExists(string humanName) => false;
    protected override bool DoShopNameExists(string shopName) => false;
    protected override bool DoShopAdd(string shopName, string humanName) => false;
    protected override bool DoShopDelete(int shopId) => false;
    protected override bool DoShopRename(int shopId, string newShopName) => false;
    protected override bool DoHumanRename(string oldName, string newName) => false;
    protected override bool DoUpdateHumanBusiness(string humanName, bool isBusiness) => false;
    protected override bool DoAddItem(int shopId, ref TUserShopItem shopItem, string itemName) => false;
    protected override bool DoUpdateItem(int shopId, int itemId, int itemType, int allowSell, int moneyType, int price) => false;
    protected override bool DoBuyItem(int shopId, int itemId, string buyer) => false;
    protected override bool DoGetMoneyItem(int shopId, int itemId) => false;
    protected override bool DoDeleteItem(int shopId, int itemId) => false;
    protected override void DoRun() { }
}

namespace GameOfGeeM2.CSharp.Common
{
    internal static class NamespaceMarker
    {
    }
}
