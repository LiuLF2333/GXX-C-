# Wave 39 / 042 - PathFindClient parity audit

Compared `staged/M2Engine/PathFindClient.cs` with
`GameOfGeeM2/M2Engine/PathFindClient.pas` and inspected the shared
`staged/Client-HGE/PathFind.cs` weighted-wave implementation. The production
change is limited to the M2 facade.

## Findings and fixes

1. `TLegendMap.Find` previously acquired `_operationGate` before scheduling
   `FindPathAsync`. If another search owned the gate, `Find` blocked until that
   earlier search finished. Delphi `Find` creates an auto-free
   `TFindPathThread` and returns immediately. The facade now registers the
   pending task under a small `_pendingGate` without waiting for the search
   gate; `Stop` clears `_pendingFind` under that same gate after draining the
   active operation.
2. `TLegendMap.Find` forwarded the current `PathWidth` to its worker. The
   Delphi worker's `Execute` calls
   `LegendMap.FindPath(FStartX, FStartY, FStopX, FStopY)` with four arguments,
   so `PathSpace` takes its default value `0`. The facade now passes `0`.

The algorithm itself matches the assigned Delphi source:

- `TestNeighbours` iterates clockwise directions `0..7` and appends candidates
  in that order. Both `TWave` and the shared managed wave preserve insertion
  order and subtract the wave minimum cost.
- Orthogonal moves cost `4`; odd (diagonal) directions cost
  `4 + (4 shr 1) = 6`. Only the destination cell is checked, so diagonal
  corner cutting is permitted.
- Neither Delphi `FillPathMap` nor the staged client `PathMap` imposes a node
  or wave ceiling. `TWave` grows by 30 and the managed wave uses an unbounded
  list. No artificial cap was added.
- `GetClientRect`'s scope-cropping block is commented out in Delphi. Default
  `ScopeValue` remains 120, but searches always use the whole map.
- The start cell is assigned distance zero without checking its walkability,
  while blocked destinations and unreachable targets produce no route. Equal
  start and destination returns a singleton route.

Managed cancellation and serialization remain conservative adaptations:
a canceled queued token cannot call `Stop` on the active owner; `Stop`
cooperatively cancels the active search and any queued searches, resets the
source-visible state, and leaves the map reusable.

## Validator coverage

The standalone Release validator compiles only the staged client pathfinder,
the staged M2 facade, and its own `Program.cs`. It uses small deterministic
in-memory maps and a blocking fake host:

- source anchors for the wave growth, direction loop, diagonal cost formula,
  start seeding, and four-argument thread call;
- direction callback order `0..7`, default `ScopeValue`, and singleton route;
- equal-cost route fixture on an open `5x3` map:
  `(0,0) (1,0) (2,0) (3,1) (4,2)`, weighted cost `20`;
- diagonal corner cut with both orthogonal cells blocked;
- blocked-column detour, blocked destination, unreachable target, blocked
  start behavior, equal endpoints, out-of-map start and destination handling;
- a deterministic `2025x1` corridor that reaches 2024 cells with a blocked
  target and `ScopeValue = 8`, proving there is no 2000-node/wave cap or active
  scope crop;
- nonblocking queued `Find`, `PathSpace = 0` forwarding, queued-token
  cancellation isolation, `Stop` cancellation of active and queued tasks,
  full state reset, and a successful later `Find`.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave39/042/PathFindClientParity.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

## Remaining risks

- `staged/Client-HGE/PathFind.cs` is outside this task's write scope. For a
  positive destination farther than the map dimensions, Delphi exits
  `FillPathMap` early with an empty `PathMapArray`, while the shared managed
  core explores the map and then returns no route. The caller-visible path is
  still `nil`/`null`, but work and retained path-map dimensions differ.
- The managed core rejects an out-of-bounds start with
  `ArgumentOutOfRangeException` instead of indexing outside the Delphi dynamic
  array. This is a deliberate safety adaptation and leaves the facade usable
  after the failed call.
- Delphi's `Find` assigns `FExcludeMonster` from another thread while its
  worker synchronously resets the field to `False` via the default overload;
  that source race is not reproduced. The facade forwards its explicit
  `excludeMonster` parameter to the worker.
- Concurrent async requests are serialized safely, but more than one queued
  waiter has no documented FIFO ordering, matching Delphi's lack of an
  explicit FIFO queue between `TFindPathThread` instances.
