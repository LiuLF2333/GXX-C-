# Wave 32 / 021 — M2Engine PathFind boundary audit

Compared `GameOfGeeM2/M2Engine/PathFind.pas` with `CSharpPort/staged/M2Engine/PathFind.cs` for the wave-map start/target bounds, route reconstruction, and the `SetStartPos` plus `FindPath2` flow.

The Delphi `FillPathMap` start guard compares `nX1` with the number of rows and `nY1` with the number of columns, although the subsequent access is `Result[nY1, nX1]`. This rejects valid starts near the right edge of wide maps and near the bottom edge of tall maps. The staged C# uses a row/column-aware `Inside` check and safely rejects invalid coordinates. This is a bounded safety correction and needs no change.

Delphi conditionally protects `FindPath1`, `FindPath2`, `SetStartPos`, and `Stop` with the same `FCriticalSection` when `MULTI_THREAD` is enabled and `g_MultiThreadRun` is true. The C# search entry points already use `lock (this)`, but `Stop` previously cleared the state outside that lock. It now takes the same lock, so a concurrent stop waits for an in-flight search before clearing state. The focused validator blocks inside the injected collision callback to hold a search open, starts `Stop` on another worker, and verifies that stop remains blocked until the callback is released.

Target bounds also differ slightly. Delphi only uses target distance as an early limit and later rejects an out-of-map destination during reconstruction. C# rejects that destination before expansion. Both expose no route to the caller. `SetStartPos` intentionally does not set map dimensions or enable `StartFind`; callers must initialize dimensions and search state before precomputing a map, as the source routine also leaves these values unchanged.

The focused validator compiles the staged M2Engine candidate with warnings treated as errors and checks both non-square orientations, invalid start/target coordinates, and precomputed-map reconstruction.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave32/021/M2EnginePathFind.Check.csproj --configuration Release -p:NuGetAudit=false
```

Both Release checks passed on the current working tree. The focused validator printed `M2Engine PathFind boundary and precomputed-map checks passed.` The existing Wave13 manifest validator printed `Wave13 manifest 017 Release checks passed.`

The existing Wave13 manifest validator can also be run with:

```powershell
dotnet run --project validation/wave13/manifest_017/Manifest017.Check.csproj --configuration Release --no-restore
```
