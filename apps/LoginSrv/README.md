# LoginSrv executable

`LoginSrv.App.csproj` builds a real WinForms executable around the staged `LoginSrvMainLifecycle`. Build it with:

```powershell
dotnet build apps/LoginSrv/LoginSrv.App.csproj -c Release -p:TreatWarningsAsErrors=true
```

The executable now includes a built-in LoginSrv host for SQLite deployments. It composes `Logsrv.ini`, `SqliteAccountDB`, the five-minute account/IP feed parser, the MAS server listener, and a managed Gate listener. The built-in Gate path handles gateway open/send/close and keepalive frames, protocol certification, ID/password login against the SQLite account table, login session tracking, and server selection through `!addrtable.txt` and live MAS server status. The bind addresses, database file, and active endpoints are written to the UI log.

Run an isolated loopback profile with a disposable local account for client/gateway integration testing:

```powershell
GameOfGeeM2.LoginSrv.exe --local-test-root .\LoginSrvLocalTest --seed-account testuser --seed-password pass123
```

The account is created only because `--seed-account` and `--seed-password` were explicitly supplied; the local profile binds Gate and MAS to loopback and adds loopback to the test allow-list. `GAMEOFGEE_LOGINSRV_TEST_PORT` selects the Gate port (default `15500`); `GAMEOFGEE_LOGINSRV_TEST_MAS_PORT` selects the MAS port (default `15600`). The profile creates its own `Logsrv.ini`, `DB\Account.DB`, and may be deleted after testing. To test a real game-server route, add a Delphi-format route to `!addrtable.txt` and configure the local MAS game-server port/allow-list.

Without provider arguments, the built-in SQLite host reads the deployed `Logsrv.ini`, `!ServerAddr.txt`, `!UserLimit.txt`, `!addrtable.txt`, and `DisablePassword.txt` from its application directory. For external command-line deployment providers, use:

```text
GameOfGeeM2.LoginSrv.exe --host-assembly <provider.dll> --host-type <Namespace.ProviderType>
```

The external provider path remains available for MySQL and customized service integrations. The built-in host rejects MySQL, remote control (`ControlPort`), login captcha, and secondary-password enforcement at startup instead of claiming to implement those services. Registration, phone login, password recovery, additional account-edit handlers, and GameCenter WM_COPYDATA remain outside the migrated Gate message dispatcher. Servers that rely on those features must keep their Delphi LoginSrv until those handlers and the control/GameCenter bridges are migrated.
