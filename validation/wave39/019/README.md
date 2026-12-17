# Wave 39 / 019 - ItmUnit item calculation boundary parity

Compared `staged/M2Engine/ItmUnit.cs` with `M2Engine/ItmUnit.pas`,
`M2Engine/M2Share.pas`, `Common/Grobal2.pas`, and `M2Engine/M2Server.cfg`.
The M2Server project settings at `M2Server.cfg:17-18` disable overflow and range
checking (`-$Q-`, `-$R-`), which governs every narrowing and wrapping operation
reviewed here.

## Source findings and production fixes

- Packed record widths now match Delphi assignments. `TUserItem.Dura` and
  `DuraMax` are `Word` (`Grobal2.pas:3971-3972`), `btNewValue` is `Word`
  (`Grobal2.pas:3981`), and the `TStdItem` fields written or read by the
  projection (`StdMode`, `Shape`, `Weight`, `Looks`, `Color`) are
  `Byte`/`Word` (`Grobal2.pas:3583-3612`). `ItemUpgradeData.Durability`,
  `MaxDurability`, and the five fixed-width `StandardItemData` properties now
  store the narrowed value using explicit `unchecked` casts. `Source`,
  `Reserved`, stat fields, `Need`, and `NeedLevel` retain their Delphi
  `Integer`/`Byte` widths.
- All arithmetic that can wrap under `-$Q-` is explicitly unchecked. This
  covers `GetRandomRange` counts, `amount + 1`, durability `(count + 1) * scale`
  and stored-value additions, weapon hit-speed `(speed + 1) div 3`, mystery
  totals and multipliers, the `LongWord` capped additions in
  `GetItemAddValue`, MAC2 subtraction and negation, and the
  `Byte(btValue[7] - 1) < 10` source selector.
- `GetItemAddValue` keeps Delphi's exact `StdMode` groups and value-slot
  mapping. Stat additions emulate `V := LongWord(StdItem.Field) + btValue[n]`
  followed by `Min(V, High(Integer))`. MAC2 retains its zero, below-ten, and
  at-least-ten branches, including unchecked subtraction, `Abs(Int32.MinValue)`
  behavior, and the signed-int cap.
- `SystemItemUpgradeRandom.Next` now follows Delphi Win32 `Random(range)`:
  take one unsigned 32-bit sample, multiply by `UInt32(range)`, and return the
  high 32 bits. A zero range still consumes a sample and returns zero; negative
  ranges use their unsigned bit pattern instead of being collapsed to zero.
  Positive ranges remain in `[0, range)`. The implementation uses .NET random
  samples, not the Delphi `RandSeed` generator state.
- All public item-taking methods now throw `ArgumentNullException` for a null
  item before reading settings or calling random/host services. The constructor
  still rejects null settings and host, and `GetItemAddValue` rejects both its
  item and standard-item arguments.
- Weight, stacking, and price were checked against the Delphi unit and its
  callers. `ItmUnit.pas:1312-1316` delegates overlap weight to
  `CheckOverLapItem`/`OverLapItemWeight` (`M2Share.pas:11016-11032`) and effects
  to `SetItemEffect`. The managed port delegates those rules through
  `IItemUpgradeHost` and now narrows any returned weight to `TStdItem.Weight`'s
  `Byte` width. `ItmUnit.pas` performs no price calculation.
- `ItmUnit.pas` contains no string parsing, `Trim`, `StrToIntDef`, or
  string-to-enum conversion. `ItemNewAbil` bounds come from
  `M2Share.pas:2060-2064`; the private managed `MysteryKind` enum is internal
  dispatch only and has no external conversion.

## Validator coverage

`ItmUnitBoundaries.Check.csproj` compiles the production slice directly with
`CheckForOverflowUnderflow=true` and `TreatWarningsAsErrors=true`, and copies
`ItmUnit.pas`, `M2Share.pas`, `Grobal2.pas`, and `M2Server.cfg` for source
anchors. The validator checks:

- Compiler flags, packed field widths, `ItemNewAbil` bounds, overlap helpers,
  source-selector narrowing, capped addition, and callback ordering.
- `Byte`/`Word` truncation for negative, boundary, and overflow assignments,
  including dispatch through a Byte-narrowed `StdMode`.
- Every `StdMode` group and every unlisted representative, full slot mapping,
  `Need`/`NeedLevel` positivity guards, `Source` predicate, `Reserved` bit 0,
  `LongWord` addition wrap/cap, and MAC2 edge cases through `Int32.MinValue`,
  `Int32.MaxValue`, subtraction overflow, and the below-ten baseline.
- Overlap callback order, durability forwarding, `Byte` weight truncation,
  color precedence, timed-item `Need` values 100 through 104, and appearance
  overrides across zero/full `Word` values.
- Exact random-call order and count for weapon, fashion weapon, and all twelve
  armor/accessory upgrade methods; stat and durability caps; strict chance
  comparisons; negative maximum behavior; and zero-result speed preservation.
- `SystemItemUpgradeRandom` against the Delphi unsigned high-product formula
  for zero, positive, and negative ranges, including sample consumption
  alignment, deterministic seeds, and distribution sanity.
- `ItemNewAbilRandomUpgrade` for all 25 slots, single-select and loop modes,
  attack-damage flags at indices 1/7/8/10/22, short-circuit ordering, failed
  rolls, `AddRate` zero, out-of-range locations, `Word` narrowing at
  65535/65536, and negative maximums.
- `UnknowHelmet`, `UnknowRing`, and `UnknowNecklace` thresholds, priority
  branches, fallback formulas, zero preservation, `Random(30)`, durability
  changes, and cap at 65000.
- Null rejection for the constructor, `GetItemAddValue`, and every public
  item-upgrade method before either random or settings/host side effects.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/019/ItmUnitBoundaries.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected output:

```text
Wave 39 / 019 ItmUnit boundary checks passed.
```

## Remaining boundaries

- `StandardItemData` is a managed projection of the fields `ItmUnit` mutates.
  `TStdItem.DuraMax`, `TStdItem.OverLap`, and `TStdItem.Price`
  (`Grobal2.pas:3594,3610-3611`) are not carried by that projection. The host
  adapter bound to `IItemUpgradeHost` must supply the exact `g_Config` values
  and retain Delphi's overlap/weight rules using its own record or lookup.
- `SystemItemUpgradeRandom` reproduces the `Random(range)` range mapping, not
  the Delphi linear-congruential `RandSeed` stream, so sequence-level replay
  would require a separate Delphi-compatible RNG implementation.
- Trial counts that would require billions of iterations remain source-audited
  instead of executed. The validator limits live runs to finite boundary cases
  while exercising overflow directly through MAC2, unsigned additions, and
  field narrowing.
