# Wave 39 / 043 - PlayObject combat delegation and ObjDummy target guard parity

Compared `staged/M2Engine/PlayObjectCombatDelegation.cs` and `staged/M2Engine/ObjDummy.cs` with the inherited combat entry points in `M2Engine/ObjBase.pas`, the `TPlayObject` declaration in `M2Engine/ObjPlayer.pas`, and the dummy combat paths in `M2Engine/ObjDummy.pas`.

## Production changes

`PlayObjectCombatDelegation.cs`:

- Delphi declares `TSmartObject.ActThink(wMagicID: Word)` and `TSmartObject.StartAttack(wMagIdx: Word)`. `TDummyObject.Run` stores `SelectMagic()` in `Integer nSelectMagic` and passes it directly, including `-1`. With Delphi's default unchecked range conversion, the method body receives the low 16 bits (`-1` becomes `65535`, `65536` becomes `0`).
- The two public wrappers apply `unchecked((ushort)magicId)` before calling `IPlayCombatRuntime`. `SelectMagic()` still returns the full Delphi `Integer`; `GetMagicCD` and `AllowUseMagic` already take `ushort`.
- Callbacks are synchronous and receive the original actor. `Allow66HitSkill` forwards `null` for Delphi `nil`. A missing binding throws `InvalidOperationException`, while null bindings throw `ArgumentNullException`. Host exceptions propagate once without retry; source-owned reporting stays inside the bound `ActThink` / `StartAttack` implementation.

`ObjDummy.cs`:

- `TryAttackTarget` now preserves Delphi's second `m_TargetCret <> nil` check immediately before `StartAttack` at the shared warrior/mage/taoist exit (`staged/M2Engine/ObjDummy.cs:593-599`). Delphi has the corresponding guard in all three job branches: warrior `ObjDummy.pas:858`, wizard `ObjDummy.pas:958`, and taoist `ObjDummy.pas:1022`.
- `m_dwHitTick = Runtime.TickCount` remains before all job callbacks (`ObjDummy.cs:555`, matching `ObjDummy.pas:830`, `876`, and `976`). If `ActThink` clears the target and returns false, the attack cooldown tick is still consumed, exactly as in Delphi, but `StartAttack` is skipped.
- `m_SkillUseTick[selectMagic]` is still assigned only after `StartAttack` returns true and remains bounds-checked (`ObjDummy.cs:595-599`, matching `ObjDummy.pas:858-864`, `958-964`, and `1022-1028`). A false `StartAttack` result leaves the skill tick untouched.
- `TryHeroJointAttack` runs at the same positions as before: before `ActThink` for warriors and after `ActThink`/optional movement for mages and taoists. The shared pre-`StartAttack` guard also protects against a target cleared by that callback.

## Validator coverage

The independent Release validator compiles the real `staged/M2Engine/ObjDummy.cs` and `staged/M2Engine/PlayObjectCombatDelegation.cs`, together with the staged dummy configuration, state, map, movement, and pickup slices they reference. `ValidatorStubs.cs` supplies only the minimal base object, map-scene, item/event, and runtime host surfaces needed to execute `TryAttackTarget` without the full server. A fake `IPlayCombatRuntime` records every callback and can mutate the dummy target during `ActThink`.

Source anchors:

- Verifies all three Delphi target guards and pins the C# guard to the single shared exit.
- Verifies the three Delphi `m_dwHitTick` commits and three guarded `m_SkillUseTick` updates against the corresponding C# anchors.
- Verifies C# source order: attack tick commit, `ActThink`, nil-target guard, post-`StartAttack` skill tick update.
- Retains the existing Delphi declaration, Word conversion, inheritance, Tick/avoidance, and exception-ownership anchors.

Behavior regressions for `JOB_WARR`, `JOB_WIZARD`, and `JOB_TAOS`:

- `ActThink` returns false and clears `m_TargetCret`: `StartAttack` is never called, the flow returns `Continue`, `m_dwHitTick` was already committed before `ActThink`, and `m_SkillUseTick` stays at its sentinel.
- Callback order is checked for all jobs: `TryHeroJointAttack -> ActThink` for warriors, `ActThink -> TryHeroJointAttack` for mages/taoists, and no trailing `StartAttack` when the target is nil.
- Retained target with `StartAttack` true: `StartAttack` is called once after the expected callbacks, observes the committed attack tick and pre-update skill tick, and the skill tick becomes `Runtime.TickCount` only after it returns true.
- Retained target with `StartAttack` false: `StartAttack` is called once, `m_dwHitTick` stays committed, and `m_SkillUseTick` is unchanged.
- Cooldown gate: all callbacks and Tick writes are skipped while elapsed time is within the attack interval; equality is still gated and one tick past the interval dispatches.
- Magic boundaries: `-1` preserves the warrior callback sequence and narrows to `65535` at `StartAttack`; `300` writes the final valid skill-tick slot; `301` still calls `StartAttack` but performs no skill-tick write.
- Replacing the target with another non-null object during `ActThink` still reaches `StartAttack`.
- An exception escaping `ActThink` leaves the pre-callback attack tick committed, skips `StartAttack`, preserves the skill tick, and propagates once.

The existing delegation checks still cover every `IPlayCombatRuntime` method, return types, exact payloads, optional `ShowLowMPHit`, nil/non-null `Allow66HitSkill`, integer-to-Word boundary vectors, unbound operations, null binding rejection, late binding, and host exception propagation.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/043/PlayObjectCombatDelegationParity.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

## Remaining boundaries

- The validator uses fake map/world/runtime objects and a fake combat host. It does not run the live map, magic manager, damage/hit resolution, hero state, combat database, or network layer.
- Spell selection and execution, damage, hit tests, target acquisition, cooldown storage, and full `TryHeroJointAttack` eligibility/movement remain host responsibilities.
- For mages and taoists, Delphi's movement block after `ActThink` itself reads `m_TargetCret` when the movement gate is active (`ObjDummy.pas:884-905` and `984-1001`). The nil-target regression keeps that gate closed (`Elapsed == 0`) to isolate the requested pre-`StartAttack` guard; this change intentionally adds only the guard Delphi has at `StartAttack` and does not invent a new guard in the movement block.
