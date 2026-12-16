# Wave 33 / 021 — SQLite user-shop sort boundaries

Compared `SqliteUserShopDatabase.GetAllShop` and `GetSellItems` with the corresponding Delphi routines in `M2Engine/SqliteUserShopDB.pas`.

The Delphi empty-keyword paths select prepared statements. `GetAllShop` returns no rows when its sort value does not select one of the six prepared statements. The keyword-built shop query still runs without an `ORDER BY` for an unsupported sort value. `GetSellItems` likewise has two behaviors: the prepared no-keyword statements treat zero as ascending and every other value as descending, while its keyword-built SQL adds an order clause only for sort values zero and one. The C# implementation previously returned descending sell-item results for every nonzero sort value, including the keyword-built query.

The C# query now keeps the source's distinct behavior for supported and unsupported sort values. The focused Release test uses a temporary shared in-memory SQLite database and source anchors. It verifies ascending and descending keyword sorting, invalid shop sort handling, the keyword-free prepared-query fallback, and that the unsupported keyword sort maps to an empty order clause. SQLite leaves row order unspecified when no `ORDER BY` is present, so the test does not assume a stable runtime order for that branch.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave33/021/SqliteUserShopSortType.Check.csproj --configuration Release -p:NuGetAudit=false
```

This validator passed. The existing direct SQLite user-shop test, Wave 13 manifest 066, and Wave 22 persistence boundary checks also passed after the change.
