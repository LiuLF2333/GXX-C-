# Wave 37 / 023 — ObjGuard checked-arithmetic and attack boundaries

Compared the represented `TSuperGuard` and `TMoveSuperGuard` predicates and attack helpers in `staged/M2Engine/ObjGuard.cs` with `M2Engine/ObjGuard.pas`, the shared tick-difference helper in `M2Engine/M2Share.pas`, and the M2Server arithmetic option. `M2Server.cfg` sets `-$Q-`.

The review found that `TMoveSuperGuard.Run` increments its signed waypoint index before checking for either overflow or a negative result, then resets out-of-range values to zero. The staged helper used an ordinary C# addition, which could throw when compiled with overflow checking. It now makes the source's unchecked increment explicit. Patrol keep-count addition and coordinate absolute-value handling were already explicitly unchecked and are exercised as boundary guards.

The focused Release validator compiles the production helper with checked arithmetic enabled. It tests waypoint wrap and reset, large keep-count wrap, `Abs(Int32.MinValue)`, the `tick_diff` wrap boundary, target eligibility/exclusions for both guard types, separate hit/focus clock samples, attack callback order, restoration of guard coordinates, and the stale-target same-map guard.

The Pascal `Run` methods also enumerate `m_VisibleActors` in index order under a source lock. The staged selection predicates do not own an actor list or its synchronization, so enumeration ordering, the lock, target registration, and world-state integration remain host boundaries. This validator does not claim those engine paths are connected.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/023/ObjGuard.CheckedArithmetic.Check.csproj -c Release -p:NuGetAudit=false
```

The check is fully in-memory and does not connect to a game service or database, edit Common/Component sources, or load native plugins.
