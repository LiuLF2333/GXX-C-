# Wave 13 / manifest 073

Run from this directory with:

```powershell
dotnet run --project Manifest073.Check.csproj -c Release
```

The Release build treats compiler warnings as errors and compiles all three assigned staged candidates. The checks verify the exact manifest mappings, directly supported empty-form details for `uFrmBaseConfig`, and source-derived category, filtering, and node-data behavior for `uFrmFileList`.

The task maps MicroServer's `DelphiSource/uFrmMain.pas` to `staged/DBServer/uFrmMain.cs`. The candidate's own header identifies `DBServer/uFrmMain.pas`, and the two Delphi units have distinct responsibilities. The validator checks and reports that attribution rather than claiming the DBServer form implements the MicroServer updater form. Wave 13 manifest 025 separately covers the DBServer candidate against its matching Delphi source. No behavior was guessed to fill the MicroServer gap.
