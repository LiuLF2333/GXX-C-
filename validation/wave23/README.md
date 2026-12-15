# Wave 23 validation

Wave 23 continues the staged Delphi-to-C# migration with focused host-boundary audits and source-backed compatibility checks. Every validator uses explicit compile items and excludes generated `bin`/`obj` trees.

## Current checks

| Area | Project | Coverage |
| --- | --- | --- |
| GameCenter INI adapters | `gamecenter_ini_adapters/GameCenter.IniAdapters.Check.csproj` | Compares the Unicode profile-file adapters, signed and `$` hexadecimal `StrToIntDef` parsing, section enumeration, Boolean persistence, and Unicode paths. |
| DBServer HumanExport runtime | `../wave21/dbserver_runtime/DbServerRuntimeComposition.Check.csproj`, `../wave21/humanexport_menu/HumanExportMenu.Check.csproj` | Provider-neutral runtime factory, explicit initialization hooks, owner forwarding, fresh modal form instances, and missing-provider failures. |
| SQLite HumanExport | `../wave22/sqlite_humanexport/Sqlite.HumanExport.Check.csproj` | Delphi-compatible level/phone queries, distinct and bound-number filters, shared connection access, and empty-result error handling. |
| SQLite lifecycle | `../wave22/sqlite_lifecycle/SqliteRoleLifecycle.Check.csproj` | Initialization/finalization, transaction serialization, rollback boundaries, and HumanExport read locking. Existing SQLitePCLRaw advisories are restore-time metadata only. |
| DBServer role queries | `../wave22/role_queries/RoleQueries.Check.csproj` | Account/role search columns, level/phone parameter order, Hero/Human joins, and database exception semantics. |
| DBServer SelectGate dialog | `../wave22/dbserver_select_gate/DbServer.SelectGate.Check.csproj` | Main-form owner propagation, modal lifetime, injected dialog factory, and runtime hook invocation. |
| DBServer log ACP | `../wave22/dbserver_log_acp/DbServer.LogAcp.Check.csproj` | Delphi process-ACP log persistence and non-UTF8 compatibility. |
| GameCenter path setup | `../wave23_gamecenter_path/GameCenter.PathSetup.Check.csproj` | Delphi `btnSetPathClick` path rebasing and INI update order for GameConf, SQLite, ClearServer, BackList, and server configs. |
| GameCenter default backup composition | `default_backup_composition/GameCenter.DefaultBackupComposition.Check.csproj` | Default task creation, persisted task order, and refresh-before-save lifecycle. |
| GameCenter backup host lifecycle | `../wave23_gamecenter_host/GameCenter.HostBackup.Check.csproj` | Backup start/clear/dispose binding, BackList persistence, and config refresh behavior. |
| CustomActor host binding | `../wave23_customactor_host/CustomActor.Host.Check.csproj` | Scoped runtime binding, actor creation, disposal, and restoration of the previous runtime. |
| M2 data composition | `m2_data_composition/M2Data.Composition.Check.csproj` | Explicit SQLite/MySQL provider selection, initialization failure, keepalive, and disposal. |
| M2 protocol/ABI | `m2_protocol/M2.Protocol.Check.csproj` | Delayed-message flags, ACP payload bytes, embedded NUL, `BuffLen`, and x64 `TProcessMessage` layout. |
| Late message replacement | `object_messages_late/ObjectMessages.Late.Check.csproj` | Zero-delay update replacement preserves Delphi `LateDelivery` state. |
| Update transport host | `update_host/Update.Host.Check.csproj` | Timeout/retry order, late responses, reconnect scheduling, and tick wrap. |
| WIS archive integration | `wis_archive/WisArchive.Check.csproj` | Common image archive projection, palette/origin/row layout, and resource disposal. |
| SDK UI loader | `sdk_ui_loader/SdkUiLoader.Check.csproj` | Candidate order, stream clearing, fallback, and failure semantics for `TryLoadUIFile`. |
| DBServer SelectGate binding | `dbserver_select_gate_binding/DbServer.SelectGate.Binding.Check.csproj` | Route lookup, owner forwarding, modal lifetime, and callback wiring. |
| DX button assignment | `dxbutton/DxButton.Assign.Check.csproj` | Delphi `Assign` field coverage, callback order, mouse events, and draw alignment. |
| DX MainBottom defaults | `dxmainbottom_defaults/DxMainBottom.Defaults.Check.csproj` | Writable image property, change notification, and null-resolver preservation. |
| DX component ABI | `dx_components_abi/DxComponents.Abi.Check.csproj` | Event delegates, packed record layout, and component ABI anchors. |

Run the available checks from `GameOfGeeM2/CSharpPort`:

```powershell
Get-ChildItem validation/wave23 -Recurse -Filter *.csproj |
  Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
  ForEach-Object { dotnet run --project $_.FullName -c Release }
```

The migration remains staged; this wave does not claim that the Delphi applications have been fully replaced. GameCenter has a `GameCenterPathSetupPolicy` for the source-backed `btnSetPathClick` path/update order, a backup composition adapter, default-task composition, and `ReloadConfig` synchronization for `EmbeddedWindowEnabled`. Wave 29 connects the directory button in the built-in application host and adds ClearServer key enumeration to its Win32 profile-INI adapter, with an end-to-end host-boundary check. DBServer now has MySQL and SQLite runtime factories, synchronized SQLite HumanExport reads, and SelectGate dialog composition; production credentials, concrete provider factories, socket policy, menu registration, and the real WinForms main-form lifetime remain deployment choices and are not hardcoded.

RunGate startup and timer/update slices are validated, while the full `uFrmMain` still needs deployment-provided manager, DB socket, download worker, and online-list composition. M2 `CustomActor` has a scoped runtime host binder; `ObjDummy` still requires the real `IObjectRuntime`/`IPlayObjectRuntime` gameplay graph and is not given fake defaults. SDK/WinSock/resource slices have validators, but the full renderer, resource-handle, socket, and application message-loop host remains incomplete.

ClientBass, all BASS-bearing projects (including `MemoryModule.Port`), and the quarantined `ClientBass.ProjectAudit.Check.dll` are permanently excluded. No validator in this directory builds, loads, or executes those artifacts.
