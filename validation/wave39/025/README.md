# Wave 39 / 025: MySqlAuctionDB

## Scope

This validation covers `staged/M2Engine/MySqlAuctionDB.cs` against the Delphi
auction implementation. It uses only an in-memory fake ADO.NET provider and does
not connect to MySQL.

## Delphi Anchors

- `M2Engine/MySqlAuctionDB.pas`: SQL text, query result mapping, add/cancel/
  retrieve/delete/attention/bid behavior, settlement logic, and rename.
- `M2Engine/M2DataCommon.pas`: `TAuctionDB` price-range swapping, wrapper
  success/exception defaults, pagination, and periodic `Run`.
- `Component/MySqlWrap/MySqlDataBase.pas`: `TMySqlStatement.Step`, `Query`,
  `RowCount`, and low-level result accessors for NULL, integer, Boolean, text,
  and date/time values.
- `Common/MySqlCreateTableSql.pas`: `AuctionData`, `AuctionAttention`, and item
  table column types/defaults.
- `M2Engine/M2Server.cfg`: `-$R-`, `-$Q-`, and `-$Z1`, which determine the
  checked arithmetic, narrowing, and enum assumptions used by the audit.

## Implemented Behavior

- All dynamic SQL values are bound parameters. Only fixed table/column names and
  whitelisted sort expressions are part of command text. Parameters are added in
  first-SQL-occurrence order, including the attention lookup before filters.
- Listing and count queries share the reversed non-zero price-bound swap.
  Pagination uses the page-size divisor consistently and avoids count-plus-
  divisor overflow.
- Add, delete (all eleven tables), rename (owner, last bidder, attention),
  attention insertion during bids, and settlement execute in explicit
  transactions with rollback on failure. Cancel, retrieve, and attention-only
  writes preserve the Delphi autocommit paths.
- `DoAddAuctionItem` item-name processing executes inside the insert transaction.
  An empty max-id result starts at 1, while a selected SQL NULL maps to 0 and does
  not open a transaction.
- `RowCount <> 0` attention checks treat a selected row containing `DBNull` as
  present; only a missing row maps to absent.
- `JoinItemBid` reports and ignores attention failures like Delphi, still runs the
  bid/buy update, and rolls back the entire transaction if that update fails.
- Query readers are fully drained and disposed before host item loading, so item
  loading cannot execute a nested command while the same connection still has an
  active reader.
- Settlement matches the Delphi order: expire unbid rows, query candidates,
  credit valid currencies 0 through 4, emit optional transfer logs, invoke seller
  and buyer scripts, mark the auction succeeded, then commit. Transfer-log and
  script callbacks swallow failures up to the same callback boundary as Delphi.
- Seller tax emulates the Delphi 32-bit signed tax-rate narrowing and 80-bit
  Extended division/multiplication with nearest-even rounding. Currency updates
  reproduce the `Int64` sum, upper cap, and unchecked `LongWord` assignment.
- Mapping preserves NULL defaults, low-32-bit integer narrowing, low-byte Boolean
  conversion, unsigned `LongWord` price views, empty/missing text, and
  `TDateTime` day units with a NULL `AddDateTime` mapping to zero.

## Verification

Run from `E:\GxxSource\GameOfGeeM2\CSharpPort`:

```powershell
dotnet run --project validation/wave39/025/MySqlAuctionDBParity.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Result:

```text
Wave 39 / 025 MySqlAuctionDB parity checks passed.
```

Regression checks:

```powershell
dotnet run --project validation/port_041/Port041.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
dotnet run --project validation/wave13/manifest_058/Manifest058.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Results:

```text
MySqlAuctionDB compatibility checks passed.
Wave13 manifest_058 source-backed candidate checks passed.
```

## Remaining Boundaries

- No live MySQL server was used. Provider-specific date value types, `datetime(0)`
  handling, character-set decoding, server timezone, and `CURRENT_TIMESTAMP`
  behavior remain the responsibility of the host/provider adapter.
- The database transaction commits before the host settlement session commits.
  If `session.Commit()` fails, the database commit cannot be atomically undone;
  the adapter attempts `session.Rollback()` and propagates the failure.
- Delphi's add, delete, attention, bid, rename, and settlement paths rely on
  autocommit or lack a transaction. The port strengthens these paths to explicit
  transactions as required, so failure recovery differs from the legacy
  implementation by design.
- When an attention row exists but its auction row is missing,
  `QueryMyAttentionItems` returns a deterministic empty record with the requested
  auction id. Delphi reuses a local record and may expose stale values there.
- Attention deduplication is still a check-then-insert sequence without a
  transaction; concurrent inserts race and rely on the primary key as the final
  constraint.
- Auction id allocation via `Max(AuctionID) + 1` is not serialized across
  connections; concurrent inserts can collide and fail through the primary key,
  rolling back the affected transaction.
- `ProcessItemName` and other host callbacks may have external side effects that a
  database rollback cannot undo.
- An injected date converter must accept the raw provider date type and return
  Delphi `TDateTime` day units. The default handles `DateTime`, `DateTimeOffset`,
  numeric values, and fails explicitly for unknown provider types.
- `MySqlAuctionDatabase` creates and disposes a connection per call instead of
  using Delphi's persistent `FDB`. Connection pooling, isolation level, and
  cross-process locking are host configuration concerns.
- Direct `RunSettlement()` propagates failures for test/host observability;
  `Run()` catches and reports them to match the `TAuctionDB.Run` outer boundary.
- Re-evaluate signed narrowing, unchecked arithmetic, and `Round` expectations
  if the Delphi build changes `-$R-` or `-$Q-`.
