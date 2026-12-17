# Wave 39 / 048 - SqliteStorageDB CRUD, identity, rollback, and NULL parity

Compared `staged/M2Engine/SqliteStorageDB.cs` with
`M2Engine/SqliteStorageDB.pas`, the wrapping/error boundaries in
`M2Engine/M2DataCommon.pas`, the SQLite statement helpers in
`../../Component/SQLite3Wrap/SQLite3DataBase.pas`, and the official `StorageEx` /
`Items` schema in `Common/SqliteCreateTableSql.pas`.

## Production findings and repairs

Only `staged/M2Engine/SqliteStorageDB.cs` was changed.

- **Returned row versus SQL NULL.** Delphi branches on
  `Step = SQLITE_ROW`; value conversion happens separately through
  `GetColumnValueInt` / `OrderGetColumnValueInt`, which call
  `SQLite3_Column_Int` and map SQL NULL to zero. The managed port previously
  used `ExecuteScalar` and treated both "no row" and `DBNull` as missing.
  It now reads row presence explicitly with `TryReadInt`.
  - `DeleteStorageItem` still finds a matching row with `ItemIndex = NULL`
    and deletes index zero, rather than returning false.
  - Name resolution still recognizes a matching row whose `StorageID` is
    `NULL`, maps it to zero, and does not attempt another insert.
  - `GetAllHumans` maps nullable text to an empty string and nullable integer
    keys to zero.
- **Delphi nil/empty string binding.** `OrderBindText` binds a zero-length
  string as empty TEXT (`''`), not SQL NULL. The managed parameter helper
  mapped a null `string` argument to `DBNull`. All name arguments, including
  both rename names, are now normalized to empty text before binding.
- **Rollback-handler failures.** Delphi's inner `except` calls
  `FDB.RollBack`; if that rollback raises, the exception reaches the outer
  `TStorageDB` wrapper and is reported under `TStorageDB:SaveStorageItems`,
  `TStorageDB:DeleteStorageItem`, or `TStorageDB:ClearStorageItem`. The
  previous `TryRollback` helper silently swallowed rollback exceptions.
  `transaction.Rollback()` now propagates them to the existing outer catch.
  A normal rollback remains silent inside the inner handler, as in Delphi.

The following source behaviors were verified and intentionally retained:

- `SaveStorageItems` replaces storage rows in zero-based caller order and
  clears all eight child tables for the configured item type before deleting
  `Items`. `AddStorageItem` instead uses
  `ifnull(Max(ItemIndex), 0) + 1` for the configured item type, so the first
  row added to an empty storage gets index 1.
- `SaveStorageItems` deletes `Items` with hard-coded `ItemType = 0` and
  `GetAllHumans` filters with hard-coded `ItemType = 0`, even when the managed
  constructor's optional item-type extension is non-zero.
- `DeleteStorageItem` and `ClearStorageItem` resolve only an existing
  `StorageEx` row and never create one. `LoadStorageItems`,
  `SaveStorageItems`, and `AddStorageItem` create a missing named row.
- The bulk loader delegates `sortByDbIndex: true` to
  `ISqliteStorageItemAdapter`; `SqliteM2DataDB` supplies `ORDER BY DBIndex`.
  `SqliteStorageDB` itself does not reorder returned rows. `GetAllHumans`
  executes its original query without adding an `ORDER BY`.
- Each item-write exception is caught under `TM2DataDB:SaveItemToDB`, so bulk
  save continues to commit its deletes and any partial/successful writes, and
  single-item add can return true after the wrapped write fails. Item loading
  retains the Wave 33 / 014 exception boundary.

## Focused memory-SQLite validation

`SqliteStorageParity.Check.csproj` compiles the production slice directly,
copies the three Delphi source anchors, enables `TreatWarningsAsErrors`, and
uses shared-cache in-memory SQLite only. `Program.cs` covers:

- **CRUD and ordering:** create, load, add, single delete, clear, bulk save,
  empty bulk save, missing-name delete/clear, and missing-item delete.
  Assertions check adapter arguments (`parentId`, type zero,
  `sortByDbIndex: true`), DBIndex-ordered results, zero-based save indexes,
  `Max(ItemIndex)+1` add indexes, all eight child tables, non-storage item
  type preservation, and `GetAllHumans` filtering plus exact query order.
- **StorageID and name identity:** the official `StorageID INTEGER PRIMARY KEY
  AUTOINCREMENT` / `HumanName TEXT(14) NOT NULL COLLATE NOCASE UNIQUE` schema
  is used. Direct duplicate ID and case-insensitive duplicate name inserts are
  rejected. Case variants reuse one `StorageID` while preserving stored
  spelling. Rename lookup follows `NOCASE`, collisions are blocked, and a
  case-only rename is blocked by the source `NOT EXISTS` self-match. The check
  also pins SQLite's ASCII-only `NOCASE` behavior for accented case variants
  and its significant trailing spaces.
- **NULL boundaries:** a nil C# name behaves as empty TEXT across load, add,
  delete, bulk save, and both rename arguments. Loose-schema fixtures verify
  that a matched `StorageID = NULL` row maps to zero without an insert, a
  matched `ItemIndex = NULL` row maps to zero for deletion, and a
  `HumanName = NULL` result maps to an empty string.
- **Transactions and failure recovery:** memory-SQLite delete triggers using
  `RAISE(ABORT)` force rollback in save, delete, and clear; prior child and
  `Items` deletes must all be restored. A `RAISE(ROLLBACK)` fixture verifies
  the provider's implicit full rollback. A thin fault-injecting
  `DbConnection` / `DbTransaction` wrapper over memory SQLite surfaces
  synthetic rollback exceptions and verifies each outer wrapper diagnostic.
  Adapter failures before and after an insert verify that per-item errors are
  swallowed and partial writes commit. A missing child table verifies that
  the pre-transaction `StorageEx` creation survives later rollback, as in
  Delphi.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/048/SqliteStorageParity.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected output:

```text
Wave 39 / 048 SqliteStorageDB parity checks passed.
```

Related existing validators that remain green:

```powershell
dotnet run --project validation/port_036/Port036.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
dotnet run --project validation/wave33/014/SqliteStorageLoadFailure.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

## Remaining boundaries and risks

- **Schema owns identity and collation.** The wrapper does not create tables,
  alter collation, normalize names, trim spaces, enforce the declared
  `TEXT(14)` width (SQLite does not enforce it), or add uniqueness. Those
  guarantees require the official schema. A legacy/custom schema without
  `COLLATE NOCASE` and `UNIQUE` would allow different lookup and duplicate
  behavior. `NOCASE` folds ASCII letters only.
- **Select-then-insert is not atomic.** `ResolveStorageId` matches Delphi's
  lookup followed by insert. The instance lock serializes one
  `SqliteStorageDB`; independent wrapper instances or connections can race.
  The official unique constraint converts the losing insert into an exception
  that the outer wrapper reports, with no retry or re-resolution.
- **Deliberate commit boundaries.** Creating/resolving `StorageEx` happens
  before the bulk transaction. `AddStorageItem` has no transaction. Per-item
  adapter exceptions are caught by the `TM2DataDB` boundary and do not trigger
  rollback. Only structural failures inside the managed transaction roll
  back. Rollback failures now propagate, but no compensating cleanup or retry
  is attempted.
- **Provider transaction behavior.** Under Microsoft.Data.Sqlite,
  `SqliteTransaction.Rollback()` returns without an error after a trigger
  `RAISE(ROLLBACK)` has already ended the transaction. Delphi's
  `TSQLite3Database.RollBack` sends an explicit `ROLLBACK;` statement.
  Rollback-exception propagation itself is verified through the provider
  wrapper, not by making Microsoft.Data.Sqlite fail a normal rollback.
- **Packed item persistence is outside this unit.** Real `TUserItem` saves and
  ordering are delegated to `ISqliteStorageItemAdapter`; validation uses a
  deterministic in-memory adapter. Production host composition and packed-row
  serialization remain separate.
- **Exact SQLite C-API coercions and Delphi ANSI text loss are not fully
  emulated.** Official schema columns hold ordinary integer IDs/indices and
  text names. NULL integer/text behavior is now aligned, but malformed loose
  schemas containing out-of-range integers, REAL/TEXT in integer columns, or
  embedded-NUL/ancient-codepage text can still differ from the raw
  `SQLite3_Column_Int` / `PAnsiChar` wrapper conversion.
- Managed null-list/user-item guards (`ArgumentNullException.ThrowIfNull`) are
  intentional .NET API checks and are not relaxed to emulate Delphi nil
  `TList`/pointer access violations.
