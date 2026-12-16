# Wave 32 / 002 — GameEvent parity audit

Compared `GameOfGeeM2/M2Engine/GameEvent.pas` with `CSharpPort/staged/M2Engine/GameEvent.cs`.

The reviewed event lifecycle keeps the Delphi defaults and ordering. The base event enables closing, expires after the configured duration, clears a ghost/dead owner, and removes itself from the environment on close. `TEventManager` retains the 250 ms event cadence gate, the ten-millisecond processing budget, and the separate stone-mine cleanup path. Safe-event and map-effect expiry comparisons preserve their source thresholds. The custom magic event keeps Delphi's active unmodified-damage send path, and map magic effects continue to target player objects only.

No production code change was warranted. The source-anchor validator checks these behavior boundaries without loading native or third-party dependencies.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave32/002/GameEventParity.Check.csproj --configuration Release -p:NuGetAudit=false
```

Result: `GameEvent Delphi parity source checks passed.`
