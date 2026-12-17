# Wave 39 / 029 - MySqlStorageDB parity validation

This validation compiles the real `staged/M2Engine/MySqlStorageDB.cs` candidate
against a local in-memory ADO.NET host. It never opens a MySQL connection and
does not use an external provider package.

## Source anchors

Delphi source (`../M2Engine` relative to the repository root):

- `MySqlStorageDB.pas:89-141`: six prepared storage statements.
- `MySqlStorageDB.pas:156-186`: name lookup/create followed by
  `Owner.LoadItemsFromDB(StorageID, 0, True, List)`.
- `M2DataCommon.pas:1665-1687`: `SaveItemToDB` and `LoadItemsFromDB` catch item
  adapter failures and report `TM2DataDB:*`; without a throw they do not reach
  the outer `TStorageDB:*` wrapper.
- `MySqlStorageDB.pas:198-256`: bulk save transaction, eight configured-type
  child deletes, the literal `ItemType = 0` `Items` delete, per-item owner
  wrapper calls, commit, and inner `except FDB.RollBack`.
- `MySqlStorageDB.pas:258-304`: add resolves/creates only for ID zero, computes
  `max(ItemIndex)+1`, writes outside a transaction, and reports success after
  the item wrapper swallows an item-write failure.
- `MySqlStorageDB.pas:306-405`: delete/clear resolve names only for ID zero,
  guard mutations with `StorageID > 0`, and use embedded
  `except FDB.RollBack` handlers.
- `MySqlStorageDB.pas:407-423`: human enumeration clears the destination and
  preserves `(StorageID, HumanName)` with the literal container `ItemType = 0`.
- `M2DataCommon.pas:518-637`: outer `TStorageDB:*` lock and diagnostic
  wrappers.
- `../Common/MySqlCreateTableSql.pas:2974-2980`: `StorageEx` auto-increment primary
  key, `VARCHAR(14)` human name, and `UNIQUE INDEX uk_HumanName(HumanName)`.

Managed candidate anchors:

- `staged/M2Engine/MySqlStorageDB.cs:52`: statement preparation.
- `staged/M2Engine/MySqlStorageDB.cs:66`: load lookup/create and inner
  `TM2DataDB:LoadItemsFromDB` diagnostic.
- `staged/M2Engine/MySqlStorageDB.cs:94`: bulk save and transaction cleanup.
- `staged/M2Engine/MySqlStorageDB.cs:127`: single add.
- `staged/M2Engine/MySqlStorageDB.cs:151` and `:180`: delete/clear guards and
  transaction cleanup.
- `staged/M2Engine/MySqlStorageDB.cs:205`: rename with the derived-table
  duplicate guard.
- `staged/M2Engine/MySqlStorageDB.cs:223`: projected human enumeration with
  hard-coded container type zero.

## Fixes proved by this slice

1. Item adapter iteration failures inside load are reported under
   `TM2DataDB:LoadItemsFromDB`, not `TStorageDB:LoadStorageItems`, and keep the
   resolved `storageId` plus already appended items.
2. The three transaction inner catches call `transaction.Rollback()` directly.
   If rollback succeeds, the mutation failure is swallowed exactly as in the
   Delphi inner `except`; if rollback itself throws, the exception reaches the
   outer `TStorageDB:*` handler. There is no helper that silently converts a
   rollback failure into a diagnostic under the wrong context.
3. `DeleteStorageItem` and `ClearStorageItem` return `false` immediately for a
   negative `StorageID`, before opening a connection. Zero still tries to
   resolve an existing name, and positive IDs use the supplied value. This
   matches `StorageID > 0`, as distinct from the `StorageID <> 0` checks in
   load/save/add.

## Behavior fixtures

`Program.cs` runs focused checks for:

- all six `Initialize` prepares, statement order, default/configured item-type
  bindings, and connection cleanup after a prepare failure;
- load of existing/new storage, literal parameter values for hostile input,
  missing-row re-read, duplicate insert failure, retry after release, load item
  type zero and DB-index ordering, partial item iteration, and connection fail
  cleanup;
- bulk save statement order and parameters inside one transaction, hard-coded
  container `Items` type zero, configured item type on child cleanup, zero-based
  adapter indexes, continuing after a per-item failure, create-on-zero, commit,
  delete failure rollback, commit failure rollback, begin failure, and rollback
  failure propagation;
- single add max-index selection, no transaction, create-on-zero, nonzero and
  negative ID handling, item type scoping, lookup failure, and reported success
  after an item-write wrapper failure;
- delete and clear existing-name lookup, absent-name non-creation, negative-ID
  short circuit, child order, single-row versus bulk predicates, other-type
  preservation, commit, rollback, rollback-failure diagnostics, and disposal;
- rename collision guard, derived-table SQL, three `new/old/new` parameters,
  database failure diagnostic, and the source schema's unique name index;
- human enumeration ID/name preservation, hard-coded type zero, partial rows on
  reader failure, diagnostics, and reader/command/connection disposal;
- copied Delphi and candidate source anchors so the slice fails if the key
  contracts or the three fixes disappear.

## Fake host boundary

The fake host implements `DbConnection`, `DbTransaction`, `DbCommand`,
`DbParameterCollection`, and `DbDataReader` locally. It records normalized SQL,
parameter names/values, transaction ownership, prepares, commands, and readers.
Transactions clone in-memory state at begin, mutate the clone, and publish it
only on successful commit; rollback leaves the committed state untouched.
Failure rules can inject connection, prepare, query, delete, begin, commit,
reader, adapter, and rollback failures.

This is a contract fixture, not a SQL engine. It does not parse arbitrary SQL,
enforce column lengths, apply MySQL collation or trimming rules, model isolation
between connections, or exercise provider pooling, packet timing, or
multi-statement execution.

## Preserved legacy behavior and caveats

- `storageItemType` defaults to `0`, matching `STORAGEEX_ITEM_TYPE`. The
  candidate deliberately preserves the source's mixed literals when a non-zero
  value is supplied: child cleanup, item lookup, max-index, add, and adapter
  saves use the configured type where the Pascal uses `STORAGEEX_ITEM_TYPE`,
  while bulk `Items` deletion, load, and `GetAllHumans` retain the explicit
  literal `0`.
- A non-zero `AddStorageItem` ID, including a negative ID, ignores `humanName`;
  save resolves/creates only when ID is zero; delete and clear resolve only an
  existing name when ID is zero and never create `StorageEx` rows.
- Item save failures are caught and reported per item. Bulk save continues with
  later items and commits successful writes; single add returns `true` if index
  lookup reached the write call, even when its item wrapper reported a failure.
- Delete/clear child and item mutations are transactional, but name/index
  lookups, single add, and rename are not wrapped in transactions.
- Human-name uniqueness is enforced by the `StorageEx` schema and, for rename,
  the derived-table `NOT EXISTS` predicate. There is no application-level
  pre-query or migration in this class.
- The in-memory name dictionary is ordinal/case-sensitive. Real MySQL duplicate
  behavior depends on server/database/column collation and is not asserted here.
- Delphi sends multi-statement delete batches through one `FDB.Exec`. The
  candidate sends the same ordered statements as individual commands within
  one transaction. This preserves transactional intent only when the server
  tables use a transactional engine.
- C# collection/item null guards throw before the private try/catch; Delphi's
  untyped `TList` and pointer parameters have no equivalent API guard.

## Run

From `E:\GxxSource\GameOfGeeM2\CSharpPort`:

```powershell
dotnet run --project validation/wave39/029/MySqlStorageWave39_029.Check.csproj `
  --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected output:

```text
Wave 39/029 MySqlStorageDB fake-DB parity checks passed.
```

## Remaining risks

- No live MySQL/provider validation. Real collation effects, `VARCHAR(14)`
  truncation/errors, transactional table engines, multi-statement timing,
  provider-specific prepare behavior, and driver disposal exceptions remain
  unverified.
- The instance-local `sync` lock is not the shared `TM2DataDB` critical section
  used by all Delphi provider facades. Cross-instance and cross-process races,
  including `max(ItemIndex)+1` and lookup-then-insert, still depend on database
  constraints and isolation.
- `Initialize` only prepares the six statements. Providers may defer schema
  errors, and absent indexes, wrong collations, or incompatible schemas are not
  fully diagnosed there.
- Atomicity depends on `IMySqlStorageItemAdapter.SaveItem` using the supplied
  connection and transaction for every write and on transactional storage
  tables. The fake adapter checks transaction ownership but cannot prove an
  external implementation does.
- This standalone slice is not yet wired to `M2DataCommon`'s `TStorageDB`
  suite, and the overlapping `staged/M2Engine/MySqlStorageDatabase.cs` remains
  a separate implementation outside this slice.
