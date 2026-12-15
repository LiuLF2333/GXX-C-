# Wave 21 security guard

`SecurityGuard.Check.csproj` is a read-only, fail-closed policy check for the supported Release build surface. It verifies that the explicit production allow-list has no ClientBass/BASS or quarantined checker references, that BASS projects remain outside the allow-list, and that build automation does not invoke `ClientBass.ProjectAudit.Check.dll` or its project.

Run from the workspace root:

```powershell
dotnet run --project GameOfGeeM2/CSharpPort/validation/wave21/security_guard/SecurityGuard.Check.csproj -c Release -p:TreatWarningsAsErrors=true
```

This guard never restores, loads, executes, or builds BASS-bearing projects.
