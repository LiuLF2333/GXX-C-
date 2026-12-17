using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;

CheckSourceAnchors();
CheckInitialize();
CheckLoad();
CheckSave();
CheckDeleteAndClear();
CheckAdd();
CheckRenameAndEnumeration();

Console.WriteLine("Wave 39/029 MySqlStorageDB fake-DB parity checks passed.");

static void CheckSourceAnchors()
{
    string root = AppContext.BaseDirectory;
    string storage = NormalizeSource(File.ReadAllText(Path.Combine(root, "MySqlStorageDB.pas")));
    string common = NormalizeSource(File.ReadAllText(Path.Combine(root, "M2DataCommon.pas")));
    string schema = NormalizeSource(File.ReadAllText(Path.Combine(root, "MySqlCreateTableSql.pas")));
    string candidate = NormalizeSource(File.ReadAllText(Path.Combine(root, "MySqlStorageDB.candidate.cs")));

    Check(storage.Contains("StorageID := 0;", StringComparison.Ordinal) &&
          storage.Contains("Owner.LoadItemsFromDB(StorageID, 0, True, List);", StringComparison.Ordinal) &&
          common.Contains("MainOutMessage('[Exception] TM2DataDB:LoadItemsFromDB;' + E.Message);", StringComparison.Ordinal),
        "Delphi item loading is caught by TM2DataDB.LoadItemsFromDB before TStorageDB returns");
    Check(storage.Contains("Owner.SaveItemToDB(UserItem, StorageID, STORAGEEX_ITEM_TYPE, I);", StringComparison.Ordinal) &&
          storage.Contains("Result := True;", StringComparison.Ordinal) &&
          storage.Contains("FDB.StartTransaction;", StringComparison.Ordinal) &&
          storage.Contains("FDB.Commit;", StringComparison.Ordinal) &&
          Count(storage, "FDB.RollBack;") == 3,
        "Delphi save/add/delete/clear transaction and per-item wrapper anchors");
    Check(storage.Contains("if StorageID > 0 then", StringComparison.Ordinal) &&
          storage.Contains("if StorageID <> 0 then", StringComparison.Ordinal),
        "Delphi distinguishes nonnegative delete/clear IDs from any nonzero load/save/add ID");
    Check(storage.Contains("not EXISTS(select 1 from ((select HumanName from StorageEx) t2) where t2.HumanName = ?)", StringComparison.Ordinal) &&
          schema.Contains("UNIQUE INDEX `uk_HumanName`(`HumanName`) USING BTREE", StringComparison.Ordinal),
        "Delphi rename keeps the derived-table duplicate guard and StorageEx schema makes HumanName unique");
    Check(storage.Contains("SL.Clear;", StringComparison.Ordinal) &&
          storage.Contains("SL.AddObject(HumanName, TObject(StorageID));", StringComparison.Ordinal) &&
          storage.Contains("where ItemType = 0 and ParentID = A.StorageID", StringComparison.Ordinal),
        "Delphi enumeration clears, preserves IDs, and filters container ItemType zero");
    Check(candidate.Contains("diagnostics.Report(\"TM2DataDB:LoadItemsFromDB\", ex);", StringComparison.Ordinal) &&
          Count(candidate, "transaction.Rollback();") == 3,
        "candidate routes item-load failures through the owner wrapper and propagates rollback failures");
}

static void CheckInitialize()
{
    var server = new FakeMySqlServer();
    var storage = NewStorage(server, out _, out var diagnostics);
    storage.Initialize();

    var calls = server.Calls.ToArray();
    Check(calls.Length == 6 && calls.All(call => call.Action == "Prepare" && call.Transaction is null),
        "Initialize prepares exactly six statements outside transactions");
    Check(calls[0].Sql == "select storageid from storageex where humanname = @p0" &&
          calls[1].Sql == "insert into storageex(humanname) values (@p0)" &&
          calls[2].Sql.Contains("ifnull(max(itemindex), 0) + 1", StringComparison.Ordinal) &&
          calls[3].Sql.Contains("makeindex = @p1 and dbindex = @p2 and itemtype = @p3", StringComparison.Ordinal) &&
          calls[4].Sql.Contains("itemtype = 0 and parentid = a.storageid", StringComparison.Ordinal) &&
          calls[5].Sql.Contains("not exists (select 1 from (select humanname from storageex) t2", StringComparison.Ordinal),
        "prepared SQL retains lookup/create/max/item-index/container/rename query shapes");
    Check(calls[2].Values.SequenceEqual(new object?[] { 0, 0 }) &&
          calls[3].Values.SequenceEqual(new object?[] { 0, 0, 0, 0 }) &&
          calls[4].Values.Length == 0,
        "default initialization binds Storage item type zero while enumeration stays hard-coded");
    Check(diagnostics.Reports.Count == 0 && server.AllConnectionsDisposed,
        "Initialize leaves no diagnostic or undisposed connection");

    var typedServer = new FakeMySqlServer();
    var typed = NewStorage(typedServer, out _, out _, storageItemType: 4);
    typed.Initialize();
    var typedCalls = typedServer.Calls.Where(call => call.Action == "Prepare").ToArray();
    Check(typedCalls[2].Values.SequenceEqual(new object?[] { 0, 4 }) &&
          typedCalls[3].Values.SequenceEqual(new object?[] { 0, 0, 0, 4 }) &&
          typedCalls[4].Sql.Contains("itemtype = 0", StringComparison.Ordinal),
        "custom storage item type reaches item-index lookup but not GetAllHumans");

    var failingServer = new FakeMySqlServer();
    failingServer.AddFailure("Prepare", "update storageex", new IOException("prepare failed"));
    var failing = NewStorage(failingServer, out _, out var failingDiagnostics);
    IOException failure = Throws<IOException>(failing.Initialize, "Initialize propagates prepare failures");
    Check(failure.Message == "prepare failed" && failingDiagnostics.Reports.Count == 0 &&
          failingServer.AllConnectionsDisposed,
        "prepare failure escapes initialization and still disposes its connection");
}

static void CheckLoad()
{
    var server = new FakeMySqlServer();
    server.SeedHuman(41, "O'Brien");
    server.SeedItem(41, 0, 3, 100, 200, "second");
    server.SeedItem(41, 0, 1, 101, 100, "first");
    server.SeedItem(41, 1, 0, 102, 50, "wrong-type");
    var storage = NewStorage(server, out var adapter, out var diagnostics);
    int id = -5;
    var destination = new List<object> { "prefix" };
    storage.LoadStorageItems("O'Brien", destination, ref id);

    Check(id == 41 && destination.SequenceEqual(new object[] { "prefix", "first", "second" }),
        "existing load resolves StorageID, appends, and requests DBIndex order for ItemType zero");
    LoadRequest load = adapter.Loads.Single();
    Check(load.ParentId == 41 && load.ItemType == 0 && load.SortByDbIndex &&
          server.Calls.Single().Action == "Scalar" &&
          diagnostics.Reports.Count == 0 && server.AllConnectionsDisposed,
        "existing load uses no insert/transaction and disposes its connection");

    var createServer = new FakeMySqlServer { NextStorageId = 73 };
    var creating = NewStorage(createServer, out var createAdapter, out _);
    const string hostileName = "O'Brien; drop table StorageEx";
    int createdId = 99;
    creating.LoadStorageItems(hostileName, new List<object>(), ref createdId);
    var createCalls = createServer.Calls.ToArray();
    Check(createdId == 73 && createCalls.Select(call => call.Action)
              .SequenceEqual(new[] { "Scalar", "NonQuery", "Scalar" }) &&
          createCalls[1].Values.SequenceEqual(new object?[] { hostileName }) &&
          !createCalls[1].Sql.Contains("drop table", StringComparison.OrdinalIgnoreCase) &&
          createAdapter.Loads.Single().ParentId == 73,
        "missing load inserts an escaped parameter, rereads the generated ID, and loads that ID");
    Check(createServer.State.IdToName[73] == hostileName && createServer.AllConnectionsDisposed,
        "created storage retains the literal human name and disposes its connection");

    var typedServer = new FakeMySqlServer();
    typedServer.SeedHuman(12, "Typed");
    var typed = NewStorage(typedServer, out var typedAdapter, out _, storageItemType: 4);
    int typedId = 0;
    typed.LoadStorageItems("Typed", new List<object>(), ref typedId);
    Check(typedId == 12 && typedAdapter.Loads.Single().ItemType == 0 && typedAdapter.Loads.Single().SortByDbIndex,
        "configured storage item type does not alter Delphi's hard-coded load ItemType zero");

    var duplicateServer = new FakeMySqlServer();
    duplicateServer.AddFailure("NonQuery", "insert into storageex",
        new IOException("duplicate human name"), occurrence: 1);
    var duplicate = NewStorage(duplicateServer, out var duplicateAdapter, out var duplicateDiagnostics);
    int duplicateId = 99;
    duplicate.LoadStorageItems("Racer", new List<object>(), ref duplicateId);
    Check(duplicateId == 0 && duplicateAdapter.Loads.Count == 0 &&
          duplicateDiagnostics.Reports is [{ Operation: "TStorageDB:LoadStorageItems", Message: "duplicate human name" }] &&
          duplicateServer.AllConnectionsDisposed,
        "insert failure leaves StorageID zero, reports the outer context, and does not load items");
    duplicateServer.Failures.Clear();
    duplicateServer.SeedHuman(5, "Retry");
    var retryDestination = new List<object>();
    duplicate.LoadStorageItems("Retry", retryDestination, ref duplicateId);
    Check(duplicateId == 5 && duplicateDiagnostics.Reports.Count == 1,
        "a failed load releases the provider lock for the next call");

    var partialServer = new FakeMySqlServer();
    partialServer.SeedHuman(12, "Partial");
    var partial = NewStorage(partialServer, out var partialAdapter, out var partialDiagnostics);
    partialAdapter.FailureItems = ["kept"];
    partialAdapter.FailureAfterItems = new IOException("item reader failed");
    int partialId = 0;
    var partialDestination = new List<object>();
    partial.LoadStorageItems("Partial", partialDestination, ref partialId);
    Check(partialId == 12 && partialDestination.SequenceEqual(new object[] { "kept" }) &&
          partialDiagnostics.Reports is [{ Operation: "TM2DataDB:LoadItemsFromDB", Message: "item reader failed" }] &&
          partialServer.AllConnectionsDisposed,
        "item-load failures are caught at TM2DataDB, preserve the resolved ID and prior items, and dispose the connection");

    var openServer = new FakeMySqlServer { OpenException = new IOException("open failed") };
    var openFailure = NewStorage(openServer, out _, out var openDiagnostics);
    int openId = 55;
    openFailure.LoadStorageItems("Any", new List<object>(), ref openId);
    Check(openId == 0 && openDiagnostics.Reports is [{ Operation: "TStorageDB:LoadStorageItems", Message: "open failed" }] &&
          openServer.Connections.Count == 1 && openServer.AllConnectionsDisposed,
        "connection open failure resets the ref ID, reports LoadStorageItems, and disposes the failed connection");

    var nullServer = new FakeMySqlServer();
    var nullStorage = NewStorage(nullServer, out _, out _);
    Throws<ArgumentNullException>(() =>
    {
        int value = 0;
        nullStorage.LoadStorageItems("Any", null!, ref value);
    }, "LoadStorageItems rejects a null destination before opening a connection");
    Check(nullServer.Connections.Count == 0, "null destination guard does not allocate a connection");
}

static void CheckSave()
{
    var server = new FakeMySqlServer();
    server.SeedHuman(17, "Hero");
    foreach (string table in Expected.ChildTables)
    {
        server.SeedChild(table, 17, 0, 0, 2);
        server.SeedChild(table, 17, 0, 5, 1);
        server.SeedChild(table, 17, 1, 0, 1);
        server.SeedChild(table, 18, 0, 0, 1);
    }
    server.SeedItem(17, 0, 0, 1, 1, "old-zero");
    server.SeedItem(17, 0, 9, 1, 1, "old-nine");
    server.SeedItem(17, 1, 0, 1, 1, "other-type");
    var storage = NewStorage(server, out var adapter, out var diagnostics);
    adapter.FailSaveIndexes.Add(1);
    object saveA = "a";
    object saveB = "b";
    object saveC = "c";
    storage.SaveStorageItems("ignored-name", new object[] { saveA, saveB, saveC }, 17);

    var saveCalls = server.Calls.ToArray();
    Check(saveCalls.Length == 9 && saveCalls.All(call => call.Action == "NonQuery" && call.Transaction is not null),
        "bulk save issues eight child deletes and one Items delete inside one transaction");
    Check(saveCalls.Zip(Expected.ChildTables).All(pair => pair.First.Sql.StartsWith("delete from " + pair.Second.ToLowerInvariant() + " ", StringComparison.Ordinal)) &&
          saveCalls[^1].Sql == "delete from items where itemtype = 0 and parentid = @p0",
        "bulk save preserves child-table order and the hard-coded Items ItemType zero");
    Check(saveCalls.Take(8).All(call => call.Values.SequenceEqual(new object?[] { 0, 17 })) &&
          saveCalls[^1].Values.SequenceEqual(new object?[] { 17 }),
        "bulk delete predicates are scoped by StorageID and the configured item type");
    Check(adapter.Saves.Count == 3 &&
          adapter.Saves.Select(save => save.ItemIndex).SequenceEqual(new[] { 0, 1, 2 }) &&
          adapter.Saves.All(save => save.ParentId == 17 && save.ItemType == 0) &&
          ReferenceEquals(adapter.Saves[0].Item, saveA) &&
          adapter.Saves.All(save => ReferenceEquals(save.Transaction, saveCalls[0].Transaction)),
        "bulk save calls the adapter with zero-based indexes and the shared transaction");
    Check(diagnostics.Reports is [{ Operation: "TM2DataDB:SaveItemToDB", Message: "synthetic item failure" }],
        "an item-write exception reports TM2DataDB context and does not abort the bulk loop");
    Check(server.State.Items.Count(item => item.Key.ParentId == 17 && item.Key.ItemType == 0) == 2 &&
          server.State.Items[new ItemKey(17, 0, 0)].Name == "a" &&
          server.State.Items[new ItemKey(17, 0, 2)].Name == "c" &&
          !server.State.Items.ContainsKey(new ItemKey(17, 0, 1)) &&
          server.State.Items.ContainsKey(new ItemKey(17, 1, 0)),
        "bulk commit retains successful writes from the continuing loop and unrelated item types");
    Check(!server.State.HasChild(new ItemKey(17, 0, 0)) &&
          !server.State.HasChild(new ItemKey(17, 0, 5)) &&
          server.State.HasChildInEveryTable(new ItemKey(17, 1, 0)) &&
          server.State.HasChildInEveryTable(new ItemKey(18, 0, 0)),
        "bulk child cleanup is limited to the configured type and parent");
    FakeTransaction committed = server.Transactions.Single();
    Check(committed.Committed && !committed.RolledBack && committed.Disposed &&
          server.AllConnectionsDisposed,
        "successful bulk save commits, disposes the transaction, and closes the connection");

    var createServer = new FakeMySqlServer { NextStorageId = 88 };
    var creating = NewStorage(createServer, out var createAdapter, out var createDiagnostics);
    const string hostileName = "New'; DELETE FROM StorageEx; --";
    creating.SaveStorageItems(hostileName, new object[] { "created" }, 0);
    Check(createServer.State.NameToId[hostileName] == 88 &&
          createAdapter.Saves.Single().ParentId == 88 &&
          createServer.Calls[1].Values.SequenceEqual(new object?[] { hostileName }) &&
          !createServer.Calls[1].Sql.Contains("delete from", StringComparison.OrdinalIgnoreCase) &&
          createDiagnostics.Reports.Count == 0,
        "bulk save with StorageID zero creates one uniquely named row and writes against its generated ID");

    var rollbackServer = new FakeMySqlServer();
    rollbackServer.SeedHuman(5, "Rollback");
    rollbackServer.SeedItem(5, 0, 0, 10, 20, "old");
    rollbackServer.SeedChild("ItemProgress", 5, 0, 0, 1);
    rollbackServer.AddFailure("NonQuery", "delete from itemadddatabyte", new IOException("delete failed"));
    var rollbackStorage = NewStorage(rollbackServer, out var rollbackAdapter, out var rollbackDiagnostics);
    rollbackStorage.SaveStorageItems("Rollback", new object[] { "replacement" }, 5);
    FakeTransaction rolledBack = rollbackServer.Transactions.Single();
    Check(rolledBack.RolledBack && !rolledBack.Committed && rollbackAdapter.Saves.Count == 0 &&
          rollbackServer.State.Items[new ItemKey(5, 0, 0)].Name == "old" &&
          rollbackServer.State.HasChild(new ItemKey(5, 0, 0)) &&
          rollbackDiagnostics.Reports.Count == 0 && rollbackServer.AllConnectionsDisposed,
        "bulk delete failure rolls back all earlier deletes and is swallowed by the inner handler");

    var commitFailServer = new FakeMySqlServer();
    commitFailServer.SeedHuman(5, "Rollback");
    commitFailServer.SeedItem(5, 0, 0, 10, 20, "old");
    commitFailServer.CommitException = new IOException("commit failed");
    var commitFailStorage = NewStorage(commitFailServer, out _, out var commitFailDiagnostics);
    commitFailStorage.SaveStorageItems("Rollback", new object[] { "replacement" }, 5);
    Check(commitFailServer.Transactions.Single().RolledBack &&
          commitFailServer.State.Items[new ItemKey(5, 0, 0)].Name == "old" &&
          commitFailDiagnostics.Reports.Count == 0,
        "commit failure rolls back staged deletes without an outer diagnostic when rollback succeeds");

    var rollbackFailServer = new FakeMySqlServer();
    rollbackFailServer.SeedHuman(5, "Rollback");
    rollbackFailServer.SeedItem(5, 0, 0, 10, 20, "old");
    rollbackFailServer.AddFailure("NonQuery", "delete from itemprogress", new IOException("delete failed"));
    rollbackFailServer.RollbackException = new IOException("rollback failed");
    var rollbackFailStorage = NewStorage(rollbackFailServer, out _, out var rollbackFailDiagnostics);
    rollbackFailStorage.SaveStorageItems("Rollback", new object[] { "replacement" }, 5);
    Check(rollbackFailDiagnostics.Reports is
          [{ Operation: "TStorageDB:SaveStorageItems", Message: "rollback failed" }] &&
          rollbackFailServer.Transactions.Single().RollbackAttempts == 1 &&
          rollbackFailServer.State.Items[new ItemKey(5, 0, 0)].Name == "old" &&
          rollbackFailServer.AllConnectionsDisposed,
        "rollback failure escapes the inner handler to the outer SaveStorageItems context");

    var beginFailServer = new FakeMySqlServer();
    beginFailServer.SeedHuman(5, "Begin");
    beginFailServer.BeginException = new IOException("begin failed");
    var beginFailStorage = NewStorage(beginFailServer, out _, out var beginFailDiagnostics);
    beginFailStorage.SaveStorageItems("Begin", new object[] { "value" }, 5);
    Check(beginFailDiagnostics.Reports is
          [{ Operation: "TStorageDB:SaveStorageItems", Message: "begin failed" }] &&
          beginFailServer.Calls.Count == 0 && beginFailServer.AllConnectionsDisposed,
        "BeginTransaction failure is caught by the outer wrapper before any delete executes");
}

static void CheckDeleteAndClear()
{
    var deleteServer = new FakeMySqlServer();
    SeedStorageWithRows(deleteServer, 9, "Hero", 4, 123, 456);
    var deleting = NewStorage(deleteServer, out _, out var deleteDiagnostics);
    bool deleted = deleting.DeleteStorageItem(0, "Hero", 123, 456);
    var deleteCalls = deleteServer.Calls.ToArray();
    Check(deleted && deleteCalls.Length == 11 &&
          deleteCalls[0].Sql == "select storageid from storageex where humanname = @p0" &&
          deleteCalls[1].Sql.Contains("makeindex = @p1 and dbindex = @p2 and itemtype = @p3", StringComparison.Ordinal) &&
          deleteCalls.Skip(2).All(call => call.Action == "NonQuery" && call.Transaction is not null),
        "DeleteStorageItem resolves name and ItemIndex before a nine-delete transaction");
    Check(deleteCalls.Skip(2).Zip(Expected.ChildTables).All(pair => pair.First.Sql.StartsWith("delete from " + pair.Second.ToLowerInvariant(), StringComparison.Ordinal)) &&
          deleteCalls[^1].Sql.StartsWith("delete from items where itemtype = @p0 and parentid = @p1 and itemindex = @p2", StringComparison.Ordinal) &&
          deleteCalls.Skip(2).All(call => call.Values.SequenceEqual(new object?[] { 0, 9, 4 })),
        "DeleteStorageItem preserves child order and predicates for one resolved ItemIndex");
    Check(!deleteServer.State.Items.ContainsKey(new ItemKey(9, 0, 4)) &&
          deleteServer.State.Items.ContainsKey(new ItemKey(9, 0, 5)) &&
          !deleteServer.State.HasChild(new ItemKey(9, 0, 4)) &&
          deleteServer.State.HasChildInEveryTable(new ItemKey(9, 0, 5)) &&
          deleteServer.Transactions.Single().Committed &&
          deleteDiagnostics.Reports.Count == 0 && deleteServer.AllConnectionsDisposed,
        "DeleteStorageItem removes only the resolved item and its children, then commits");

    var missingItemServer = new FakeMySqlServer();
    missingItemServer.SeedHuman(9, "Hero");
    var missingItem = NewStorage(missingItemServer, out _, out _);
    Check(!missingItem.DeleteStorageItem(9, "ignored", 1, 2) &&
          missingItemServer.Transactions.Count == 0 &&
          missingItemServer.Calls.All(call => call.Action == "Scalar") &&
          missingItemServer.AllConnectionsDisposed,
        "DeleteStorageItem returns false without a transaction when MakeIndex/DBIndex do not resolve");

    var negativeServer = new FakeMySqlServer();
    var negative = NewStorage(negativeServer, out _, out _);
    Check(!negative.DeleteStorageItem(-7, "ignored", 1, 2) &&
          !negative.ClearStorageItem(-7, "ignored") &&
          negativeServer.Connections.Count == 0,
        "negative StorageIDs return false for delete and clear without opening a connection");

    var missingServer = new FakeMySqlServer();
    var missing = NewStorage(missingServer, out _, out _);
    Check(!missing.DeleteStorageItem(0, "absent", 1, 2) &&
          missingServer.Calls.Single().Sql.Contains("select storageid", StringComparison.Ordinal) &&
          missingServer.State.IdToName.Count == 0,
        "delete by absent name does not create StorageEx");
    var missingClearServer = new FakeMySqlServer();
    var missingClear = NewStorage(missingClearServer, out _, out _);
    Check(!missingClear.ClearStorageItem(0, "absent") &&
          missingClearServer.Calls.Single().Sql.Contains("select storageid", StringComparison.Ordinal) &&
          missingClearServer.State.IdToName.Count == 0,
        "clear by absent name does not create StorageEx");

    var clearServer = new FakeMySqlServer();
    SeedStorageWithRows(clearServer, 14, "Clear", 3, 8, 9);
    var clearing = NewStorage(clearServer, out _, out var clearDiagnostics);
    Check(clearing.ClearStorageItem(0, "Clear") &&
          clearServer.Calls.Count == 10 &&
          clearServer.Calls[0].Action == "Scalar" &&
          clearServer.Calls.Skip(1).All(call => call.Action == "NonQuery" && call.Transaction is not null) &&
          clearServer.State.Items.Keys.All(key => !(key.ParentId == 14 && key.ItemType == 0)) &&
          clearServer.State.Items.ContainsKey(new ItemKey(14, 1, 3)) &&
          !clearServer.State.HasChild(new ItemKey(14, 0, 3)) &&
          !clearServer.State.HasChild(new ItemKey(14, 0, 4)) &&
          clearServer.State.HasChildInEveryTable(new ItemKey(14, 1, 3)) &&
          clearServer.Transactions.Single().Committed &&
          clearDiagnostics.Reports.Count == 0 && clearServer.AllConnectionsDisposed,
        "ClearStorageItem resolves an existing name, removes all matching children/items, and preserves other types");

    var deleteRollbackServer = new FakeMySqlServer();
    SeedStorageWithRows(deleteRollbackServer, 9, "Hero", 4, 123, 456);
    deleteRollbackServer.AddFailure("NonQuery", "delete from itemadddatabyte", new IOException("delete failed"));
    var deleteRollback = NewStorage(deleteRollbackServer, out _, out var deleteRollbackDiagnostics);
    Check(!deleteRollback.DeleteStorageItem(9, "ignored", 123, 456) &&
          deleteRollbackServer.Transactions.Single().RolledBack &&
          deleteRollbackServer.State.Items.ContainsKey(new ItemKey(9, 0, 4)) &&
          deleteRollbackServer.State.HasChildInEveryTable(new ItemKey(9, 0, 4)) &&
          deleteRollbackDiagnostics.Reports.Count == 0,
        "delete statement failure rolls back earlier child deletes and returns false without an outer diagnostic");

    var clearRollbackFailServer = new FakeMySqlServer();
    SeedStorageWithRows(clearRollbackFailServer, 9, "Hero", 4, 123, 456);
    clearRollbackFailServer.AddFailure("NonQuery", "delete from itemvalueadd", new IOException("delete failed"));
    clearRollbackFailServer.RollbackException = new IOException("rollback failed");
    var clearRollbackFail = NewStorage(clearRollbackFailServer, out _, out var clearRollbackFailDiagnostics);
    Check(!clearRollbackFail.ClearStorageItem(9, "ignored") &&
          clearRollbackFailDiagnostics.Reports is
          [{ Operation: "TStorageDB:ClearStorageItem", Message: "rollback failed" }] &&
          clearRollbackFailServer.State.Items.ContainsKey(new ItemKey(9, 0, 4)) &&
          clearRollbackFailServer.AllConnectionsDisposed,
        "clear rollback failure reaches the outer ClearStorageItem context and still returns false");
}

static void CheckAdd()
{
    var server = new FakeMySqlServer();
    server.SeedHuman(30, "Hero");
    server.SeedItem(30, 0, 2, 1, 1, "old-two");
    server.SeedItem(30, 0, 9, 1, 1, "old-nine");
    server.SeedItem(30, 1, 99, 1, 1, "other-type");
    var storage = NewStorage(server, out var adapter, out var diagnostics);
    object newItem = "new";
    Check(storage.AddStorageItem(30, "ignored", newItem) &&
          adapter.Saves is [{ ParentId: 30, ItemType: 0, ItemIndex: 10, Transaction: null }] &&
          ReferenceEquals(adapter.Saves[0].Item, newItem) &&
          server.State.Items[new ItemKey(30, 0, 10)].Name == "new" &&
          server.Transactions.Count == 0 && diagnostics.Reports.Count == 0,
        "AddStorageItem uses max(ItemIndex)+1, ignores the name for a nonzero ID, and writes outside a transaction");
    Check(server.Calls.All(call => call.Transaction is null) && server.AllConnectionsDisposed,
        "AddStorageItem creates no transaction and disposes its connection");

    var createServer = new FakeMySqlServer { NextStorageId = 70 };
    var creating = NewStorage(createServer, out var createAdapter, out _);
    Check(creating.AddStorageItem(0, "Fresh", "first") &&
          createServer.State.IdToName[70] == "Fresh" &&
          createAdapter.Saves.Single().ParentId == 70 &&
          createAdapter.Saves.Single().ItemIndex == 1,
        "AddStorageItem with ID zero creates storage and falls back to ItemIndex one when max is absent");

    var typedServer = new FakeMySqlServer();
    typedServer.SeedHuman(4, "Typed");
    typedServer.SeedItem(4, 4, 5, 1, 1, "typed-five");
    typedServer.SeedItem(4, 0, 88, 1, 1, "type-zero");
    var typed = NewStorage(typedServer, out var typedAdapter, out _, storageItemType: 4);
    Check(typed.AddStorageItem(4, "ignored", "next") &&
          typedAdapter.Saves.Single() is { ItemType: 4, ItemIndex: 6 },
        "configured item type scopes max(ItemIndex)+1 and the inserted item");

    var failureServer = new FakeMySqlServer();
    failureServer.SeedHuman(8, "Failure");
    var failing = NewStorage(failureServer, out var failingAdapter, out var failureDiagnostics);
    failingAdapter.FailSaveIndexes.Add(0);
    Check(failing.AddStorageItem(8, "ignored", "lost") &&
          failingAdapter.Saves.Count == 1 &&
          failureDiagnostics.Reports is
          [{ Operation: "TM2DataDB:SaveItemToDB", Message: "synthetic item failure" }] &&
          failureServer.State.Items.Count == 0 &&
          failureServer.Transactions.Count == 0,
        "single-add item failure is reported as TM2DataDB:SaveItemToDB while AddStorageItem still succeeds");

    var lookupFailServer = new FakeMySqlServer();
    lookupFailServer.SeedHuman(8, "Failure");
    lookupFailServer.AddFailure("Scalar", "ifnull(max(itemindex)", new IOException("max failed"));
    var lookupFail = NewStorage(lookupFailServer, out var lookupAdapter, out var lookupDiagnostics);
    Check(!lookupFail.AddStorageItem(8, "ignored", "not-written") &&
          lookupAdapter.Saves.Count == 0 &&
          lookupDiagnostics.Reports is [{ Operation: "TStorageDB:AddStorageItem", Message: "max failed" }] &&
          lookupFailServer.AllConnectionsDisposed,
        "index lookup failure is caught by the outer AddStorageItem context and returns false");

    var negativeServer = new FakeMySqlServer();
    var negative = NewStorage(negativeServer, out var negativeAdapter, out _);
    Check(negative.AddStorageItem(-3, "ignored", "negative-parent") &&
          negativeAdapter.Saves.Single() is { ParentId: -3, ItemIndex: 1 } &&
          negativeServer.State.Items.ContainsKey(new ItemKey(-3, 0, 1)),
        "AddStorageItem treats any nonzero StorageID, including a negative one, as supplied just as Delphi does");
}

static void CheckRenameAndEnumeration()
{
    var server = new FakeMySqlServer();
    server.SeedHuman(11, "Alice");
    server.SeedHuman(29, "Bob");
    server.SeedHuman(50, "Lonely");
    server.SeedHuman(60, "TypedOnly");
    server.SeedItem(11, 0, 0, 1, 1, "a");
    server.SeedItem(29, 0, 0, 1, 1, "b");
    server.SeedItem(60, 4, 0, 1, 1, "typed");
    var storage = NewStorage(server, out _, out var diagnostics);

    storage.RenameHumanName("Alice", "Bob");
    var collision = server.Calls.Single();
    Check(collision.Action == "NonQuery" && collision.Transaction is null &&
          collision.Sql.Contains("not exists (select 1 from (select humanname from storageex) t2", StringComparison.Ordinal) &&
          collision.Values.SequenceEqual(new object?[] { "Bob", "Alice", "Bob" }) &&
          server.State.IdToName[11] == "Alice" && diagnostics.Reports.Count == 0,
        "rename collision is guarded by NOT EXISTS and sends new/old/new as bound parameters");
    server.Calls.Clear();

    storage.RenameHumanName("Alice", "Renamed");
    IReadOnlyList<MySqlStorageHuman> humans = storage.GetAllHumans();
    Check(humans.SequenceEqual(new[]
          {
              new MySqlStorageHuman(11, "Renamed"),
              new MySqlStorageHuman(29, "Bob")
          }) &&
          server.Calls.Count == 2 &&
          server.Calls[1].Sql.Contains("where itemtype = 0 and parentid = a.storageid", StringComparison.Ordinal) &&
          server.Calls[1].Values.Length == 0,
        "GetAllHumans preserves StorageID/name pairs, uses hard-coded container type zero, and excludes empty/other-type storage");
    IStorageDbProvider provider = storage;
    var structuredHumans = new List<TStorageHuman> { new(-1, "stale") };
    provider.GetAllHumans(structuredHumans);
    Check(structuredHumans.SequenceEqual(new[]
          {
              new TStorageHuman(11, "Renamed"),
              new TStorageHuman(29, "Bob")
          }),
        "IStorageDbProvider projection preserves MySQL StorageID and query order while clearing stale rows");
    Check(diagnostics.Reports.Count == 0 && server.AllConnectionsDisposed,
        "rename and enumeration complete without diagnostics or leaked connections");

    server.ReaderFailureAtRow = 1;
    server.ReaderFailure = new IOException("reader failed");
    IReadOnlyList<MySqlStorageHuman> partial = storage.GetAllHumans();
    Check(partial.SequenceEqual(new[] { new MySqlStorageHuman(11, "Renamed") }) &&
          diagnostics.Reports is [{ Operation: "TStorageDB:GetAllHumans", Message: "reader failed" }] &&
          server.AllReadersDisposed && server.AllCommandsDisposed && server.AllConnectionsDisposed,
        "enumeration failure preserves rows already read, reports GetAllHumans, and disposes reader/command/connection");
    server.ReaderFailureAtRow = null;
    server.ReaderFailure = null;
    diagnostics.Reset();

    server.AddFailure("NonQuery", "update storageex", new IOException("rename failed"));
    storage.RenameHumanName("Bob", "Robert");
    Check(server.State.IdToName[29] == "Bob" &&
          diagnostics.Reports is [{ Operation: "TStorageDB:RenameHumanName", Message: "rename failed" }] &&
          server.AllConnectionsDisposed,
        "rename database failure is swallowed with the TStorageDB:RenameHumanName diagnostic");
}

static MySqlStorageDB NewStorage(FakeMySqlServer server, out FakeItemAdapter adapter,
    out TestDiagnostics diagnostics, int storageItemType = 0)
{
    adapter = new FakeItemAdapter(server);
    diagnostics = new TestDiagnostics();
    return new MySqlStorageDB(server.Connect, adapter, diagnostics, storageItemType);
}

static void SeedStorageWithRows(FakeMySqlServer server, int storageId, string humanName,
    int itemIndex, int makeIndex, int dbIndex)
{
    server.SeedHuman(storageId, humanName);
    server.SeedItem(storageId, 0, itemIndex, makeIndex, dbIndex, "target");
    server.SeedItem(storageId, 0, itemIndex + 1, makeIndex + 1, dbIndex + 1, "sibling");
    server.SeedItem(storageId, 1, itemIndex, makeIndex, dbIndex, "other-type");
    foreach (string table in Expected.ChildTables)
    {
        server.SeedChild(table, storageId, 0, itemIndex, 1);
        server.SeedChild(table, storageId, 0, itemIndex + 1, 1);
        server.SeedChild(table, storageId, 1, itemIndex, 1);
    }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static TException Throws<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException exception)
    {
        return exception;
    }

    throw new InvalidOperationException("FAILED: " + message);
}

static string NormalizeSource(string text) =>
    string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static int Count(string text, string value)
{
    int count = 0;
    int offset = 0;
    while ((offset = text.IndexOf(value, offset, StringComparison.Ordinal)) >= 0)
    {
        count++;
        offset += value.Length;
    }
    return count;
}

readonly record struct ItemKey(int ParentId, int ItemType, int ItemIndex);

sealed record FakeItem(int MakeIndex, int DbIndex, string Name);

sealed record FakeCall(
    string Action,
    string Sql,
    string[] ParameterNames,
    object?[] Values,
    FakeConnection Connection,
    FakeTransaction? Transaction);

sealed record LoadRequest(FakeConnection Connection, int ParentId, int ItemType, bool SortByDbIndex);

sealed record SaveRequest(
    FakeConnection Connection,
    FakeTransaction? Transaction,
    object Item,
    int ParentId,
    int ItemType,
    int ItemIndex);

sealed record Diagnostic(string Operation, string Message, Exception Exception);

sealed class TestDiagnostics : IMySqlStorageDiagnostics
{
    public List<Diagnostic> Reports { get; } = [];

    public void Report(string operation, Exception exception) =>
        Reports.Add(new Diagnostic(operation, exception.Message, exception));

    public void Reset() => Reports.Clear();
}

sealed class FakeState
{
    public int NextStorageId { get; set; } = 1;
    public Dictionary<string, int> NameToId { get; } = new(StringComparer.Ordinal);
    public Dictionary<int, string> IdToName { get; } = [];
    public Dictionary<ItemKey, FakeItem> Items { get; } = [];
    public Dictionary<string, Dictionary<ItemKey, int>> ChildRows { get; } =
        new(StringComparer.OrdinalIgnoreCase);

    public FakeState Clone()
    {
        var clone = new FakeState { NextStorageId = NextStorageId };
        foreach (var pair in NameToId) clone.NameToId.Add(pair.Key, pair.Value);
        foreach (var pair in IdToName) clone.IdToName.Add(pair.Key, pair.Value);
        foreach (var pair in Items) clone.Items.Add(pair.Key, pair.Value);
        foreach (var table in ChildRows)
        {
            var rows = new Dictionary<ItemKey, int>();
            foreach (var pair in table.Value) rows.Add(pair.Key, pair.Value);
            clone.ChildRows.Add(table.Key, rows);
        }
        return clone;
    }

    public bool HasChild(ItemKey key) => ChildRows.Values.Any(rows => rows.ContainsKey(key));

    public bool HasChildInEveryTable(ItemKey key) =>
        ChildRows.Count == Expected.ChildTables.Length &&
        ChildRows.Values.All(rows => rows.ContainsKey(key));
}

sealed class FakeMySqlServer
{
    private static readonly HashSet<string> LowerChildTables =
        new(Expected.ChildTables.Select(table => table.ToLowerInvariant()), StringComparer.Ordinal);

    public FakeState State { get; set; } = new();
    public List<FakeConnection> Connections { get; } = [];
    public List<FakeTransaction> Transactions { get; } = [];
    public List<FakeCall> Calls { get; } = [];
    public List<FailureRule> Failures { get; } = [];
    public Exception? OpenException { get; set; }
    public Exception? BeginException { get; set; }
    public Exception? CommitException { get; set; }
    public Exception? RollbackException { get; set; }
    public int? ReaderFailureAtRow { get; set; }
    public Exception? ReaderFailure { get; set; }
    public int NextStorageId { get => State.NextStorageId; set => State.NextStorageId = value; }
    public bool AllConnectionsDisposed => Connections.All(connection => connection.IsDisposed);
    public bool AllCommandsDisposed => Commands.All(command => command.IsDisposed);
    public bool AllReadersDisposed => Readers.All(reader => reader.Disposed);
    public List<FakeCommand> Commands { get; } = [];
    public List<FakeDataReader> Readers { get; } = [];

    public FakeConnection Connect()
    {
        var connection = new FakeConnection(this);
        Connections.Add(connection);
        return connection;
    }

    public void SeedHuman(int storageId, string humanName)
    {
        State.IdToName.Add(storageId, humanName);
        State.NameToId.Add(humanName, storageId);
        State.NextStorageId = Math.Max(State.NextStorageId, storageId + 1);
    }

    public void SeedItem(int parentId, int itemType, int itemIndex, int makeIndex, int dbIndex, string name) =>
        State.Items[new ItemKey(parentId, itemType, itemIndex)] = new FakeItem(makeIndex, dbIndex, name);

    public void SeedChild(string table, int parentId, int itemType, int itemIndex, int count)
    {
        var key = new ItemKey(parentId, itemType, itemIndex);
        if (!State.ChildRows.TryGetValue(table, out var rows))
        {
            rows = [];
            State.ChildRows.Add(table, rows);
        }
        rows[key] = rows.GetValueOrDefault(key) + count;
    }

    public void AddFailure(string action, string? sqlFragment, Exception exception, int occurrence = 1) =>
        Failures.Add(new FailureRule(action, sqlFragment, exception, occurrence));

    public void ThrowIfRequested(string action, string sql)
    {
        foreach (FailureRule rule in Failures)
        {
            if (!string.Equals(rule.Action, action, StringComparison.Ordinal) ||
                (rule.SqlFragment is not null &&
                 !sql.Contains(rule.SqlFragment, StringComparison.Ordinal))) continue;
            rule.Remaining--;
            if (rule.Remaining == 0) throw rule.Exception;
        }
    }

    public void RecordPrepare(FakeCall call)
    {
        Calls.Add(call);
        ThrowIfRequested("Prepare", call.Sql);
    }

    public int RecordNonQuery(FakeCall call)
    {
        Calls.Add(call);
        ThrowIfRequested("NonQuery", call.Sql);
        return HandleNonQuery(call, StateFor(call.Transaction));
    }

    public object? RecordScalar(FakeCall call)
    {
        Calls.Add(call);
        ThrowIfRequested("Scalar", call.Sql);
        return HandleScalar(call, StateFor(call.Transaction));
    }

    public FakeDataReader RecordReader(FakeCommand command)
    {
        FakeCall call = command.Snapshot("Reader");
        Calls.Add(call);
        ThrowIfRequested("Reader", call.Sql);
        if (!call.Sql.StartsWith("select a.storageid, a.humanname from storageex a", StringComparison.Ordinal))
            throw new InvalidOperationException("Unsupported fake reader SQL: " + call.Sql);

        FakeState state = StateFor(call.Transaction);
        var rows = state.IdToName.Keys
            .OrderBy(id => id)
            .Where(id => state.Items.Keys.Any(key => key.ParentId == id && key.ItemType == 0))
            .Select(id => new object?[] { id, state.IdToName[id] })
            .ToList();
        var reader = new FakeDataReader(rows, ReaderFailureAtRow, ReaderFailure);
        Readers.Add(reader);
        return reader;
    }

    public IReadOnlyList<object> ReadItems(int parentId, int itemType, bool sortByDbIndex)
    {
        IEnumerable<KeyValuePair<ItemKey, FakeItem>> query =
            State.Items.Where(pair => pair.Key.ParentId == parentId && pair.Key.ItemType == itemType);
        query = sortByDbIndex
            ? query.OrderBy(pair => pair.Value.DbIndex).ThenBy(pair => pair.Key.ItemIndex)
            : query.OrderBy(pair => pair.Key.ItemIndex);
        return query.Select(pair => (object)pair.Value.Name).ToArray();
    }

    public void WriteItem(FakeConnection connection, FakeTransaction? transaction, object item,
        int parentId, int itemType, int itemIndex)
    {
        if (transaction is not null && !ReferenceEquals(transaction.OwnerConnection, connection))
            throw new InvalidOperationException("Adapter used a transaction from another connection.");
        FakeState state = StateFor(transaction);
        state.Items[new ItemKey(parentId, itemType, itemIndex)] =
            new FakeItem(0, 0, Convert.ToString(item, CultureInfo.InvariantCulture) ?? string.Empty);
    }

    private FakeState StateFor(FakeTransaction? transaction) => transaction?.WorkingState ?? State;

    private int HandleNonQuery(FakeCall call, FakeState state)
    {
        string sql = call.Sql;
        if (sql.StartsWith("insert into storageex(humanname) values (@p0)", StringComparison.Ordinal))
        {
            string name = Text(call, 0);
            if (state.NameToId.ContainsKey(name))
                throw new IOException("Duplicate entry for key uk_HumanName");
            int id = state.NextStorageId++;
            state.NameToId.Add(name, id);
            state.IdToName.Add(id, name);
            return 1;
        }

        if (sql.StartsWith("update storageex set humanname = @p0 where humanname = @p1", StringComparison.Ordinal))
        {
            string newName = Text(call, 0);
            string oldName = Text(call, 1);
            if (Text(call, 2) != newName)
                throw new InvalidOperationException("FAILED: rename predicate repeats the new name");
            if (!state.NameToId.TryGetValue(oldName, out int id) || state.NameToId.ContainsKey(newName)) return 0;
            state.NameToId.Remove(oldName);
            state.NameToId.Add(newName, id);
            state.IdToName[id] = newName;
            return 1;
        }

        if (sql.StartsWith("delete from ", StringComparison.Ordinal))
            return DeleteRows(call, state);

        throw new InvalidOperationException("Unsupported fake non-query SQL: " + sql);
    }

    private static object? HandleScalar(FakeCall call, FakeState state)
    {
        string sql = call.Sql;
        if (sql.StartsWith("select storageid from storageex where humanname = @p0", StringComparison.Ordinal))
            return state.NameToId.TryGetValue(Text(call, 0), out int id) ? id : null;
        if (sql.StartsWith("select ifnull(max(itemindex), 0) + 1 from items", StringComparison.Ordinal))
        {
            int parentId = Int(call, 0);
            int itemType = Int(call, 1);
            int[] indexes = state.Items.Keys
                .Where(key => key.ParentId == parentId && key.ItemType == itemType)
                .Select(key => key.ItemIndex).ToArray();
            return indexes.Length == 0 ? 1 : indexes.Max() + 1;
        }

        if (sql.StartsWith("select itemindex from items where parentid = @p0 and makeindex = @p1", StringComparison.Ordinal))
        {
            int parentId = Int(call, 0);
            int makeIndex = Int(call, 1);
            int dbIndex = Int(call, 2);
            int itemType = Int(call, 3);
            int[] matches = state.Items
                .Where(pair => pair.Key.ParentId == parentId && pair.Key.ItemType == itemType &&
                               pair.Value.MakeIndex == makeIndex && pair.Value.DbIndex == dbIndex)
                .Select(pair => pair.Key.ItemIndex).OrderBy(index => index).ToArray();
            return matches.Length == 0 ? null : matches[0];
        }

        throw new InvalidOperationException("Unsupported fake scalar SQL: " + sql);
    }

    private static int DeleteRows(FakeCall call, FakeState state)
    {
        string remainder = call.Sql["delete from ".Length..];
        string table = remainder[..remainder.IndexOf(' ')];
        if (table == "items")
        {
            int itemType = call.Values.Length == 1 ||
                           call.Sql.Contains("itemtype = 0 and parentid = @p0", StringComparison.Ordinal)
                ? 0
                : Int(call, 0);
            int parentId = call.Values.Length == 1 ? Int(call, 0) : Int(call, 1);
            int? itemIndex = call.Values.Length == 3 ? Int(call, 2) : null;
            var keys = state.Items.Keys.Where(key =>
                key.ParentId == parentId && key.ItemType == itemType &&
                (itemIndex is null || key.ItemIndex == itemIndex)).ToArray();
            foreach (ItemKey key in keys) state.Items.Remove(key);
            return keys.Length;
        }

        if (!LowerChildTables.Contains(table))
            throw new InvalidOperationException("Unsupported child table in fake delete: " + table);

        int childType = Int(call, 0);
        int childParent = Int(call, 1);
        int? childIndex = call.Values.Length == 3 ? Int(call, 2) : null;
        int removed = 0;
        if (!state.ChildRows.TryGetValue(table, out var childRows)) return 0;
        var childKeys = childRows.Keys.Where(key =>
            key.ParentId == childParent && key.ItemType == childType &&
            (childIndex is null || key.ItemIndex == childIndex)).ToArray();
        foreach (ItemKey key in childKeys)
        {
            removed += childRows[key];
            childRows.Remove(key);
        }
        return removed;
    }

    private static int Int(FakeCall call, int index) =>
        Convert.ToInt32(call.Values[index], CultureInfo.InvariantCulture);

    private static string Text(FakeCall call, int index) =>
        Convert.ToString(call.Values[index], CultureInfo.InvariantCulture) ?? string.Empty;
}

sealed class FailureRule(string action, string? sqlFragment, Exception exception, int remaining)
{
    public string Action { get; } = action;
    public string? SqlFragment { get; } = sqlFragment?.ToLowerInvariant();
    public Exception Exception { get; } = exception;
    public int Remaining { get; set; } = remaining;
}

sealed class FakeConnection(FakeMySqlServer server) : DbConnection
{
    private ConnectionState state = ConnectionState.Closed;

    public bool IsDisposed { get; private set; }
    [AllowNull]
    public override string ConnectionString { get; set; } = "fake-mysql";
    public override string Database => "fake";
    public override string DataSource => "memory";
    public override string ServerVersion => "fake-8.0";
    public override ConnectionState State => state;
    public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
    public override void Close() => state = ConnectionState.Closed;

    public override void Open()
    {
        if (state == ConnectionState.Open) return;
        if (server.OpenException is not null) throw server.OpenException;
        state = ConnectionState.Open;
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        if (server.BeginException is not null) throw server.BeginException;
        var transaction = new FakeTransaction(this, server, isolationLevel, server.State.Clone());
        server.Transactions.Add(transaction);
        return transaction;
    }

    protected override DbCommand CreateDbCommand()
    {
        var command = new FakeCommand(this, server);
        server.Commands.Add(command);
        return command;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            IsDisposed = true;
            state = ConnectionState.Closed;
        }
        base.Dispose(disposing);
    }
}

sealed class FakeTransaction : DbTransaction
{
    private readonly FakeMySqlServer server;
    private bool completed;

    public FakeTransaction(FakeConnection connection, FakeMySqlServer server,
        IsolationLevel isolationLevel, FakeState workingState)
    {
        OwnerConnection = connection;
        this.server = server;
        IsolationLevel = isolationLevel;
        WorkingState = workingState;
    }

    public FakeConnection OwnerConnection { get; }
    public FakeState WorkingState { get; }
    public int CommitAttempts { get; private set; }
    public int RollbackAttempts { get; private set; }
    public bool Committed { get; private set; }
    public bool RolledBack { get; private set; }
    public bool Disposed { get; private set; }
    public override IsolationLevel IsolationLevel { get; }
    protected override DbConnection DbConnection => OwnerConnection;

    public override void Commit()
    {
        CommitAttempts++;
        if (server.CommitException is not null) throw server.CommitException;
        if (completed) throw new InvalidOperationException("Transaction is already complete.");
        server.State = WorkingState;
        completed = true;
        Committed = true;
    }

    public override void Rollback()
    {
        RollbackAttempts++;
        if (server.RollbackException is not null) throw server.RollbackException;
        if (completed) throw new InvalidOperationException("Transaction is already complete.");
        completed = true;
        RolledBack = true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Disposed = true;
        base.Dispose(disposing);
    }
}

sealed class FakeCommand(FakeConnection connection, FakeMySqlServer server) : DbCommand
{
    private readonly FakeParameterCollection parameters = new();
    private FakeTransaction? transaction;

    public bool IsDisposed { get; private set; }
    [AllowNull]
    public override string CommandText { get; set; } = string.Empty;
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; }
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    [AllowNull]
    protected override DbConnection DbConnection { get => connection; set => throw new NotSupportedException(); }
    protected override DbParameterCollection DbParameterCollection => parameters;
    protected override DbTransaction? DbTransaction { get => transaction; set => transaction = (FakeTransaction?)value; }
    public override void Cancel() { }
    public override int ExecuteNonQuery() => server.RecordNonQuery(Snapshot("NonQuery"));
    public override object? ExecuteScalar() => server.RecordScalar(Snapshot("Scalar"));
    public override void Prepare() => server.RecordPrepare(Snapshot("Prepare"));
    protected override DbParameter CreateDbParameter() => new FakeParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => server.RecordReader(this);

    public FakeCall Snapshot(string action) => new(
        action,
        NormalizeSql(CommandText),
        parameters.Cast<DbParameter>().Select(parameter => parameter.ParameterName).ToArray(),
        parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray(),
        connection,
        transaction);

    protected override void Dispose(bool disposing)
    {
        if (disposing) IsDisposed = true;
        base.Dispose(disposing);
    }

    private static string NormalizeSql(string sql) =>
        string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToLowerInvariant();
}

sealed class FakeParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    [AllowNull]
    public override string ParameterName { get; set; } = string.Empty;
    [AllowNull]
    public override string SourceColumn { get; set; } = string.Empty;
    public override object? Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override void ResetDbType() { }
}

sealed class FakeParameterCollection : DbParameterCollection
{
    private readonly List<DbParameter> items = [];
    public override int Count => items.Count;
    public override object SyncRoot => ((ICollection)items).SyncRoot;
    public override int Add(object value) { items.Add((DbParameter)value); return items.Count - 1; }
    public override void AddRange(Array values) { foreach (object? value in values) Add(value!); }
    public override void Clear() => items.Clear();
    public override bool Contains(object value) => items.Contains((DbParameter)value);
    public override bool Contains(string value) => IndexOf(value) >= 0;
    public override void CopyTo(Array array, int index) => ((ICollection)items).CopyTo(array, index);
    public override IEnumerator GetEnumerator() => items.GetEnumerator();
    public override int IndexOf(object value) => items.IndexOf((DbParameter)value);
    public override int IndexOf(string parameterName) =>
        items.FindIndex(parameter => parameter.ParameterName == parameterName);
    public override void Insert(int index, object value) => items.Insert(index, (DbParameter)value);
    public override void Remove(object value) => items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => items.RemoveAt(index);
    public override void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));
    protected override DbParameter GetParameter(int index) => items[index];
    protected override DbParameter GetParameter(string parameterName) => items[IndexOf(parameterName)];
    protected override void SetParameter(int index, DbParameter value) => items[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value)
    {
        int index = IndexOf(parameterName);
        if (index < 0) items.Add(value);
        else items[index] = value;
    }
}

sealed class FakeDataReader(IReadOnlyList<object?[]> rows, int? failAfterRows, Exception? failure) : DbDataReader
{
    private int index;
    private int rowsRead;
    private object?[] current = [];
    private bool isClosed;

    public bool Disposed { get; private set; }
    public override int Depth => 0;
    public override int FieldCount => 2;
    public override bool HasRows => rows.Count > 0;
    public override bool IsClosed => isClosed || Disposed;
    public override int RecordsAffected => -1;
    public override object this[int ordinal] => GetValue(ordinal);
    public override object this[string name] => GetValue(GetOrdinal(name));

    public override bool Read()
    {
        if (failAfterRows is not null && rowsRead == failAfterRows)
            throw failure ?? new InvalidOperationException("Synthetic reader failure.");
        if (index >= rows.Count) return false;
        current = rows[index++];
        rowsRead++;
        return true;
    }

    public override bool NextResult() => false;
    public override object GetValue(int ordinal) => current[ordinal] ?? DBNull.Value;
    public override int GetValues(object[] values)
    {
        int count = Math.Min(values.Length, FieldCount);
        for (int ordinal = 0; ordinal < count; ordinal++) values[ordinal] = GetValue(ordinal);
        return count;
    }
    public override bool IsDBNull(int ordinal) => GetValue(ordinal) is DBNull;
    public override string GetName(int ordinal) => ordinal == 0 ? "StorageID" : "HumanName";
    public override int GetOrdinal(string name) => name == "StorageID" ? 0 : name == "HumanName" ? 1 : -1;
    public override Type GetFieldType(int ordinal) => ordinal == 0 ? typeof(int) : typeof(string);
    public override string GetDataTypeName(int ordinal) => ordinal == 0 ? "INTEGER" : "VARCHAR";
    public override IEnumerator GetEnumerator() => new DbEnumerator(this, closeReader: false);
    public override bool GetBoolean(int ordinal) => Convert.ToBoolean(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override byte GetByte(int ordinal) => Convert.ToByte(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) =>
        throw new NotSupportedException();
    public override char GetChar(int ordinal) => Convert.ToChar(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) =>
        throw new NotSupportedException();
    public override DateTime GetDateTime(int ordinal) => Convert.ToDateTime(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override decimal GetDecimal(int ordinal) => Convert.ToDecimal(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override double GetDouble(int ordinal) => Convert.ToDouble(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override float GetFloat(int ordinal) => Convert.ToSingle(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override Guid GetGuid(int ordinal) => (Guid)GetValue(ordinal);
    public override short GetInt16(int ordinal) => Convert.ToInt16(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override int GetInt32(int ordinal) => Convert.ToInt32(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override long GetInt64(int ordinal) => Convert.ToInt64(GetValue(ordinal), CultureInfo.InvariantCulture);
    public override string GetString(int ordinal) => Convert.ToString(GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty;
    public override void Close() => isClosed = true;

    protected override void Dispose(bool disposing)
    {
        if (disposing && !Disposed)
        {
            Disposed = true;
            isClosed = true;
        }
        base.Dispose(disposing);
    }
}

sealed class FakeItemAdapter(FakeMySqlServer server) : IMySqlStorageItemAdapter
{
    public List<LoadRequest> Loads { get; } = [];
    public List<SaveRequest> Saves { get; } = [];
    public List<object>? FailureItems { get; set; }
    public Exception? FailureAfterItems { get; set; }
    public HashSet<int> FailSaveIndexes { get; } = [];

    public IReadOnlyList<object> LoadItems(DbConnection connection, int parentId, int itemType, bool sortByDbIndex)
    {
        var fakeConnection = (FakeConnection)connection;
        Loads.Add(new LoadRequest(fakeConnection, parentId, itemType, sortByDbIndex));
        if (FailureItems is not null)
            return new ThrowAfterList<object>(FailureItems,
                FailureAfterItems ?? new IOException("Synthetic lazy item failure."));
        return server.ReadItems(parentId, itemType, sortByDbIndex);
    }

    public void SaveItem(DbConnection connection, DbTransaction? transaction, object item,
        int parentId, int itemType, int itemIndex)
    {
        var fakeConnection = (FakeConnection)connection;
        var fakeTransaction = (FakeTransaction?)transaction;
        int callIndex = Saves.Count;
        Saves.Add(new SaveRequest(fakeConnection, fakeTransaction, item, parentId, itemType, itemIndex));
        if (FailSaveIndexes.Contains(callIndex))
            throw new IOException("synthetic item failure");
        server.WriteItem(fakeConnection, fakeTransaction, item, parentId, itemType, itemIndex);
    }
}

sealed class ThrowAfterList<T>(IEnumerable<T> prefix, Exception exception) : IReadOnlyList<T>
{
    private readonly T[] values = prefix.ToArray();
    public int Count => values.Length;
    public T this[int index] => values[index];
    public IEnumerator<T> GetEnumerator()
    {
        foreach (T value in values) yield return value;
        throw exception;
    }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

static class Expected
{
    public static readonly string[] ChildTables =
    [
        "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
        "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd"
    ];
}
