# Wave 14: GameCenter project registration audit

Scope: `GameCenter.Port.csproj` only. Compared its explicit `Compile` items with `GameOfGeeM2/GameCenter/GameCenter.dpr` and `GameCenter.dproj`, then reviewed the staged GameCenter candidates for ownership, completeness, and direct C# project use. No Delphi, C# source, or third-party source files were changed.

## Result

No omitted staged source met the bar for addition to `GameCenter.Port.csproj`: the omitted first-party candidates are isolated recovered behavior slices with no direct reference from the integrated GameCenter C# implementation; the two staged Paradox ports carry upstream GPL/copyright notices and are not concrete dependencies of the C# converter. The project file was left unchanged.

`GameCenter.Port.csproj` passed a strict Release build with warnings treated as errors:

```text
dotnet build GameCenter.Port.csproj -c Release -warnaserror
Succeeded; 0 warnings, 0 errors.
```

## Delphi registration coverage

The current Delphi startup source and project manifest list these GameCenter units: `GMain`, `GShare`, `Grobal2`, `GLoginServer`, `GHeroDB`, `GHeroDBConfig`, `CheckPrevious`, `DataBackUp`, `uSqliteDB`, and `GBDEtoSqlite`. The shared `Common`, `EDcode`, and `HUtil32` units are also listed; the C# project receives their shared compatibility support through `Foundation.csproj`.

Nine of the ten registered GameCenter units have corresponding staged C# files included in `GameCenter.Port.csproj`. The gap is `DataBackUp.pas`: there is no full `DataBackUp.cs` unit. Several `RecoveredSlices` files implement separate policies from its manager/task behavior and from `GMain`, but they are isolated host-facing slices rather than a complete, wired replacement. They remain incomplete and are not added as production compile items without a direct production call site.

`DataBackUp1.pas` is a separate older file that also declares `unit DataBackUp`; it is absent from the current `.dpr` and `.dproj` registration and is not a missing unit for this project. The current application registers `DataBackUp.pas`.

## Candidate disposition

- `RecoveredSlices\BackupFileTraversalPolicy.cs`, `BackupJobRegistry.cs`, `BackupTaskAddPolicy.cs`, `BackupTaskSchedulePolicy.cs`, `DataBackupCopyDirectoryPolicy.cs`, `DataBackupRestorePolicy.cs`, and `DataBackupValidation.cs` remain outside the integrated project. They preserve narrow backup decisions, but the staged tree has no full C# backup manager wired into `GMain`; Delphi timer, VCLZip, file enumeration, and host lifecycle behavior remain outstanding.
- `RecoveredSlices\GameCenterLoginServerWizardStep.cs`, `GameCenterSelectGateWizardValidation.cs`, `GameCenterWizardStep099.cs`, `GameCenterWizardTransition.cs`, and `RunGateStartTogglePolicy.cs` are isolated recovered handlers. No direct reference from the compiled production GameCenter C# sources justifies adding them to this application compile list.
- `ParadoxConv.cs` and `ParadoxDataSet.cs` are staged under the GameCenter folder, but their Delphi counterparts carry upstream GPL and author notices, and they are not direct registrations in `GameCenter.dpr` or `GameCenter.dproj`. The staged `GBDEtoSqlite.cs` deliberately exposes `IParadoxMigrationSource` as a host boundary and does not call either concrete port. They are excluded from this first-party project manifest.
- `GCertServerSet.cs` and `GLoginServerRouteSet.cs` are already compiled by the C# project, but neither unit appears in the current Delphi startup/project registration list. Their presence is an existing extra, not evidence for adding more candidates; this audit left them unchanged.

## Remaining coverage notes

The staged registered-unit sources preserve explicit runtime boundaries: `GMain.cs` leaves startup/configuration services, database preparation, backup execution, and VCL lifecycle to a host; `GBDEtoSqlite.cs` requires host-provided Access/Paradox and SQLite adapters; and `GHeroDB.cs` exposes BDE session/alias operations through an adapter. A clean compile validates this current subset, not a drop-in replacement for the Delphi application.
