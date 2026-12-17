# Wave 39 / 049 - SQLite user-shop parity

Compared `staged/M2Engine/SqliteUserShopDB.cs` with
`M2Engine/SqliteUserShopDB.pas` and the SQLite wrapper in
`Component/SQLite3Wrap/SQLite3DataBase.pas`. The focused validator uses a shared
in-memory SQLite database (`Mode=Memory;Cache=Shared`), copies the Delphi/C#
sources to the output directory for anchor checks, and builds with
`TreatWarningsAsErrors=true`.

## Parity changes

- No-keyword `GetAllShop` and `GetAllShopCount` now bind the prepared query's
  `IsBusiness 0..1` range, or `1..1` when `OfflineCloseShops` is enabled.
  Keyword-built queries keep the source's different behavior: they apply only
  the `OfflineCloseShops` filter.
- No-keyword `GetSellItems` and `GetSellItemsCount` now apply the prepared
  defaults `ItemType 0..255`, `MoneyType 0..6`, `ItemPrice 0..Int32.MaxValue`,
  and the same business range. Explicit item/money/price filters override those
  defaults, and keyword-built queries do not apply dimension defaults.
- `GetHumanItemWithMakeIndex` now always applies `IsBusiness 0..1` to selling
  lookups, including the owner's own shop. Offline mode narrows only public
  selling lookups to `IsBusiness = 1`; non-selling categories remain unfiltered
  by business state.
- `ProcessExpiredListings` performs the source's native 32-bit multiplication
  with `unchecked(minutes * 60)`. On a successful update it writes the computed
  status back to the local item and invokes `OnExpiredItemMoved` only when the
  update succeeded and the item may enter storage.
- `UpdateHumanBusiness` still executes the update, but now matches the Delphi
  `Step = SQLITE_ROW` check. A completed SQLite `UPDATE` returns `SQLITE_DONE`,
  so this method returns `false` even when it changes the row. The recovered
  policies `SqliteBusinessUpdateResultPolicy` and
  `UserShopBusinessFlagPolicy` document the same odd source contract.
- `AddItem` reads `MAX(ItemID) + 1` before opening its transaction, matching the
  Delphi statement order. Metadata insertion, payload persistence, and commit
  or rollback remain together.
- Reading SQLite integers into 32-bit fields now mirrors
  `sqlite3_column_int` truncation for declared `INTEGER` values that arrive as
  `Int64` from ADO.NET. This covers counts, IDs, prices, and the wraparound of
  values such as `2147483648` on keyword paths that intentionally skip the
  normal price range.

## Verification

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/049/SqliteUserShopDB.Wave39.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Result:

```text
Wave 39/049 SqliteUserShopDB parity checks passed (in-memory SQLite).
```

The validator covers boundary rows for `NULL`, negative, and out-of-range
business, item, money, and price values; keyword/default branch separation;
explicit filters; make-index ownership/business rules; duplicate shop and
member conflicts; first-buyer ownership and sold-item update protection;
withdrawal/reserved direct-buy legacy behavior; 64-bit grouped proceeds;
empty-result step semantics; business-flag return parity; rollback after
save/delete/rename/header failures; expired-list threshold overflow, policy
denial, storage capacity, failed updates, callback suppression, and disabled
sweeps.

## Compatibility note

Existing validators `validation/wave12/009` and
`validation/wave13/manifest_066` assert that `UpdateHumanBusiness` returns
`true`. Those assertions encode affected-row semantics rather than the Delphi
SQLite statement's `SQLITE_ROW` check. They were not edited because this task's
write scope only allows `staged/M2Engine/SqliteUserShopDB.cs` and this new
directory, and they were not re-run because their projects would create build
output outside that scope.

## Remaining boundaries

- `IShopItemRepository` owns the nine auxiliary item-detail tables for item
  save/delete. A production implementation must use the supplied connection
  and transaction. The validator repository deletes all nine tables and proves
  that both a repository exception after partial deletion and a later
  `UserShopItem` failure roll the detail rows back.
- Expiry policy is host-supplied. `CanStoreExpiredItem` combines bind-option,
  item-rule, and storage eligibility. The DTO cannot distinguish Delphi's
  `StdItem = nil` early skip from a storage-denial status, and the host must
  apply `NeedIdentify = 1` logging rules inside `OnExpiredItemMoved`.
- `AddItem` accepts already-derived `ItemDbName`/`ItemName` values. Packed
  `TUserItem.btValue[13]` inspection and `ProcessItemName` remain host
  responsibilities.
- `AddShop` keeps the source's check-then-insert race, and `AddItem` keeps its
  pre-transaction ID allocation. Concurrent writers still rely on SQLite
  uniqueness/primary-key failures and rollback rather than serialization.
- Keyword SQL is parameterized instead of concatenated as in Delphi. This
  intentionally removes SQL injection while retaining `LIKE` wildcard and
  collation behavior.
- `BuyItem`, `UpdateItem`, and `GetMoneyItem` preserve the source SQL guards.
  Direct callers must still enforce that a listing is sellable/open; the
  database methods themselves intentionally allow legacy storage/reserved
  direct buys and repeated collection calls.
- Integer truncation parity targets values returned as `Int64` for declared
  `INTEGER` columns. Extreme non-integer dirty values (`REAL`/`TEXT`) still
  follow ADO.NET conversion rules rather than a full reimplementation of every
  SQLite C numeric coercion edge case.
