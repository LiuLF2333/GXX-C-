# Wave 32 / 006 — NpcActionCmd source audit

Compared `GameOfGeeM2/M2Engine/NpcActionCmd.pas` with `staged/M2Engine/NpcActionCmd.cs` for the currently ported script primitives. The review covered `JmpToLable`, quest-flag reset and set operations, time recall tick arithmetic, parameter capture, MOV/INC/DEC/DIV/MUL/PERCENT variable updates, GOTO parameter splitting, and AddList/DelList file-list behavior.

No source-backed production discrepancy was found in this scoped port. The C# implementation preserves the Delphi strict comparison and fallback order, unchecked tick and integer arithmetic, list-variable handling, one-based string deletion, ASCII whitespace trimming, case-insensitive list matching, duplicate suppression, and ordered GOTO argument assignment. The remainder of the Delphi unit contains many handlers that are intentionally outside this first-pass C# surface and remains documented in the source comments.

Existing Release checks passed with NuGet audit metadata disabled for the offline environment:

```powershell
dotnet run --project validation/wave26/npc_execution/NpcScriptExecution.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/m2engine_slices/028/NpcActionCommandPolicy.Check.csproj --configuration Release -p:NuGetAudit=false
```

The first check covers script execution, goto limits, repeated-label wraparound, and command ordering. The second covers source-backed GameGold action policy and exception/error ordering. No production C# file was changed for this audit.
