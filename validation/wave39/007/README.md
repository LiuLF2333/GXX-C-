# Wave 39 / 007 - SQLite auction lifecycle, settlement, and rollback

Compared `staged/M2Engine/SqliteAuctionDB.cs` with
`M2Engine/SqliteAuctionDB.pas`, the `TAuctionDB` wrapper in
`M2Engine/M2DataCommon.pas`, the auction validation flow in
`M2Engine/ObjPlayer.pas`, and the M2DATA table schema in
`staged/Common/SqliteCreateTableSql.cs`.

Only `staged/M2Engine/SqliteAuctionDB.cs` was changed in production. This
directory is the independent Release validator.

## Implemented in the production slice

- Transactional `AddAuctionItemAsync`: allocates `Max(AuctionID) + 1`, applies
  the Delphi item-group/color/custom-name rules, inserts `AuctionData`, invokes
  `IAuctionItemPersistence<TItem>` on the same connection/transaction, and
  rolls both header and item writes back on failure.
- Guarded attention and bidding: `JoinItemBidAsync` records attention, checks
  owner/status/retrieval/time/price preconditions in the update itself, supports
  exact-price buy-now, and rolls back the attention insert when a bid is
  rejected.
- Cancellation and retrieval state guards: cancellation requires the owner, an
  active unbid unretrieved listing, and time remaining strictly greater than
  zero. Seller retrieval accepts cancelled or expired unbid listings; buyer
  retrieval requires the winning bidder, status `2`, and an unretrieved item.
- Transactional deletion: `DeleteAuctionItemAsync` requires owner and
  `IsItemGive = 1`, then deletes the eight child item tables, `Items`,
  `AuctionAttention`, and `AuctionData` in the Delphi order. Only the canonical
  `(ItemType = 5, ItemIndex = 0)` payload is removed; the header delete is
  checked for exactly one affected row.
- Transactional player rename across `AuctionData.HumanName`,
  `AuctionData.LastBidder`, and `AuctionAttention.HumanName`, rolling back on
  primary-key conflicts or SQL errors.
- Complete transactional `DoRunAsync` / `DoRunAtAsync` settlement:
  - expires unbid listings at `(AddDateTime + AuctionTime * 3600) - now <= 0`;
  - selects only canonical `Items(ItemType = 5, ItemIndex = 0)` winners;
  - computes proceeds with the Delphi Win32 Extended divide/multiply/round
    behavior and validates tax rates in `0..100`;
  - stages seller credit, `NeedIdentify` Sell/Buy logs, and seller/buyer NPC
    script contexts through `ISqliteAuctionSettlementHost`;
  - checks that each active listing transitions to sold with one affected row;
  - encloses expiry, candidate read, host staging, and status `2` writes in one
    SQLite transaction and rolls the host session back if SQLite or a
    pre-commit host operation fails.
- Existing Wave 38 query builders and public constants remain available for
  compatibility. The new lifecycle methods use the hardened guarded builders.

Deliberate hardening beyond the Delphi unit includes whole-run transactionality,
owner/state/time guards in SQL, exact affected-row checks, canonical
`ItemIndex = 0` selection/deletion, rollback of attention on rejected bids, and
deterministic time injection through `DoRunAtAsync`. `ObjPlayer.pas` performs
some equivalent checks only in higher layers, and the original Delphi
`DoRun`/delete paths are not fully transactional.

## Validator coverage

`Program.cs` links the production slice directly and runs against an isolated
in-memory SQLite database with a tracing `DbConnection`. It verifies:

1. Add item allocation, classification, color fallback, custom-name mapping,
   header/item/child-table SQL order, and mapper-failure rollback.
2. Attention add/delete, normal and buy-now bids, failed-bid rollback, exact
   expiration boundaries, cancellation guards, and seller/buyer retrieval.
3. Exact 11-table delete order, preservation of wrong-parent/type/index decoys,
   and rollback when the final `AuctionData` delete fails.
4. Rename SQL order, attention primary-key conflict rollback, and successful
   commit.
5. Full `DoRunAtAsync`: expiry counts, exact boundary rows, active/sold/cancel
   exclusion, canonical item filtering, tax rounding, online/offline credits,
   currency caps, currency mapping, identification logs, NPC scripts, SQL and
   host commit order, and final statuses.
6. Rollback of SQLite expiry/status changes and staged host effects when the
   settlement host throws mid-run.
7. Rollback of earlier host staging and sold updates when a later SQLite sold
   update fails.
8. End-to-end add -> bid -> expiry settlement -> buyer retrieval -> seller
   delete, including header, attention, `Items`, and all child-table cleanup.

The project sets `TreatWarningsAsErrors=true`. Run from `CSharpPort`:

```powershell
dotnet build validation/wave39/007/SqliteAuctionDB.Wave39.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave39/007/SqliteAuctionDB.Wave39.csproj -c Release -p:NuGetAudit=false
```

Existing auction checks are also expected to remain green:

```powershell
dotnet run --project validation/wave38/008/SqliteAuctionDB.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/port_037/SqliteAuctionDB.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave33/017/SqliteAuctionDB.Check.csproj -c Release -p:NuGetAudit=false
```

## External boundaries and remaining risks

- **Item mapper boundary:** `IAuctionItemPersistence<TItem>` must serialize the
  full `TUserItem` payload (`Items` plus all eight child tables) using the
  supplied connection and transaction. The production slice does not inspect
  payload fields or verify that a mapper silently persisted nothing.
- **Host balance/log/script boundary:** `ISqliteAuctionSettlementHost` and
  `ISqliteAuctionSettlementSession` own tax configuration, `StdItem` and
  `NeedIdentify` lookup, online-player detection, currency caps and callbacks,
  offline `DataEngine.HumanChangeGold` delivery, currency audit logs,
  identification logs, and `@AuctionSellItem` / `@AuctionBuyItem` execution.
  `AddCurrencyWithCap` reproduces the Delphi online cap/unchecked assignment,
  but the host must actually apply it and restore/reset player script fields.
- **Dual-write boundary:** SQLite commits before `session.Commit()` so SQLite
  remains authoritative. If a host commit fails after that SQLite commit, the
  database cannot be rolled back; `DoRunAsync` attempts best-effort session
  rollback and rethrows. A production host must make commit idempotent,
  persist payouts/logs through the supplied SQLite transaction, or use a
  durable outbox/reconciliation path. A pre-commit host or SQL failure rolls
  both sides back.
- **Buy-now boundary:** `JoinItemBidAsync(..., buyNow: true)` performs only the
  SQLite listing/attention/status transition. Immediate buyer debit, prior
  bidder refund, seller credit, logs, and NPC callbacks belong to the
  `ObjPlayer`/host call path. `DoRunAsync` only settles expired status `0`
  listings with a bidder.
- **Custom currency boundary:** the Delphi SQLite `DoRun` explicitly maps only
  currency types `0..4`. This slice delegates tax rate and credit behavior for
  any `CurrencyType` to the host; an unsupported custom currency must be
  rejected by the host, which rolls the settlement transaction back instead of
  silently dropping payment.
- **Allocator/concurrency:** `Max(AuctionID) + 1` matches Delphi. Under
  concurrent writers, SQLite write lock conflicts or primary-key contention
  require caller retry/serialization. The validator is deterministic and does
  not stress concurrent connections.
- **Corrupt/legacy rows:** expired auctions with a bidder but no canonical
  `Items(5, 0)` row remain unsettled, matching Delphi's join behavior. Negative
  `LastBidPrice` or an invalid tax rate aborts and rolls back the settlement
  run. A missing `StdItem` produces an empty item name and skips identification
  logs while still invoking scripts, matching Delphi.
- **Integration scope:** this is an in-memory SQLite and fake host/mapper check.
  It does not exercise a real game database, real balance persistence, UI
  packet flow, or production NPC scripts.
