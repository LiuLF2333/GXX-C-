# Wave 39 / 014 - DataManage ownership, cleanup, locking, and lifecycle parity

This standalone validator compares `staged/M2Engine/DataManage.cs` with
`M2Engine/DataManage.pas` and exercises the staged implementation with fake
Access/Jet hosts and in-memory runtimes/queries only.

## Production changes

The normal source paths were retained:

- ignored `CreateAccessDB` result, missing shop table/index creation, exact
  shop field definition, Jet connection string, and initial-connect logging;
- constructor-time table-wrapper cache, exact case-sensitive lookup,
  load/create table behavior that does not mutate that cache, and
  free-then-replace ownership in `SetTable`;
- unit-global current query behavior shared by live engines, connection
  reconnect/disconnect state, and recursive explicit `Lock`/`Unlock`;
- COM initialize/uninitialize pairing and destructor order
  (query before connection).

The managed ownership fixes close verifiable failure and teardown holes:

- a constructor exception after creating the query or runtime now disposes
  every partially owned object before pairing COM teardown;
- a query that throws during recovery from a failed initial connection or
  during normal engine disposal is released before the connection, while the
  connection `Dispose` and COM teardown still run if query disposal throws;
- engine, shared database state, and table-wrapper disposal use atomic claim
  state, so repeated or re-entrant `Dispose` calls perform cleanup once;
- the shared database state is published before the initial `Connect`, so an
  engine created re-entrantly by that callback remains the current global
  state as in Delphi; failed construction retracts the partial state.

## Checked parity

- Delphi anchors: `DataManage.pas:59-63` globals/constants, `74-128`
  construction/destruction, `130-179` locking and connection lifecycle,
  `181-205` exact cache lookup/replacement, `208-275` table/query forwarding.
- C# anchors: `DataManage.cs:78-87` constants, `89-186` construction and
  ownership, `189-243` locking/connection, `245-310` cache/lifecycle,
  `311-368` database state and table wrappers.
- The memory fake records host operations and counters to prove table/index
  creation, SQL forwarding, exact lookup, wrapper disposal, reconnect state,
  cross-thread mutual exclusion, same-thread recursive callback and
  constructor re-entry, failed-construction cleanup, and throwing/re-entrant
  disposal.

## Remaining boundaries

- Delphi's `DBQry`/`ADOConnection` are unsafe unit globals: destroying a newer
  engine frees objects still referenced by older engines. The managed port
  intentionally keeps a live-state stack and restores the previous state;
  the validator preserves this documented safety difference.
- Locking remains explicit, as in Delphi. Query/table operations do not acquire
  the critical section automatically; callers must bracket multi-step work
  with `Lock`/`Unlock` and coordinate disposal against in-flight operations.
  Atomic disposal makes repeated/re-entrant teardown safe, not concurrent use
  of a disposed query.
- `TAccessTable.Lock`/`Unlock` target the constructing engine. The supplied
  `DataManage.pas` calls an undeclared/global `AccessEngine.Lock`, so
  multi-engine lock routing cannot be resolved from this unit alone.
- `SetTable` preserves Delphi's free-then-store order: assigning the wrapper
  already in that slot leaves a disposed/dangling wrapper, and assigning a
  wrapper from another live engine creates shared ownership. Callers must
  remove the old slot and transfer only an otherwise unowned wrapper.
- Host contracts remain outside this file: `CreateQuery` must stay associated
  with its runtime across `Disconnect`/`Connect` (Delphi reassigns
  `DBQry.Connection` on reconnect); `Disconnect()` and `Dispose()` must realize
  ADO connection-state teardown; table/index calls must use the supplied exact
  names/schema; hosts must share one `Log` sink when matching global
  `MainOutMessage`; callbacks from connection/query property getters/setters
  and `Disconnect` must not create engines, and table-setup callbacks must not
  re-enter engine construction before the runtime is created; COM apartment
  calls are per-thread and only native on Windows; real Jet/ADO behavior and
  cross-module callers' locking are not exercised.

## Verification

```powershell
dotnet run --project validation/wave39/014/DataManageOwnershipCleanup.Check.csproj -c Release -p:NuGetAudit=false
```

`TreatWarningsAsErrors=true` is enabled in the project.
