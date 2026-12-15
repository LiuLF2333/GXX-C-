# Wave 14: DBServer setting project audit

Scope: `DBServer.Setting.Port.csproj` only. Compared its explicit compile manifest with `DBServer.dpr`, `DBServer.dproj`, all root candidates in `staged/DBServer`, and existing source-level checks. No Pascal sources or staged C# candidates were edited.

## Result

Added the two omitted, DBServer-owned transport/protocol candidates `SelectClient.cs` and `ServerClient.cs`. Both Delphi units are registered by the DBServer program and project, both have staged C# candidates, and their provider/database operations are exposed through host interfaces. The existing Wave 13 manifest-024 check exercises select-client protocol behavior and server-client framing. No provider package or database UI dependency was introduced.

`DBServer.Setting.Port.csproj` now explicitly compiles 19 of the 21 root DBServer staged candidates and three recovered policy slices. The project remains a managed subset; this audit did not try to assemble the Delphi application or claim application parity.

## Delphi comparison and owned omissions

`DBServer.dpr` registers 22 units: 17 from `DBServer` and five shared/external units (`SDK`, `uFrmDataManager`, `Grobal2`, `EDcode`, and `HUtil32`). `DBServer.dproj` also lists `CheckUnit` and `MemoryStreamEx`. All 21 Pascal units physically in `DBServer` have same-name root C# candidates under `staged/DBServer`; four (`AddrEdit`, `CreateId`, `FDBexpl`, and `PlugIn`) are candidates beyond the program's direct uses list.

Two owned candidates remain out of this setting project:

- `uFrmMain.cs` ports the main application form and depends on the broad `IDbServerRuntime` host boundary for configuration, DB initialization, protocol dispatch, service lifecycle, and other app services. It is compiled separately by the existing `validation/wave13/manifest_025` check. It is not part of this settings/runtime-support project manifest.
- `uFrmRoleDataEdit.cs` is database editing UI whose persistence and packed-record serialization are supplied by required `IRoleDataPersistence` and `IRoleDataBinaryCodec` adapters. The full Delphi record codec is not available here. Keeping this UI out avoids implying that the incomplete provider/data integration is ready for the project.

The external `LoginSrv\uFrmDataManager.pas` is registered by Delphi but has no matching DBServer staged candidate. Shared Delphi units and project files (`SDK`, `Grobal2`, `EDcode`, `HUtil32`, `CheckUnit`, `MemoryStreamEx`) are not root DBServer candidate omissions and remain integration boundaries outside this manifest audit.

The project also includes the three already recovered policy slices `Wave9_003_CreateChrInputPolicy`, `Wave9_063_AutoCleanClockSamplingPolicy`, and `Wave9_056_ManualRankingRefreshPolicy`, which are intentionally narrower units than a Delphi application form.

## Validation

From `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build DBServer.Setting.Port.csproj -c Release -warnaserror
dotnet build validation/wave13/manifest_024/Manifest024.Check.csproj -c Release -warnaserror
dotnet run validation/wave13/manifest_024/Manifest024.Check.csproj -c Release -warnaserror
dotnet run validation/wave13/manifest_025/Manifest025.Check.csproj -c Release -warnaserror
```

All succeeded. The project Release build and manifest-024 build reported 0 warnings and 0 errors; the runtime checks reported `Wave13 manifest 024 Release checks passed.` and `Wave13 manifest 025 DBServer behavior checks passed.`
