# Wave 37 / 007 — combat-power calculation

This review compares `staged/M2Engine/uCombatPowerUtils.cs` with `M2Engine/uCombatPowerUtils.pas`, the shared `GetValNameNo` implementation in `M2Engine/M2Share.pas`, the `TAbility` layout in `Common/Grobal2.pas`, and the source declarations and call sites in `ObjBase.pas`, `ObjPlayer.pas`, `ObjHero.pas`, `NpcActionCmd.pas`, and `Forms/uFrmCombatPowerSetting.pas`.

## Findings and changes

- The main formula already preserves Win32 Delphi `Extended` rounding for MaxHP/MaxMP, unsigned `LongWord` ability fields, 32-bit `Integer` products, and the 64-bit combat-power total. Those semantics were previously verified by the focused Wave 33 check and local Win32 Delphi probes.
- The optional per-player variable formula also multiplies two Delphi `Integer` values before the `Int64` accumulation. The staged C# widened the first operand early, changing overflow results. It now uses the same unchecked 32-bit product helper as the base formula. The focused fake-target test covers `50000 * 50000`, which Delphi Win32 evaluates as `-1794967296` before adding it to the score.
- Delphi `StrToIntDef` accepts signed hexadecimal suffixes and uses Win32 `Integer` wrap semantics. A local `dcc32` probe showed `StrToIntDef('-$FFFFFFFF', ...)` returns `1`. The staged parser now preserves that behavior even in the validator's checked build.
- The source enum and `RC_PLAYOBJECT = 0` agree with the staged attribute order and race gate. All 25 extended ability entries are covered in the focused validation.

## Host integration boundary

The staged unit exposes `ICombatPowerTarget`, `ICombatPowerPlayer`, `ICombatPowerIniStore`, and `CombatPowerRuntime` so a host can supply actor state and persistence. The staged M2Engine actor classes do not currently implement these interfaces, expose the Delphi `m_nCombatPower` field, or call `CombatPowerRuntime.Recalculate`. The settings form similarly depends on `ICombatPowerSettingsBackend`. Therefore, the formula and in-memory config behavior can be validated here, while connecting live actor fields, configuration flags, persistence, recalculation call sites, and settings UI remains a host integration task. No real DB, game service, native plugin, BASS, or ProjectAudit was used.

## Release validation

Run the focused deterministic validator with:

```powershell
dotnet run --project validation/wave37/007/CombatPowerUtilsParity.Check.csproj --configuration Release -p:NuGetAudit=false
```

The validator compiles the staged source with checked arithmetic and warnings as errors. It uses fake targets and an in-memory INI store to exercise disabled-state reset, attribute ordering, supported player and custom-list contributions, race gating, the Delphi integer overflow edge, source declaration/caller anchors, and config load/save.

Related Release checks also pass:

```powershell
dotnet run --project validation/wave33/024/CombatPowerParity.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave9/085/Wave9_085.Check.csproj --configuration Release -p:NuGetAudit=false
```

The Delphi source and declaration files were read-only. Temporary local Win32 Delphi probes used to confirm arithmetic and signed-hex parsing were kept outside the repository.
