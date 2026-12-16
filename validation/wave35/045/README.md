# Wave 35 / 045 — integer parser cross-review

Read-only cross-review of the integer parsing changes in `ItemDropLimit`, `GroupItemSkillPowerConfig`, `MagicIntervalUtils`, `ItemDropLog`, `GlobalVarEdit`, and `CustomMagicUtils`. The comparison covered the owning Delphi calls and, where available, `Common/IniFilesEx.pas`. A temporary Delphi 37.0 Win32 probe confirmed the `StrToIntDef` cases below; it did not modify project sources.

| Slice | Review result |
| --- | --- |
| `ItemDropLimit` | A remaining mismatch was found. Delphi passes tab-separated fields directly to `StrToIntDef`, which accepts `$`, `0x`, and `x` hexadecimal prefixes. The staged parser handles `$` only. Its decimal `NumberStyles.Integer` fallback also accepts trailing and Unicode whitespace. Delphi accepts leading ASCII whitespace but rejects trailing spaces and NBSP. |
| `GroupItemSkillPowerConfig` | Matches the call-site behavior reviewed. Delphi explicitly applies `Trim` before `StrToIntDef`; the C# helper trims only U+0000–U+0020, accepts `$`/`0x`/`x`, preserves 32-bit sign behavior, and rejects NBSP. |
| `MagicIntervalUtils` | Matches the reviewed numeric path. Both implementations trim fields before parsing, and the C# helper handles signed `$`/`0x`/`x` forms and 32-bit wrap behavior. |
| `ItemDropLog` | Ordinary coordinate tokens match. The Delphi tokenizer splits on spaces and tabs before calling `StrToIntDef`, and the C# tokenizer uses the same delimiters. The public pure parser has a broader trim operation, but the normal form-load route has already removed those delimiters. |
| `GlobalVarEdit` | At review time, the direct `StrToIntDef` port handled signed `$` values and Delphi leading ASCII whitespace, but still lacked the documented `0x`/`x` aliases. An independent regression for those aliases was added under `validation/wave35/044`; this gap was reported to the owning task. |
| `CustomMagicUtils` | The integer aliases and 32-bit sign handling are present. A whitespace difference remains in the INI document parser: Delphi `IniFilesEx.SetStrings` uses `SysUtils.Trim` for lines, keys, and values, which removes only characters through U+0020. The C# loader uses .NET `Trim`, which also removes NBSP. That can turn a Delphi-invalid NBSP-wrapped integer into a valid C# integer. The C# `TryParseDelphiInteger` also uses broad .NET numeric whitespace handling. |

The probe confirmed `$10`, `0x10`, `x10`, and `X10` parse as 16; `-$FFFFFFFF` and `-0xFFFFFFFF` parse as 1; `-$80000000` remains `Int32.MinValue`; leading ASCII spaces are accepted, while trailing spaces and NBSP cause the supplied default. `0$10` returns the default.

The following focused Release checks passed during this review:

```powershell
dotnet run --project validation/wave34/002/ItemDropLimitRemoveFailure.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/005/GroupItemSkillPowerIntegerParsing.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/018/ItemDropLogHexBoundary.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/026/CustomMagicIntegerFormat.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/028/MagicIntervalSignedHex.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/034/GlobalVarEdit.Check.csproj -c Release -p:NuGetAudit=false
```

These existing tests did not cover every mismatch listed above. No production files were edited in this cross-review.
