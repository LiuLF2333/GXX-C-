# Wave 38 / 006 - M2Engine `GameEvent` release parity audit

Compared `M2Engine/GameEvent.pas` with `staged/M2Engine/GameEvent.cs`, using
`M2Server.cfg` (`-$B-` short-circuit boolean evaluation, `-$Q-` overflow checks
off, `-$R-` range checks off), `Common/Grobal2.pas` ability layout, and the
adjacent `TGameObject`, `TBaseObject`, and `TAdditionalDamage` declarations.
Production `staged/M2Engine/GameEvent.cs` was updated to align the timer and
steal paths with Delphi.

The isolated Release check compiles the staged `GameEvent.cs` directly and
exercises constructors and constants, base event expiry and cleanup, stone-mine
and pile events, map effects, custom effect damage and additional-effect
ordering, custom magic, map magic filters and messages, and `TEventManager`
cadence and cleanup, including null entries returned by map collections.

## Production parity fixes covered

- `TFireBurnEvent` shadows the base run tick with a derived field, matching
  Delphi's zero-initialized derived `m_dwRunTick`.
- Raw DWORD subtraction uses `Elapsed` in the base event, safe event, fire
  event, both custom effect timers, map magic, and closed-event cleanup,
  including rollover boundaries.
- `TickDiff` retains the event-manager cadence and stone-mine age checks where
  Delphi calls `M2Share.tick_diff`'s one-less rollover formula.
- `FShowTime * 1000`, `FAttackInterval * 1000`, and `FAttackTime * 1000` wrap
  in signed 32-bit arithmetic and widen to `Int64` for comparison, so negative
  or overflowed thresholds are due immediately as in Delphi.
- HP and MP steals use a binary80 model for Delphi's separate Win32 `Extended`
  division and multiplication steps followed by nearest-even `Round`. The
  helper returns `7655` for `810 / 100 * 945`, and the full HP/MP branch
  transfers `7655` rather than the exact-decimal result `7654`.
- The rounded steal is narrowed without saturation to Delphi's `Integer`
  locals. For damage `2147483642` and time `65535`, the rounded value
  `1407353404785` becomes `-1395868303`, so both positive-only restore checks
  are skipped and the target's `LongWord` MP is unchanged.
- Positive narrowed steals compare against `LongWord`-backed target MP. A
  target MP above `Int32.MaxValue` therefore subtracts the positive steal
  instead of being mistaken for negative; a target MP smaller than the steal is
  capped to the remaining MP.
- Non-positive custom-effect and custom-magic attack intervals floor to one
  second, with the strict `> 1000` tick boundary covered for both classes.
- `UnForeverFrozenRate` is stored as `uint`, so `Random(100)` widens through
  signed 64-bit like Delphi's mixed signed/`LongWord` comparison.

The null-safe owner checks remain a deliberate safety difference from Delphi's
nil-dereference edge. `IGameEventRuntime.GetFireWallDamage` is a host adapter
contract; the default implementation throws `NotSupportedException` rather
than supplying a gameplay damage formula.

The executable check compiles `GameEvent.cs` against isolated fake actors. The
adjacent `TGameObject`, `TBaseObject`, and `TAdditionalDamage` declarations were
reviewed manually; they are not compiled or executed by this validator. It
does not exhaustively cover `TIcePeakEvent`, non-fire cross-map cleanup, or all
additional-effect callbacks.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave38/006/GameEventWave38_006.Check.csproj --configuration Release -p:NuGetAudit=false
```
