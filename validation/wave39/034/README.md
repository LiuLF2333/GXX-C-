# Wave 39 / 034 - ObjBase lifecycle, owner, state, and event-order parity

This task compared `M2Engine/ObjBase.pas` with `staged/M2Engine/ObjBase.cs` and
the derived `staged/M2Engine/TSmartObject.cs` contract. Source anchors also use
`Common/Grobal2.pas`, `M2Engine/M2Definition.pas`, and `M2Engine/M2Server.cfg`.
The Delphi project configuration contains `-$Q-`, `-$R-`, and `-$B-`:
overflow/range checks are disabled, so several legacy operations intentionally
wrap or narrow instead of throwing.

Only `staged/M2Engine/ObjBase.cs` was changed in production code. The independent
validator lives entirely under `validation/wave39/034/`.

## Concrete parity fixes

- **Race identifiers match `Grobal2.pas:190-198`.** The previous
  `RaceMonster = 2` and `RacePlayerMonster = 3` were not the Delphi constants.
  `ObjBase.cs:25-30` now defines `RacePlayer = 0`, `RaceHero = 1`,
  `RaceAnimal = 50`, `RaceMonster = 80`, and `RacePlayerMonster = 150`, and
  exports `MaximumStatusAttributes = 18`. `RaceMonster` and `RacePlayerMonster`
  also feed the smart-combat race predicate in `GetAttackPower`.

- **Status arrays can no longer be under-allocated, and writes preserve Delphi
  Word narrowing.** Delphi `TStatusTime` is an 18-element `Word` array
  (`Grobal2.pas:36,4118`). `TBaseObject` construction now rejects any
  `statusCount < 18` (`ObjBase.cs:107-115`), and `MakePoison` rejects types
  outside `0..17` (`ObjBase.cs:310-313`). `MakePoison` / `MakeFrozen`
  (`ObjBase.cs:317-335`) compare the non-negative `Integer` duration with the
  existing value first, then assign `unchecked((ushort)timeSeconds)`.
  This matters for cases such as an existing 30-second status overwritten by
  `65536`: Delphi compares `30 < 65536`, then stores Word `0`, rather than
  comparing against a prematurely narrowed zero. The status-change callback
  receives the original non-negative Integer time. Negative status indexes now
  return zero/false without relying on a checked `(uint)` cast
  (`ObjBase.cs:307-312`).

- **Owner target pre-filtering moved to the base class.** Delphi
  `ObjBase.pas:35485-35498` rejects null/self targets, the resolved root
  `Master`, and a player target when `m_nSlaveAttackHumPowerRate = 0` and an
  owner exists, all before `IsAttackTarget`. `ObjBase.cs:412-419` now performs
  those guards before invoking `IObjectRuntime.IsProperTarget`. A nested summon
  still compares the target against the root `Master` (matching
  `GetMaster`, `ObjBase.pas:27033-27047`), not an intermediate direct owner.
  `TSmartObject.IsProperTarget` inherits the same guards.

- **Transparent hiding is cancelled for the correct races.** Delphi
  `WalkTo` only consults `TSmartObject.m_nHideModeEx` for
  `RC_PLAYOBJECT`/`RC_HEROOBJECT` (`ObjBase.pas:13654-13665`); other races
  cancel transparency even when the managed extended-hide flag is set.
  `ObjBase.cs:452-460` now uses that exact race condition. Ordinary players and
  heroes still cancel hidden state, active extended-hide players/heroes retain
  it, and all other races cancel it after a successful walk.

- **`GetNextDamage` now matches unchecked negative overflow.**
  Delphi `ObjBase.pas:2926-2936` caps `I64 >= High(Integer)` at `High(Integer)`,
  assigns all smaller `Int64` values to `Integer` with range checks disabled,
  and always resets the rate to 100. `ObjBase.cs:380-386` now caps only the
  upper bound and uses `unchecked((int)result)` for lower overflow instead of
  clamping to `Int32.MinValue`. Examples locked by the validator include
  `GetNextDamage(int.MaxValue)` with rate `-1000` -> `10` and
  `GetNextDamage(int.MinValue)` with rate `200` -> `0`.

- **Distance and luck arithmetic is explicitly wrapping.** Delphi
  `CanMove` (`ObjBase.pas:11795-11817`) and lucky-power paths
  (`ObjBase.pas:2965,3029`) compile with overflow/range checks off.
  `ObjBase.cs:136,160,184-187,276-284` now uses explicit `unchecked`
  subtraction/negation and an unchecked `Abs`. This prevents exceptions at
  `Int32.MinValue` and preserves Delphi's `Abs(Low(Integer)) = Low(Integer)`
  behavior. The validator compiles with `CheckForOverflowUnderflow=true` so
  missing explicit wrapping is caught.

- **Verified event ordering and rollback behavior.** No speculative rewrites
  were made where the managed subset already matched:
  `MakePoison` / `MakeFrozen` calculate character status after storing the
  duration and tick, emit `OnStatusChanged` only when the status value actually
  changes, and emit poison callbacks in the same order as
  `ObjBase.pas:40235-40298,40306-40341`. `WalkTo` keeps direction mutation
  before bounds/safe-tile checks, rolls failed walk packets back through
  `RemoveFromMap(new)` -> restore coordinates -> `AddToMap(old)`, and emits
  `OnSuccessfulWalk` after transparent-hide cleanup (`ObjBase.cs:429-462`).
  `Initialize` preserves the Delphi subset order: set `AddToMapFailed`, attempt
  `CanWalk` then `TryAddToMap`, recalculate status, and call `AddBodyLuck(0)`
  (`ObjBase.cs:403-410`, `ObjBase.pas:32898-32902`).

## Validator

`validation/wave39/034/ObjBaseWave39_034.Check.csproj` is an independent
`net10.0` Release executable with:

- `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`
- `<CheckForOverflowUnderflow>true</CheckForOverflowUnderflow>`
- real `ObjBase.cs`, `TSmartObject.cs`, and the existing
  `RecoveredSlices/BaseObjectLegacyState.cs` projection compiled in;
- copied Delphi references (`ObjBase.pas`, `Grobal2.pas`, `M2Server.cfg`) for
  source anchors.

`Program.cs` uses only fake hosts (`RecordingRuntime`, `FakeSmartCombat`) and a
minimal `TPlayObject` compile stub for the `BaseObjectLegacyState` ghost
property. No map, socket, UI, or real game runtime is instantiated. Coverage
includes:

- Delphi/config anchors for race constants, 18 Word status entries, owner
  guards, `GetNextDamage`, `MakePosion`/`MakeFrozen`, `WalkTo`, `Initialize`,
  `CanMove`, and lucky-power overflow paths;
- constructor/runtime null and capacity failures, required minimum capacity,
  status index bounds, negative/overflow status queries;
- front/back coordinate boundaries, both `CanMove` overloads, walk/run routing,
  `Int32.MinValue` distance wrapping, and lucky-power overflow paths;
- green/red poison ordering, resist gating, status-change suppression,
  `keepLonger`, tick refresh, Word narrowing (`65536 -> 0`, `70000 -> 4464`),
  and frozen/CanMove gates;
- root vs intermediate `Master`, null/self/root rejection, zero slave human-rate
  rejection, host call short-circuiting, host-result pass-through, and
  `TSmartObject` inheritance;
- all 10 race x extended-hide combinations for successful `WalkTo`, failed walk
  packet rollback ordering, direction retention, border/safe-tile/MoveTo
  failures, and DingShen/HolySeize early exits;
- `Initialize` success and failure callback order, `Walk`/`Run`/pickup host
  forwarding, `Ask`, and `TSmartObject.OnSpaceMove` path cleanup.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/034/ObjBaseWave39_034.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Verified Release output:

```text
Wave 39/034 ObjBase lifecycle/state checks passed (source anchors, Race/status constants, Owner guards, Word status storage, walk rollback/hide matrix, Initialize order, overflow boundaries, TSmartObject derivation).
```

## Remaining gaps and precise follow-ups

- **Base-object lifecycle and cleanup are not fully represented.**
  `TBaseObject` does not inherit a `TGameObject`/owned-resource base and has no
  `IDisposable`, `ClearObject`, `MakeGhost`, or disappearance cleanup path.
  Delphi declares these at `ObjBase.pas:94,759-775,31537,33697` and owns
  `m_MsgList`, `m_VisibleActors`, `m_VisibleHumanList`, `m_VisibleItems`, and
  `m_ItemList` (`ObjBase.pas:308-323`) that must be released with ghosting.
  `m_boGhost`/`m_boDeath` exist only as projections in
  `RecoveredSlices/BaseObjectLegacyState.cs`, not in `ObjBase.cs`. **Follow-up:**
  introduce a shared object-platform lifetime base and explicit
  owner/target/visibility/message-list cleanup contract; validate
  dispose-after-ghost and once-only cleanup in a separate task.

- **Message dispatch and delayed/ref messages are not wired.**
  `SendMsg`, `SendDelayMsg`, `SendRefMsg`, `SendUpdateMsg`,
  `SendUpdateMsgA`, `SendUpdateBaseObject`, and `SendUpdateDelayMsg`
  (`ObjBase.pas:30339,30402,30460,30495,30566,30608,30980`) have no `TBaseObject` surface here; only
  `IObjectRuntime` callbacks such as `OnStatusChanged` and
  `SendWalkMessage` exist. `ObjectMessageQueue` is an independent slice and is
  not connected to this class. **Follow-up:** define one runtime dispatcher
  seam that owns recipient resolution, broadcast fan-out, delay ticks, and
  ghost suppression, then assert callback ordering for status/walk/cleanup.

- **`Initialize` is only the intrinsic subset.**
  Delphi copies abilities (`AbilCopyToWAbil`, `ObjBase.pas:32886`), trims magic
  levels for players/heroes/play-monsters (`32888-32896`), and after map/body
  handling calls `LoadSayMsg` and optional `MonsterSayMsg` (`32903-32905`).
  None of those host/derived operations exist in `ObjBase.cs`. **Follow-up:**
  add explicit pre-initialize ability/skill and post-initialize say-message
  hooks to the host contract, with tests for race-specific magic trimming and
  nil/default say lists.

- **Status countdown and fixed Word backing remain partial.**
  `_statusSeconds` is still `int[]` with default capacity 64 (retained because
  `TSmartObject` outside this write scope also defaults to 64); this task
  enforces the Delphi 18-entry upper bound at `MakePoison` and narrows writes
  to Word. The full per-second countdown and status-power arrays
  (`ObjBase.pas:21903-21947`) remain unported. **Follow-up:** move the backing
  store and `TSmartObject` default to a single Delphi-shaped representation
  (18 Word durations plus LongWord ticks) when the derived constructors can be
  changed together, then add countdown/expiry callback tests.

- **Derived constructors still rely on the C# default race.**
  Delphi `TBaseObject.Create` initializes `m_btRaceServer := RC_ANIMAL`
  (`ObjBase.pas:11272`), while players/heroes/monsters override it in their own
  constructors. The managed `Race` property still defaults to `0` (player), and
  `TPlayObject` does not currently assign `Race` explicitly. Changing the base
  default now would misclassify existing players. **Follow-up:** set
  `Race = RacePlayer` / `RaceHero` / `RaceAnimal` / `RaceMonster` in each
  derived constructor, then align the base default to `RaceAnimal`.

- **The host seam drops `allowOccupied` for `CanRun(x, y, allowOccupied)`.**
  `ObjBase.cs:289-290` forwards to `IObjectRuntime.CanRun(obj, fromX, fromY,
  toX, toY)` (`ObjBase.cs:494`), whose signature has no `boFlag`. Delphi
  `CanRun(nX,nY,boFlag)` at `ObjBase.pas:12494` does receive it. **Follow-up:**
  add an optional/versioned host overload or capability interface rather than
  changing the existing interface and breaking legacy validators.

- **`RoundDelphi` uses .NET `double`, not Win32 x87 `Extended`.**
  `GetNextDamage` and lucky-power math use `double` + banker's rounding.
  The modeled integer bounds and unchecked narrowing match Delphi, but extreme
  products near a half-integer at magnitudes above 2^53 can round differently
  from Delphi 7's 80-bit intermediate. **Follow-up:** if exact large-value
  damage parity is needed, use an explicit checked rational/Int128 rounding
  model or an x87-compatible helper, with boundary cases derived from `dcc32`.

- **Master cycles are intentionally not defended.** `Master` walks the owner
  chain exactly like Delphi `GetMaster` (`ObjBase.pas:27033-27047`); a cyclic
  `m_Master` graph loops forever in both. **Follow-up:** enforce acyclic owner
  assignment in summon/charm creation and add graph diagnostics, rather than
  silently truncating resolution here.

- **Minor API/input differences remain for compatibility.** `TryGetBackPosition`
  uses `int step` where Delphi uses `Byte`; `GetFrontPosition` exposes an
  explicit-direction overload; `WalkTo` defensively rejects direction values
  above 7 whereas Delphi's `case` leaves the next coordinates at zero for an
  invalid enum. These are retained as safer public API boundaries and should
  be aligned only if a dedicated API-compatibility wave requires it.
