# Wave 22 validation

Wave 22 continues the staged Delphi-to-C# migration with focused checks for
GameCenter backup behavior and validator hygiene. The checks in this directory
are deliberately source-backed and use explicit compile items; generated
`bin`/`obj` trees are never part of the validator inputs.

## Current checks

| Area | Project | Coverage |
| --- | --- | --- |
| GameCenter recursive copy | `backup_copy_edges/BackupCopyEdges.Check.csproj` | Recursive directory attributes, trailing separators, empty sources, and `.`/`..` filtering. |
| GameCenter copy adapter | `backup_copy_adapter_edges/BackupCopyAdapterEdges.Check.csproj` | File-copy adapter exception boundaries, destination creation, and current-directory restoration. |
| GameCenter timer dispatch | `gamecenter_timer/GameCenter.TimerDispatch.Check.csproj` | One-second timer interval, disabled startup state, tick dispatch, counter updates, and disabled-timer behavior. |
| GameCenter ZIP edges | `gamecenter_zip_edges/GameCenter.ZipEdges.Check.csproj` | Archive duplicate-name, empty-source, timestamp/update, and setup/error boundaries. |
| GameCenter BackConfig persistence | `gamecenter_backconfig/GameCenter.BackConfig.Check.csproj` | Delphi-compatible `BackConfig.txt` defaults, ACP persistence, and AutoStart round trips. |
| GameCenter backup persistence | `gamecenter_persistence/GameCenter.BackupPersistence.Check.csproj` | `BackList.txt` task keys, defaults, row filtering, and round-trip behavior. |
| GameCenter backup schedule | `gamecenter_schedule/GameCenter.Schedule.Check.csproj` | Daily/interval scheduling and due-time boundary behavior. |
| GameCenter INI compatibility | `gamecenter_ini/GameCenter.Ini.Check.csproj` | Windows ACP and Delphi profile-file parsing/writing behavior. |
| GameCenter ClearServer rebasing | `../wave21/clearserver_config/ClearServer.Config.Check.csproj` | `MyGetTxt`, `MyGetFile`, and `MyGetDir` defaults, persistence, and case-insensitive old-root rebasing. |
| GameCenter backup path migration | `../wave21/gmain_rebase/GMain.Rebase.Check.csproj` | Old/new root validation, partial `BackList.txt` writes, and Delphi path-replacement behavior. |
| GameCenter lifecycle composition | `../wave21/gamecenter_composition/GameCenterBackupComposition.Check.csproj` | Task synchronization, start/stop/clear/dispose ownership, and timer-backed host mapping. |
| GameCenter configuration lifecycle | `../wave21/gamecenter_config/GameCenter.ConfigLifecycle.Check.csproj` | Initialization order, `BackList.txt` filtering, startup timer, delayed cleanup, and disposal. |
| GameCenter default tasks | `../wave21/gamecenter_default_tasks/GameCenterDefaultBackupTask.Check.csproj` | Delphi default backup sources, destination, schedule, mode, start, and compression values. |
| Client-HGE WZL archive | `wzl_archive/WzlArchive.Check.csproj` | WZL/WZX metadata/index parsing, palette injection, DIB row normalization, and shared archive projection. |
| M2 persistence boundary | `m2_data/M2Data.Persistence.Check.csproj` | SQLite bulk child-row semantics, item-property persistence gates, MySQL keepalive, reversed auction-price bounds, and focused persistence-manifest presence. |
| Validator hygiene | `validator_audit/ValidatorAudit.Check.csproj` | Rejects non-BASS validation projects that mix explicit `Compile` items with SDK default compilation. |

The Wave 22 tree also includes focused checks for Client-HGE WinSock address/
protocol/QoS behavior, GameImages full-sweep timing, DBServer and SQLite
HumanExport ACP/query boundaries, SelGate session edges, ObjDummy movement,
and validator project hygiene. Each project is explicit-compile and can be
run by the command below; the table above highlights the GameCenter work
that depends on the Wave 21 composition adapters.

Run the checks from `GameOfGeeM2/CSharpPort`:

```powershell
Get-ChildItem validation/wave22 -Recurse -Filter *.csproj |
  Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' } |
  ForEach-Object { dotnet run --project $_.FullName -c Release --no-restore }
```

The migration remains staged. Full `ObjDummy`/`CustomActor` gameplay host
composition, the complete Client-HGE SDK unit, and several VCL application
composition roots remain explicit host boundaries documented in Wave 21.

ClientBass, all BASS-bearing projects (including `MemoryModule.Port`), and the
quarantined `ClientBass.ProjectAudit.Check.dll` are permanently excluded from
these checks. No validator in this directory loads or executes those artifacts.


