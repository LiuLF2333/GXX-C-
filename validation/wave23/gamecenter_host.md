# Wave 23 GameCenter host boundaries

This note records the GameCenter host seams reviewed in Wave 23. The unit slices and policies remain source-backed; deployment code supplies the application-owned paths, form lifetime, and configuration store.

## Covered checks

- `gamecenter_ini_adapters/GameCenter.IniAdapters.Check.csproj` compares both Win32 Unicode profile adapters, signed decimal and `$` hexadecimal integer parsing, section enumeration, Boolean persistence, and Unicode paths.
- `default_backup_composition` checks Delphi's two default backup rows, refresh-before-save order, and empty-list-only creation.
- Wave 22 `gamecenter_backconfig`, `gamecenter_persistence`, `gamecenter_timer`, `gamecenter_schedule`, and `clearserver_config` cover persistence, timer dispatch, schedule boundaries, and ClearServer rebasing.

## Remaining application wiring

The Delphi `btnSetPathClick` flow rewrites the game root, SQLite filename, ClearServer path sections, BackList source/destination paths, and DBServer/LogSrv configuration paths. The staged migration exposes these operations as policies; a real GameCenter host must call them when the executable directory changes and then refresh the visible task list.

`ReloadConfig` now refreshes `EmbeddedWindowEnabled` from the loaded configuration. Backup persistence and default-task policies remain injectable so a host can bind them to its actual `BackList.txt` store, database-preparation callback, timer, and WinForms form lifetime.

All checks use explicit compile items and exclude generated `bin`/`obj` trees. ClientBass, BASS-bearing projects, and the quarantined `ClientBass.ProjectAudit.Check.dll` are excluded from every migration check.
