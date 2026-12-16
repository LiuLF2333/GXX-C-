# Wave 32/016: ObjCustomMon source audit

Compared `M2Engine/ObjCustomMon.pas` with `staged/M2Engine/ObjCustomMon.cs`. No Delphi or production C# files were changed in this audit. The staged C# file has the same SHA-256 as the candidate snapshot used by the existing Wave 13 source checks, so those checks apply to the current file.

## Confirmed behavior

- The race-155 target override accepts race 108, or race 154 only when its image type is 156. It intentionally does not apply the base dead/ghost/owner checks inside this override. The `Run` caller separately rejects dead candidates in the stone/hide wake-up path.
- `AttackTarget` clears the target and exits for race 154, race 159 (`RC_BOX2`), or `NoAttack`, and returns without attacking during holy-seize mode.
- The configured attack-rate test preserves Delphi's inclusive boundary. Delphi accepts `Random(100) <= AttackRate`; C# skips only when `NextRandom(100) > Rate`.
- The checked attack path preserves the strict `adjacent target count > AttackTargetCount` threshold and banker rounding for `Round`-based power scaling.

## Remaining parity and integration limits

`CustomMonster` is a behavior slice behind host interfaces, not a complete `TCustomMonster` replacement. The Delphi `Run` method owns mission-point advancement, movement/wait timers, run-away handling, master-relax search behavior, and inherited dispatch. The C# `Run` delegates mission behavior and base behavior to `ICustomMonsterHost`, and does not reproduce all those source branches in this class. Correct runtime behavior therefore depends on a host adapter implementing them.

The Delphi attack path schedules persistent target/explosion effects through `TCustomEffectEvent` and sends client-configured attack/effect payloads. C# declares `SchedulePersistentEffect` on `ICustomMonsterHost`, but the current `AttackTarget` path does not call it and uses a reduced attack-animation callback. Those visual/persistent-effect behaviors remain unported in this slice. Friend selection and protection buffs likewise remain host responsibilities as documented in the C# interfaces.

## Verification

Both source-anchored Release validators passed on the current working tree:

- `dotnet run --project validation/wave13/manifest_061/Manifest061.Check.csproj -c Release --no-restore` — `Wave13 manifest task 061 checks passed.`
- `dotnet run --project validation/wave19/objcustommon/ObjCustomMonRace155.Check.csproj -c Release --no-restore` — `ObjCustomMon race-155 target policy checks passed.`

This audit confirms the listed branches and documents remaining source scope. It does not certify full combat, animation, mission movement, or application-host parity.
