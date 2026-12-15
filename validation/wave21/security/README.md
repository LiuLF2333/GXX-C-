# Wave 21 security/build exclusion check

This check is intentionally read-only. It verifies that the migration README
documents the permanent exclusion of `ClientBass.Port.csproj`, all BASS-bearing
projects, and the Huorong-quarantined `ClientBass.ProjectAudit.Check.dll`.
It also scans build automation files (`.ps1`, `.cmd`, `.bat`, `.yml`, `.yaml`)
for accidental `dotnet build/run/test` or `msbuild` invocations of those
projects. The historical Wave 14 project audit README is excluded from that
scan because it records the commands that must not be rerun.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave21/security/BuildExclusion.Check.csproj -c Release
```

Do not build `ClientBass.Port.csproj`, any BASS-bearing project, or the
quarantined audit checker while the Huorong detection remains unresolved.
