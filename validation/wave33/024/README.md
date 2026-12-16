# Wave 33 / 024 — combat-power arithmetic and variable parsing

Compared `staged/M2Engine/uCombatPowerUtils.cs` with `M2Engine/uCombatPowerUtils.pas`, `M2Share.pas`, and the shared `TAbility` declaration in `Common/Grobal2.pas`.

## Corrections

- The server project targets Win32, where Delphi evaluates the active `Round(MaxHP / 1000 * coefficient)` expression with 80-bit `Extended` intermediates. The C# implementation used `double`. A local Delphi `dcc32` probe against the same expression confirmed results `1/1000*1500 → 1`, `9/1000*1500 → 14`, and `17/1000*6500 → 110`. The C# path now rounds the division and multiplication separately to binary80 precision before applying nearest-even `Round`.
- Delphi `TAbility.MaxHP`, `MaxMP`, and each `NewValue` are `LongWord`. The managed model now uses `uint` for those fields, retaining values above `Int32.MaxValue`.
- Source attribute products with two `Integer` operands wrap as 32-bit integers before their contribution is added to the `Int64` total. A `dcc32` arithmetic probe confirmed `50000 * 50000` produces `-1794967296` in the combat-power expression. The C# path now preserves that intermediate behavior, including under checked builds. LongWord-by-Integer terms widen to signed 64-bit arithmetic, as confirmed by a separate probe.
- `GetValNameNo` calls `StrToIntDef` for numeric suffixes, so forms such as `D$1` and `U$1F` use hexadecimal indices. The C# parser now recognizes Delphi `$` hex syntax while retaining the special `N$` and `S$` custom-list lookup paths.

The temporary Pascal arithmetic probes were compiled and run locally to establish Win32 compiler semantics, then removed. They are not part of the committed validator or production project. This validator itself is deterministic and source-anchored.

## Release checks

Focused checked Release validation:

```powershell
dotnet run --project validation/wave33/024/CombatPowerParity.Check.csproj --configuration Release -p:NuGetAudit=false
```

Existing related checks also passed:

```powershell
dotnet run --project validation/wave9/085/Wave9_085.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave6/087/CombatPowerShortStringPolicy.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_067/Manifest067.Check.csproj --configuration Release -p:NuGetAudit=false
```

The focused check exercises MaxHP rounding boundaries, the unsigned field ranges, unchecked signed-product wrap, LongWord multiplication, and hexadecimal variable contributions. The Delphi source files were read-only and were not changed.
