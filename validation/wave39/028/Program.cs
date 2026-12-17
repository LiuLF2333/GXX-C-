using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;

CheckSourceAnchors();
CheckLifecycleAndConnections();
CheckMappingSqlAndBulkOperations();
CheckTransactionsAndFailureRecovery();
CheckSerializedAccess();

Console.WriteLine("Wave 39/028 MySqlStorageDatabase fake-DB compatibility checks passed.");

static void CheckSourceAnchors()
{
    string root = AppContext.BaseDirectory;
    string storage = File.ReadAllText(Path.Combine(root, "MySqlStorageDB.pas"));
    string common = File.ReadAllText(Path.Combine(root, "M2DataCommon.pas"));

    Check(storage.Contains("StorageID := 0;", StringComparison.Ordinal),
        "Delphi DoLoadStorageItems clears the caller StorageID before lookup");
    Check(storage.Contains("SL.AddObject(HumanName, TObject(StorageID));", StringComparison.Ordinal),
        "Delphi GetAllHumans maps the name string and StorageID object");
    Check(storage.Contains("FDB.StartTransaction;", StringComparison.Ordinal) &&
          storage.Contains("FDB.Commit;", StringComparison.Ordinal) &&
          storage.Contains("FDB.RollBack;", StringComparison.Ordinal),
        "Delphi storage operations use explicit transaction, commit, and rollback calls");

    string[] contexts =
    [
        "TStorageDB:LoadStorageItems",
        "TStorageDB:SaveStorageItems",
        "TStorageDB:DeleteStorageItem",
        "TStorageDB:AddStorageItem",
        "TStorageDB:ClearStorageItem",
        "TStorageDB:RenameHumanName",
        "TStorageDB:GetAllHumans"
    ];
    foreach (string context in contexts)
    {
        Check(common.Contains($"MainOutMessage('[Exception] {context};' + E.Message);", StringComparison.Ordinal),
            "Delphi TStorageDB catches and reports " + context);
    }
}

static void CheckLifecycleAndConnections()
{
    var database = new FakeDatabase();
    var host = new RecordingHost();
    var factory = new FakeConnectionFactory(database);
    using (var storage = new MySqlStorageDatabase(factory.Create, host))
    {
        storage.Initialize();
        FakeConnection initialized = factory.Created.Single();
        Check(initialized.OpenCalls == 1 && initialized.IsDisposed,
            "Initialize opens one closed connection and disposes it after success");

        storage.FinalizeDatabase();
        ExpectThrows<InvalidOperationException>(
            () => storage.GetAllHumans(new List<StorageHuman>()),
            "FinalizeDatabase returns the bridge to the uninitialized state");
    }

    var failingDatabase = new FakeDatabase();
    var failingHost = new RecordingHost();
    var failingFactory = new FakeConnectionFactory(failingDatabase)
    {
        OpenFailure = new IOException("synthetic open failure")
    };
    using (var storage = new MySqlStorageDatabase(failingFactory.Create, failingHost))
    {
        ExpectThrows<IOException>(
            () => storage.Initialize(),
            "Initialize propagates a connection open failure like TM2DataDB.Init");
        Check(failingFactory.Created.Single().IsDisposed,
            "OpenConnection disposes a factory connection when Open fails");
        int unusedStorageId = 0;
        ExpectThrows<InvalidOperationException>(
            () => storage.LoadStorageItems("Alice", new List<object>(), ref unusedStorageId),
            "failed Initialize does not mark the bridge initialized");

        failingFactory.OpenFailure = null;
        storage.Initialize();
        failingFactory.OpenFailure = new IOException("operation open failure");
        failingFactory.ResetTracking();
        failingDatabase.Commands.Clear();
        failingHost.Errors.Clear();

        int storageId = 91;
        storage.LoadStorageItems("Alice", new List<object>(), ref storageId);
        Check(storageId == 0, "a load lookup/open failure leaves the caller StorageID at zero");
        Check(failingFactory.Created.Single().IsDisposed,
            "an operation disposes a connection whose open failed");
        Check(failingHost.Errors.SequenceEqual(["TStorageDB:LoadStorageItems"]),
            "an operation open failure is reported with the outer TStorageDB load context");

        failingFactory.OpenFailure = null;
        failingFactory.ReturnNullNext = true;
        var humans = new List<StorageHuman> { new("stale", 99) };
        failingHost.Errors.Clear();
        storage.GetAllHumans(humans);
        Check(humans.Count == 0, "GetAllHumans clears stale entries even when the factory returns null");
        Check(failingHost.Errors.SequenceEqual(["TStorageDB:GetAllHumans"]),
            "a null connection-factory result is reported by the outer wrapper");
    }

    var preopenedFactory = new FakeConnectionFactory(new FakeDatabase()) { StartOpen = true };
    using (var storage = new MySqlStorageDatabase(preopenedFactory.Create, new RecordingHost()))
    {
        storage.Initialize();
        FakeConnection preopened = preopenedFactory.Created.Single();
        Check(preopened.OpenCalls == 0 && preopened.IsDisposed,
            "OpenConnection accepts an already-open connection and still disposes it");
    }
}

static void CheckMappingSqlAndBulkOperations()
{
    var database = new FakeDatabase();
    int alice = database.SeedStorage("Alice");
    int empty = database.SeedStorage("Empty");
    int bob = database.SeedStorage("Bob");

    database.SeedItem(alice, 0, 0, 100, 300, "sword");
    database.SeedItem(alice, 0, 1, 101, 200, "shield");
    database.SeedItem(alice, 1, 0, 102, 201, "alice-other-type");
    database.SeedItem(bob, 1, 0, 200, 400, "bob-other-type");

    foreach (string table in FakeDatabase.ChildTableNames)
    {
        database.SeedChild(table, alice, 0, 0);
        database.SeedChild(table, alice, 0, 1);
        database.SeedChild(table, alice, 1, 0);
        database.SeedChild(table, bob, 0, 0);
    }

    var host = new RecordingHost();
    var factory = new FakeConnectionFactory(database);
    using var storage = new MySqlStorageDatabase(factory.Create, host);
    storage.Initialize();
    factory.ResetTracking();
    database.Commands.Clear();

    int storageId = 77;
    var loaded = new List<object>();
    storage.LoadStorageItems("Alice", loaded, ref storageId);
    Check(storageId == alice, "LoadStorageItems maps the name to StorageEx.StorageID");
    Check(loaded.SequenceEqual(new object[] { "shield", "sword" }),
        "LoadStorageItems appends the host's DBIndex-sorted storage items");
    Check(host.LoadCalls.Count == 1 &&
          host.LoadCalls[0].ParentId == alice &&
          host.LoadCalls[0].ItemType == 0 &&
          host.LoadCalls[0].Sort &&
          ReferenceEquals(host.LoadCalls[0].Connection, factory.Created.Single()),
        "LoadStorageItems passes the same open connection, StorageID, item type zero, and sort=true");
    Check(factory.Created.Single().IsDisposed, "LoadStorageItems disposes its connection");
    Check(database.Commands.All(command => !command.Sql.Contains("Alice", StringComparison.Ordinal)),
        "character names are never interpolated into SQL text");

    var preserved = new List<object> { "keep" };
    storageId = 23;
    storage.LoadStorageItems("Empty", preserved, ref storageId);
    Check(storageId == empty && preserved.SequenceEqual(new object[] { "keep" }),
        "an empty storage result leaves pre-existing caller-list entries unchanged");

    const string hostileName = "O'Brien; DROP TABLE StorageEx";
    storageId = 0;
    var hostileItems = new List<object>();
    storage.LoadStorageItems(hostileName, hostileItems, ref storageId);
    Check(storageId > 0 && database.FindStorageId(hostileName) == storageId && hostileItems.Count == 0,
        "a missing storage row is created and resolved through bound name parameters");
    Check(database.Commands.All(command => !command.Sql.Contains(hostileName, StringComparison.Ordinal)) &&
          database.Commands.Any(command => command.Values.Values.Any(value => Equals(value, hostileName))),
        "hostile-looking names remain parameter data rather than SQL syntax");

    int existingAlice = alice;
    database.NullStorageIdInReader = true;
    storageId = 42;
    int loadCallsBeforeNullId = host.LoadCalls.Count;
    int storageCountBeforeNullId = database.StorageCount;
    storage.LoadStorageItems("Alice", new List<object>(), ref storageId);
    Check(storageId == 0 &&
          host.LoadCalls.Count == loadCallsBeforeNullId &&
          database.StorageCount == storageCountBeforeNullId &&
          database.FindStorageId("Alice") == existingAlice,
        "a fetched NULL StorageID maps to zero and does not insert a duplicate storage row");
    database.NullStorageIdInReader = false;
    host.Errors.Clear();

    int addSavesBefore = host.SaveCalls.Count;
    Check(storage.AddStorageItem(alice, "ignored", "new-item"),
        "AddStorageItem succeeds for an existing storage ID");
    SaveObservation add = host.SaveCalls[addSavesBefore];
    Check(add.ParentId == alice && add.ItemType == 0 && add.ItemIndex == 2 &&
          add.Transaction is null && ReferenceEquals(add.Connection, factory.Created[^1]),
        "AddStorageItem uses MAX(ItemIndex)+1 and saves outside a transaction");
    Check(database.CountItems(alice, 0, 2) == 1,
        "the added item is stored at the next item index");

    Check(storage.AddStorageItem(0, "CreatedByAdd", "first"),
        "AddStorageItem creates a missing StorageEx row");
    int createdByAdd = database.FindStorageId("CreatedByAdd");
    Check(createdByAdd > 0 &&
          host.SaveCalls[^1].ParentId == createdByAdd &&
          host.SaveCalls[^1].ItemIndex == 1,
        "AddStorageItem resolves the inserted row and starts an empty storage at item index one");

    host.Errors.Clear();
    host.SaveFailure = observation => Equals(observation.Item, "host-reject")
        ? new IOException("synthetic item serializer failure")
        : null;
    Check(storage.AddStorageItem(alice, "ignored", "host-reject") &&
          host.Errors.SequenceEqual(["TM2DataDB:SaveItemToDB"]),
        "AddStorageItem still returns true when the owner wrapper catches an item write error");
    host.SaveFailure = null;

    host.Errors.Clear();
    Check(storage.DeleteStorageItem(0, "Alice", 100, 300),
        "DeleteStorageItem resolves an existing name without creating a storage row");
    Check(database.CountItems(alice, 0, 0) == 0 && database.CountItems(alice, 0, 1) == 1,
        "DeleteStorageItem removes only the item selected by MakeIndex and DBIndex");
    foreach (string table in FakeDatabase.ChildTableNames)
    {
        Check(database.CountChildren(table, alice, 0, 0) == 0 &&
              database.CountChildren(table, alice, 0, 1) == 1 &&
              database.CountChildren(table, bob, 0, 0) == 1,
            $"DeleteStorageItem deletes the matching row from {table} and preserves other rows");
    }
    FakeTransaction deleteTransaction = factory.Created[^1].Transactions.Single();
    Check(deleteTransaction.Committed && deleteTransaction.CommitAttempts == 1 &&
          deleteTransaction.RollbackAttempts == 0,
        "DeleteStorageItem commits one transaction");

    int transactionsBeforeMissingDelete = factory.Created.Sum(connection => connection.Transactions.Count);
    Check(!storage.DeleteStorageItem(alice, "ignored", 999, 999) &&
          factory.Created.Sum(connection => connection.Transactions.Count) == transactionsBeforeMissingDelete,
        "a missing MakeIndex/DBIndex pair returns false without starting a transaction");

    int storageCountBeforeMissing = database.StorageCount;
    Check(!storage.DeleteStorageItem(0, "Missing-Human", 1, 1) &&
          !storage.ClearStorageItems(0, "Missing-Human") &&
          database.StorageCount == storageCountBeforeMissing,
        "missing-name delete and clear operations return false without creating StorageEx rows");

    host.SaveCalls.Clear();
    storage.SaveStorageItems("Alice", new object[] { "first", "second" }, alice);
    Check(host.SaveCalls.Count == 2 &&
          host.SaveCalls[0].ItemIndex == 0 &&
          host.SaveCalls[1].ItemIndex == 1 &&
          host.SaveCalls[0].ParentId == alice &&
          host.SaveCalls[0].ItemType == 0 &&
          ReferenceEquals(host.SaveCalls[0].Transaction, host.SaveCalls[1].Transaction) &&
          host.SaveCalls[0].Transaction is not null &&
          ReferenceEquals(host.SaveCalls[0].Connection, host.SaveCalls[1].Connection),
        "SaveStorageItems binds all items to one connection/transaction with zero-based indexes");
    Check(database.CountItems(alice, 0, 0) == 1 &&
          database.CountItems(alice, 0, 1) == 1 &&
          database.CountItems(alice, 0, 2) == 0 &&
          database.CountItems(alice, 1, 0) == 1 &&
          database.CountItems(bob, 1, 0) == 1,
        "bulk save replaces storage ItemType=0 items and preserves other types and owners");
    foreach (string table in FakeDatabase.ChildTableNames)
    {
        Check(database.CountChildren(table, alice, 0, null) == 0 &&
              database.CountChildren(table, alice, 1, 0) == 1,
            $"bulk save clears only ItemType=0 rows in {table}");
    }
    FakeTransaction bulkTransaction = factory.Created[^1].Transactions.Single();
    Check(bulkTransaction.Committed && bulkTransaction.CommitAttempts == 1,
        "SaveStorageItems commits its transaction");

    host.SaveCalls.Clear();
    storage.SaveStorageItems("Alice", Array.Empty<object>(), alice);
    Check(host.SaveCalls.Count == 0 &&
          database.CountItems(alice, 0, null) == 0 &&
          database.CountItems(alice, 1, 0) == 1 &&
          factory.Created[^1].Transactions.Single().Committed,
        "bulk save of an empty list deletes all ItemType=0 storage items and commits");

    storage.SaveStorageItems("CreatedByEmptySave", Array.Empty<object>(), 0);
    Check(database.FindStorageId("CreatedByEmptySave") > 0,
        "bulk save of a missing name creates StorageEx before committing an empty rewrite");

    storage.SaveStorageItems("CreatedByAdd", Array.Empty<object>(), createdByAdd);
    database.SeedItem(alice, 0, 1, 110, 210, "alice-visible");
    database.SeedItem(empty, 1, 0, 111, 211, "empty-type-one");
    var humans = new List<StorageHuman> { new("stale", -1) };
    storage.GetAllHumans(humans);
    Check(humans.SequenceEqual(new[] { new StorageHuman("Alice", alice) }),
        "GetAllHumans clears stale data and maps HumanName/StorageID in the correct columns");
    Check(humans.All(human => human.HumanName != "Empty" && human.HumanName != "Bob"),
        "GetAllHumans returns only storages with at least one actual ItemType=0 item");
    IStorageDbProvider provider = storage;
    var structuredHumans = new List<TStorageHuman> { new(-1, "stale") };
    provider.GetAllHumans(structuredHumans);
    Check(structuredHumans.SequenceEqual([new TStorageHuman(alice, "Alice")]),
        "IStorageDbProvider projection preserves MySqlStorageDatabase StorageID and clears stale rows");

    storage.SaveStorageItems("Alice", Array.Empty<object>(), alice);
    storage.GetAllHumans(humans);
    Check(humans.Count == 0, "GetAllHumans leaves the destination empty when the query returns no rows");

    int oldId = database.SeedStorage("OldName");
    int takenId = database.SeedStorage("TakenName");
    database.Commands.Clear();
    storage.RenameHumanName("OldName", "FreshName");
    CommandRecord rename = database.Commands.Last(command =>
        command.Sql.StartsWith("UPDATE StorageEx", StringComparison.OrdinalIgnoreCase));
    Check(database.FindStorageId("OldName") == 0 &&
          database.FindStorageId("FreshName") == oldId &&
          Equals(rename.Values["@p0"], "FreshName") &&
          Equals(rename.Values["@p1"], "OldName") &&
          Equals(rename.Values["@p2"], "FreshName"),
        "RenameHumanName binds new name, old name, and duplicate guard new name in source order");

    storage.RenameHumanName("FreshName", "TakenName");
    Check(database.FindStorageId("FreshName") == oldId &&
          database.FindStorageId("TakenName") == takenId,
        "the derived-table NOT EXISTS guard keeps an existing destination name unchanged");
}

static void CheckTransactionsAndFailureRecovery()
{
    {
        var (database, factory, host, storage) = CreateInitialized();
        int alice = SeedOldAlice(database);
        database.Failure = (sql, _) => sql.Contains("DELETE FROM ItemProperty", StringComparison.OrdinalIgnoreCase)
            ? new IOException("delete failure")
            : null;

        storage.SaveStorageItems("Alice", new object[] { "replacement" }, alice);
        FakeTransaction transaction = factory.Created[^1].Transactions.Single();
        Check(transaction.RollbackAttempts == 1 && transaction.CommitAttempts == 0 &&
              database.CountItems(alice, 0, 0) == 1 &&
              database.CountChildren("ItemProperty", alice, 0, 0) == 1 &&
              host.SaveCalls.Count == 0 && host.Errors.Count == 0,
            "a bulk-save delete failure rolls back the full rewrite without escaping or reporting twice");
    }

    {
        var (database, factory, host, storage) = CreateInitialized();
        int alice = SeedOldAlice(database);
        database.Failure = (sql, _) => sql.StartsWith("DELETE FROM Items", StringComparison.OrdinalIgnoreCase)
            ? new IOException("clear failure")
            : null;

        Check(!storage.ClearStorageItems(alice, "Alice"),
            "ClearStorageItems returns false when a delete fails inside its transaction");
        FakeTransaction transaction = factory.Created[^1].Transactions.Single();
        Check(transaction.RollbackAttempts == 1 &&
              database.CountItems(alice, 0, 0) == 1 &&
              database.CountChildren("ItemValueAdd", alice, 0, 0) == 1 &&
              host.Errors.Count == 0,
            "clear failure rolls back prior child deletes and keeps the internal source catch silent");
    }

    {
        var (database, factory, host, storage) = CreateInitialized();
        int alice = SeedOldAlice(database);
        database.Failure = (sql, _) => sql.StartsWith("DELETE FROM ItemProgress", StringComparison.OrdinalIgnoreCase)
            ? new IOException("delete-one failure")
            : null;

        Check(!storage.DeleteStorageItem(alice, "Alice", 100, 300),
            "DeleteStorageItem returns false when a row delete fails inside its transaction");
        FakeTransaction transaction = factory.Created[^1].Transactions.Single();
        Check(transaction.RollbackAttempts == 1 &&
              database.CountItems(alice, 0, 0) == 1 &&
              database.CountChildren("ItemProgress", alice, 0, 0) == 1 &&
              host.Errors.Count == 0,
            "single-item delete failure rolls back prior table deletes");
    }

    {
        var (database, factory, _, storage) = CreateInitialized();
        int alice = SeedOldAlice(database);
        database.NextCommitFailure = new IOException("commit failure");

        storage.SaveStorageItems("Alice", new object[] { "replacement" }, alice);
        FakeTransaction transaction = factory.Created[^1].Transactions.Single();
        Check(transaction.CommitAttempts == 1 && transaction.RollbackAttempts == 1 &&
              database.CountItems(alice, 0, 0) == 1 &&
              database.CountItems(alice, 0, null) == 1,
            "a commit failure enters the source rollback path and restores the old inventory");
    }

    {
        var (database, _, host, storage) = CreateInitialized();
        int alice = SeedOldAlice(database);
        database.Failure = (sql, _) => sql.Contains("DELETE FROM ItemProperty", StringComparison.OrdinalIgnoreCase)
            ? new IOException("delete failure")
            : null;
        database.NextRollbackFailure = new IOException("rollback failure");

        storage.SaveStorageItems("Alice", new object[] { "replacement" }, alice);
        Check(host.Errors.SequenceEqual(["TStorageDB:SaveStorageItems"]),
            "a rollback failure escapes the inner handler into the outer TStorageDB catch");
    }

    {
        var (database, _, host, storage) = CreateInitialized();
        int alice = SeedOldAlice(database);
        database.Failure = (sql, _) => sql.StartsWith("DELETE FROM ItemProgress", StringComparison.OrdinalIgnoreCase)
            ? new IOException("delete failure")
            : null;
        database.NextRollbackFailure = new IOException("rollback failure");

        Check(!storage.DeleteStorageItem(alice, "Alice", 100, 300) &&
              host.Errors.SequenceEqual(["TStorageDB:DeleteStorageItem"]),
            "DeleteStorageItem reports a rollback failure through its outer wrapper and returns false");
    }

    {
        var (database, factory, host, storage) = CreateInitialized();
        int alice = SeedOldAlice(database);
        host.SaveFailure = observation => observation.ItemIndex == 1
            ? new IOException("second item rejected")
            : null;

        storage.SaveStorageItems("Alice", new object[] { "first", "second" }, alice);
        FakeTransaction transaction = factory.Created[^1].Transactions.Single();
        Check(transaction.Committed &&
              database.CountItems(alice, 0, 0) == 1 &&
              database.CountItems(alice, 0, 1) == 0 &&
              host.SaveCalls.Count == 2 &&
              host.Errors.SequenceEqual(["TM2DataDB:SaveItemToDB"]),
            "per-item SaveItemToDB failures are reported and swallowed before the bulk transaction commits");

        host.SaveFailure = null;
        host.SaveFailure = _ => new IOException("single item rejected");
        host.Errors.Clear();
        Check(storage.AddStorageItem(alice, "Alice", "third") &&
              host.Errors.SequenceEqual(["TM2DataDB:SaveItemToDB"]),
            "single AddStorageItem reports success after the owner item wrapper swallows its error");
    }

    {
        var (database, _, host, storage) = CreateInitialized();
        int alice = SeedOldAlice(database);
        host.LoadFailure = new IOException("load host failure");
        var destination = new List<object> { "already-present" };
        int storageId = -9;

        storage.LoadStorageItems("Alice", destination, ref storageId);
        Check(storageId == alice &&
              destination.SequenceEqual(new object[] { "already-present", "partial" }) &&
              host.Errors.SequenceEqual(["TM2DataDB:LoadItemsFromDB"]),
            "item-load failure is caught inside TM2DataDB context and preserves resolved ID and partial items");
        host.LoadFailure = null;
    }

    {
        var (database, _, host, storage) = CreateInitialized();
        database.SeedStorage("Alice");
        database.Failure = (sql, _) => sql.StartsWith("SELECT StorageID", StringComparison.OrdinalIgnoreCase)
            ? new IOException("lookup failure")
            : null;
        int storageId = 55;

        storage.LoadStorageItems("Alice", new List<object>(), ref storageId);
        Check(storageId == 0 && host.Errors.SequenceEqual(["TStorageDB:LoadStorageItems"]),
            "a StorageID lookup failure resets the caller ID to zero and reports the outer context");

        host.Errors.Clear();
        Check(!storage.AddStorageItem(0, "Alice", "item") &&
              host.Errors.SequenceEqual(["TStorageDB:AddStorageItem"]),
            "AddStorageItem lookup failure returns false and reports the outer context");

        host.Errors.Clear();
        Check(!storage.DeleteStorageItem(0, "Alice", 1, 1) &&
              host.Errors.SequenceEqual(["TStorageDB:DeleteStorageItem"]),
            "DeleteStorageItem lookup failure returns false and reports the outer context");

        host.Errors.Clear();
        Check(!storage.ClearStorageItems(0, "Alice") &&
              host.Errors.SequenceEqual(["TStorageDB:ClearStorageItem"]),
            "ClearStorageItems lookup failure reports the source's singular ClearStorageItem context");
    }

    {
        var (database, _, host, storage) = CreateInitialized();
        database.SeedStorage("Alice");
        database.Failure = (sql, _) => sql.Contains("IFNULL(MAX(ItemIndex)", StringComparison.OrdinalIgnoreCase)
            ? new IOException("max-index failure")
            : null;
        Check(!storage.AddStorageItem(1, "Alice", "item") &&
              host.Errors.SequenceEqual(["TStorageDB:AddStorageItem"]),
            "an AddStorageItem max-index query failure returns false and reports the outer context");

        host.Errors.Clear();
        database.Failure = (sql, _) => sql.StartsWith("UPDATE StorageEx", StringComparison.OrdinalIgnoreCase)
            ? new IOException("rename failure")
            : null;
        storage.RenameHumanName("Alice", "Renamed");
        Check(host.Errors.SequenceEqual(["TStorageDB:RenameHumanName"]),
            "RenameHumanName catches and reports SQL failures");

        host.Errors.Clear();
        database.Failure = (sql, _) => sql.Contains("FROM StorageEx A", StringComparison.OrdinalIgnoreCase)
            ? new IOException("enumeration failure")
            : null;
        var humans = new List<StorageHuman> { new("stale", 1) };
        storage.GetAllHumans(humans);
        Check(humans.Count == 0 && host.Errors.SequenceEqual(["TStorageDB:GetAllHumans"]),
            "GetAllHumans clears stale entries and reports an execution failure without throwing");
    }
}

static void CheckSerializedAccess()
{
    var database = new FakeDatabase();
    int alice = database.SeedStorage("Alice");
    database.SeedItem(alice, 0, 0, 100, 300, "sword");
    var host = new RecordingHost();
    using var entered = new ManualResetEventSlim();
    using var release = new ManualResetEventSlim();
    host.LoadEntered = entered;
    host.LoadRelease = release;

    var factory = new FakeConnectionFactory(database);
    using var storage = new MySqlStorageDatabase(factory.Create, host);
    storage.Initialize();
    factory.ResetTracking();

    int firstId = 0;
    Task first = Task.Run(() =>
    {
        var items = new List<object>();
        storage.LoadStorageItems("Alice", items, ref firstId);
        Check(firstId == alice && items.SequenceEqual(new object[] { "sword" }),
            "the first serialized load completes normally");
    });

    Task? second = null;
    try
    {
        Check(entered.Wait(TimeSpan.FromSeconds(5)), "first storage call reaches the fake host");
        int connectionsWhileBlocked = factory.Created.Count;
        second = Task.Run(() => storage.GetAllHumans(new List<StorageHuman>()));
        Thread.Sleep(150);
        Check(!second.IsCompleted && factory.Created.Count == connectionsWhileBlocked,
            "a second storage call waits for the first call's host work, matching the TStorageDB lock");
    }
    finally
    {
        release.Set();
        Task.WaitAll(first);
        if (second is not null)
            Task.WaitAll(second);
    }
    Check(host.Errors.Count == 0, "serialized storage calls complete without diagnostics");
}

static (FakeDatabase Database, FakeConnectionFactory Factory, RecordingHost Host, MySqlStorageDatabase Storage)
    CreateInitialized()
{
    var database = new FakeDatabase();
    var factory = new FakeConnectionFactory(database);
    var host = new RecordingHost();
    var storage = new MySqlStorageDatabase(factory.Create, host);
    storage.Initialize();
    factory.ResetTracking();
    database.Commands.Clear();
    return (database, factory, host, storage);
}

static int SeedOldAlice(FakeDatabase database)
{
    int alice = database.SeedStorage("Alice");
    database.SeedItem(alice, 0, 0, 100, 300, "old");
    foreach (string table in FakeDatabase.ChildTableNames)
        database.SeedChild(table, alice, 0, 0);
    return alice;
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

static TException ExpectThrows<TException>(Action action, string message)
    where TException : Exception
{
    Exception? caught = null;
    try
    {
        action();
    }
    catch (Exception error)
    {
        caught = error;
    }

    Check(caught is TException, message);
    return (TException)caught!;
}

sealed class RecordingHost : IMySqlStorageItemHost
{
    public List<string> Errors { get; } = [];
    public List<LoadObservation> LoadCalls { get; } = [];
    public List<SaveObservation> SaveCalls { get; } = [];
    public Exception? LoadFailure { get; set; }
    public Func<SaveObservation, Exception?>? SaveFailure { get; set; }
    public ManualResetEventSlim? LoadEntered { get; set; }
    public ManualResetEventSlim? LoadRelease { get; set; }

    public void LoadItems(DbConnection connection, int parentId, int itemType, bool sort, IList<object> items)
    {
        LoadCalls.Add(new LoadObservation(connection, parentId, itemType, sort));
        LoadEntered?.Set();
        LoadRelease?.Wait();

        if (LoadFailure is not null)
        {
            items.Add("partial");
            throw LoadFailure;
        }

        using DbCommand command = connection.CreateCommand();
        command.CommandText =
            "SELECT Name FROM Items WHERE ParentID = @p0 AND ItemType = @p1 ORDER BY DBIndex";
        AddParameter(command, "@p0", parentId);
        AddParameter(command, "@p1", itemType);
        using DbDataReader reader = command.ExecuteReader();
        while (reader.Read())
            items.Add(reader.GetString(0));
    }

    public void SaveItem(DbConnection connection, DbTransaction? transaction, object? item,
        int parentId, int itemType, int itemIndex)
    {
        var observation = new SaveObservation(connection, transaction, item, parentId, itemType, itemIndex);
        SaveCalls.Add(observation);
        Exception? failure = SaveFailure?.Invoke(observation);
        if (failure is not null)
            throw failure;

        using DbCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "INSERT INTO Items(ParentID, ItemType, ItemIndex, MakeIndex, DBIndex, Name) " +
            "VALUES (@p0, @p1, @p2, @p3, @p4, @p5)";
        AddParameter(command, "@p0", parentId);
        AddParameter(command, "@p1", itemType);
        AddParameter(command, "@p2", itemIndex);
        AddParameter(command, "@p3", 1000 + itemIndex);
        AddParameter(command, "@p4", 2000 + itemIndex);
        AddParameter(command, "@p5", Convert.ToString(item, CultureInfo.InvariantCulture) ?? string.Empty);
        command.ExecuteNonQuery();
    }

    public void ReportItemError(string context, Exception exception) => Errors.Add(context);

    private static void AddParameter(DbCommand command, string name, object value)
    {
        DbParameter parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}

sealed record LoadObservation(DbConnection Connection, int ParentId, int ItemType, bool Sort);

sealed record SaveObservation(
    DbConnection Connection,
    DbTransaction? Transaction,
    object? Item,
    int ParentId,
    int ItemType,
    int ItemIndex);

sealed record CommandRecord(
    string Sql,
    IReadOnlyDictionary<string, object?> Values,
    FakeTransaction? Transaction);

sealed record StorageRow(int Id, string Name);

sealed record ItemRow(
    int ParentId,
    int ItemType,
    int? ItemIndex,
    int? MakeIndex,
    int? DbIndex,
    string Name);

sealed record ChildRow(int ItemType, int ParentId, int? ItemIndex);

sealed class FakeDatabase
{
    public static readonly string[] ChildTableNames =
    [
        "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
        "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd"
    ];

    private readonly List<StorageRow> _storage = [];
    private readonly List<ItemRow> _items = [];
    private readonly Dictionary<string, List<ChildRow>> _children =
        new(StringComparer.OrdinalIgnoreCase);
    private int _nextStorageId = 1;

    public FakeDatabase()
    {
        foreach (string table in ChildTableNames)
            _children[table] = [];
    }

    public List<CommandRecord> Commands { get; } = [];
    public bool NullStorageIdInReader { get; set; }
    public Func<string, IReadOnlyDictionary<string, object?>, Exception?>? Failure { get; set; }
    public Exception? NextCommitFailure { get; set; }
    public Exception? NextRollbackFailure { get; set; }
    public int StorageCount => _storage.Count;

    public int SeedStorage(string name)
    {
        int id = _nextStorageId++;
        _storage.Add(new StorageRow(id, name));
        return id;
    }

    public void SeedItem(int parentId, int itemType, int itemIndex, int makeIndex, int dbIndex, string name)
    {
        _items.Add(new ItemRow(parentId, itemType, itemIndex, makeIndex, dbIndex, name));
    }

    public void SeedChild(string table, int parentId, int itemType, int? itemIndex)
    {
        _children[table].Add(new ChildRow(itemType, parentId, itemIndex));
    }

    public int FindStorageId(string name) =>
        _storage.FirstOrDefault(row => row.Name == name)?.Id ?? 0;

    public int CountItems(int parentId, int? itemType, int? itemIndex) =>
        _items.Count(row =>
            row.ParentId == parentId &&
            (itemType is null || row.ItemType == itemType) &&
            (itemIndex is null || row.ItemIndex == itemIndex));

    public int CountChildren(string table, int parentId, int itemType, int? itemIndex) =>
        _children[table].Count(row =>
            row.ParentId == parentId &&
            row.ItemType == itemType &&
            (itemIndex is null || row.ItemIndex == itemIndex));

    public void Record(FakeCommand command)
    {
        string sql = Normalize(command.CommandText);
        var values = command.Parameters.Cast<DbParameter>()
            .ToDictionary(parameter => parameter.ParameterName, parameter => parameter.Value, StringComparer.OrdinalIgnoreCase);
        Commands.Add(new CommandRecord(sql, values, command.DbTransactionForTest));

        Exception? failure = Failure?.Invoke(sql, values);
        if (failure is not null)
            throw failure;
    }

    public object? ExecuteScalar(FakeCommand command)
    {
        string sql = Normalize(command.CommandText);
        if (sql.StartsWith("SELECT IFNULL(MAX(ItemIndex), 0) + 1 FROM Items", StringComparison.OrdinalIgnoreCase))
        {
            int parentId = Int(command, "@p0");
            int itemType = Int(command, "@p1");
            int[] indexes = _items
                .Where(row => row.ParentId == parentId && row.ItemType == itemType && row.ItemIndex is not null)
                .Select(row => row.ItemIndex!.Value)
                .ToArray();
            return indexes.Length == 0 ? 1 : indexes.Max() + 1;
        }

        throw new InvalidOperationException("Unexpected scalar SQL: " + sql);
    }

    public int ExecuteNonQuery(FakeCommand command)
    {
        string sql = Normalize(command.CommandText);
        if (sql.StartsWith("INSERT INTO StorageEx(HumanName) VALUES (@p0)", StringComparison.OrdinalIgnoreCase))
        {
            string name = Text(command, "@p0");
            if (_storage.Any(row => row.Name == name))
                throw new InvalidOperationException("duplicate StorageEx.HumanName");
            _storage.Add(new StorageRow(_nextStorageId++, name));
            return 1;
        }

        if (sql.StartsWith("INSERT INTO Items(", StringComparison.OrdinalIgnoreCase))
        {
            int parentId = Int(command, "@p0");
            int itemType = Int(command, "@p1");
            int itemIndex = Int(command, "@p2");
            int makeIndex = Int(command, "@p3");
            int dbIndex = Int(command, "@p4");
            string name = Text(command, "@p5");
            _items.Add(new ItemRow(parentId, itemType, itemIndex, makeIndex, dbIndex, name));
            return 1;
        }

        if (sql.StartsWith("DELETE FROM ", StringComparison.OrdinalIgnoreCase))
        {
            Match match = Regex.Match(
                sql,
                @"^DELETE FROM (?<table>[A-Za-z0-9_]+) WHERE (?<where>.+)$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!match.Success)
                throw new InvalidOperationException("Unrecognized DELETE SQL: " + sql);
            string table = match.Groups["table"].Value;
            string where = match.Groups["where"].Value;

            if (where.Contains("ItemIndex = @p2", StringComparison.OrdinalIgnoreCase))
            {
                int itemType = Int(command, "@p0");
                int parentId = Int(command, "@p1");
                int? itemIndex = Int(command, "@p2");
                return DeleteRows(table, itemType, parentId, itemIndex);
            }

            if (string.Equals(where, "ItemType = 0 AND ParentID = @p0", StringComparison.OrdinalIgnoreCase))
            {
                int parentId = Int(command, "@p0");
                return DeleteRows("Items", 0, parentId, null);
            }

            if (string.Equals(where, "ItemType = @p0 AND ParentID = @p1", StringComparison.OrdinalIgnoreCase))
            {
                int itemType = Int(command, "@p0");
                int parentId = Int(command, "@p1");
                return DeleteRows(table, itemType, parentId, null);
            }

            throw new InvalidOperationException("Unrecognized DELETE predicate: " + where);
        }

        if (sql.StartsWith("UPDATE StorageEx SET HumanName = @p0", StringComparison.OrdinalIgnoreCase))
        {
            string newName = Text(command, "@p0");
            string oldName = Text(command, "@p1");
            string guardName = Text(command, "@p2");
            if (newName != guardName)
                throw new InvalidOperationException("Rename duplicate guard parameter does not match new name");
            if (_storage.Any(row => row.Name == newName))
                return 0;

            int changed = 0;
            for (int index = 0; index < _storage.Count; index++)
            {
                if (_storage[index].Name != oldName)
                    continue;
                _storage[index] = _storage[index] with { Name = newName };
                changed++;
            }
            return changed;
        }

        throw new InvalidOperationException("Unexpected non-query SQL: " + sql);
    }

    public FakeReader ExecuteReader(FakeCommand command)
    {
        string sql = Normalize(command.CommandText);
        if (sql.StartsWith("SELECT StorageID FROM StorageEx WHERE HumanName = @p0", StringComparison.OrdinalIgnoreCase))
        {
            string name = Text(command, "@p0");
            StorageRow? row = _storage.FirstOrDefault(candidate => candidate.Name == name);
            if (row is null)
                return new FakeReader([]);
            object? id = NullStorageIdInReader ? DBNull.Value : row.Id;
            return new FakeReader([new object?[] { id }]);
        }

        if (sql.StartsWith("SELECT ItemIndex FROM Items WHERE ParentID = @p0", StringComparison.OrdinalIgnoreCase))
        {
            int parentId = Int(command, "@p0");
            int makeIndex = Int(command, "@p1");
            int dbIndex = Int(command, "@p2");
            int itemType = Int(command, "@p3");
            return new FakeReader(_items
                .Where(row =>
                    row.ParentId == parentId &&
                    row.MakeIndex == makeIndex &&
                    row.DbIndex == dbIndex &&
                    row.ItemType == itemType)
                .Select(row => new object?[] { row.ItemIndex })
                .ToList());
        }

        if (sql.StartsWith("SELECT Name FROM Items WHERE ParentID = @p0", StringComparison.OrdinalIgnoreCase))
        {
            int parentId = Int(command, "@p0");
            int itemType = Int(command, "@p1");
            return new FakeReader(_items
                .Where(row => row.ParentId == parentId && row.ItemType == itemType)
                .OrderBy(row => row.DbIndex ?? int.MaxValue)
                .Select(row => new object?[] { row.Name })
                .ToList());
        }

        if (sql.StartsWith("SELECT A.StorageID, A.HumanName FROM StorageEx A", StringComparison.OrdinalIgnoreCase))
        {
            return new FakeReader(_storage
                .Where(row => _items.Any(item => item.ParentId == row.Id && item.ItemType == 0))
                .Select(row => new object?[] { row.Id, row.Name })
                .ToList());
        }

        throw new InvalidOperationException("Unexpected reader SQL: " + sql);
    }

    public Snapshot Capture() =>
        new(
            _storage.ToArray(),
            _items.ToArray(),
            _children.ToDictionary(
                pair => pair.Key,
                pair => pair.Value.ToArray(),
                StringComparer.OrdinalIgnoreCase),
            _nextStorageId);

    public void Restore(Snapshot snapshot)
    {
        _storage.Clear();
        _storage.AddRange(snapshot.Storage);
        _items.Clear();
        _items.AddRange(snapshot.Items);
        foreach (string table in ChildTableNames)
        {
            _children[table].Clear();
            if (snapshot.Children.TryGetValue(table, out ChildRow[]? rows))
                _children[table].AddRange(rows);
        }
        _nextStorageId = snapshot.NextStorageId;
    }

    private int DeleteRows(string table, int itemType, int parentId, int? itemIndex)
    {
        if (string.Equals(table, "Items", StringComparison.OrdinalIgnoreCase))
        {
            return _items.RemoveAll(row =>
                row.ItemType == itemType &&
                row.ParentId == parentId &&
                (itemIndex is null || row.ItemIndex == itemIndex));
        }

        return _children[table].RemoveAll(row =>
            row.ItemType == itemType &&
            row.ParentId == parentId &&
            (itemIndex is null || row.ItemIndex == itemIndex));
    }

    private static string Normalize(string sql) =>
        string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static int Int(FakeCommand command, string name)
    {
        object? value = command.ValueForTest(name);
        return value is null
            ? 0
            : Convert.ToInt32(value, CultureInfo.InvariantCulture);
    }

    private static string Text(FakeCommand command, string name) =>
        Convert.ToString(command.ValueForTest(name), CultureInfo.InvariantCulture) ?? string.Empty;

    public sealed class Snapshot(
        StorageRow[] storage,
        ItemRow[] items,
        Dictionary<string, ChildRow[]> children,
        int nextStorageId)
    {
        public StorageRow[] Storage { get; } = storage;
        public ItemRow[] Items { get; } = items;
        public Dictionary<string, ChildRow[]> Children { get; } = children;
        public int NextStorageId { get; } = nextStorageId;
    }
}

sealed class FakeConnectionFactory(FakeDatabase database)
{
    public List<FakeConnection> Created { get; } = [];
    public Exception? OpenFailure { get; set; }
    public bool ReturnNullNext { get; set; }
    public bool StartOpen { get; set; }

    public DbConnection Create()
    {
        if (ReturnNullNext)
        {
            ReturnNullNext = false;
            return null!;
        }

        var connection = new FakeConnection(database, OpenFailure, StartOpen);
        Created.Add(connection);
        return connection;
    }

    public void ResetTracking() => Created.Clear();
}

#pragma warning disable WFO1000
sealed class FakeConnection(FakeDatabase database, Exception? openFailure, bool startOpen) : DbConnection
{
    private ConnectionState _state = startOpen ? ConnectionState.Open : ConnectionState.Closed;

    public FakeDatabase Store { get; } = database;
    public List<FakeTransaction> Transactions { get; } = [];
    public FakeTransaction? ActiveTransaction { get; private set; }
    public int OpenCalls { get; private set; }
    public bool IsDisposed { get; private set; }
    [AllowNull] public override string ConnectionString { get; set; } = string.Empty;
    public override string Database => "fake";
    public override string DataSource => "in-memory-fake";
    public override string ServerVersion => "fake";
    public override ConnectionState State => _state;
    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
    public override void Close() => _state = ConnectionState.Closed;

    public override void Open()
    {
        OpenCalls++;
        if (openFailure is not null)
            throw openFailure;
        if (_state == ConnectionState.Open)
            throw new InvalidOperationException("Open called on an already-open connection");
        _state = ConnectionState.Open;
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        TestAssert.Check(_state == ConnectionState.Open && ActiveTransaction is null,
            "a transaction starts only on an idle open connection");
        Exception? rollbackFailure = Store.NextRollbackFailure;
        Store.NextRollbackFailure = null;
        Exception? commitFailure = Store.NextCommitFailure;
        Store.NextCommitFailure = null;
        var transaction = new FakeTransaction(this, isolationLevel, Store.Capture(), commitFailure, rollbackFailure);
        ActiveTransaction = transaction;
        Transactions.Add(transaction);
        return transaction;
    }

    protected override DbCommand CreateDbCommand() => new FakeCommand(this);

    public void CompleteTransaction(FakeTransaction transaction)
    {
        if (ReferenceEquals(ActiveTransaction, transaction))
            ActiveTransaction = null;
    }

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        ActiveTransaction?.Abandon();
        ActiveTransaction = null;
        _state = ConnectionState.Closed;
        base.Dispose(disposing);
    }
}
#pragma warning restore WFO1000

sealed class FakeTransaction(
    FakeConnection connection,
    IsolationLevel isolationLevel,
    FakeDatabase.Snapshot snapshot,
    Exception? commitFailure,
    Exception? rollbackFailure) : DbTransaction
{
    public int CommitAttempts { get; private set; }
    public int RollbackAttempts { get; private set; }
    public bool Committed { get; private set; }
    public bool RolledBack { get; private set; }
    public bool Disposed { get; private set; }
    public override IsolationLevel IsolationLevel => isolationLevel;
    protected override DbConnection DbConnection => connection;

    public override void Commit()
    {
        CommitAttempts++;
        if (commitFailure is not null)
            throw commitFailure;
        connection.CompleteTransaction(this);
        Committed = true;
    }

    public override void Rollback()
    {
        RollbackAttempts++;
        if (rollbackFailure is not null)
            throw rollbackFailure;
        connection.Store.Restore(snapshot);
        connection.CompleteTransaction(this);
        RolledBack = true;
    }

    public void Abandon() => connection.CompleteTransaction(this);

    protected override void Dispose(bool disposing)
    {
        if (!Disposed)
        {
            Disposed = true;
            Abandon();
        }
        base.Dispose(disposing);
    }
}

sealed class FakeCommand(FakeConnection connection) : DbCommand
{
    private readonly FakeParameterCollection _parameters = new();
    [AllowNull] public override string CommandText { get; set; } = string.Empty;
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    [AllowNull] protected override DbConnection? DbConnection
    {
        get => connection;
        set
        {
            if (value is not null && !ReferenceEquals(value, connection))
                throw new InvalidOperationException("The command is bound to a different fake connection");
        }
    }
    protected override DbParameterCollection DbParameterCollection => _parameters;
    protected override DbTransaction? DbTransaction { get; set; }
    public FakeTransaction? DbTransactionForTest => DbTransaction as FakeTransaction;

    public override void Cancel() { }

    public override int ExecuteNonQuery()
    {
        PrepareCommand();
        return connection.Store.ExecuteNonQuery(this);
    }

    public override object? ExecuteScalar()
    {
        PrepareCommand();
        return connection.Store.ExecuteScalar(this);
    }

    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new FakeParameter();

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        PrepareCommand();
        return connection.Store.ExecuteReader(this);
    }

    public object? ValueForTest(string name) => _parameters[name].Value;

    private void PrepareCommand()
    {
        TestAssert.Check(connection.State == ConnectionState.Open && !connection.IsDisposed,
            "commands execute only on an open, undisposed fake connection");
        if (connection.ActiveTransaction is null)
            TestAssert.Check(DbTransaction is null, "commands outside a transaction must not carry a transaction");
        else
            TestAssert.Check(ReferenceEquals(connection.ActiveTransaction, DbTransaction),
                "commands inside a transaction must carry that exact transaction");

        MatchCollection placeholders = Regex.Matches(CommandText, @"@p\d+", RegexOptions.CultureInvariant);
        var grouped = placeholders.Cast<Match>()
            .GroupBy(match => match.Value, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        TestAssert.Check(grouped.All(group => group.Count() == 1),
            "every named SQL placeholder appears at most once");
        string[] expected = Enumerable.Range(0, grouped.Length)
            .Select(index => "@p" + index.ToString(CultureInfo.InvariantCulture))
            .ToArray();
        string[] actual = _parameters.Cast<DbParameter>()
            .Select(parameter => parameter.ParameterName)
            .ToArray();
        TestAssert.Check(actual.SequenceEqual(expected, StringComparer.OrdinalIgnoreCase) &&
              grouped.Select(group => group.Key).OrderBy(name => name, StringComparer.Ordinal)
                  .SequenceEqual(expected, StringComparer.Ordinal),
            "SQL placeholders and bound parameters match exactly without gaps or extras");
        TestAssert.Check(_parameters.Cast<DbParameter>().All(parameter => parameter.Value is not null),
            "every parameter binds SQL NULL as DBNull rather than a null reference");

        connection.Store.Record(this);
    }
}

static class TestAssert
{
    public static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }
}

sealed class FakeParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    [AllowNull] public override string ParameterName { get; set; } = string.Empty;
    [AllowNull] public override string SourceColumn { get; set; } = string.Empty;
    public override object? Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override void ResetDbType() { }
}

sealed class FakeParameterCollection : DbParameterCollection
{
    private readonly List<DbParameter> _items = [];

    public override int Count => _items.Count;
    public override object SyncRoot => this;
    public override int Add(object value) { _items.Add((DbParameter)value); return _items.Count - 1; }
    public override void AddRange(Array values) { foreach (object value in values) Add(value); }
    public override void Clear() => _items.Clear();
    public override bool Contains(object value) => value is DbParameter parameter && _items.Contains(parameter);
    public override bool Contains(string value) => IndexOf(value) >= 0;
    public override void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
    public override IEnumerator GetEnumerator() => _items.GetEnumerator();
    protected override DbParameter GetParameter(int index) => _items[index];
    protected override DbParameter GetParameter(string parameterName) => _items[IndexOf(parameterName)];
    public override int IndexOf(object value) => value is DbParameter parameter ? _items.IndexOf(parameter) : -1;
    public override int IndexOf(string parameterName) =>
        _items.FindIndex(parameter =>
            string.Equals(parameter.ParameterName, parameterName, StringComparison.OrdinalIgnoreCase));
    public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
    public override void Remove(object value) => _items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => _items.RemoveAt(index);
    public override void RemoveAt(string parameterName) => _items.RemoveAt(IndexOf(parameterName));
    protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value)
    {
        int index = IndexOf(parameterName);
        if (index < 0)
            Add(value);
        else
            _items[index] = value;
    }
}

sealed class FakeReader(List<object?[]> rows) : DbDataReader
{
    private int _row = -1;
    public override int FieldCount => rows.Count == 0 ? 0 : rows[0].Length;
    public override bool HasRows => rows.Count > 0;
    public override bool IsClosed => false;
    public override int RecordsAffected => 0;
    public override int Depth => 0;
    public override object this[int ordinal] => GetValue(ordinal);
    public override object this[string name] => GetValue(GetOrdinal(name));
    public override bool Read() => ++_row < rows.Count;
    public override bool NextResult() => false;
    public override bool GetBoolean(int ordinal) => Convert.ToBoolean(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override byte GetByte(int ordinal) => Convert.ToByte(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) =>
        throw new NotSupportedException();
    public override char GetChar(int ordinal) => Convert.ToChar(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) =>
        throw new NotSupportedException();
    public override string GetDataTypeName(int ordinal) => GetFieldType(ordinal).Name;
    public override DateTime GetDateTime(int ordinal) => Convert.ToDateTime(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override decimal GetDecimal(int ordinal) => Convert.ToDecimal(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override double GetDouble(int ordinal) => Convert.ToDouble(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override Type GetFieldType(int ordinal)
    {
        object value = GetValue(ordinal);
        return value is DBNull ? typeof(object) : value.GetType();
    }
    public override float GetFloat(int ordinal) => Convert.ToSingle(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override Guid GetGuid(int ordinal) => (Guid)GetValue(ordinal);
    public override short GetInt16(int ordinal) => Convert.ToInt16(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override int GetInt32(int ordinal) => Convert.ToInt32(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override long GetInt64(int ordinal) => Convert.ToInt64(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override string GetName(int ordinal) => "c" + ordinal.ToString(CultureInfo.InvariantCulture);
    public override int GetOrdinal(string name) => int.Parse(name[1..], CultureInfo.InvariantCulture);
    public override string GetString(int ordinal) => Convert.ToString(GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty;
    public override object GetValue(int ordinal) => rows[_row][ordinal] ?? DBNull.Value;
    public override int GetValues(object[] values)
    {
        int count = Math.Min(values.Length, FieldCount);
        for (int index = 0; index < count; index++)
            values[index] = GetValue(index);
        return count;
    }
    public override bool IsDBNull(int ordinal) => GetValue(ordinal) is DBNull;
    public override IEnumerator GetEnumerator() => rows.GetEnumerator();
    public override void Close() { }
}
