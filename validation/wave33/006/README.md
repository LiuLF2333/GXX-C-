# Wave 33 / 006 — ClientPickItemsCfg boundary audit

Compared `M2Engine/ClientPickItemsCfg.pas` with `staged/M2Engine/ClientPickItemsCfg.cs`, including packed-word layout, sorting keys, duplicate retention, search, flag queries, odd-length payload behavior, and the byte-span overload boundary.

The source masks to a 14-bit item key and subtracts the requested `Integer` key to determine search order. The Delphi M2Engine build uses unchecked 32-bit arithmetic. C# now explicitly uses `unchecked` for that subtraction so a caller passing `Int32.MinValue` or another out-of-domain key retains the source's comparison behavior even when the project enables checked arithmetic. Such keys cannot match any packed entry.

The quicksort's pivot correction and duplicate handling match the Pascal routine. Odd payload lengths return before replacing the old item array. No changes were needed for packing, flags, or sorting.

Run from the CSharpPort root with:

```powershell
dotnet run --project validation/wave33/006/ClientPickItemsBoundary.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/client_pick_items/ClientPickItemsCheck.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave8/063/NegativeOddBufferLength.Check.csproj --configuration Release -p:NuGetAudit=false
```

The focused boundary and existing ClientPickItems checks passed on the current host.
