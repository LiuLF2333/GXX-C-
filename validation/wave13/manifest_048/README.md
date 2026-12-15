# Wave13 manifest task 048

Run the source-proven candidate checks with:

```powershell
dotnet run --project GameOfGeeM2/CSharpPort/validation/wave13/manifest_048/Manifest048.Check.csproj -c Release
```

The project builds all five task-048 staged candidates with warnings as errors, checks their assigned source/candidate mapping against `wave11/audit-assignments.json`, and compares focused behavior points with their Delphi units. It also exercises the Delphi-compatible combat-power variable trimming edge cases.
