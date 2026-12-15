# Wave 31 / 007 — GroupItems membership and ordering

Compared `staged/M2Engine/GroupItems.cs` with `../M2Engine/GroupItems.pas`, focusing on `FindIndex`, `Find`, `Add`, `Delete`, and the order in which `Get` appends matching groups.

The Delphi methods search numeric indices by `FLD_INDEX`, search item membership by pointer identity, append items without sorting, and adjust `FRecordCount` only when an add or delete succeeds. The C# implementation preserves these semantics through an ordered list, `ReferenceEquals` for `Find`, and `List.Remove` on `GroupItem`, which currently has the default reference-identity equality behavior. Failed deletes leave both the list and counter unchanged. No production code change was required.

The focused Release validator covers duplicate numeric indices, object identity versus equal field values, insertion order, successful and failed delete count changes, and `Get` appending satisfied groups after existing entries in source order.

Run it from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave31/007/GroupItemsMembership.Check.csproj --configuration Release -p:NuGetAudit=false
```
