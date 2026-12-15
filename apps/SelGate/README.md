# SelGate application

Build:

```powershell
dotnet build apps/SelGate/SelGate.App.csproj -c Release -p:TreatWarningsAsErrors=true
```

Run `SelGate.App.exe` from a directory containing `Config.ini` to use the built-in C# host. It loads the Delphi-compatible profile settings and IP lists, starts the managed client listener and upstream game-server connection, and forwards the original encoded character-selection packets. The default configuration selects upstream `127.0.0.1:5100` and client port `7100`; the listener binds to all IPv4 interfaces, as the Delphi service does. Edit `[SelGates_iocp]` before launch to match your test servers and available ports. The application writes `SelGate.log`, `DataLog`, and the two IP list files in its working directory.

GameCenter `WM_COPYDATA` messages are sent only when launched with the parent window handle as the first argument, matching the Delphi command-line convention. General settings and packet-rule forms use the built-in managed adapters. An alternate deployment composition can still be loaded with `SelGate.App.exe --host <provider-assembly> <fully-qualified-provider-type>`; the provider must implement `ISelGateRuntimeProvider`.

The local TCP regression check exercises the actual accept loop and both forwarding directions:

```powershell
dotnet run --project validation/wave25/selgate_loopback/SelGate.Runtime.Loopback.Check.csproj -c Release -p:TreatWarningsAsErrors=true
```

It verifies the upstream `%S` handshake, client `%O` registration, unchanged encoded `CM_QUERYCHR` forwarding, and one upstream response forwarded to the client. Use real server/client captures for broader protocol verification.
