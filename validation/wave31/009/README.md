# Wave 31 / 009 — JClasses `CList` parity audit

Compared `staged/M2Engine/JClasses.cs` with `M2Engine/JClasses.pas`, including index validation, capacity growth, notification order, extraction and move behavior, sorting, and all `Assign` operators. The implementation tracks the Delphi behavior in the examined paths. Existing checks cover mutation notifications, nil entries, `Assign` order and the legacy `ListB` overload, virtual error/clear dispatch, and the empty-list sort comparator edge. No source-backed code change was needed.

Release checks passed:

```powershell
dotnet run --project validation/port_065/Port065.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave28/044/JClassesWave28_044.Check.csproj --configuration Release -p:NuGetAudit=false
```

Results were `JClasses CList compatibility checks passed.` and `Wave28/044 JClasses empty-sort compatibility check passed.` The audit setting avoids an unavailable NuGet vulnerability metadata endpoint; these projects use no external package dependencies.
