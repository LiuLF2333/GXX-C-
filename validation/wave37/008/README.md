# Wave 37 / 008 — GameGoldDealDB history semantics

Compared `staged/M2Engine/GameGoldDealDB.cs` with `M2Engine/GameGoldDealDB.pas` and the `TQuickList` comparison used by its quick indexes.

The C# history lists held `DealInfo` references. The Delphi implementation stores separate `TLastDealInfo` snapshots, so reusing a seller's cleared current listing must not change an earlier buyer's in-memory history. The C# port now keeps independent history values. Live completed-history updates follow purchase order, while reload chooses the greatest stored `SellDateTime` for a buyer, matching the two source paths. The quick-list comparator now uses current-culture case-insensitive comparison, corresponding to Delphi `CompareText` in its default case-insensitive mode.

The focused Release validator reads the Pascal and staged source anchors, exercises reuse and purchase-order cases with a temporary fixed-record fixture, and checks the Turkish dotted/dotless-I comparison boundary. It uses an in-memory item codec and local temp files only. No MySQL, native plugin, or live game data is used.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/008/GameGoldDealHistory.Check.csproj -c Release -p:NuGetAudit=false
```

The source reads and writes a packed file, not SQL. The nested `TUserItem` record layout remains supplied through the existing codec interface.
