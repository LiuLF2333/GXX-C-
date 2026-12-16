# Wave 33 / 017 — SQLite auction settlement rounding

Compared the implemented auction query and settlement helpers in `staged/M2Engine/SqliteAuctionDB.cs` with `M2Engine/SqliteAuctionDB.pas`. The existing `port_037` validator covers item classification, listing predicates, parameter binding, count/page consistency, and currency underflow behavior.

One numerical mismatch was found in `SellerProceeds`. Delphi's active seller payment expression is `LastBidPrice - Round((LastBidPrice / 100 * nAuctionTaxRate))`. `M2Server.dproj` targets Win32, so Delphi evaluates `/` and then `*` using separate 80-bit Extended intermediate results. Binary64 produced a different tax for a valid small input. I compiled a temporary expression check with the installed Delphi 37.0 Win32 compiler. For `59 / 100 * 50`, Delphi rounds the computed value to 29, while C# binary64 previously rounded to 30.

`SellerProceeds` now models the two Win32 Extended operations with a 64-bit significand and nearest-even rounding after each operation, followed by Delphi's nearest-even `Round` to Int64. The arithmetic model stays local to this settlement helper.

Run the focused Release check from the CSharpPort root:

```powershell
dotnet run --project validation/wave33/017/SqliteAuctionDB.Check.csproj --configuration Release -p:NuGetAudit=false
```

The focused test passed. The existing isolated SQLite compatibility test should also be run after the change:

```powershell
dotnet run --project validation/port_037/SqliteAuctionDB.Check.csproj --configuration Release -p:NuGetAudit=false
```

The old Wave 13 manifest 065 expected `AddCurrencyWithCap(10, -30)` to clamp to zero. Source inspection showed that its Delphi payment path stores the signed result in `Int64`, caps only values above `High(LongWord)`, then assigns to a `LongWord` while `M2Server.cfg` disables range checks (`-$R-`). That narrowing keeps the low 32 bits, so the compatible value is `4294967276`. The manifest assertion was corrected and split into separate checks for rounding, upper-cap behavior, and unchecked negative narrowing. The Delphi source remains unchanged.

This C# file remains a query and calculation slice. It does not implement the full `TSqliteAuctionDB` lifecycle, auction item payload storage, or online player/script integration.
