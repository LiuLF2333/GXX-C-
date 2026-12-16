# Castle lifecycle and date parity checks

This focused Release check links `staged/M2Engine/Castle.cs` directly and exercises
the managed castle lifecycle against `M2Engine/Castle.pas`, including ownership
hooks, wall repair, attacker dates, war scheduling, and daily income rollover.

## Date behavior covered

- `GetWarDate` and `GetAttackWarList` mirror Delphi `DecodeDate` plus
  `Format('%d')`/integer conversion: date components are not zero-padded.
- `AddAttacker(Guild, DateTime)` preserves the supplied `DateTime`, matching the
  Delphi `AttackDate: TDate` overload instead of silently applying `.Date`.
- The integer day overload mirrors `M2Share.AddDateTimeOfDay`: positive offsets
  apply `Dec(nDay)` and return midnight, while non-positive offsets return the
  original `Now` including its time. It also follows the source non-leap
  `MonthDays[False]` table and the year-99 rollover to 2000.
- Calendar-day comparisons drive income reset and scheduled-war selection.

## Host boundaries

`Castle.cs` does not parse or serialize `SabukW.txt` or `AttackSabukWall.txt`.
The Delphi INI date reader (`ReadDateTime` and the slash-to-dash
`StrToDateTime` fallback), map-list parsing, attacker-file parsing with
`DateToStr`/`StrToDate`, malformed-date fallback to `Now`, and persistence
formatting remain host-owned. `ICastleRepository` accepts typed `DateTime`
values and a typed attacker list, and `Save` passes those values through
unchanged.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/m2engine_slices/castle/CastleLifecycle.Check.csproj --configuration Release -p:NuGetAudit=false
```
