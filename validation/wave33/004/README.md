# Wave 33 / 004 — PathFindClient queued-cancellation isolation

Compared the M2 facade in `staged/M2Engine/PathFindClient.cs` with `M2Engine/PathFindClient.pas`, and inspected its shared `LegendMap` implementation in the staged Client-HGE pathfinder.

The M2 facade serializes searches on one shared `LegendMap` with `_operationGate`. `FindPathAsync` previously registered every request's cancellation token to call `_legendCore.Stop()` before acquiring that gate. If a second request was queued behind a slow active search and then canceled, its callback stopped the first request's map state. The request that did not own the shared search core could therefore erase or truncate another caller's route.

The token callback is now registered only after that operation enters `_operationGate` and claims the shared search state. A queued canceled operation observes its canceled token before it can register a callback or mutate the core. `TLegendMap.Stop` still signals the current active search before waiting on the operation gate, preserving cooperative cancellation. Both pathfinding facades now make the base `Stop` virtual and override it in the legend-map type, so calls through a base reference run the legend-specific cancellation and state cleanup.

The deterministic Release validator blocks the first search in the host collision callback, queues and cancels a second request, then releases the first and verifies its route remains complete. It also verifies that the queued operation reports cancellation. A second blocked search is stopped through a `TPathMap` reference and checks task cancellation and legend state cleanup. The shared Client-HGE `LegendMap` is also stopped through a `PathMap` reference.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave33/004/PathFindClientQueuedCancellation.Check.csproj --configuration Release -p:NuGetAudit=false
```
