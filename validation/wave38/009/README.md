# Wave 38 / 009 - M2DataCommon parity and owned-list review

Compared `staged/M2Engine/M2DataCommon.cs` and
`staged/M2Engine/RecoveredSlices/M2DataCommonOwnedRecordList.cs` with
`M2Engine/M2DataCommon.pas`, `Common/Grobal2.pas`,
`M2Engine/MySqlStorageDB.pas`, `M2Engine/SqliteStorageDB.pas`, and
`M2Engine/Forms/uFrmStorageItemsView.pas`.

## Production fix covered

`M2OwnedRecordCell<T>.Value` now returns a reference to the cell's owned
storage. Mutating a value-type record field through a cell returned by
`GetItem` persists in the list, matching Delphi's pointer-to-record list cells.

## Confirmed contract gap

Delphi `TStorageDB.DoGetAllHumans` / `GetAllHumans` accepts a
`var SL: TStringList`. Both concrete providers store the per-human storage ID
in `TStringList.Objects`:

```pascal
SL.AddObject(HumanName, TObject(StorageID));
```

The staged abstract adapter still declares
`DoGetAllHumans(IList<string> names)` and `GetAllHumans(IList<string> names)`,
so its projection has no channel for those IDs. The direct staged MySQL and
SQLite provider slices already return `(StorageID, Name)` records, and the
checked Delphi caller `uFrmStorageItemsView.pas` reads only `SL[I]`; wiring IDs
back through the abstract wrapper remains an open contract gap rather than a
verified production fix.

## Verified parity

- Item-type constants, packed field order, one-byte Booleans,
  `ShortString[14]`, `TDateTime`, `Int64`, and packed sizes.
- `TUserShopList`, `TUserShopItemList`, and `TAuctionItemList` copy records on
  Add/Insert, return mutable stored cells, return `null` out of range, ignore
  out-of-range deletes, preserve entries across `SetCapacity`, clear entries,
  and insert auction entries at index zero.
- `TUserItem` copies clone every managed array, including progress names,
  custom-property values, item-origin names, and all three add-data arrays.
- The recovered generic `M2DataCommonOwnedRecordList<T>` preserves copy
  isolation, front insertion, null rejection, out-of-range reads/deletes, and
  clear semantics.
- Wrapper exception contexts (including the historical
  `TUserShopDB:GetMyItemWithMakeIndex` typo), lock/unlock on success and
  failure, fallback values, ref/list mutations before catches, reversed auction
  price bounds, and provider/auction/shop/storage lifecycle order are exercised
  with fake adapters.

## Boundaries

- PowerShell/GC keeps an externally held managed cell readable after `Clear`;
  Delphi's `Clear` disposes its heap records. This is a managed-memory
  adaptation, not claimed Delphi behavior equivalence.
- The executable check uses fake adapters and does not run the staged MySQL or
  SQLite storage providers. Conclusions about their direct `(StorageID, Name)`
  return shape are static source findings.
- `TAuctionRecord` and `TAuctionInfo` are managed records because their Delphi
  declarations contain dynamic strings; this check does not claim a packed
  binary ABI for those two types.

Run from the `CSharpPort` root:

```powershell
dotnet run --project validation/wave38/009/M2DataCommonParity.Check.csproj --configuration Release -p:NuGetAudit=false
```

The check prints `Wave 38/009 M2DataCommon parity checks passed.` and reports
the `TStorageDB.GetAllHumans` contract gap found during Wave 38. Wave 39/001
subsequently adds `TStorageHuman`, a provider contract, a concrete
`TStorageDbProviderAdapter`, and structured projections for MySQL and SQLite
storage. The provider-to-`TM2DataDB.StorageDB` bridge is now covered with a
fake host, including the legacy name-only projection.
