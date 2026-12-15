# Safe build policy

This policy defines the build boundary for the staged Delphi-to-C# migration.
It is intentionally conservative because Huorong quarantined the generated
`ClientBass.ProjectAudit.Check.dll` as
`HEUR:VirTool/MSIL.Obfuscator.gen!BA`.

## Allowed validation

Run only the managed C# projects listed in the root `README.md` build matrix,
plus focused validators under `validation/` and `validation/wave21/` that do
not reference ClientBass or BASS resources. Use Release builds with warnings
treated as errors for production projects:

```powershell
dotnet build GameOfGeeM2\CSharpPort\Foundation.csproj -c Release --no-restore -p:TreatWarningsAsErrors=true
dotnet build GameOfGeeM2\CSharpPort\GameCenter.Port.csproj -c Release --no-restore -p:TreatWarningsAsErrors=true
dotnet build GameOfGeeM2\CSharpPort\DBServer.Setting.Port.csproj -c Release --no-restore -p:TreatWarningsAsErrors=true
```

## Permanently excluded artifacts

Do not build, run, restore, regenerate, or distribute:

- `ClientBass.Port.csproj`;
- `MemoryModule.Port.csproj` (it compiles the shared BASS/DLLLoader sources);
- `validation/clientbass/ClientBass.Check.csproj`;
- `validation/wave14/project_clientbass/ClientBass.ProjectAudit.Check.csproj`;
- `ClientBass.ProjectAudit.Check.dll`;
- any project embedding BASS resources or invoking `DLLLoader`/native BASS.

The exclusion is a security boundary, not an antivirus bypass. Leave any
quarantined file in place and submit the detection to Huorong for review. Do
not disable security software or whitelist the artifact merely to complete a
build. This migration has no requirement to produce a BASS binary.

## Review rule

Before adding a project to an automated matrix, confirm that its project file
does not reference `ClientBass`, `BassDllFiles`, embedded BASS payloads, or a
native loader. If a validator needs to inspect those sources, keep it as a
read-only source review and do not compile or execute its checker assembly.
