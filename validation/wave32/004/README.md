# Wave 32 / 004 — M2Share parity audit

Compared `GameOfGeeM2/M2Engine/M2Share.pas` with `CSharpPort/staged/M2Engine/M2Share.cs`.

The migrated slice intentionally contains stable constants, packed key/version records, skill identifiers, direction helpers, equipment mappings, and variable-name parsing. The reviewed values match the Delphi source, including the gateway minimum versions, engine strings, `High(Word)` level limits, skill gaps such as `SKILL_85 = 84`, direction fallback values, and the known `GetPointDistance` horizontal expression preserved by the C# port. The packed key option and key info byte counts are consistent with the Delphi Boolean/Word/DWord declarations.

No source-backed production mismatch was found in this bounded slice. The existing M2Share Release check covers Delphi `Trim` behavior, control whitespace, non-breaking-space rejection, and `ExtractVar` out-parameter side effects:

```powershell
dotnet run --project validation/wave19/m2share/M2Share.Check.csproj --configuration Release -p:NuGetAudit=false
```

Result: `M2Share Delphi Trim compatibility checks passed.` The full Delphi unit remains much larger than this staged slice and still owns mutable engine globals and service integrations outside this audit.
