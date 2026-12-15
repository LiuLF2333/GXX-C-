# Wave 14 LogDataServer project manifest audit

Scope: `LogDataServer.Port.csproj` compile-item inventory versus
`GameOfGeeM2/LogDataServer/LogDataServer.dpr` and `LogDataServer.dproj` unit
registration. This audit made no Pascal edits and no C# behavior edits.

## Manifest change

The project had explicit compile items for the six principal staged files and
`Wave9_027_RemoteQueryDeleteSelectionPolicy.cs`, but omitted three ready,
source-owned staged recovery slices. The project now includes:

- `staged/LogDataServer/RecoveredSlices/LogManagePathPolicy.cs`
- `staged/LogDataServer/RecoveredSlices/SearchActionPolicy.cs`
- `staged/LogDataServer/RecoveredSlices/Wave9_052_ThreadPoolLifecyclePolicy.cs`

All staged `LogDataServer` C# sources are now represented in the explicit
manifest, including its four recovered slices. The project keeps
`EnableDefaultCompileItems=false`, so this list remains authoritative.

## Delphi registration comparison and remaining gaps

The DPR `uses` list and dproj `DCCReference` items agree on the application
units: `LogDataMain`, `LDShare`, `LogManage`, `ThreadPool`, `FileSearchPool`,
and `uFrmRemoteQuerySetting`. The DPR additionally names shared units
`HUtil32`, `Grobal2`, and `Common`. The C# project compiles the five staged
LogDataServer units that have direct staged counterparts (`LogDataMain`,
`LDShare`, `LogManage`, `FileSearchPool`, and `uFrmRemoteQuerySetting`).

`ThreadPool.pas` remains a file-level port gap: there is no staged
`ThreadPool.cs` or complete `TPoolManager`/`TPoolThread` implementation. The
manifest includes the ready `Wave9_052_ThreadPoolLifecyclePolicy.cs`, which
documents/test-enables selected base lifecycle rules and explicitly does not
claim to implement the abstract pool/worker system. `FileSearchPool.cs` uses a
managed worker queue in place of the Delphi pool, so that is also a behavior
and integration difference to review when exact worker scheduling, pool
property exposure, or the VCL synchronization model matters.

The DPR's `HUtil32`, `Grobal2`, and `Common` are shared Delphi dependencies,
not LogDataServer-owned files. C# counterparts are staged under
`staged/Common`, outside this project manifest. The LogDataServer C# files
provide their required local behavior through port code and host abstractions;
this audit did not add the unrelated shared source files or change their
behavior.

`uFastFileStream.cs` is included as a staged LogDataServer source, but its
Delphi `uFastFileStream.pas` is not registered in this DPR/dproj's unit list.
Its inclusion is therefore an additional staged module source, not a missing
DPR registration. The DPR's resource and VCL application startup are likewise
Delphi shell concerns, not C# compile items.

Other explicit host/integration differences are documented in the staged
sources: `LogDataMain.cs` exposes runtime services and callbacks in place of
the VCL form, Delphi global state, and `WM_COPYDATA` shell; the settings and
log-management forms use host interfaces/WinForms adapters. These are not
resolved by a project manifest edit.

## Verification

Strict Release build command, run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build LogDataServer.Port.csproj -c Release -warnaserror `
  -p:BaseOutputPath=validation/wave14/project_logdata/bin/ `
  -p:BaseIntermediateOutputPath=validation/wave14/project_logdata/obj/ `
  -p:RestoreIgnoreFailedSources=true
```

Result: succeeded; 0 warnings, 0 errors. Captured output is in
`build-release-warnings-as-errors.log`.
