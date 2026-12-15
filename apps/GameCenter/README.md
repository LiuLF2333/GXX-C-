# GameCenter executable

Build a strict Release executable:

```powershell
dotnet build apps/GameCenter/GameCenter.App.csproj -c Release -p:TreatWarningsAsErrors=true
```

Launch `GameCenter.App.exe` beside an existing `Config.ini`, or pass its absolute/relative path with `--config <Config.ini>`. The app now has a built-in local host: it reads/writes the Windows profile INI files, logs to `GameCenter.log`, checks an existing SQLite game database using the migrated schema routine, loads and runs the migrated backup scheduler, and starts/stops configured child processes. The “自动设置服务器目录” button confirms the change, then rebases the main configuration, ClearServer entries, BackList paths, and available server INI paths to the executable directory. No provider DLL is needed for those features.

For the built-in database check, set `[GameConf] UseSqliteDB=1` and point `SqliteDBName` at an existing database. The port intentionally refuses to create an empty database and does not migrate BDE/Paradox files. The checked SQLite schema must contain the legacy `StdItems`, `Monster`, and `Magic` tables. A failed database check disables child-process launch and is recorded in `GameCenter.log`.

The process runner reads `Processes.ini` from the executable directory. Each enabled service named by `Config.ini` must have a matching section. `File` is required; `Directory` defaults to the executable's directory, and `Arguments` may contain `{MainWindowHandle}`, `{X}`, `{Y}`, and `{DoubleLine}` substitutions. The entire enabled service list is validated before the first process is started.

Example for one C# service and one local test helper:

```ini
[DBServer]
File=DBServer\GameOfGeeM2.DBServer.exe
Directory=DBServer
Arguments=--sqlite "D:\\TestData\\roles.db" --port 6000 --gate-port 5100

[LoginGate]
File=LoginGate\GameOfGeeM2.LoginGate.exe
Directory=LoginGate
Arguments=--host "LoginGate\\DeploymentHost.dll" Example.LoginGateProvider
```

Create sections only for the services enabled by `Config.ini` (DBServer, LoginServer, LogServer, M2Server, RunGate/RunGate1…, SelGate, SelGate1, LoginGate, LoginGate1). Arguments are passed as written to the child process; use the substitutions where the selected service expects the legacy parent-window and position arguments. Configure C# child applications with their required deployment settings and providers. Process creation is logged separately from service readiness: the current GameCenter host monitors process exits, but it does not speak each service's readiness protocol or reproduce the full Delphi WM_COPYDATA control exchange.

Close requests and the stop button close child windows where possible, then terminate remaining process trees after `dwStopTimeOut` (bounded at two minutes). Review service logs if a process does not become protocol-ready. Use the following non-UI check to validate an INI and every enabled service path without starting processes:

```powershell
apps/GameCenter/bin/Release/net10.0-windows/GameCenter.App.exe --check-config <Config.ini>
```

`validation/wave25/gamecenter_app/Config.smoke.ini` is a small fixture for that command. The editable visual tree is in `staged/GameCenter/GameCenterMainForm.Designer.cs`, paired with `GMain.cs` as a normal WinForms partial class in `GameCenter.Port.csproj`; `GameCenterMainForm.resx` contains all 11 button glyphs, the hidden About bitmap, and 26 Delphi hints. The designer mirrors all 19 pages and 353 visible component objects in `GameCenter/GMain.dfm`; `--preview-ui` opens it without loading configuration or starting services, and `--check-ui` verifies the page/control structure, key styles, image, hints, and glyphs. Third-party Raize controls are represented by standard editable WinForms controls, so their themed borders and some spin/button details differ from Delphi. The seven service selection checkboxes on the main page now reflect and update Config.ini-backed startup flags. RunGate instance checkboxes and the wizard, backup, and cleanup controls remain visual until their configuration-generation and event flows are ported. A complete game deployment still needs the actual C# service hosts, their protocol readiness adapters, and real game data.
