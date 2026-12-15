# Artifact safety check

`ArtifactSafety.Check.csproj` performs a read-only inspection of managed DLL
outputs. It checks DOS/PE signatures, accepts the normal x86/x64/ARM64 PE
machines, and prints a SHA-256 hash. It never loads or executes an artifact.

ClientBass/BASS paths and `ClientBass.ProjectAudit.Check.dll` are explicitly
excluded because the ProjectAudit checker was quarantined by Huorong as
`HEUR:VirTool/MSIL.Obfuscator.gen!BA`. This validator does not restore,
regenerate, or bypass antivirus handling for that file.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave21/artifact_scan/ArtifactSafety.Check.csproj -c Release --no-restore
```
