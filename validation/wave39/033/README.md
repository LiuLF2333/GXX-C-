# Wave 39 / 033 - ObjAxeMon AI, timing, and 32-bit parity

Compared `M2Engine/ObjAxeMon.pas` with `staged/M2Engine/ObjAxeMon.cs`, together
with the inherited helpers it calls in `M2Engine/ObjBase.pas` and
`M2Engine/M2Share.pas`. `M2Engine/M2Server.cfg` compiles with `-$Q-`, `-$R-`,
and `-$B-`, so overflow/range checks are disabled and boolean `and` is
short-circuiting.

Delphi 37.0 Win32 `dcc32` was used as an external probe (not kept in the
repository) for the mixed-type expressions. It confirmed that `Cardinal` versus
`Integer` comparisons widen both operands to `Int64` (compiler warning W1023),
but `Integer + Integer` still wraps at 32 bits before widening. It also
confirmed `Abs(Low(Integer)) = Low(Integer) < 0`, `Inc(High(Integer))` wraps,
and `tick_diff`'s wrap branch omits the usual `+1`.

## Concrete parity fixes

- **Unchecked 32-bit distance and range arithmetic.** `ObjAxeMon.pas` lines 135,
  156, 217, 240, and 242 subtract coordinates and call `Abs` with `-$Q-`/`-$R-`.
  The previous `Math.Abs`/checked subtraction could throw at
  `Int32.MinValue`, and the Manhattan sum could overflow. `ObjAxeMon.cs` now
  uses explicit unchecked subtraction, `AbsUnchecked`, `ManhattanUnchecked`,
  and `WithinUncheckedRange` (`staged/M2Engine/ObjAxeMon.cs:532-542`).

- **32-bit threshold wrap before Int64 widening.** `ObjAxeMon.pas` lines 131 and
  237 compare `tick_diff(...)` (Cardinal) against `Integer + Integer`. Delphi
  evaluates the sum as a wrapping 32-bit `Integer` first, then widens both
  operands for the comparison. The previous port widened before adding
  (`(long)nextHitTime + hitDelay`). `AttackTargetCore` and `Run` /
  `ShouldChooseBackPosition` now wrap the sum and sign-extend that result
  (`ObjAxeMon.cs:393-464`, `252-364`, `367-391`).
  `AxeMonsterBehavior.AttackTarget` no longer delegates to
  `staged/M2Engine/RecoveredSlices/Wave9_032_AxeAttackTickSamplingPolicy.cs`
  (outside this task's write scope), whose line 41 still has the old widened
  `(long)` sum and whose `AttackMax - 1` / `Inc` operations are not explicitly
  unchecked.

- **Search callback order and full target state.** `ObjAxeMon.pas` lines 211-215
  skip dead actors, call `IsProperTarget`, then apply the hide/CoolEye gate.
  Both `SearchTarget` and `Run` now follow that order. `Run` also models
  `SetTargetCreat` (`ObjBase.pas:35806-35823`): an unchanged target pointer is
  a no-op, dead/ghost candidates and a non-matching `m_sAttackTargetName` are
  rejected, and a changed target updates `m_TargetCret` plus samples the clock
  separately for `m_dwTargetFocusTick` and `m_dwSetTargetCretTick`
  (`ObjAxeMon.cs:466-494`). The name comparison mirrors Delphi `SameText` /
  Win32 `CompareText` ASCII-only folding. When a search finds nothing, `Run`
  retains the previous target, matching `ObjAxeMon.pas:231-234`.

- **Walk gating, unconditional delay reset, and back-position mutation.**
  `ObjAxeMon.pas` line 237 samples the walk clock on every guard-passing `Run`,
  even with a nil target. Lines 239-252 clear `m_nWalkDelay` immediately after
  the gate opens and target exists, before checking distance, so a target
  beyond four tiles still resets the delay. The `<=2` branch uses `Random(3)=0`;
  the larger `<=4` branch always calls `GetBackPosition`. Since
  `m_nTargetX/m_nTargetY` are `var` parameters and `TBaseObject.GetBackPosition`
  (`ObjBase.pas:2599-2655`) overwrites them from the monster's current position
  and facing direction, `Run` exposes and updates `RunState.TargetX/TargetY`.

- **Attack timing, volley wrap, and target coordinates.** `AttackTargetCore`
  preserves the source's 0/1/2/3 clock samples (nil/safe-zone exit, closed gate,
  open gate without focus slot, open gate with focus slot), wraps
  `m_nAttackMax - 1` and `Inc(m_nAttackCount)`, applies the 7-tile attack window
  before the environment comparison, and applies the 11-tile same-map
  `SetTargetXY` update (`TargetX/TargetY`) versus cross-map `DelTargetCreat`
  (which clears only `Target`). `FlyAxeAttack`'s `CanFly` call happens after the
  focus-tick sample and before `GetNextDirection`; `Direction` is mutated only
  when `CanFly` succeeds (`ObjAxeMon.cs:393-464`).

- **Host seam.** `IAxeMonsterMap` supplies `CanFly` and the var-parameter
  `GetBackPosition` contract; `IAxeMonsterHost` supplies `Map`, `ReadTick`,
  `IsProperTarget`, and `RunInherited` so callers can reproduce the exact
  clock/callback order without the full engine. Existing `SearchTarget`,
  `AttackTarget(state, uint/Func<uint>, ..., bool canFly)`,
  `ShouldChooseBackPosition`, `Profile`, `TickDiff`, and `GetNextDirection`
  signatures remain source-compatible (`ObjAxeMon.cs:142-366`, `500-530`).

- **Drop audit.** `ObjAxeMon.pas` contains no drop/rate logic or overrides; the
  validator asserts this against the copied Pascal source. Monster drops belong
  to inherited `TBaseObject.Die` (`ObjBase.pas:41987`, with
  `UserEngine.MonGetRandomItems` at line 42617 and `DropUseItems` /
  `DropGold` branches after line 42644), so they remain a host boundary here.

## Validator

`Program.cs` uses pure fake objects:

- `FakeMap` implements `CanFly` with call recording and `GetBackPosition`
  mirroring `TBaseObject.GetBackPosition`'s direction steps, map bounds, and
  nil-environment overwrite behavior.
- `FakeHost` scripts every `ReadTick` value, records `IsProperTarget` calls, and
  records the final `RunInherited` handoff.
- Fake targets are `Actor` records with explicit dead/hidden/safe-zone/ghost/
  environment/name properties.

Coverage includes source/config anchors, all three monster profiles,
`tick_diff` normal/wrap/no-`+1` edges, search guard and uint rollover, target
filter ordering, strict `< 9999`, a 2,401-case extreme Manhattan model, attack
nil/safe-zone exits, gate wrap matrix (60 combinations) and Int64 widening,
3-sample attack state transitions, volley exhaustion, `AttackMax` wrap, 7/11
tile boundary and `Int32.MinValue` cases, `SetTargetXY` / `DelTargetCreat`,
`CanFly`/direction ordering, `Run` guard and 5-sample search-to-walk callback
order, target retention, `SetTargetCreat` same-pointer/ghost/name behavior,
unconditional `WalkDelay` reset beyond four tiles, `<=2` random and `<=4`
unconditional back-position branches, `GetBackPosition` var mutation and nil
map behavior, legacy overload compatibility, and a 28,561-case
`GetNextDirection` model grid.

The project builds with `TreatWarningsAsErrors=true` and
`CheckForOverflowUnderflow=true` so any missing explicit `unchecked` block in
the port fails under a checked host build.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/033/ObjAxeMonParity.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Verified Release output:

```text
Wave 39/033 ObjAxeMon parity checks passed (source anchors, profiles, search, attack, Run, fake map/host contract, 32-bit boundaries, direction grid).
```

## Remaining boundaries

- `FlyAxeAttack`'s combat pipeline (`ObjAxeMon.pas:53-116`) is host-owned:
  damage roll, defense bypass, elemental/NG/suck absorption, `StruckDamage`,
  delayed messages, damage rebound, paralysis, and `RM_FLYAXE` broadcasting.
  This slice models only the `CanFly` gate, direction mutation, and launch
  action.

- The `inherited;` call at `ObjAxeMon.pas:256` enters `TMonster.Run` /
  `TAnimalObject.Run` / `TBaseObject.Run` (movement, station tick, attack
  invocation, pickup, and related locks). It is represented by
  `IAxeMonsterHost.RunInherited`. In particular, `bo558` only guards the
  `TDualAxeMonster.Run` prelude; the inherited runtime is not modeled and may
  call the overridden `AttackTarget` independently.

- Loot/rate behavior is not in `ObjAxeMon.pas`; it lives in inherited
  `TBaseObject.Die` / `MonGetRandomItems` / `DropUseItems` / `DropGold` and is
  not simulated.

- `m_VisibleActors.Lock` / `UnLock` (`ObjAxeMon.pas:202,228`) is not modeled;
  the caller passes a snapshot enumeration. A nil `VisibleActor.BaseObject`
  is skipped defensively even though Delphi only guards the outer visible
  object pointer.

- `SetTargetCreat`'s `Self <> m_TargetCret` guard and
  `m_DoTauntTarget := nil` side effect are not represented. Team/master
  filtering lives behind `IsProperTarget` in the host.

- Constructor defaults not carried in `Profile`/`RunState` (for example
  `m_dwSearchTick` from `ObjAxeMon.pas:177`, distinct from
  `m_dwSearchEnemyTick` used at line 199, plus inherited walk/attack timing
  fields) are initialized by the host. `m_sAttackTargetName` itself is a host
  field; `RunState.RequiredTargetName` models its value at `Run` time.

- `SearchState`, `AttackState`, and `RunState` remain separate immutable
  snapshots for compatibility with the existing validators. A host chaining
  `Run` into `AttackTarget` carries `Target`, `TargetFocusTick`, `Direction`,
  target coordinates, and timer fields between those snapshots.

- `Wave9_032_AxeAttackTickSamplingPolicy.cs` was left unchanged because it is
  outside this task's write scope. `AxeMonsterBehavior` no longer calls it;
  any external caller using that slice directly still sees its widened
  threshold sum.
