# Wave 35 / 041 — custom monster INI parser cross-review

This read-only review rechecked `MonsterIniDocument.ReadInt32` and the Wave 33 packed-field narrowing fix against `uCustomMonsterUtils.pas`, shared `Common/IniFilesEx.pas`, and the Win32 Delphi project configuration. No additional ABI/field-width issue was found in the reviewed packed codec slice.

The review identified a syntax mismatch in `MonsterIniDocument.ReadInt32`. The owned Delphi caller uses `TIniFileEx.ReadInteger`. The shared implementation rewrites a leading `0x`/`0X` to `$`, then calls `StrToIntDef`; the RTL also accepts `$` and `x`/`0x` hexadecimal forms directly, with an optional sign. At review time, C# accepted only unsigned `0x`/`0X` before decimal parsing.

I confirmed these examples with a temporary Embarcadero Delphi 37.0 Win32 probe using `StrToIntDef`, including the 32-bit boundary (`$FFFFFFFF` -> `-1`, `-$FFFFFFFF` -> `1`, `-$80000000` -> `Int32.MinValue`). The probe files were created under the system temporary directory and were not added to the repository. This assignment was read-only and made no production change.

Follow-up status: Wave 35/049 added the signed Delphi hexadecimal grammar and a focused checked Release test covering prefixes, bit-pattern boundaries, whitespace, and fallbacks. The original parser finding is resolved in the reviewed slice. Existing narrowing, codec, defaults, game-policy, and target-ordering checks also pass. These tests do not establish whole-unit or runtime integration parity.

Run the related checks from `CSharpPort`:

```powershell
dotnet run --project validation/wave33/027/CustomMonsterNarrowing.Check.csproj -c Release -p:NuGetAudit=false -p:CheckForOverflowUnderflow=true
dotnet run --project validation/custom_monster/Check.csproj -c Release -p:NuGetAudit=false -p:CheckForOverflowUnderflow=true
dotnet run --project validation/wave6/095/CustomMonsterDefaults.Check.csproj -c Release -p:NuGetAudit=false -p:CheckForOverflowUnderflow=true
dotnet run --project validation/port_072/MonsterConfig.Check.csproj -c Release -p:NuGetAudit=false -p:CheckForOverflowUnderflow=true
dotnet run --project validation/m2engine_slices/066/CustomMonsterTargetOrdering.Check.csproj -c Release -p:NuGetAudit=false -p:CheckForOverflowUnderflow=true
```
