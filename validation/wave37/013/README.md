# Wave 37 / 013 — `TLegendMap.Stop` base-reference dispatch

The current `staged/M2Engine/PathFindClient.cs` already has the required virtual dispatch. Commit `0e25547` changed `TPathMap.Stop` from a nonvirtual method to `virtual` and changed `TLegendMap.Stop` from `new` to `override`. No production-source change was needed.

The focused validator uses a deterministic fake host. It blocks the first collision lookup, invokes `Stop` through a `TPathMap` reference, confirms that the active task is canceled, and checks that the legend counters, coordinates, route buffers, path map, start flag, and pending task are reset. It then runs a separate find on the same map and verifies that this newer task completes and publishes its route.

The project compiles only the staged Client-HGE pathfinder source, the M2 facade, and the validator. It does not compile or load Client-HGE or BASS binaries and uses no live services.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/013/PathFindClientStopDispatch.Check.csproj --configuration Release -p:NuGetAudit=false
```

Release run result:

```text
TLegendMap base-dispatch Stop cancellation, reset, and subsequent-operation checks passed.
```
