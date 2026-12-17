# Wave 39 / 028 - MySqlStorageDatabase connection, mapping, and recovery parity

Reviewed `staged/M2Engine/MySqlStorageDatabase.cs` against
`M2Engine/MySqlStorageDB.pas` and the locking/exception wrappers in
`M2Engine/M2DataCommon.pas`. There is no Delphi unit named
`MySqlStorageDatabase.pas`; `MySqlStorageDB.pas` is the matching concrete
storage unit and `TStorageDB` in `M2DataCommon.pas` is its outer contract.

## Production fixes covered

- `OpenConnection` now rejects a null factory result and disposes a returned
  connection when `Open()` fails.
- Provider calls are serialized under one lock, matching the `FOwner.Lock`
  and `FOwner.UnLock` region in every public `TStorageDB` method.
- Public storage methods now catch and report failures using the exact Delphi
  wrapper contexts, preserve their boolean/void/list failure results, and keep
  the source's nested `try`/`except` recovery boundaries.
- `LoadStorageItems` resets the caller's `StorageID` to zero before lookup.
  Name resolution uses reader row presence like `Query and Fetch`; a missing row
  creates one, while a fetched `NULL`/zero ID remains zero and does not cause a
  duplicate insert.
- Item lookup uses a reader so an empty result remains `false`.
- Bulk delete and single-item delete SQL now bind each parameter once. The
  earlier duplicate `ItemIndex = @p2` predicate and unused `@p0` binding in the
  bulk `Items` delete are gone.
- Empty bulk-save lists still delete and commit, `GetAllHumans` clears stale
  entries even on failure, and `LoadStorageItems` leaves pre-existing list
  entries untouched for an empty storage.

## Validator

`Program.cs` uses an in-memory ADO.NET fake (`DbConnection`, `DbCommand`,
`DbParameter`, `DbDataReader`, and `DbTransaction`). It never opens a MySQL
connection or loads a database provider package. The fake validates connection
lifecycle, active-transaction assignment, exact placeholder/parameter pairing,
and one-use placeholders on every command.

The check covers:

- initialization/finalization, null factory results, open failures, pre-opened
  connections, disposal, and stale `StorageID` reset;
- name-to-ID lookup/creation, non-interpolated hostile names, fetched-NULL ID
  handling, StorageID/name mapping in `GetAllHumans`, and rename collisions;
- `MAX(ItemIndex)+1`, 0-based bulk indexes, all nine delete tables, child-row
  scope, empty saves, empty loads, missing deletes/clears, and type-0 filters;
- commit/rollback on injected failures, rollback failures, commit failures,
  per-item host failures, load host partial results, and outer wrapper
  reporting;
- serialized access while a host call is blocked.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/028/MySqlStorageDatabase.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected output:

`Wave 39/028 MySqlStorageDatabase fake-DB compatibility checks passed.`

## Remaining boundaries

- The fake DB verifies command shape, parameters, transactions, and mapped
  state; it is not a MySQL parser or a substitute for MySQL collation, locking,
  affected-row, or provider-specific prepare behavior.
- `MySqlStorageDatabase.cs` remains a legacy bridge with per-call connections,
  while Delphi keeps one `TMySqlDataBase` and prepared statements alive. The
  check verifies the bridge's ownership/disposal contract, not server session
  affinity.
- The managed bridge retains its explicit `Initialize()` guard. Exception
  swallowing in this check applies after successful initialization, matching
  normal `TStorageDB` use rather than calling an unprepared Delphi object.
- Item payload packing and full `TM2DataDB` item persistence remain behind
  `IMySqlStorageItemHost`; only the host call arguments, transaction handoff,
  and wrapper failure boundaries are exercised.
- Only `Validation`-level parity is claimed here. The separate newer
  `staged/M2Engine/MySqlStorageDB.cs` has its own manifest and SQLite checks
  and was not modified.
