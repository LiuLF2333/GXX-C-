# Wave 38 / 001 — JClasses `CList` boundary audit

This focused Release validator compares source anchors in `M2Engine/JClasses.pas`
and `staged/M2Engine/JClasses.cs`, then runs the staged managed implementation
against isolated in-memory checks. It covers the three capacity-growth bands,
`Count` growth and shrink notification order, nil-item extraction, equal-index
`Move` behavior, and the legacy `ListB` overload anchor.

The broader `CList` operations and notification behavior are already exercised by
`validation/port_065` and `validation/wave13/manifest_056`. Empty and singleton
sort behavior is covered by `validation/wave28/044` and `validation/wave9/046`.
This check introduces no production change and does not load native libraries,
services, or project data.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave38/001/CListWave38_001.Check.csproj --configuration Release -p:NuGetAudit=false
```
