# Wave 35 / 005 — Group item skill-power form

Compared `M2Engine/Forms/GroupItemSkillPowerConfig.pas` with the staged WinForms slice.

The form shows a skill-name column plus editable attack and defense percentages. Delphi looks up human magic first and then continuous magic, labels a fixed set of skills as invalid, and commits trimmed `StrToIntDef` values into one-based byte arrays. The C# slice preserves the fallback order, invalid-ID set, and unchecked byte narrowing. Its grid has 115 total rows, including the heading and the 114 valid skill rows. Delphi sets `RowCount` to 115 and then iterates IDs 1 through 115 while indexing both row and arrays one past their declared ranges on the final iteration. The managed slice deliberately stays within the declared array bounds.

The comparison found that Delphi `StrToIntDef` accepts `$`, `0x`, and `x` hexadecimal prefixes, with an optional leading sign, while the candidate handled only `$`. The candidate also used .NET `Trim`, which removes NBSP and other Unicode whitespace that Delphi `SysUtils.Trim` leaves intact. The parser now recognizes the supported hexadecimal forms and emulates Delphi's ASCII control/space trim. Explicit `unchecked` conversion preserves Delphi's 32-bit hexadecimal representation and sign behavior even in checked builds.

A temporary Delphi 37.0 Win32 probe confirmed representative behavior: `0x10` and `x10` parse as 16, `-$80000000` returns `Int32.MinValue`, `-$FFFFFFFF` returns 1, `$FFFFFFFF` returns -1, `0$10` returns the default, and NBSP around decimal input is rejected after `Trim`. The focused Release project tests these cases against the C# parser with overflow checking enabled. It calls no game services and writes no production data.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/005/GroupItemSkillPowerIntegerParsing.Check.csproj -c Release -p:NuGetAudit=false
```

This is a behavior slice. The remaining game engine host and the integration with ViewList2 group-item selection are outside this form audit.
