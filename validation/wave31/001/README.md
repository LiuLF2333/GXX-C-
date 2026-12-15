# Wave 31 / 001 — Box prize exception result parity

Compared `M2Engine/Boxs.pas` `TBoxsList.GetBoxsItem` with `staged/M2Engine/Boxs.cs` `BoxList.GetBoxItem`.

Delphi assigns `Result := Box.BoxSet` before selecting and materializing the item, then catches failures without resetting that return value. The C# catch block previously returned `default`, losing the box settings after a later operation failed. The implementation now preserves the last assigned result while logging the exception.

The isolated Release check throws from `IsOverlapItem` after the box settings and client-item fields have been written. It verifies the return value, partial client-item state, and logged message.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave31/001/BoxGetItemException.Check.csproj --configuration Release -p:NuGetAudit=false
```

The broader existing Boxs check is `validation/port_054/Port054.csproj` and the source-backed inventory is `validation/wave13/manifest_041/Manifest041.Check.csproj`.
