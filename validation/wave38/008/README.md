# Wave 38 / 008 - SQLite auction query and update parity

Reviewed `staged/M2Engine/SqliteAuctionDB.cs` against
`M2Engine/SqliteAuctionDB.pas` and the `TAuctionDB` wrapper in
`M2Engine/M2DataCommon.pas`.

## Production fix covered

Delphi `DoJoinItemBid` calls `AddAttentionItem(HumanName, Index)` before either
the ordinary bid update or the buy-now update. `BuildBidQuery` now emits the
same idempotent `INSERT ... WHERE NOT EXISTS` attention statement before its
parameterized `UPDATE AuctionData`, so both bid paths record attention for the
acting character.

## What this check runs

The Release check uses an isolated in-memory SQLite database, not a game
database. It executes and verifies:

- active-auction, seller-retrieval, buyer-win, and my-listing count queries;
- attention insert, duplicate insert, existence lookup, and delete;
- normal bid and buy-now updates, including the preceding attention write and
  quoted player-name binding;
- owner-scoped cancellation and the expired-unbid sweep.

The query builders and neighboring slices are also covered by
`validation/port_037` (active listing filters, color/currency masks, variable
page size, sorting, pagination) and `validation/wave33/017`
(`SellerProceeds` Extended-rate rounding).

## Boundaries

- `DefaultPageSize` is the Delphi seven-row page size, while
  `AuctionSearchOptions.PageSize` remains a managed configurable extension;
  existing checks intentionally exercise other page sizes.
- This file is a query/update slice, not the full `TSqliteAuctionDB` lifecycle.
  `DoRun` settlement orchestration (winning-bid queries, seller payment, logs,
  NPC callbacks, and status `2` write-back), add/delete item persistence, and
  online-player integration remain host boundaries.
- The cancellation assertion checks affected SQL rows; it is not a test of the
  Delphi wrapper's unconditional `True` return on a non-exceptional path.
- Expiry verification covers the sweep SQL only; it does not execute full
  auction settlement.
- Parameters bind all dynamic values. Only validated enum/sort expressions are
  interpolated.

Run from the `CSharpPort` root:

```powershell
dotnet run --project validation/wave38/008/SqliteAuctionDB.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/port_037/SqliteAuctionDB.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave33/017/SqliteAuctionDB.Check.csproj --configuration Release -p:NuGetAudit=false
```
