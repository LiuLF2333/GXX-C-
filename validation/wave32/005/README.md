# Wave 32 / 005 — NpcConditionCmd parity audit

Compared `GameOfGeeM2/M2Engine/NpcConditionCmd.pas` with `staged/M2Engine/NpcConditionCmd.cs`, focusing on quest-flag expression parsing, whitespace handling, numeric conversion, condition normalization, text-list lookup, cache behavior, item-count forwarding, and Delphi rounding.

No source-backed production mismatch was found in the reviewed paths. Delphi `ExtractStrings([','], [' '], ...)` ignores configured whitespace while splitting comma-delimited expressions, which matches the C# token handling. Descending ranges, empty separators, invalid expressions, non-player rejection, and the script-error callback are covered by the existing behavior check. Text-list path resolution and cache lifetime also match the source helpers. The item condition forwards storage/bind flags and normalizes a non-positive requested count to one. Durability uses the same banker's rounding behavior.

Validation passed in Release configuration:

```powershell
dotnet run --project validation/npc_condition_behavior/NpcConditionBehavior.Check.csproj --configuration Release -p:NuGetAudit=false
```

Result: all 12 `NpcConditionCmd` behavior checks passed. No production C# file was changed.
