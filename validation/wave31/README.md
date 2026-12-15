# Wave 31 — M2Engine source parity

Wave 31 closed out several narrow C# behavior gaps and added focused Delphi-to-C# audits across M2Engine utility units. The audits distinguish verified source parity from remaining host and gameplay integration work described in the migration overview.

## Source-backed fixes

- `001` preserves the assigned `BoxSet` when a later prize-selection operation throws, matching Delphi's exception return behavior.
- `002` aligns `CastleRules` defaults with the Delphi initializers in `M2Share.pas`.

## Additional audits

- `003` reviewed `DataEngn` task counters, message layout, CRC and receive framing. Existing source-backed checks passed. Malformed negative-frame behavior remains an explicitly documented divergence.
- `006` verified `FilterTexts` normalization, filtering, duplicate rows, replacement order, and deletion behavior.
- `007` verified `GroupItems` lookup identity, order, and counter semantics.
- `008` verified `ItemEffects` persistence field order, token handling, narrowing, and save failure behavior.
- `009` verified `JClasses.CList` validation, notifications, mutation, sorting, and assignment.
- `010` reviewed `ItemEvent` timing, wraparound, cleanup and lookup behavior.
- `011` reviewed `ItemRules` index validation and comparison semantics.
- `013` verified `MagicIntervalUtils` storage widths, search order, and parse conversions.
- `014` reviewed `Nations` comparison, bounds, ordering, and rename behavior.
- `016` verified `PowerBase64` alphabet, packing, padding, decode sizing, and cipher behavior.
- `018` reviewed `SafeAreaManager` geometry, ordering, bounds, and wraparound.

## Validation

Run the completed focused and reused Release checks from the CSharpPort directory:

```powershell
pwsh -NoProfile -File validation/wave31/Validate-Wave31.ps1
```

The script disables NuGet audit lookups during restore because the remote advisory feed is unavailable in this environment. No external package dependencies are added by these checks.

All 18 Release checks passed. The shared `validation/port_064/Port064.Check.csproj` was tightened to compile only its explicit program, `Nations.cs`, and name-comparison policy sources. This prevents stale generated files from an older `obj` layout from entering its default SDK compile glob.

`GameOfGeeM2.CSharpApps.sln` passed its strict Release build with zero warnings and errors. `GameOfGeeM2.CSharpPort.sln` also passed and reported five existing CS0414 warnings for retained fields in `staged/Client-HGE/IntroScn.cs`.

The `DataManage` and `EHookLIB` reviews were unfinished when this stage closed. Their unverified working edits were restored, and neither unit is represented as completed work in this report.
