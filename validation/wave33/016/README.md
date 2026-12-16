# Wave 33 / 016 — MySQL auction listing query audit

Compared the implemented `MySqlAuctionDB` C# query slice with `M2Engine/MySqlAuctionDB.pas`, concentrating on item classification, public listing filters, sorting, pagination, query parameter order, and page-count calculation.

The C# classification branch order agrees with the Delphi `DoAddAuctionItem` mapping for the covered `StdMode`, overlap, and shape values. The listing builder preserves the active status and remaining-time gates, topmost-auction exclusion, one-based currency selection, six configured color bits, inclusive price limits, wildcard name search, three sortable fields, and the default descending auction-ID sort. Attention lookup is bound before the remaining listing parameters to reflect its earlier position in the SQL text. The count query intentionally omits the topmost exclusion and pagination, as Delphi does.

No source-backed mismatch in this query slice justified a production edit. The source implementation catches database exceptions, logs them, and returns zero. `ExecutePageCount` is a lower-level ADO.NET helper and currently lets provider exceptions propagate because this slice has no source-compatible logging host. It also owns opening and closing a connection only when it opened it. Real MySQL execution, auction-item materialization, mutation transactions, statement lifetime, and logging remain outside this extracted query builder.

## Validation

```powershell
dotnet run --project validation/port_041/Port041.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Result: `MySqlAuctionDB compatibility checks passed.` The check covers classification branches, injection-like item text as a bound wildcard parameter, selection/color/money/price filters, placeholder ordering, sort selection, page offsets, unavailable configured colors, count-query filter scope, and overflow-safe page counts. It uses no live database connection.
