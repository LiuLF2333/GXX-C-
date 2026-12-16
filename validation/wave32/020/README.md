# Wave 32 / 020 — ObjMon parity audit

Compared `GameOfGeeM2/M2Engine/ObjMon.pas` with `CSharpPort/staged/M2Engine/ObjMon.cs`, limited to the implemented `ObjMonRules.Think` and `ObjMonRules.AttackTarget` slices.

The strict three-second think gate, safe-zone pet object/NPC occupancy branches, invalid-target cleanup, duplicate-tile walk reset, slave player-target rejection, adjacent attack cooldown ordering, same-map target positioning, cross-map target clearing, stone appearance poison chance, and unsigned tick-difference wrap behavior match the Delphi source. The staged C# file intentionally does not claim to port the many subclass-specific run and combat methods in the full Delphi unit.

No source-backed production change was required.

The existing Release validator covers the implemented slice and source anchors:

```powershell
dotnet run --project validation/wave19/objmon/ObjMonTickDiff.Check.csproj --configuration Release -p:NuGetAudit=false
```

Result: `ObjMon target behavior checks passed.`
