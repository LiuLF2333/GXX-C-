# LoginGate executable

`LoginGate.App.csproj` builds the staged WinForms entrypoint as `GameOfGeeM2.LoginGate.exe`. It has a real in-process local host, so you can run the migrated listener and upstream TCP relay without writing a provider first.

Build and run the local configuration:

```powershell
dotnet build apps/LoginGate/LoginGate.App.csproj -c Release -p:TreatWarningsAsErrors=true
apps/LoginGate/bin/Release/net10.0-windows/GameOfGeeM2.LoginGate.exe --local --config .\Config.ini
```

The `[LoginGate]` section uses the migrated Delphi keys `Count`, `ServerAddr1`, `ServerPort1`, and `GatePort1`. The listener accepts clients on the configured gate port and connects to each configured upstream server. Missing settings are initialized from the same source defaults by the INI manager. The process also loads or creates `BlockIPList.txt` and `BlockIPAreaList.txt` beside the configuration file. Set `CheckNullSession=0` only if you want to disable per-IP connection accounting for an isolated test; the source default enables it.

For deployment composition, the explicit provider entrypoint remains available:

```text
GameOfGeeM2.LoginGate.exe --host <assembly-path> <provider-type>
```

The local host runs the migrated IOCP-compatible socket accept/read/write pipeline, LoginGate session, framing, password/checksum handling, configured upstream reconnect client, IP filter, session timeout manager, logging, and synchronous GameCenter `WM_COPYDATA` adapter. It does not claim the licensed Delphi `VER_TYPE=1` branch: WinLicense verification and the protected protocol-key exchange are not present. It uses the non-license protocol defaults from the Delphi source. General/IP-filter dialog, real GameCenter handle, and account/game server availability still depend on the environment. Configure a reachable LoginSrv or M2 upstream before expecting successful account login/gameplay.

The transport smoke test starts a local upstream listener and client and checks the source wire frames in both directions:

```powershell
dotnet run --project validation/wave25/login_gate_loopback/LoginGate.Loopback.Check.csproj -c Release
```

Client LoginGate frames begin with `#1` followed by the encoded 22-byte command; the app strips the two-byte marker before processing, as `LoginGate/AppMain.pas::UserReadBuffer` does. The upstream frame starts `%A<socket>/#1` and ends `!$`; responses use `%<socket>/#<message>!$` and are relayed to the matching client.

