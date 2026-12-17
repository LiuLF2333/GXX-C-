# Wave 39 / 036 - ObjHero Parity Check

## Scope

This standalone validator checks the deterministic hero behavior slice in:

- `staged/M2Engine/ObjHero.cs`
- `validation/wave39/036/Program.cs`
- `validation/wave39/036/ObjHeroParity.Check.csproj`

The project has no reference to the main port project. It compiles `ObjHero.cs` and
`Program.cs` directly, using `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` and
`<Nullable>enable</Nullable>` in Release configuration. Delphi sources are copied beside
the test executable and read as text for source-anchor assertions; the validator does not
need a Delphi compiler at test time.

## Delphi References

The implementation and expected boundary behavior are anchored to:

| Area | Delphi source |
| --- | --- |
| Master range, last-hitter range, Run target invalidation | `M2Engine/ObjHero.pas:2435-2460`, `2842-2869` |
| Run ordering, master timeout, extension timers, hints, map transfer | `M2Engine/ObjHero.pas:2462-2672` |
| `tick_diff`, hero defaults, status defaults | `M2Engine/M2Share.pas:32953-32959`, `4661-4669`, `5295`, `5328`, `5335` |
| Logout, MakeGhost, rule-22 drops, RestHero | `M2Engine/ObjHero.pas:7216-7419` |
| Base MakeGhost target/tick/disappear/plugin sequence | `M2Engine/ObjBase.pas:33697-33706` |
| Die immediate state and dead-hero cleanup | `M2Engine/ObjHero.pas:8275-8290`, `M2Engine/ObjBase.pas:21286-21288` |
| Hero ghost free-list timestamps and strict delay | `M2Engine/UsrEngn.pas:990-997`, `7117-7125` |
| Hero recall gates and main/deputy branches | `M2Engine/ObjPlayer.pas:34504-34621` |
| Target movement wrappers and HeroAutoMove | `M2Engine/ObjHero.pas:8905-9034` |
| Warrior cooldown and post-run attack catch-up | `M2Engine/ObjHero.pas:9702-9778` in `HeroWarrAttackTarget` |
| GetAttackIntervalTime | `M2Engine/ObjHero.pas:13504-13539` |
| HeroGotoNext and GotoNextOne | `M2Engine/ObjHero.pas:13562-13574`, `14559-14644` |
| RunTo, WalkTo, and GetMoveTime | `M2Engine/ObjHero.pas:14060-14172`, `14646-14662` |
| Player/hero race constants 0 and 1 | `Common/Grobal2.pas:190-191` |

During implementation, a temporary probe compiled with Delphi 37.0 confirmed the exact
mixed signed/unsigned promotions used by the Win32 compiler:

- `GetAttackIntervalTime(True) * 2` is evaluated and wrapped as 32-bit `LongWord`.
- Adding signed `GetMoveTime` then widens the sum to signed 64-bit `Int64`.
- Direct `MyGetTickCount - m_dwMoveTimeTick` remains a wrapped 32-bit `LongWord` before
  being compared with that 64-bit threshold.
- Assigning `GetMoveTime` to a `LongWord` local in RunTo/WalkTo and to an `Integer` local
  in GotoNextOne gives different results for bit patterns above `Int32.MaxValue`.

The probe was removed; these cases are permanently encoded as C# assertions in `Program.cs`.

## Covered Parity Slices

- Tick and integer arithmetic: unchecked `LongWord` subtraction, exact `tick_diff`
  across wrap, 32-bit `abs(Int32.MinValue)`, and range-check subtraction boundaries.
- Attack and move timing: `GetMoveTime` wide subtraction then clamp, per-assignment
  `LongWord` truncation in `GetAttackIntervalTime`, 90 percent banker's rounding, the
  signed versus unsigned RunTo/WalkTo and GotoNextOne paths, and the widened attack
  catch-up threshold including negative and above-`High(LongWord)` results.
- Lifecycle: idempotent LogOut, loyalty deduction, `CanSend` hint gating, direct logout
  messages, rule-22 equipment/bag drops and removal order, owner hero/recall-tick updates,
  ghost target fields and cleanup callback order, and preservation of the unreachable NPC
  logout branch after MakeGhost clears the master.
- Timeout and death cleanup: master missing/dead/ghost timeout with `>=`, terminal state
  stop, Die immediate fields, dead cleanup with strict `> 3000`, free-list insertion and
  strict `> 300000`, all with direct unsigned elapsed checks across wrap.
- Recall: password/change-mode/offline/wait/no-recall-map/master-death gates, click
  throttle at `500`, strict main/deputy cooldowns, fixed and non-fixed branches, stored
  hero fallthrough, and the original non-fixed deputy reuse of `RecallHeroTick`.
- Movement: pushed-lock `tick_diff >= 1000` and same-call exit, target wrappers using
  `>` versus `>=`, DuanJin/cobweb fallback preserving false, HeroAutoMove selection,
  GotoNextOne early true paths and attack-count reset, and HeroGotoNext final-step clear.
- Run preamble and status: map reset, force-peace/anger strictness, low HP/MP hints,
  cross-map transfer with back-position and eight-direction fallback, NoMoveOnSleep,
  blocked-movement gates, and next-Run reset after SpaceMove changes maps.
- RestHero: mode cycling, pre-scan `SlaveRelax` assignment quirk, allowed-mode skipping,
  slave target clearing only in modes 1 and 2, and message emission.
- Locked target retention: ghost/dead, player/hero safe zone, owned minion safe zone,
  map identity, 20-tile boundary, and wrapped 32-bit coordinate differences.

## Fake Dependencies

`FakeMap` supplies deterministic walkability and direction stepping with per-test
overrides. `FakeHost` implements both `IHeroLifecycleHost` and `IHeroMovementHost`,
records ordered callbacks, controls drop/load/movement results, and emulates SpaceMove
updating the hero's map and position. `ConditionWorld` stubs the magic-condition count
queries. No live map, socket, database, inventory, NPC, or scheduler is used.

## Run

From the repository root:

```powershell
dotnet run --project validation/wave39/036/ObjHeroParity.Check.csproj -c Release -p:NuGetAudit=false
```

The process exits nonzero if any group fails. A passing run prints `PASS` for all 12
groups followed by `Wave39/036 ObjHero parity checks passed.`

## Remaining Risks

- This is a deterministic policy slice, not a complete `THeroObject` actor. Full spell
  selection, combat damage, group attacks, wizard/taoist attack branches, station-tick
  chasing bypass, movement pathfinding internals, networking, persistence, and inventory
  storage remain in the runtime.
- `HeroAttackGatePolicy` models the inherited cooldown check and the warrior post-run
  catch-up gates. The 600 ms recent-station bypass in `HeroWarrAttackTarget`, which sets
  `IsChasingTarget`, is not part of this policy.
- `Die` models the immediate dead flag, death tick, and recovery accumulator reset. The
  remainder of `THeroObject.Die`, including deaths drops, penalties, guild/castle logic,
  and loyalty changes, is not ported here.
- `AdvanceRunPreamble` stops at the movement gates. Same-map FollowMaster behavior, item
  pickup, auto-shield, group-spell setup, and later HeroThink/HeroAttackTarget flow are
  outside this slice. SpaceMove is assumed synchronous, matching the fake host contract.
- Configuration fields here are normalized milliseconds, counts, booleans, and integral
  timing values. Pathological negative or overflowing raw `M2Share` configuration values
  outside those field contracts are not modeled.
- Host adapters must preserve the documented callback order and implement actual item
  drop, messages, map transfer, disappearance, plugin hook, and movement side effects.
