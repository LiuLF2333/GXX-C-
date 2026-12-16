# Wave 35 / 020 — User shop unclaimed-money report

Compared `M2Engine/Forms/uFrmUserShopGetMoneyTotal.pas` with the staged `uFrmUserShopGetMoneyTotal.cs` behavior and its existing aggregation checks.

The aggregator matches the source for adjacent-row grouping, Delphi `SameText` comparison, accepting only money types 0 through 4, signed `Int64` accumulation under the M2Server `$Q-` build setting, and omission of all-zero rows. It also preserves the source's asymmetric empty-name behavior: intermediate groups with an empty name are suppressed, while the final group is emitted if it has a nonzero amount. The WinForms refresh action clears and rebuilds rows and summary fields, matching the Delphi refresh handler.

No production change was justified. The C# host exposes only a returned list, while the Delphi form invokes `GetSelledAndNoGetMoneyTotal(ItemList)` and processes the list only when its returned count is positive. The migrated runtime/database host is not connected by this slice, so its partial-result and failure semantics remain outside this review. Currency label sizing also remains an approximation because the port uses a character-count width estimate instead of GDI `Canvas.TextWidth`.

Release checks passed with warnings treated as errors:

```powershell
dotnet run --project validation/port_066/UserShopMoneyTotal.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
dotnet run --project validation/wave13/manifest_051/Manifest051.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

The checks exercise the aggregator and source mapping using explicit input data. They do not contact a database or open the form interactively.
