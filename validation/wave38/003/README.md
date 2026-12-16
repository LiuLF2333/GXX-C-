# Wave 38 / 003 — Hero path Stop cancellation and boundaries

Compared `M2Engine/PathFind_Hero.pas` with `staged/M2Engine/PathFind_Hero.cs` for
`TFindPath.Stop`, search locking, path reconstruction, singleton routes, and map
bounds.

The current Delphi `M2Share.pas` declares `MULTI_THREAD = 0`. Therefore the
conditional `FCriticalSection` acquisitions surrounding `FindPath` and `Stop`
compile out, allowing `Stop` to set `StartFind := False` while a search is in
progress. The C# implementation now publishes cancellation under a small cancel
gate and records a cancellation generation before waiting for the search lock.
A search that is already setting up first publishes `StartFind = true` while
holding that same cancel gate, so Stop either cancels an active setup or rejects
a queued setup; the two operations cannot interleave their flag writes. A
queued `FindPath` or `SetStartPos` whose generation is stale returns without
starting after Stop, and Stop still waits for `_gate` to clear coordinates and
the path map safely.

The fake-host test blocks a collision callback, queues a second search behind
the active one, starts Stop, and confirms cancellation is visible while cleanup
is still serialized. After release, both the active search and the previously
queued search must return no route before Stop clears the state.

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
