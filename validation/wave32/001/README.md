# Wave 32 / 001 — M2DataCommon parity audit

Compared `GameOfGeeM2/M2Engine/M2DataCommon.pas` with `staged/M2Engine/M2DataCommon.cs`.

The item-type constants match Delphi. The packed `TUserShop`, `TUserShopItem`, `TSimpleUserShopItem`, and `TSelledAndNoGetMoneyTotal` projections preserve one-byte Boolean fields, Pascal short-string payloads, integer widths, and the `TDateTime`/`Int64` representations used by the port. Owned list wrappers preserve Delphi's copy-on-add behavior, deep-copying inline item and short-string payloads while returning mutable reference-backed cells. Auction insertion remains at index zero, matching `FList.Insert(0, ...)`. Database adapter wrappers retain the source lock, fallback, exception logging, price-range swap, and initialization/finalization order.

No source-backed production mismatch was found in this review.

The existing strict Release check covers the mapped source contract, constants, copied shop records, and deep-copy behavior:

```powershell
dotnet run --project validation/wave13/manifest_057/Manifest057.Check.csproj --configuration Release -p:NuGetAudit=false
```

Result: `Wave13 manifest 057 M2Engine mapping and source-contract checks passed.`
