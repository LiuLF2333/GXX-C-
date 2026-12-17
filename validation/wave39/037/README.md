# Wave 39 / 037 - ObjMon base state, host order, and tick parity

Compared `staged/M2Engine/ObjMon.cs` with:

- `M2Engine/ObjMon.pas`: `TMonster` declaration/constructor (9-23, 788-799),
  `Think` (845-886), `AttackTarget` (888-932), and the base `Run` gate
  (1121-1379).
- `M2Engine/ObjBase.pas`: `Master`/`GetMaster` (806, 27033-27048), base
  defaults (11431-11434, 11573), `TAnimalObject.Create` timing seeds
  (14475-14479), and `TAnimalObject.DelTargetCreat` (39954-39959).
- `M2Engine/M2Share.pas` `tick_diff` (32953-32959),
  `M2Engine/M2Definition.pas` `POISON_STONE` (13), and
  `M2Engine/M2Server.cfg` overflow/range switches (17-18).

## Proven deviations fixed

1. **Attack cooldown used the wrong signedness.**
   `ObjMon.pas` compares `tick_diff(...)` (a `Cardinal`) with the `Integer`
   sum `m_nNextHitTime + m_nHitDelay`. A Delphi Win32 compile of that expression
   widens both operands to signed 64-bit (compiler W1023); it does not compare as
   unsigned 32-bit. The server is built with `-$Q-`/`-$R-`, so the 32-bit sum
   wraps before widening. `m_nHitDelay` intentionally starts as
   `-Random(3000)`; the old `unchecked((uint)(next + delay))` made an initial
   negative delay a roughly 49-day cooldown and also misread overflowed sums.
   `ObjMonRules.HasAttackCooldownElapsed` now computes the wrapped signed 32-bit
   threshold and compares it after widening elapsed time to `long`.

2. **`m_Master` and the `Master` property were conflated.**
   Delphi's `Think` checks whether direct `m_Master` exists, but reads
   `Master.m_btRaceServer` through the root-owner `GetMaster` chain. A nested pet
   whose direct master is a monster and whose root master is a player must take
   the NPC-overlap branch. `MonsterTargetState` now has `DirectMaster` plus a
   root-resolving `Master` property, and `Think` uses the same split.

3. **`DelTargetCreat` did not reset target destination coordinates.**
   `TAnimalObject.DelTargetCreat` clears the target and then sets
   `m_nTargetX`/`m_nTargetY` to `-1`. `ClearTarget` on the host now clears the
   reference, and the rules layer applies that coordinate reset in `Think` and
   both `AttackTarget` clear paths.

4. **Base scalar defaults and poison constants drifted.**
   The state now defaults to `TMonster.Create`'s race `80`,
   `TBaseObject.Create`'s next-hit time `2000`, and
   `m_nSlaveAttackHumPowerRate = 100`. Previously these were `0`, `0`, and `0`;
   the last one made every pet without an explicit override reject player
   targets. Appearance `622` now always poisons with fixed `POISON_STONE = 5`
   and `Random(3) + 2` seconds instead of reading a host-overridable poison id.
   The existing interface property remains for source compatibility.

## Retained source behavior

- `Think` uses direct wrapping `Cardinal` subtraction with strict `> 3000`,
  reads the host clock again before storing `ThinkTick`, detects generic object
  overlap or the safe-zone player-pet NPC overlap, validates the target every
  think interval, and attempts one `Random(8)` walk while duplicate-tile mode
  is set. Movement is judged only by coordinate change: the `WalkTo` return
  value is ignored, matching Delphi.
- `AttackTarget` rejects nil/dead/ghost targets without clearing them, applies
  the zero-power slave player filter, delegates attack direction, repositions
  to same-map targets, and clears targets on another map.
- Attack cooldown remains strict `>`. When it expires, the host clock is read
  three separate times (condition, `HitTick`, `TargetFocusTick`), followed by
  `Attack`, `BreakHolySeizeMode`, `Random(10)`, `Random(3)`, and poison in that
  exact order.
- `Elapsed` remains ordinary modulo-2^32 subtraction for `Think`.
  `TickDiff` preserves `High(Cardinal) - start + end`, including the
  one-millisecond rollover shortfall and `tick_diff(MaxValue, 0) = 0`.

## Validator

`Program.cs` compiles the staged production file directly and verifies source
anchors from the copied Delphi files before running behavioral checks. A fake
map holds per-tile object/NPC counts and map identity; a fake host records every
clock read, random bound/result, map query, target clear/reposition, movement,
attack, seize break, and poison call. Queued clocks prove the independent tick
reads, and queued random values fail if any unexpected draw occurs.

Coverage includes default properties, nested root-master resolution, safe-zone
object versus NPC overlap, strict think boundaries and rollover, duplicate-mode
retention/retry/clear, dead and live target validation, target-destination
reset, nil/dead/ghost attack targets, slave-rate filtering, same/different-map
movement decisions, strict cooldown equality, negative initial delay, 32-bit
sum overflow, signed 64-bit widening, three-read tick ordering, stone poison
ordering/short-circuiting, and both timing wrap formulas.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/037/ObjMonBaseParity.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

## Remaining boundaries

This is still the narrow `TMonster.Think` / `AttackTarget` slice rather than a
full `TMonster` implementation. `Run` (map guardian/mirror transfer, pet pickup,
slave-relax return, mission movement, run-away timing, station-tick attack gate,
custom-monster ranges), `Operate`, `MakeClone`, and destructor behavior are not
implemented here. In particular, `Run`'s dead/ghost/fixed-hide/stone/`CanMove`
gate and its target-following/wandering decisions remain outside this file. Inherited
damage, target search, full death handling, and map collision also remain in
the `ObjBase`/host layer.

`MonsterTargetState` is explicit state, not a full constructor. Its scalar
defaults match the source fields covered here, but the inherited constructor's
many host clock reads, `RunTick`/`SearchTime` random draws, and negative initial
`HitDelay`/`WalkDelay` seeds must be supplied by the object factory that owns
the full actor lifecycle.
