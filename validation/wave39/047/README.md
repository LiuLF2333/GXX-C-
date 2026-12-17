# Wave 39 / 047 - SqliteM2DataDB schema, transaction, storage, and reader parity

Compared `staged/M2Engine/SqliteM2DataDB.cs` with:

- `GameOfGeeM2/M2Engine/SqliteM2DataDB.pas`
  - `DoInit`: lines 133-336
  - `UpdateDB_1` through `UpdateDB_6`: lines 338-473
  - `DoUpdate` and name backfill: lines 475-961
  - `DoFinal`: lines 963-1073
  - `DoLoadItemsFromDB`: lines 1075-1292
  - `DoLoadItemFromDB`: lines 1294-1496
  - `DoSaveItemToDB`: lines 1498-1701
- `GameOfGeeM2/Common/Grobal2.pas`
  - length/count constants: lines 27-29 and 75-77
  - progress/property/source records: lines 3662-3704
  - packed `TUserItem`: lines 3968-4019
- `GameOfGeeM2/M2Engine/SqliteStorageDB.pas`
  - prepared storage SQL and finalization: lines 79-154
  - load/rename/save/add/delete/clear/enumerate: lines 156-421
- `GameOfGeeM2/Common/SqliteCreateTableSql.pas`
  - version constant and canonical M2 schema: lines 970-1227
- `Component/SQLite3Wrap/SQLite3DataBase.pas`
  - connection setup and UTF-8 default: lines 187-273
  - execute and transaction primitives: lines 316-399
  - `Prepare`/`Step`: lines 482-541
  - ordered text binding: lines 785-812
  - `sqlite3_column_int/double/text` readers: lines 1008-1125

## Production changes

Only `staged/M2Engine/SqliteM2DataDB.cs` was changed in production.

- **Initialization and schema transactions.** File existence now follows
  Delphi's `FileExists` branch, including an existing zero-byte database and
  an explicitly supplied empty embedded resource saved before the second
  `FileExists` check. A new database executes the complete host schema script
  in one transaction, rolls back on failure, logs the original error, and
  probes the first prepared `Items` statement. The original schema error is
  logged only after `Rollback()` succeeds; a `ROLLBACK` failure propagates
  directly, matching Delphi's unguarded `FDB.RollBack` inside the
  `try/except`. Existing-database PRAGMAs, version lookup, and backfill SELECT
  failures propagate instead of being swallowed because Delphi calls them
  outside migration `try/except` blocks.
- **Historical migrations.** All exact versions and inclusive upper-bound
  branches through `20200813` are implemented with the source's per-branch
  step order and `UpdateDB_1` through `UpdateDB_6` definitions. Version zero
  uses the `<= 20190318` branch. Versions in the source gap
  `20200814..20200915` open no migration transaction. Migration steps execute
  inside one transaction; failure rolls back destructive `UpdateDB_6` table
  recreation and the version update, logs the error, and then allows the
  independent backfill phase to run as Delphi does. If that migration rollback
  itself fails, the rollback exception propagates before the original error is
  logged and before backfill begins.
- **Version and SQLite numeric coercion.** `db_constant.version` is read with
  `sqlite3_column_int` semantics: SQL `NULL` or no row yields zero, text uses
  its signed integer prefix only (decimal and exponent suffixes are ignored,
  so text `'1e20'` yields `1`), while REAL converts through truncated
  saturated `Int64` and then the low signed 32 bits (so REAL `1e20` yields
  `-1`). The reader helpers also emulate SQLite double conversions for
  provider values, including invalid text to zero.
- **Name backfill.** The shop `ItemType = 1` pass and auction pass each read
  all matching `Items` rows before opening their own transaction. Rows are
  processed in query order; `GetStandardItemName(DBIndex)` is evaluated
  before `ProcessItemName(Name)`; a failure rolls back only its pass and logs
  the error; after a successful shop rollback, the auction pass still runs.
  If either pass's `Rollback()` fails, that exception propagates, the original
  update error is not logged, and a failed shop rollback prevents the auction
  pass from starting. Empty result sets still open and commit both source
  transactions. SELECT failures remain outside those transaction handlers and
  propagate.
- **Storage identity and schema.** `StorageEx.StorageID` is an
  `INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL DEFAULT 0`; `HumanName` is
  `TEXT(14) NOT NULL COLLATE NOCASE` with a unique constraint. Storage items
  are addressed by the resolved integer `StorageID` in `Items.ParentID`.
  Canonical `UserShop`, `UserShopItem`, `AuctionData`, indexes, defaults, and
  constraints match the Delphi DDL.
- **Packed item persistence and NULLs.** `TUserItem` Byte/Word/LongWord
  boundaries, positive-only custom-property gates, zero-overlap flute
  normalization, and ANSI-byte ShortString capacities (`60`, `128`, `30`,
  `40`, `14`, `20`, `31`) are preserved. NULL columns map to zero, false,
  `0.0`, and empty strings; missing base rows return a zeroed DTO while still
  reading orphan child rows; empty bulk queries return empty lists.
- **Text termination and `sqlite3_column_*` parity.** C# string readers now
  stop at the first embedded NUL. This matches the wrapper's
  `AnsiString(PAnsiChar(sqlite3_column_text(...)))` construction, which cannot
  observe bytes after a NUL terminator. The same rule applies to base fields,
  child text, and backfill names.
- **Atomicity and serialization boundaries.** `SaveItem` deliberately has no
  enclosing transaction, matching Delphi partial-write behavior on a later
  child failure. Migration, initial schema creation, and each backfill pass
  retain their source transaction scope. Public `Init`, `Final`, load, save,
  and dispose operations share one lock; `Final` and `Dispose` are idempotent.

## Focused validation

`SqliteM2DataDB.Parity.Check.csproj` compiles the production slice and
canonical schema directly, copies the Delphi source anchors, enables
`TreatWarningsAsErrors`, and uses named shared-cache in-memory SQLite. The
temporary marker file only models Delphi's `File.Exists` decision; database
content and SQL execute in memory.

`Program.cs` covers:

- **Source anchors and native reader differential:** all migration
  versions/step orders, shop-before-auction
  backfill, `StorageID` lookup and item ownership, packed record widths,
  schema version/storage DDL, wrapper `sqlite3_column_*` calls, and explicit
  transaction primitives. A same-process `SQLitePCL.raw` statement compares
  actual `sqlite3_column_int`/`double`/`text` results with `LoadItem` across
  integer overflow, REAL overflow, TEXT decimal/exponent suffixes, extreme
  `Int64` text, NULL, and empty strings.
- **Canonical schema and storage:** all 15 M2 tables, `StorageEx`
  autoincrement/no-reuse/case-insensitive unique non-null names, lookup by
  name spelling variants, resolution to integer `StorageID`, storage item
  round-trip and empty loads, plus `UserShop` defaults/uniqueness and
  `UserShopItem` composite key.
- **Initialization paths:** new database with no backfill, existing empty
  file, empty embedded resource, existing database backfill and callback
  order, embedded database seeding, invalid-schema rollback/logging/probe,
  and PRAGMA failure propagation with no transaction or data change.
- **Packed persistence and NULLs:** base and child widths, unsigned/low-bit
  integer conversions, ANSI byte truncation for DBCS strings, oversized
  persisted strings, duplicate/partial `SaveItem` failure without rollback,
  NULL/invalid/REAL-truncated/missing values, orphan child rows, embedded NUL
  termination in base, child, and backfill text, and empty result collections.
- **Migrations:** every exact version, `0`, inclusive boundaries
  `20190318/20190606/20190928/20200813`, exact step inclusion,
  `StorageEx`/shop/auction table upgrades, destructive `UpdateDB_6`
  recreation, version coercion including textual numeric prefixes, NULL and
  missing version row fallback, migration rollback through a version-update
  trigger, and the no-branch version boundary without a migration
  transaction.
- **Backfill rollback:** a fault-injected second `UserShopItem` update proves
  the first update is rolled back, the error is logged, and the independent
  auction transaction completes. A faulted shop SELECT proves read errors
  propagate before any transaction opens.
- **Rollback failure propagation:** fault-injected `ROLLBACK` failures cover
  first-time schema creation, historical migration, shop backfill, and auction
  backfill. Each verifies that the rollback exception surfaces before the
  original error log, and that neither migration nor a failed shop rollback
  proceeds into the next phase.
- **Concurrency and lifecycle:** concurrent public operations serialize on
  the shared connection; duplicate `Init`, `Final`, reinitialization after
  `Final`, and idempotent `Dispose` behavior are checked.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/047/SqliteM2DataDB.Parity.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected output:

```text
Wave 39/047 SqliteM2DataDB parity checks passed.
```

Related existing validators run green after the change:

```powershell
dotnet run --project validation/wave6/078/SqliteM2Migration078.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/port_038/Port.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave33/020/SqliteM2DataSchemaTransaction.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave23/m2_data_composition/M2Data.Composition.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_066/Manifest066.Check.csproj --configuration Release -p:NuGetAudit=false
```

## Remaining boundaries

- **Process-level SQLite configuration.** Delphi calls
  `sqlite3_config(SQLITE_CONFIG_MULTITHREAD)` and sets `UseThreadMode` for
  full-mutex connection flags. This adapter does not mutate process-global
  SQLite configuration; the host and ADO.NET provider own connection flags
  and native library configuration.
- **Public connection escape hatch.** `DataBase` returns the underlying
  `DbConnection` for source compatibility. Commands issued directly through
  that connection bypass the instance lock; the lock only serializes calls
  through `SqliteM2DataDB`. It also does not coordinate separate instances,
  direct connections, or processes beyond native SQLite locking/WAL.
- **Host schema and migration hooks.** `CreateSchemaSql` is supplied by the
  host and is split at semicolons; it is not a general SQL parser and assumes
  semicolons do not occur inside string literals or comments, as in the
  canonical schema. Only the known historical double-quoted `version` value
  is normalized. Custom `MigrateSchema` receives the connection rather than
  the active transaction, so it must honor that transaction and must not
  commit independently. Initialization probes `Items` after a rolled-back
  new-schema attempt; a deliberately partial custom schema may defer missing
  child-table errors until first use.
- **Loose/custom schemas and collation.** SQLite does not enforce declared
  `TEXT(n)` widths, so storage-name length, uniqueness, `NOT NULL`, and
  identity rely on the canonical DDL. `COLLATE NOCASE` folds ASCII letters
  only. Legacy/custom tables without the canonical constraints can change
  lookup and duplicate behavior.
- **Reader conversion fidelity.** The managed reader emulates
  `sqlite3_column_int`, `sqlite3_column_double`, and
  `sqlite3_column_text` for normal provider values. On loose/custom tables
  where a numeric value is selected into a managed string field,
  `Convert.ToString` formatting can differ from SQLite's read-time numeric
  text formatting (for example `2147483648.0` versus `2147483648`). BLOB
  decoding and invalid UTF-8 byte sequences also depend on Microsoft.Data.Sqlite
  and its native SQLite version; these paths are not byte-for-byte compared
  with the static 3.27.1 wrapper.
- **ShortString code page.** Exact ANSI truncation requires
  `LegacyShortStringEncoding` to match the Delphi process ACP/code page.
  Default Windows handling uses `GetACP`; non-Windows or unusual legacy
  encodings must be injected by the host.
- **Storage operations are a separate unit.** This task verifies the SQLite
  M2 schema, `StorageID` identity, integer ownership, and backfill contract.
  Full CRUD behavior for `SqliteStorageDB` is validated separately by
  `validation/wave39/048`.
- **No live Delphi differential process.** All parity assertions are derived
  from checked-in Delphi/wrapper source anchors and observed in-memory SQLite
  behavior. Filesystem crash durability, WAL checkpoint/sidecar recovery, and
  cross-process lock timing are outside these deterministic tests.
