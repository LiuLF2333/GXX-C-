# Wave 35 / 030 — `dlgSearchText` source-scope review

`M2Engine/Forms/dlgSearchText.pas` is identified in its file header as the SynEdit SearchReplaceDemo original by Michael Hieke, released in 2000. The header carries the Mozilla Public License 1.1 / GPL-2.0-or-later notice and describes the unit as part of the SynEdit component suite. The staged `dlgSearchText.cs` also identifies this upstream source.

This unit is third-party-derived dialog code, so this task made no production changes. It did not audit or modify the SynEdit component implementation. The existing C# search-dialog policy coverage remains available through `validation/port_080/Port080.Check.csproj`.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/port_080/Port080.Check.csproj -c Release -p:NuGetAudit=false
```
