# Wave 38 / 003 — Hero path Stop cancellation and boundaries

Compared `M2Engine/PathFind_Hero.pas` with `staged/M2Engine/PathFind_Hero.cs` for
`TFindPath.Stop`, search locking, path reconstruction, singleton routes, and map
bounds.

The current Delphi `M2Share.pas` declares `MULTI_THREAD = 0`. Therefore the
conditional `FCriticalSection` acquisitions surrounding `FindPath` and `Stop`
compile out, allowing `Stop` to set `StartFind := False` while a search is in
progress. The C# implementation previously acquired `_gate` before publishing
the cancellation flag. Since a find holds that same lock for the whole search,
Stop could only run after the search had already completed. It now publishes
`StartFind = false` before taking `_gate`, then waits for the lock to clear the
coordinates and map safely. The fake-host test blocks a collision callback,
confirms cancellation is visible while cleanup is still serialized, then checks
the search returns no route and Stop clears the state.

The boundary checks cover an equal start and destination, run compaction of a
singleton route, a negative start, a destination immediately past the right map
edge, and the source behavior where route reconstruction consumes the map. The
C# rejects a negative start safely; the Delphi source only checks the upper
bound before indexing, so this guard avoids a negative-array access while
preserving the no-route result expected for invalid input.

The managed `StartFind` post-null branch and `Stop` lock ordering are safety
adaptations for the multithreaded C# runtime, not byte-for-byte translations of
the Delphi source compiled with `MULTI_THREAD = 0`.

The validator references `Foundation.csproj` and uses only a deterministic fake
environment. It does not load Delphi binaries, native plugins, game data, or
live services.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave38/003/PathFindHeroStop.Check.csproj --configuration Release -p:NuGetAudit=false
```
