# Wave 31 / 013 — MagicIntervalUtils audit

Compared `GameOfGeeM2/M2Engine/MagicIntervalUtils.pas` with `staged/M2Engine/MagicIntervalUtils.cs`.

The Pascal record stores `MagicId` as `Word` and `Interval` as `LongWord`. This unit stores and loads the cooldown interval but performs no tick arithmetic or elapsed-time comparisons, so there is no tick-wrap condition to translate here. C# uses the corresponding `ushort` and `uint` fields.

The audit found no behavior difference requiring a production edit. The ordered binary search, duplicate insertion point, lower-bound result, index bounds, mutable entry references, ASCII-control trimming, signed integer parse limits, hexadecimal `$` values, and unchecked `Integer`-to-`Word` conversion are covered by the existing focused validator.

Validation passed in Release configuration:

```powershell
dotnet run --project validation/magic_interval/MagicInterval.Check.csproj --configuration Release -p:NuGetAudit=false
```

Output: `MagicIntervalUtils checks passed.` NuGet audit metadata was disabled because the remote advisory feed is unavailable in this environment.
