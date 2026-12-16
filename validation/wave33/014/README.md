# Wave 33 / 014 — SQLite storage item-load failure boundary

Compared `SqliteStorageDB.DoLoadStorageItems` in `M2Engine/SqliteStorageDB.pas` with the staged C# storage adapter and the `TM2DataDB.LoadItemsFromDB` wrapper in `M2DataCommon.pas`.

The Delphi SQLite adapter resolves or creates the `StorageEx` row, then calls `Owner.LoadItemsFromDB`. That owner wrapper logs item-loader exceptions with the `TM2DataDB:LoadItemsFromDB` context and swallows them. The outer storage call therefore retains the resolved `StorageID` and returns normally, with any rows appended before the loader failed still present in the destination list.

The staged provider-neutral `SqliteStorageDB` exposes the packed-item boundary through `ISqliteStorageItemAdapter`. Its direct `LoadItems` call had been caught only by the outer storage handler, classifying failures as `TStorageDB:LoadStorageItems`. The item-loader call and destination append loop now have a narrow inner catch that reports the Delphi owner-wrapper context. This preserves the ID and any entries already appended. The legacy wrapper catch still handles connection, storage-query, and destination-setup failures.

`SqliteM2DataDB` currently has no `ISqliteStorageItemAdapter` implementation or `StorageDB` composition, so the production host integration remains a separate migration task. This check uses a shared in-memory SQLite database and a deterministic adapter enumerable that appends one item before raising an exception. Connection and storage-query failures remain handled by the outer `TStorageDB:LoadStorageItems` catch.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave33/014/SqliteStorageLoadFailure.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/port_036/Port036.Check.csproj --configuration Release -p:NuGetAudit=false
```

Both Release checks passed on the current host.
