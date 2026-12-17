# Wave 39 - M2Engine parity and persistence checks

Wave 39 contains 50 numbered focused Release validators. Each task has one
standalone project under `validation/wave39/001/` through `050/`, and each task
directory documents its Delphi comparison, production changes, and known
boundaries. Run the full wave from this directory with:

```powershell
pwsh -NoProfile -File validation/wave39/Validate-Wave39.ps1
```

The runner builds each validator in Release with `TreatWarningsAsErrors=true`
and `NuGetAudit=false`, then writes
`validation/wave39/wave39-validation-summary.json`. The latest full run on
2026-12-17 passed all 50 tasks.

## Task index

| Task | Coverage |
| --- | --- |
| 001 | `TStorageDB.GetAllHumans` storage-ID projection and provider adapter integration. |
| 002 | PowerBase64 ANSI encoding and legacy byte conversion. |
| 003 | NPC action command ANSI encoding and string-list file I/O. |
| 004 | Text editor ACP, history, BOM, and line-ending behavior. |
| 005 | EHookLIB ANSI code-page handling. |
| 006 | SndaShop ShortString and file-format behavior. |
| 007 | SQLite auction lifecycle, settlement, ordering, and rollback. |
| 008 | Castle file parsing, encoding, and persistence. |
| 009 | Client plug manager ShortString and form behavior. |
| 010 | Drop-limit map ShortString conversion, best fit, and byte truncation. |
| 011 | DataEngn response framing, typed decoding, callbacks, and host boundary. |
| 012 | StringListHelper Delphi compatibility. |
| 013 | AsyncCalls threading, waits, callbacks, and shutdown behavior. |
| 014 | DataManage ownership, cleanup, locking, and lifecycle. |
| 015 | Envir map-record decoding. |
| 016 | Packed GrobalItemRecords layouts and record semantics. |
| 017 | HandleCommands parsing, routing, and host boundary. |
| 018 | HandleNpcCmds conditions and actions. |
| 019 | ItmUnit item-calculation and narrowing boundaries. |
| 020 | LocalDB persistence and file behavior. |
| 021 | M2Locker packed state, timeouts, and lifecycle. |
| 022 | M2Threads lifecycle, reentrancy, timing, and tick arithmetic. |
| 023 | M2UserMagic training, narrowing, and skill-state rules. |
| 024 | Shared M2Engine Magic formulas and rules. |
| 025 | MySQL auction lifecycle and transaction behavior through a fake provider. |
| 026 | MySQL auction result mapping and provider conversions. |
| 027 | MySqlM2DataDB SQL, transactions, NULL handling, failures, and concurrency. |
| 028 | MySqlStorageDatabase connection and recovery behavior. |
| 029 | MySqlStorageDB provider-seam parity. |
| 030 | MySqlUserShopDB compatibility through a fake ADO.NET provider. |
| 031 | NoticeM cache, encoding, and cleanup. |
| 032 | NpcConditionCmd tokenization, comparisons, and list behavior. |
| 033 | ObjAxeMon AI, timing, and 32-bit arithmetic. |
| 034 | ObjBase lifecycle, ownership, state, and event ordering. |
| 035 | ObjCustomMon configuration, targeting, timing, effects, and boundaries. |
| 036 | ObjHero lifecycle, movement, combat timing, and target rules. |
| 037 | ObjMon state, host-call order, and tick behavior. |
| 038 | ObjMon2 targeting, guard behavior, configuration, and state transitions. |
| 039 | ObjNpc lifecycle behavior. |
| 040 | Product build-matrix and validation-runner integrity. |
| 041 | ObjSmartMon decisions, timing, range, configuration, and host policies. |
| 042 | PathFindClient facade behavior. |
| 043 | PlayObject combat delegation and ObjDummy target guards. |
| 044 | PluginImplement memory, collection, encoding, and stream behavior. |
| 045 | PluginManager ABI, dispatch, loading, reentrancy, and disposal. |
| 046 | RunSock lifecycle, framing, reconnection, and send behavior. |
| 047 | SqliteM2DataDB schema, transactions, storage, and readers. |
| 048 | SqliteStorageDB CRUD, identity, rollback, and NULL behavior. |
| 049 | SqliteUserShopDB behavior with in-memory SQLite. |
| 050 | UserCmds parsing, dispatch, persistence, and routing. |

## Validation results

The full runner passed all 50 focused tasks on 2026-12-17. Nine affected
existing regression projects also passed, covering NPC conditions, plugin
collections, M2Locker, ObjMon, SQLite user-shop, manifest tasks, and drop-limit
ShortString behavior.

The product application solution was built with:

```powershell
dotnet build GameOfGeeM2.CSharpApps.sln --configuration Release -m:1 `
  -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

All 24 projects built with zero warnings and zero errors. The broad staged
source audit was also built with:

```powershell
dotnet build StagedPortableAudit.csproj --configuration Release -m:1 `
  -p:NuGetAudit=false
```

It completed with zero errors and five CS0414 warnings for assigned Delphi
state fields retained in `staged/Client-HGE/IntroScn.cs`.

## Scope and remaining boundaries

The validators link production sources where practical and use fake hosts,
local files, loopback sockets, fake ADO.NET providers, or in-memory SQLite.
They do not connect to live MySQL services, production game databases, or a
real game service stack. Passing these checks verifies the tested slices and
their stated contracts.

Several Wave 38 findings have advanced but still have explicit integration
limits:

- Task 001 adds a structured `StorageID` projection API and a shared adapter
  connecting MySQL/SQLite storage providers to `TM2DataDB.StorageDB`. A real
  application host still needs to construct that adapter with its configured
  connection factory, item adapter, and diagnostics implementation.
- Task 007 covers SQLite auction settlement and rollback, while coordination
  with host-side balance, logging, callback, and commit effects remains a host
  responsibility. It does not validate real player balances or production NPC
  scripts.
- Task 008 adds a file codec and repository for Castle state. It does not claim
  byte-for-byte equivalence with every Windows profile-API quirk, and runtime
  map, guild, spawn, script, and broadcast integration remains host-owned.
- Task 011 decodes typed DataEngn responses and exercises callback and socket
  lifecycle boundaries. A concrete UserEngine response host and end-to-end
  compatibility with the production DB server remain open.
- The MySQL validators use fake providers, so server-specific SQL behavior,
  driver conversions, collation, and DDL transaction semantics are not covered.
- The SQLite auction and persistence validators use local or in-memory SQLite
  and do not verify a live game database or external host side effects.
- The Delphi DES stack-read behavior remains out of scope for portable
  equivalence. Wave 38 documents the deterministic managed behavior used in
  its place.

These task-level boundaries are recorded in each validator directory. Wave 39
does not establish a complete M2Engine or playable client-to-M2 migration.
