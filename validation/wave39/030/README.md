# Wave 39 / 030 - MySqlUserShopDB fake-ADO.NET parity

Compared `M2Engine/MySqlUserShopDB.pas` and the binding/result helpers in
`Component/MySqlWrap/MySqlDataBase.pas` with
`staged/M2Engine/MySqlUserShopDB.cs`. This check uses only the in-process fake
ADO.NET provider in `Program.cs`; it does not connect to MySQL or open a network
connection.

## Audited behavior

- Prepared/no-keyword shop lists, shop counts, item pages, item counts, and expiry
  storage-capacity counts preserve the Delphi `IsBusiness` lower/upper range
  (`0..1` when online, `1..1` when offline-close is enabled). Keyword queries omit
  that range while online, matching the dynamic Delphi branch.
- Text parameters bind `null` as a zero-length non-NULL value, matching
  `TMySqlStatement.BindParamText`. NULL dates map to Delphi `TDateTime(0)`, booleans
  use the low byte, reader and scalar integer reads preserve Delphi's 32-bit
  truncation behavior, and text/date conversions use invariant culture.
- Single-row lookups fetch and dispose only the first row. Item metadata is fully
  read and its reader disposed before `LoadItemFromDb` runs on the supplied
  connection, avoiding nested-reader failures.
- `ExecuteNonQuery` success is not treated as an affected-row check, matching
  `TMySqlStatement.Step`. `AddItem` saves the payload and commits after a successful
  insert even when the provider reports zero affected rows.
- `AddItem`, `RenameHuman`, `DeleteItem`, and `DeleteShop` report transaction
  begin/execution/commit failures consistently and roll back/dispose partial work.
  Money totals retain signed 64-bit sums and expiry passes preserve the source's
  unchecked age multiplication, storage-capacity rules, update parameters, and
  move-log gate.

## Verification

Run in Release with warnings treated as errors:

```powershell
dotnet run --project validation/wave39/030/MySqlUserShopDB.Compatibility.Check.csproj `
  --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

The check covers SQL shape and parameter order, NULL/empty results, single-row
lookup disposal, payload load/save ordering, zero-row Step semantics, transaction
begin/execute/commit/rollback failures, rollback-error preservation, purchase and
payout SQL, unclaimed totals, expiry eligibility/capacity transitions, and anchors
in the copied Delphi sources.

Existing regressions were also run in Release with warnings treated as errors:

```powershell
dotnet run --project validation/wave12/010/MySqlUserShopDB.Check.csproj `
  --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
dotnet run --project validation/wave33/015/MySqlUserShopDB.Compatibility.Check.csproj `
  --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

## Remaining boundaries

- The fake provider verifies generated SQL and ADO.NET call ordering, not a live
  MySQL server's type coercion, isolation level, locking, or error text.
- The Delphi algorithms compute `MAX(ItemID)+1` before an insert without a lock.
  Concurrent adds can race; a duplicate-key failure rolls back without corrupting
  state, but automatic retry or serialization is not added.
- `UpdateItem`, `BuyItem`, and `GetMoneyItem` intentionally follow Delphi `Step`
  semantics: success means the statement executed, even if another concurrent
  transaction already changed the row and zero rows matched. Callers needing a
  race winner must reconcile that through their game-domain state.
- Expiry is a snapshot sweep. Rows can change between selection and update; update
  predicates do not re-check expiry age or seller status, matching the source
  query, so a later pass or caller-level reconciliation remains necessary.
- `LoadItemFromDb` and `SaveItemToDb` remain host contracts. Transactional atomicity
  depends on a host honoring the supplied connection and transaction.
