# Wave 14 — MicroServer project integration audit

## Result

`MicroServer.Port.csproj` now includes both recovered-slice directories alongside the existing staged source and handler globs. This brings three ready C# units into the project: `CacheCandidatePolicy`, `SettingsEditedPolicy`, and `PakPasswordDictionaryPolicy`. The recovered slices have no external project dependencies; they use framework collections, path helpers, and their own host interfaces.

Strict validation passed:

```text
dotnet build MicroServer.Port.csproj --no-restore --configuration Release -warnaserror
0 warnings, 0 errors
```

The port's explicit `staged\Common\CheckUnit.cs` is the dependency used by `uMicroProto.cs`. `uPakPwd.cs` dependencies `UnitDes`, `DesUtils`, and `AESUtils` are covered by the existing vendor crypto glob. The added recovered slices have no further staged dependencies.

## Delphi registration coverage and gaps

The audited source is `GameOfGeeM2\MircroServer\DelphiSource\UpdateServer.dpr` plus its `.dproj`. The DPR registers seven forms. The DPROJ additionally lists its support units and four crypto units (`UnitDes`, `UnitHash`, `AESUtils`, `DesUtils`). Existing project globs already compile ready staged ports for the cache, directory walk, file list, client path dialog, IP filter, micro protocol, updater gate, pak password, port listener, protect-file manager, share data, and three crypto units.

The following registered sources have no project-ready staged C# counterpart for this MicroServer port:

- `uFrmMain.pas`: only staged Pascal port source is present; recovered handler/policy slices exist, but the main form C# unit is absent.
- `uFrmSafeFilter.pas`: only staged Pascal port source is present; the C# `uFrmSafeFilter.cs` under the RunGate staging tree is a different application and is not pulled into this project.
- `UnitHash.pas`: no corresponding staged MicroServer `UnitHash.cs` exists. The `UnitHash.cs` under Launcher staging is an unrelated unit. Current staged `DesUtils.cs` and `UnitDes.cs` build without it.

These were left out because there is no ready corresponding staged C# source to include. The older-style `MirUpdateGate.dpr/.dproj` in the same DelphiSource folder registers a separate x86 utility and is outside the audited `UpdateServer` integration.
