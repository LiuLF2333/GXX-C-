using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

CheckSourceAnchors();
CheckCrudAndSorting();
CheckHumanQueryOrderAndFilter();
CheckCaseUniquenessAndRename();
CheckNullSemantics();
CheckTransactionsAndFailures();

Console.WriteLine("Wave 39 / 048 SqliteStorageDB parity checks passed.");

static void CheckSourceAnchors()
{
    string root = AppContext.BaseDirectory;
    string storagePas = File.ReadAllText(Path.Combine(root, "SqliteStorageDB.pas"));
    string commonPas = File.ReadAllText(Path.Combine(root, "M2DataCommon.pas"));
    string schemaPas = File.ReadAllText(Path.Combine(root, "SqliteCreateTableSql.pas"));

    Check(storagePas.Contains("if FStatementGetStorageID.Step = SQLITE_ROW then", StringComparison.Ordinal),
        "Delphi distinguishes a returned StorageEx row from an absent row");
    Check(storagePas.Contains("if FStatementGetItemIndex.Step = SQLITE_ROW then", StringComparison.Ordinal) &&
          storagePas.Contains("ItemIndex := FStatementGetItemIndex.OrderGetColumnValueInt;", StringComparison.Ordinal),
        "Delphi delete lookup keys on Step=SQLITE_ROW and converts the column separately");
    Check(storagePas.Contains("FDB.RollBack;", StringComparison.Ordinal) &&
          commonPas.Contains("MainOutMessage('[Exception] TStorageDB:SaveStorageItems;' + E.Message);", StringComparison.Ordinal),
        "Delphi rollback errors can escape to the TStorageDB wrapper");
    Check(schemaPas.Contains("\"HumanName\"  TEXT(14) NOT NULL COLLATE NOCASE", StringComparison.Ordinal) &&
          schemaPas.Contains("CONSTRAINT \"uk_HumanName\" UNIQUE (\"HumanName\" ASC)", StringComparison.Ordinal),
        "official StorageEx schema supplies case-insensitive name uniqueness");
}

static void CheckCrudAndSorting()
{
    using var database = new MemoryDatabase("crud");
    NonQuery(database.Anchor, FixtureSchema.Standard);
    var adapter = new TestItemAdapter();
    var diagnostics = new TestDiagnostics();
    var storage = database.CreateStorage(adapter, diagnostics);
    storage.Initialize();
    Check(diagnostics.Reports.Count == 0, "Initialize does not execute or report failures");

    var destination = new List<object> { "existing" };
    int zuluId = -1;
    storage.LoadStorageItems("Zulu", destination, ref zuluId);
    Check(zuluId > 0 && destination.SequenceEqual(new object[] { "existing" }),
        "loading a missing storage creates its ID without replacing caller entries");
    Check(adapter.LastLoadParentId == zuluId && adapter.LastLoadItemType == 0 &&
          adapter.LastLoadSortByDbIndex == true,
        "bulk load delegates parent, item type zero, and sortByDbIndex=true");

    InsertItem(database.Anchor, zuluId, 0, 2, 102, 302, "db-third");
    InsertItem(database.Anchor, zuluId, 0, 7, 107, 207, "db-first");
    InsertItem(database.Anchor, zuluId, 0, 4, 104, 404, "db-second");
    InsertItem(database.Anchor, zuluId, 1, 50, 900, 100, "other-type");
    foreach (string table in FixtureSchema.ChildTables)
    {
        InsertChild(database.Anchor, table, zuluId, 0, 2);
        InsertChild(database.Anchor, table, zuluId, 0, 7);
        InsertChild(database.Anchor, table, zuluId, 1, 0);
    }

    var loaded = new List<object>();
    int resolvedId = -1;
    storage.LoadStorageItems("Zulu", loaded, ref resolvedId);
    Check(resolvedId == zuluId &&
          loaded.SequenceEqual(new object[] { "db-first", "db-third", "db-second" }),
        "load preserves the adapter's DBIndex order instead of ItemIndex or MakeIndex order");
    Check(adapter.LastLoadParentId == zuluId && adapter.LastLoadItemType == 0 &&
          adapter.LastLoadSortByDbIndex == true,
        "bulk load arguments remain stable after rows exist");

    Check(storage.AddStorageItem(zuluId, "ignored", "added"), "add reports success");
    Check(adapter.SaveCalls[^1] == new SaveCall(zuluId, 0, 8, "added"),
        "add inserts at Max(ItemIndex)+1 for type zero, ignoring a higher other-type index");
    Check(Count(database.Anchor,
              "select count(*) from Items where ParentID=$parent and ItemType=0 and ItemIndex=8 and Name='added'",
              ("$parent", zuluId)) == 1,
        "added storage row is committed on the adapter connection");

    Check(storage.AddStorageItem(0, "NewHuman", "first"), "add creates a missing named storage");
    long newHumanId = Convert.ToInt64(
        Scalar(database.Anchor, "select StorageID from StorageEx where HumanName='NewHuman'"),
        CultureInfo.InvariantCulture);
    Check(newHumanId > zuluId && adapter.SaveCalls[^1] == new SaveCall((int)newHumanId, 0, 1, "first"),
        "empty storage Max+1 yields ItemIndex 1, matching Delphi's aggregate");

    Check(storage.DeleteStorageItem(zuluId, "ignored", 102, 302), "delete finds the item by make/db indexes");
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemType=0 and ItemIndex=2",
              ("$p", zuluId)) == 0,
        "delete removes the selected Items row");
    foreach (string table in FixtureSchema.ChildTables)
    {
        Check(Count(database.Anchor, $"select count(*) from {table} where ParentID=$p and ItemType=0 and ItemIndex=2",
                  ("$p", zuluId)) == 0 &&
              Count(database.Anchor, $"select count(*) from {table} where ParentID=$p and ItemType=0 and ItemIndex=7",
                  ("$p", zuluId)) == 1 &&
              Count(database.Anchor, $"select count(*) from {table} where ParentID=$p and ItemType=1 and ItemIndex=0",
                  ("$p", zuluId)) == 1,
            $"delete removes only the selected storage child rows from {table}");
    }

    Check(storage.DeleteStorageItem(0, "NewHuman", 101, 201),
        "delete with StorageID=0 resolves an existing name");
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p", ("$p", newHumanId)) == 0 &&
          Count(database.Anchor, "select count(*) from StorageEx where StorageID=$p", ("$p", newHumanId)) == 1,
        "single-item delete leaves the StorageEx row intact");

    long storageCount = Count(database.Anchor, "select count(*) from StorageEx");
    Check(!storage.DeleteStorageItem(0, "does-not-exist", 1, 2) &&
          !storage.ClearStorageItem(0, "does-not-exist") &&
          Count(database.Anchor, "select count(*) from StorageEx") == storageCount,
        "delete and clear do not create a missing named storage");

    Check(!storage.DeleteStorageItem(zuluId, "ignored", 999, 999),
        "delete returns false when make/db lookup has no row");
    Check(storage.ClearStorageItem(0, "Zulu"), "clear resolves by name and succeeds");
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemType=0", ("$p", zuluId)) == 0,
        "clear removes all storage Items rows");
    foreach (string table in FixtureSchema.ChildTables)
    {
        Check(Count(database.Anchor, $"select count(*) from {table} where ParentID=$p and ItemType=0", ("$p", zuluId)) == 0 &&
              Count(database.Anchor, $"select count(*) from {table} where ParentID=$p and ItemType=1", ("$p", zuluId)) == 1,
            $"clear removes type-zero rows and preserves type-one rows in {table}");
    }
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemType=1", ("$p", zuluId)) == 1,
        "clear preserves non-storage item types");
    Check(storage.ClearStorageItem(zuluId, "ignored"), "clear of an existing empty storage still returns true");

    int alphaId = 0;
    storage.LoadStorageItems("Alpha", new List<object>(), ref alphaId);
    Check(storage.AddStorageItem(alphaId, "Alpha", "old-one") &&
          storage.AddStorageItem(alphaId, "Alpha", "old-two"),
        "seed Alpha with two storage items");
    foreach (string table in FixtureSchema.ChildTables)
    {
        InsertChild(database.Anchor, table, alphaId, 0, 1);
        InsertChild(database.Anchor, table, alphaId, 0, 2);
        InsertChild(database.Anchor, table, alphaId, 0, 9);
        InsertChild(database.Anchor, table, alphaId, 1, 1);
    }
    InsertItem(database.Anchor, alphaId, 1, 1, 901, 901, "alpha-other-type");

    adapter.SaveCalls.Clear();
    storage.SaveStorageItems("ignored-name", new object[] { "new-zero", "new-one" }, alphaId);
    Check(adapter.SaveCalls.SequenceEqual(new[]
          {
              new SaveCall(alphaId, 0, 0, "new-zero"),
              new SaveCall(alphaId, 0, 1, "new-one")
          }),
        "bulk save writes the caller list with zero-based ItemIndex values");
    Check(ReadItemNames(database.Anchor, alphaId, 0).SequenceEqual(new[] { "new-zero", "new-one" }),
        "bulk save replaces storage Items rows");
    foreach (string table in FixtureSchema.ChildTables)
    {
        Check(Count(database.Anchor, $"select count(*) from {table} where ParentID=$p and ItemType=0", ("$p", alphaId)) == 0 &&
              Count(database.Anchor, $"select count(*) from {table} where ParentID=$p and ItemType=1", ("$p", alphaId)) == 1,
            $"bulk save clears all type-zero children and preserves type-one children in {table}");
    }
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemType=1", ("$p", alphaId)) == 1,
        "bulk save preserves non-storage Items rows");

    adapter.SaveCalls.Clear();
    storage.SaveStorageItems("CreatedBySave", new object[] { "created" }, 0);
    long createdId = Convert.ToInt64(
        Scalar(database.Anchor, "select StorageID from StorageEx where HumanName='CreatedBySave'"),
        CultureInfo.InvariantCulture);
    Check(createdId > 0 && adapter.SaveCalls.SequenceEqual(new[] { new SaveCall((int)createdId, 0, 0, "created") }),
        "bulk save with StorageID=0 creates the named record and writes list index zero");
    storage.SaveStorageItems("CreatedBySave", Array.Empty<object>(), 0);
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p", ("$p", createdId)) == 0 &&
          Count(database.Anchor, "select count(*) from StorageEx where StorageID=$p", ("$p", createdId)) == 1,
        "bulk save of an empty list clears items but keeps StorageEx");
    Check(diagnostics.Reports.Count == 0, "successful CRUD operations do not report diagnostics");
}

static void CheckHumanQueryOrderAndFilter()
{
    using var database = new MemoryDatabase("humans");
    NonQuery(database.Anchor, FixtureSchema.Standard);
    NonQuery(database.Anchor, """
        insert into StorageEx(StorageID,HumanName) values
          (10,'Zulu'),(20,'Alpha'),(30,'OnlyOtherType'),(40,'NoItems');
        insert into Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) values
          (10,0,0,10,10,'zulu-item'),(20,0,0,20,20,'alpha-item'),(30,1,0,30,30,'other-item');
        """);
    var adapter = new TestItemAdapter();
    var diagnostics = new TestDiagnostics();
    var storage = database.CreateStorage(adapter, diagnostics);
    storage.Initialize();

    var direct = QueryDirectHumans(database.Anchor);
    var actual = storage.GetAllHumans().ToArray();
    Check(actual.SequenceEqual(direct),
        "GetAllHumans returns rows in the same order as its exact Delphi SQL statement");
    Check(actual.Select(human => human.StorageId).SequenceEqual(new[] { 10, 20 }) &&
          actual.Select(human => human.HumanName).SequenceEqual(new[] { "Zulu", "Alpha" }),
        "GetAllHumans preserves scan order and selects only storages with ItemType=0 Items rows");
    IStorageDbProvider provider = storage;
    var structured = new List<TStorageHuman> { new(-1, "stale") };
    provider.GetAllHumans(structured);
    Check(structured.SequenceEqual(new[] { new TStorageHuman(10, "Zulu"), new TStorageHuman(20, "Alpha") }),
        "IStorageDbProvider projection preserves SQLite StorageID and scan order while clearing stale rows");
    Check(diagnostics.Reports.Count == 0, "GetAllHumans succeeds against the standard fixture");
}

static void CheckCaseUniquenessAndRename()
{
    using var database = new MemoryDatabase("identity");
    NonQuery(database.Anchor, FixtureSchema.Standard);
    var adapter = new TestItemAdapter();
    var diagnostics = new TestDiagnostics();
    var storage = database.CreateStorage(adapter, diagnostics);
    storage.Initialize();

    int aliceId = 0;
    storage.LoadStorageItems("Alice", new List<object>(), ref aliceId);
    int sameAliceId = 0;
    storage.LoadStorageItems("ALICE", new List<object>(), ref sameAliceId);
    Check(aliceId > 0 && sameAliceId == aliceId &&
          Count(database.Anchor, "select count(*) from StorageEx") == 1 &&
          TextValue(database.Anchor, "select HumanName from StorageEx where StorageID=$p", ("$p", aliceId)) == "Alice",
        "official NOCASE lookup reuses the first StorageID and keeps the stored spelling");

    Check(storage.AddStorageItem(0, "alice", "added"),
        "add resolves an ASCII case variant of an existing name");
    Check(adapter.SaveCalls[^1].ParentId == aliceId &&
          Count(database.Anchor, "select count(*) from StorageEx") == 1,
        "case-variant add does not create another StorageEx row");
    storage.SaveStorageItems("aLiCe", new object[] { "saved" }, 0);
    Check(Count(database.Anchor, "select count(*) from StorageEx") == 1 &&
          ReadItemNames(database.Anchor, aliceId, 0).SequenceEqual(new[] { "saved" }),
        "case-variant bulk save reuses the same StorageID");

    storage.RenameHumanName("ALICE", "Alicia");
    Check(TextValue(database.Anchor, "select HumanName from StorageEx where StorageID=$p", ("$p", aliceId)) == "Alicia",
        "rename lookup follows the column's NOCASE collation");
    int resolved = 0;
    storage.LoadStorageItems("alicia", new List<object>(), ref resolved);
    Check(resolved == aliceId && Count(database.Anchor, "select count(*) from StorageEx") == 1,
        "renamed storage remains discoverable by case variants without another row");

    int bobId = 0;
    storage.LoadStorageItems("Bob", new List<object>(), ref bobId);
    storage.RenameHumanName("Alicia", "BOB");
    Check(Count(database.Anchor, "select count(*) from StorageEx where HumanName='Alicia'") == 1 &&
          Count(database.Anchor, "select count(*) from StorageEx where HumanName='Bob'") == 1 &&
          Count(database.Anchor, "select count(*) from StorageEx") == 2,
        "rename duplicate guard blocks a case-insensitive collision");
    storage.RenameHumanName("Alicia", "aLiCiA");
    Check(TextValue(database.Anchor, "select HumanName from StorageEx where StorageID=$p", ("$p", aliceId)) == "Alicia",
        "case-only rename is blocked because the existing row itself matches under NOCASE");

    bool duplicateNameRejected = false;
    try
    {
        NonQuery(database.Anchor, "insert into StorageEx(HumanName) values ('bob')");
    }
    catch (SqliteException)
    {
        duplicateNameRejected = true;
    }
    Check(duplicateNameRejected, "official schema enforces case-insensitive HumanName uniqueness");

    bool duplicateIdRejected = false;
    try
    {
        NonQuery(database.Anchor, "insert into StorageEx(StorageID,HumanName) values ($p,'Different')", ("$p", aliceId));
    }
    catch (SqliteException)
    {
        duplicateIdRejected = true;
    }
    Check(duplicateIdRejected, "official schema enforces StorageID uniqueness");

    int accentedUpperId = 0;
    int accentedLowerId = 0;
    storage.LoadStorageItems("Émile", new List<object>(), ref accentedUpperId);
    storage.LoadStorageItems("émile", new List<object>(), ref accentedLowerId);
    Check(accentedUpperId > 0 && accentedLowerId > 0 && accentedUpperId != accentedLowerId,
        "SQLite NOCASE folds ASCII letters only, so accented case variants remain distinct");

    int bobWithSpaceId = 0;
    storage.LoadStorageItems("Bob ", new List<object>(), ref bobWithSpaceId);
    Check(bobWithSpaceId > 0 && bobWithSpaceId != bobId,
        "the wrapper performs no trimming and SQLite NOCASE ignores neither trailing spaces nor length");
    Check(diagnostics.Reports.Count == 0, "case and uniqueness boundaries do not report diagnostic failures");
}

static void CheckNullSemantics()
{
    using (var database = new MemoryDatabase("null-names"))
    {
        NonQuery(database.Anchor, FixtureSchema.Standard);
        var adapter = new TestItemAdapter();
        var diagnostics = new TestDiagnostics();
        var storage = database.CreateStorage(adapter, diagnostics);
        storage.Initialize();

        int nullNameId = 0;
        storage.LoadStorageItems(null!, new List<object>(), ref nullNameId);
        Check(nullNameId > 0 &&
              Count(database.Anchor, "select count(*) from StorageEx where HumanName=''") == 1 &&
              Count(database.Anchor, "select count(*) from StorageEx where HumanName IS NULL") == 0,
            "Delphi nil string binds as empty TEXT rather than SQL NULL");
        int emptyNameId = 0;
        storage.LoadStorageItems("", new List<object>(), ref emptyNameId);
        Check(emptyNameId == nullNameId && Count(database.Anchor, "select count(*) from StorageEx") == 1,
            "nil and empty names resolve the same StorageID");

        Check(storage.AddStorageItem(0, null!, "added") &&
              Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemIndex=1",
                  ("$p", nullNameId)) == 1,
            "add with a nil name appends to the empty-name storage");
        Check(storage.DeleteStorageItem(0, null!, 101, 201) &&
              Count(database.Anchor, "select count(*) from Items where ParentID=$p", ("$p", nullNameId)) == 0,
            "delete with a nil name resolves and deletes from the empty-name storage");

        storage.RenameHumanName(null!, "Blank");
        Check(TextValue(database.Anchor, "select HumanName from StorageEx where StorageID=$p", ("$p", nullNameId)) == "Blank",
            "nil oldName renames the empty-name storage");
        storage.RenameHumanName("Blank", null!);
        Check(TextValue(database.Anchor, "select HumanName from StorageEx where StorageID=$p", ("$p", nullNameId)) == "" &&
              Count(database.Anchor, "select count(*) from StorageEx where HumanName IS NULL") == 0,
            "nil newName renames to empty TEXT instead of attempting SQL NULL");
        storage.SaveStorageItems(null!, new object[] { "saved" }, 0);
        Check(ReadItemNames(database.Anchor, nullNameId, 0).SequenceEqual(new[] { "saved" }),
            "bulk save with a nil name resolves the empty-name storage");
        Check(diagnostics.Reports.Count == 0, "nil string parameters behave as Delphi empty strings without errors");
    }

    using (var database = new MemoryDatabase("null-storage-id"))
    {
        NonQuery(database.Anchor, """
            CREATE TABLE StorageEx(StorageID INTEGER, HumanName TEXT UNIQUE);
            CREATE TABLE Items(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER,MakeIndex INTEGER,DBIndex INTEGER,Name TEXT);
            insert into StorageEx(StorageID,HumanName) values (NULL,'Ghost');
            """);
        var adapter = new TestItemAdapter();
        var diagnostics = new TestDiagnostics();
        var storage = database.CreateStorage(adapter, diagnostics);
        storage.Initialize();

        int ghostId = -1;
        storage.LoadStorageItems("Ghost", new List<object>(), ref ghostId);
        Check(ghostId == 0 &&
              Count(database.Anchor, "select count(*) from StorageEx where HumanName='Ghost'") == 1 &&
              Count(database.Anchor, "select count(*) from StorageEx where HumanName IS NULL") == 0 &&
              diagnostics.Reports.Count == 0,
            "a matching row whose StorageID is NULL is found, maps to zero, and does not trigger an insert");

        Check(!storage.AddStorageItem(0, "Ghost", "ignored") && diagnostics.Reports.Count == 0,
            "add treats a matched StorageID=NULL row as StorageID zero without inserting");
        storage.SaveStorageItems("Ghost", new object[] { "ignored" }, 0);
        Check(Count(database.Anchor, "select count(*) from StorageEx") == 1 &&
              Count(database.Anchor, "select count(*) from Items") == 0 &&
              diagnostics.Reports.Count == 0,
            "bulk save also preserves the matched NULL-ID row without inserting or reporting");
    }

    using (var database = new MemoryDatabase("null-item-index"))
    {
        NonQuery(database.Anchor, FixtureSchema.NullableItemsSchema);
        NonQuery(database.Anchor, """
            insert into StorageEx(StorageID,HumanName) values (1,'Loose');
            insert into StorageEx(StorageID,HumanName) values (2,NULL);
            insert into Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) values
              (1,0,NULL,42,24,'null-index'),
              (1,0,0,99,100,'zero-index'),
              (1,0,1,98,101,'one-index'),
              (2,0,0,7,8,'null-name-item');
            """);
        foreach (string table in FixtureSchema.ChildTables)
        {
            InsertChild(database.Anchor, table, 1, 0, 0);
        }
        var adapter = new TestItemAdapter();
        var diagnostics = new TestDiagnostics();
        var storage = database.CreateStorage(adapter, diagnostics);
        storage.Initialize();

        Check(storage.DeleteStorageItem(1, "Loose", 42, 24),
            "a returned ItemIndex row is found even when its column value is SQL NULL");
        Check(Count(database.Anchor, "select count(*) from Items where ParentID=1 and ItemIndex IS NULL") == 1 &&
              Count(database.Anchor, "select count(*) from Items where ParentID=1 and ItemIndex=0") == 0 &&
              Count(database.Anchor, "select count(*) from Items where ParentID=1 and ItemIndex=1") == 1,
            "NULL ItemIndex maps to zero for deletion, while SQL NULL rows and other indexes remain");
        foreach (string table in FixtureSchema.ChildTables)
        {
            Check(Count(database.Anchor, $"select count(*) from {table} where ParentID=1 and ItemIndex=0") == 0,
                $"NULL ItemIndex lookup deletes zero-index child rows in {table}");
        }

        var humans = storage.GetAllHumans();
        Check(humans.Any(human => human.StorageId == 2 && human.HumanName == ""),
            "SQL NULL HumanName maps to an empty string through GetAllHumans");
        Check(diagnostics.Reports.Count == 0, "nullable ResultSet values are handled without diagnostics");
    }
}

static void CheckTransactionsAndFailures()
{
    using var database = new MemoryDatabase("transactions");
    NonQuery(database.Anchor, FixtureSchema.Standard);
    var adapter = new TestItemAdapter();
    var diagnostics = new TestDiagnostics();
    var storage = database.CreateStorage(adapter, diagnostics);
    storage.Initialize();

    int testerId = 0;
    storage.LoadStorageItems("Tester", new List<object>(), ref testerId);
    InsertItem(database.Anchor, testerId, 0, 0, 100, 200, "old-zero");
    InsertItem(database.Anchor, testerId, 0, 1, 101, 201, "old-one");
    InsertItem(database.Anchor, testerId, 1, 0, 900, 900, "other-type");
    foreach (string table in FixtureSchema.ChildTables)
    {
        InsertChild(database.Anchor, table, testerId, 0, 0);
        InsertChild(database.Anchor, table, testerId, 0, 1);
        InsertChild(database.Anchor, table, testerId, 1, 0);
    }
    CheckOriginalTesterState(database.Anchor, testerId);

    NonQuery(database.Anchor,
        "CREATE TRIGGER AbortItemsDelete BEFORE DELETE ON Items BEGIN SELECT RAISE(ABORT, 'forced abort'); END");
    diagnostics.Reports.Clear();
    adapter.SaveCalls.Clear();
    storage.SaveStorageItems("Tester", new object[] { "replacement" }, testerId);
    CheckOriginalTesterState(database.Anchor, testerId);
    Check(adapter.SaveCalls.Count == 0 && diagnostics.Reports.Count == 0,
        "ABORT during bulk delete rolls back prior child deletes silently inside the Delphi-style handler");

    Check(!storage.DeleteStorageItem(testerId, "Tester", 100, 200), "ABORT makes single-item delete return false");
    CheckOriginalTesterState(database.Anchor, testerId);
    Check(diagnostics.Reports.Count == 0,
        "single-item delete rolls back children and Items without escaping to TStorageDB diagnostics");

    Check(!storage.ClearStorageItem(testerId, "Tester"), "ABORT makes clear return false");
    CheckOriginalTesterState(database.Anchor, testerId);
    Check(diagnostics.Reports.Count == 0,
        "clear rolls back child and Items deletes without escaping to TStorageDB diagnostics");
    NonQuery(database.Anchor, "DROP TRIGGER AbortItemsDelete");

    NonQuery(database.Anchor,
        "CREATE TRIGGER RollbackItemsDelete BEFORE DELETE ON Items BEGIN SELECT RAISE(ROLLBACK, 'forced rollback'); END");
    diagnostics.Reports.Clear();
    storage.SaveStorageItems("Tester", new object[] { "replacement" }, testerId);
    CheckOriginalTesterState(database.Anchor, testerId);
    Check(diagnostics.Reports.Count == 0,
        "Microsoft.Data.Sqlite treats Rollback after trigger RAISE(ROLLBACK) as completed without an exception");

    diagnostics.Reports.Clear();
    Check(!storage.DeleteStorageItem(testerId, "Tester", 100, 200) &&
          diagnostics.Reports.Count == 0,
        "trigger RAISE(ROLLBACK) restores delete state under the provider's completed transaction");
    CheckOriginalTesterState(database.Anchor, testerId);

    diagnostics.Reports.Clear();
    Check(!storage.ClearStorageItem(testerId, "Tester") &&
          diagnostics.Reports.Count == 0,
        "trigger RAISE(ROLLBACK) restores clear state under the provider's completed transaction");
    CheckOriginalTesterState(database.Anchor, testerId);
    NonQuery(database.Anchor, "DROP TRIGGER RollbackItemsDelete");

    NonQuery(database.Anchor,
        "CREATE TRIGGER AbortForRollbackPropagation BEFORE DELETE ON Items BEGIN SELECT RAISE(ABORT, 'forced abort'); END");
    bool failRollback = true;
    var rollbackDiagnostics = new TestDiagnostics();
    var rollbackStorage = new SqliteStorageDB(
        () => new FaultConnection(database.NewSqliteConnection(), () => failRollback),
        adapter,
        rollbackDiagnostics);
    rollbackStorage.Initialize();

    rollbackStorage.SaveStorageItems("Tester", new object[] { "replacement" }, testerId);
    CheckOriginalTesterState(database.Anchor, testerId);
    Check(rollbackDiagnostics.Reports.Select(report => report.Operation)
              .SequenceEqual(new[] { "TStorageDB:SaveStorageItems" }),
        "a rollback exception escapes the inner save handler to TStorageDB:SaveStorageItems");

    rollbackDiagnostics.Reports.Clear();
    Check(!rollbackStorage.DeleteStorageItem(testerId, "Tester", 100, 200),
        "a rollback exception still returns false from delete");
    CheckOriginalTesterState(database.Anchor, testerId);
    Check(rollbackDiagnostics.Reports.Select(report => report.Operation)
              .SequenceEqual(new[] { "TStorageDB:DeleteStorageItem" }),
        "a rollback exception escapes the inner delete handler to TStorageDB:DeleteStorageItem");

    rollbackDiagnostics.Reports.Clear();
    Check(!rollbackStorage.ClearStorageItem(testerId, "Tester"),
        "a rollback exception still returns false from clear");
    CheckOriginalTesterState(database.Anchor, testerId);
    Check(rollbackDiagnostics.Reports.Select(report => report.Operation)
              .SequenceEqual(new[] { "TStorageDB:ClearStorageItem" }),
        "a rollback exception escapes the inner clear handler to TStorageDB:ClearStorageItem");
    NonQuery(database.Anchor, "DROP TRIGGER AbortForRollbackPropagation");
    failRollback = false;

    Check(storage.ClearStorageItem(testerId, "Tester"), "clear succeeds after removing failure triggers");
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemType=0", ("$p", testerId)) == 0 &&
          Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemType=1", ("$p", testerId)) == 1,
        "successful clear removes storage rows before per-item failure checks");
    diagnostics.Reports.Clear();
    adapter.SaveCalls.Clear();
    adapter.FailBeforeSave.Add("fail");
    adapter.FailAfterSave.Add("partial");

    storage.SaveStorageItems("Tester", new object[] { "good-zero", "fail", "partial", "good-three" }, testerId);
    Check(ReadItemNames(database.Anchor, testerId, 0).SequenceEqual(new[] { "good-zero", "partial", "good-three" }),
        "per-item adapter failures are swallowed, partial writes commit, and later items continue");
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemType=1", ("$p", testerId)) == 1,
        "bulk save commits its replacement while preserving another item type");
    Check(diagnostics.Reports.Select(report => report.Operation)
              .SequenceEqual(new[] { "TM2DataDB:SaveItemToDB", "TM2DataDB:SaveItemToDB" }),
        "each swallowed bulk item failure is reported with the owner wrapper context");

    diagnostics.Reports.Clear();
    Check(storage.AddStorageItem(testerId, "Tester", "fail"),
        "add reports success when the wrapped item save fails after storage resolution");
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemIndex=4", ("$p", testerId)) == 0 &&
          diagnostics.Reports.Select(report => report.Operation).SequenceEqual(new[] { "TM2DataDB:SaveItemToDB" }),
        "failed single-item add has no row but is logged under TM2DataDB:SaveItemToDB");

    diagnostics.Reports.Clear();
    Check(storage.AddStorageItem(testerId, "Tester", "partial"),
        "add remains successful when the adapter throws after inserting");
    Check(Count(database.Anchor, "select count(*) from Items where ParentID=$p and ItemIndex=4 and Name='partial'",
              ("$p", testerId)) == 1 &&
          diagnostics.Reports.Select(report => report.Operation).SequenceEqual(new[] { "TM2DataDB:SaveItemToDB" }),
        "single-item add has no enclosing transaction, so a partial insert remains committed");

    using var resolveDatabase = new MemoryDatabase("resolve-outside-transaction");
    NonQuery(resolveDatabase.Anchor, FixtureSchema.Standard);
    var resolveDiagnostics = new TestDiagnostics();
    var resolveStorage = resolveDatabase.CreateStorage(new TestItemAdapter(), resolveDiagnostics);
    resolveStorage.Initialize();
    NonQuery(resolveDatabase.Anchor, "DROP TABLE ItemValueAdd");
    resolveStorage.SaveStorageItems("NewOnFailure", new object[] { "never-written" }, 0);
    Check(Count(resolveDatabase.Anchor,
              "select count(*) from StorageEx where HumanName='NewOnFailure'") == 1 &&
          Count(resolveDatabase.Anchor, "select count(*) from Items") == 0 &&
          resolveDiagnostics.Reports.Count == 0,
        "StorageEx creation occurs before the transaction, so it survives a later deletion failure and seamless rollback");
}

static void CheckOriginalTesterState(SqliteConnection connection, int testerId)
{
    Check(Count(connection, "select count(*) from Items where ParentID=$p and ItemType=0", ("$p", testerId)) == 2 &&
          Count(connection, "select count(*) from Items where ParentID=$p and ItemType=1", ("$p", testerId)) == 1,
        "original Items rows are intact");
    foreach (string table in FixtureSchema.ChildTables)
    {
        Check(Count(connection, $"select count(*) from {table} where ParentID=$p and ItemType=0", ("$p", testerId)) == 2 &&
              Count(connection, $"select count(*) from {table} where ParentID=$p and ItemType=1", ("$p", testerId)) == 1,
            $"original child rows in {table} are intact");
    }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void InsertItem(SqliteConnection connection, int parentId, int itemType, int itemIndex,
    int makeIndex, int dbIndex, string name)
{
    NonQuery(connection,
        "insert into Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) values ($parent,$type,$index,$make,$db,$name)",
        ("$parent", parentId), ("$type", itemType), ("$index", itemIndex),
        ("$make", makeIndex), ("$db", dbIndex), ("$name", name));
}

static void InsertChild(SqliteConnection connection, string table, int parentId, int itemType, int itemIndex)
{
    NonQuery(connection, $"insert into {table}(ParentID,ItemType,ItemIndex) values ($parent,$type,$index)",
        ("$parent", parentId), ("$type", itemType), ("$index", itemIndex));
}

static IReadOnlyList<string> ReadItemNames(SqliteConnection connection, int parentId, int itemType)
{
    var result = new List<string>();
    using SqliteCommand command = connection.CreateCommand();
    command.CommandText = "select Name from Items where ParentID=$parent and ItemType=$type order by ItemIndex";
    command.Parameters.AddWithValue("$parent", parentId);
    command.Parameters.AddWithValue("$type", itemType);
    using SqliteDataReader reader = command.ExecuteReader();
    while (reader.Read()) result.Add(reader.IsDBNull(0) ? string.Empty : reader.GetString(0));
    return result;
}

static IReadOnlyList<SqliteStorageHuman> QueryDirectHumans(SqliteConnection connection)
{
    var result = new List<SqliteStorageHuman>();
    using SqliteCommand command = connection.CreateCommand();
    command.CommandText =
        "select A.StorageID, A.HumanName from StorageEx A WHERE A.StorageID in " +
        "(select ParentID FROM items where ItemType = 0 and ParentID = A.StorageID)";
    using SqliteDataReader reader = command.ExecuteReader();
    while (reader.Read())
    {
        result.Add(new SqliteStorageHuman(
            Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture),
            reader.IsDBNull(1) ? string.Empty : reader.GetString(1)));
    }
    return result;
}

static int NonQuery(SqliteConnection connection, string sql,
    params (string Name, object? Value)[] parameters)
{
    using SqliteCommand command = connection.CreateCommand();
    command.CommandText = sql;
    AddParameters(command, parameters);
    return command.ExecuteNonQuery();
}

static object? Scalar(SqliteConnection connection, string sql,
    params (string Name, object? Value)[] parameters)
{
    using SqliteCommand command = connection.CreateCommand();
    command.CommandText = sql;
    AddParameters(command, parameters);
    return command.ExecuteScalar();
}

static void AddParameters(SqliteCommand command, params (string Name, object? Value)[] parameters)
{
    foreach ((string name, object? value) in parameters)
        command.Parameters.AddWithValue(name, value ?? DBNull.Value);
}

static long Count(SqliteConnection connection, string sql,
    params (string Name, object? Value)[] parameters)
{
    object? value = Scalar(connection, sql, parameters);
    return value is null or DBNull ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture);
}

static string TextValue(SqliteConnection connection, string sql,
    params (string Name, object? Value)[] parameters)
{
    object? value = Scalar(connection, sql, parameters);
    return value is null or DBNull ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
}

sealed class MemoryDatabase : IDisposable
{
    private readonly string connectionString;

    public MemoryDatabase(string label)
    {
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = "wave39-048-" + label + "-" + Guid.NewGuid().ToString("N"),
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared
        }.ToString();
        Anchor = new SqliteConnection(connectionString);
        Anchor.Open();
    }

    public SqliteConnection Anchor { get; }

    public DbConnection Connect()
    {
        return NewSqliteConnection();
    }

    public SqliteConnection NewSqliteConnection()
    {
        var connection = new SqliteConnection(connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public SqliteStorageDB CreateStorage(TestItemAdapter adapter, TestDiagnostics diagnostics, int itemType = 0) =>
        new(Connect, adapter, diagnostics, itemType);

    public void Dispose() => Anchor.Dispose();
}

static class FixtureSchema
{
    public static readonly string[] ChildTables =
    {
        "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
        "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd"
    };

    private const string StorageAndItems = """
        CREATE TABLE StorageEx(
          StorageID INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL DEFAULT 0,
          HumanName TEXT(14) NOT NULL COLLATE NOCASE,
          CONSTRAINT uk_HumanName UNIQUE(HumanName ASC)
        );
        CREATE TABLE Items(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          MakeIndex INTEGER,
          DBIndex INTEGER,
          Name TEXT,
          PRIMARY KEY(ParentID,ItemType,ItemIndex)
        );
        """;

    private const string Children = """
        CREATE TABLE ItemElementAdd(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemAddDataByte(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemAddDataInt(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemAddDataText(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemFlute(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemProgress(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemProperty(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemValueAdd(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        """;

    public static readonly string Standard = StorageAndItems + Children;

    public const string NullableItemsSchema = """
        CREATE TABLE StorageEx(StorageID INTEGER PRIMARY KEY AUTOINCREMENT, HumanName TEXT);
        CREATE TABLE Items(
          ParentID INTEGER,
          ItemType INTEGER,
          ItemIndex INTEGER,
          MakeIndex INTEGER,
          DBIndex INTEGER,
          Name TEXT
        );
        CREATE TABLE ItemElementAdd(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemAddDataByte(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemAddDataInt(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemAddDataText(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemFlute(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemProgress(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemProperty(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        CREATE TABLE ItemValueAdd(ParentID INTEGER NOT NULL,ItemType INTEGER NOT NULL,ItemIndex INTEGER NOT NULL);
        """;
}

readonly record struct SaveCall(int ParentId, int ItemType, int ItemIndex, string Name);

sealed class TestItemAdapter : ISqliteStorageItemAdapter
{
    public int LoadCalls { get; private set; }
    public int LastLoadParentId { get; private set; } = -1;
    public int LastLoadItemType { get; private set; } = -1;
    public bool? LastLoadSortByDbIndex { get; private set; }
    public List<SaveCall> SaveCalls { get; } = [];
    public HashSet<string> FailBeforeSave { get; } = new(StringComparer.Ordinal);
    public HashSet<string> FailAfterSave { get; } = new(StringComparer.Ordinal);

    public IReadOnlyList<object> LoadItems(DbConnection connection, int parentId, int itemType, bool sortByDbIndex)
    {
        LoadCalls++;
        LastLoadParentId = parentId;
        LastLoadItemType = itemType;
        LastLoadSortByDbIndex = sortByDbIndex;
        using DbCommand command = connection.CreateCommand();
        command.CommandText =
            "select Name from Items where ParentID=@p0 and ItemType=@p1 and Name is not null order by " +
            (sortByDbIndex ? "DBIndex" : "ItemIndex");
        Add(command, parentId);
        Add(command, itemType);
        using DbDataReader reader = command.ExecuteReader();
        var result = new List<object>();
        while (reader.Read()) result.Add(reader.GetString(0));
        return result;
    }

    public void SaveItem(DbConnection connection, DbTransaction? transaction, object item,
        int parentId, int itemType, int itemIndex)
    {
        string name = Convert.ToString(item, CultureInfo.InvariantCulture) ?? string.Empty;
        if (FailBeforeSave.Contains(name)) throw new IOException("synthetic save failure before insert: " + name);
        using DbCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText =
            "insert into Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) values(@p0,@p1,@p2,@p3,@p4,@p5)";
        Add(command, parentId);
        Add(command, itemType);
        Add(command, itemIndex);
        Add(command, 100 + itemIndex);
        Add(command, 200 + itemIndex);
        Add(command, name);
        command.ExecuteNonQuery();
        SaveCalls.Add(new SaveCall(parentId, itemType, itemIndex, name));
        if (FailAfterSave.Contains(name)) throw new IOException("synthetic save failure after insert: " + name);
    }

    private static void Add(DbCommand command, object value)
    {
        DbParameter parameter = command.CreateParameter();
        parameter.ParameterName = "@p" + command.Parameters.Count.ToString(CultureInfo.InvariantCulture);
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}

sealed class TestDiagnostics : ISqliteStorageDiagnostics
{
    public List<(string Operation, Exception Exception)> Reports { get; } = [];

    public void Report(string operation, Exception exception) => Reports.Add((operation, exception));
}

sealed class FaultConnection : DbConnection
{
    private readonly SqliteConnection inner;
    private readonly Func<bool> failRollback;

    public FaultConnection(SqliteConnection inner, Func<bool> failRollback)
    {
        this.inner = inner;
        this.failRollback = failRollback;
    }

    [AllowNull]
    public override string ConnectionString
    {
        get => inner.ConnectionString;
        set => inner.ConnectionString = value ?? string.Empty;
    }

    public override string Database => inner.Database;
    public override string DataSource => inner.DataSource;
    public override string ServerVersion => inner.ServerVersion;
    public override ConnectionState State => inner.State;

    public override void ChangeDatabase(string databaseName) => inner.ChangeDatabase(databaseName);
    public override void Close() => inner.Close();
    public override void Open()
    {
        if (inner.State != ConnectionState.Open) inner.Open();
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
        new FaultTransaction(inner.BeginTransaction(isolationLevel), this, failRollback);

    protected override DbCommand CreateDbCommand() => new FaultCommand(inner.CreateCommand(), this);

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}

sealed class FaultTransaction : DbTransaction
{
    private readonly SqliteTransaction inner;
    private readonly FaultConnection owner;
    private readonly Func<bool> failRollback;

    public FaultTransaction(SqliteTransaction inner, FaultConnection owner, Func<bool> failRollback)
    {
        this.inner = inner;
        this.owner = owner;
        this.failRollback = failRollback;
    }

    public SqliteTransaction InnerTransaction => inner;
    protected override DbConnection DbConnection => owner;
    public override IsolationLevel IsolationLevel => inner.IsolationLevel;

    public override void Commit()
    {
        inner.Commit();
    }

    public override void Rollback()
    {
        inner.Rollback();
        if (failRollback())
            throw new InvalidOperationException("synthetic rollback failure after restoring SQLite state");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}

sealed class FaultCommand : DbCommand
{
    private readonly SqliteCommand inner;
    private readonly FaultConnection owner;
    private DbTransaction? currentTransaction;

    public FaultCommand(SqliteCommand inner, FaultConnection owner)
    {
        this.inner = inner;
        this.owner = owner;
    }

    [AllowNull]
    public override string CommandText
    {
        get => inner.CommandText;
        set => inner.CommandText = value ?? string.Empty;
    }

    public override int CommandTimeout
    {
        get => inner.CommandTimeout;
        set => inner.CommandTimeout = value;
    }

    public override CommandType CommandType
    {
        get => inner.CommandType;
        set => inner.CommandType = value;
    }

    public override bool DesignTimeVisible
    {
        get => inner.DesignTimeVisible;
        set => inner.DesignTimeVisible = value;
    }

    public override UpdateRowSource UpdatedRowSource
    {
        get => inner.UpdatedRowSource;
        set => inner.UpdatedRowSource = value;
    }

    protected override DbConnection? DbConnection
    {
        get => owner;
        set { }
    }

    protected override DbParameterCollection DbParameterCollection => inner.Parameters;

    protected override DbTransaction? DbTransaction
    {
        get => currentTransaction;
        set
        {
            currentTransaction = value;
            inner.Transaction = value switch
            {
                null => null,
                FaultTransaction fault => fault.InnerTransaction,
                _ => throw new InvalidOperationException("Unexpected transaction type.")
            };
        }
    }

    public override void Cancel() => inner.Cancel();
    public override int ExecuteNonQuery() => inner.ExecuteNonQuery();
    public override object? ExecuteScalar() => inner.ExecuteScalar();
    public override void Prepare() => inner.Prepare();
    protected override DbParameter CreateDbParameter() => inner.CreateParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => inner.ExecuteReader(behavior);

    protected override void Dispose(bool disposing)
    {
        if (disposing) inner.Dispose();
        base.Dispose(disposing);
    }
}
