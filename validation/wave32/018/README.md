# Wave 32 / 018 — ObjNpc interaction parity audit

Compared the NPC interaction slice in `GameOfGeeM2/M2Engine/ObjNpc.pas` with `staged/M2Engine/ObjNpc.cs`.

`Click` resets the same six player fields before entering `@main`. Blocked-label insertion, removal, and selection filtering use the same prefix comparison and stop at the first matching list entry. `UserSelect` resets the goto counter, accepts only inputs beginning with `@`, extracts the label through the first carriage return, dispatches exact `@HeroMap`, and preserves the case-sensitive current-label comparison and case-insensitive `@back` handling.

`GetValidStr3_Ex` skips leading delimiters, but this call is guarded by the initial `@` check, so its first delimiter can only occur after the first character. With no carriage return it leaves the full input in the destination. This matches the C# split helper. No source-backed production mismatch was found in this slice.

Release checks passed:

```powershell
dotnet run --project validation/npc_interaction_behavior/NpcInteractionBehavior.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/port_059/ObjNpc.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_062/Manifest062.Check.csproj --configuration Release -p:NuGetAudit=false -p:NoWarn=CS0108
```

The manifest check emits an unrelated `CS0108` warning from `staged/M2Engine/ObjPlayer.cs` when warnings are treated as errors, so that warning was suppressed for the successful rerun. No NPC production code was changed.
