# RunGate application and M2 control-link test host

Build the Windows executable with:

```powershell
dotnet build apps/RunGate/RunGate.App.csproj -c Release -p:TreatWarningsAsErrors=true
```

Start the visible M2 control-link test window with:

```powershell
apps/RunGate/bin/Release/net10.0-windows/RunGate.App.exe [--config <Config.ini>]
```

With no deployment-host settings, the executable opens the bounded M2 control-link window. It reads `[GameGate] Server1`, `ServerPort`, and `CheckM2ServerTimeOut` from `Config.ini` using Windows profile APIs. It opens a real asynchronous TCP connection and implements the source-backed RunGate version announcement, magic-list request and response, server-check response tracking, client-check heartbeat, timeout, and eight-second reconnect behavior. You can test the protocol against a local M2 server without supplying a deployment DLL.

Use `--m2-link [--config <Config.ini>]` to explicitly select this window and ignore deployment-host environment variables. The default configuration path is `Config.ini` beside the executable; a relative `--config` path is resolved from the working directory.

An external deployment host can supply its own main form and live services:

```powershell
apps/RunGate/bin/Release/net10.0-windows/RunGate.App.exe --host-assembly C:\Deploy\RunGate.Services.dll --host-type Example.RunGateHost
```

The assembly must implement `IRunGateDeploymentHost` from `RunGateProcessBlacklist.Port.dll`, expose a public parameterless constructor, and return a non-null WinForms `Form` from `CreateMainForm()`. The executable initializes WinForms before constructing the host, runs and disposes its main form, then disposes the host. The host owns its configuration and all required services; `--config` is only accepted in M2 control-link mode because the deployment contract has no configuration-path parameter.

Alternatively, set `GAMEOFGEE_RUNGATE_HOST_ASSEMBLY` and `GAMEOFGEE_RUNGATE_HOST_TYPE`. Each explicit host argument overrides its corresponding environment variable. Both values are required when either is selected. Invalid arguments return exit code 2; missing assemblies, unavailable dependencies, constructor/form errors, or a null main form return exit code 1 with a diagnostic. A selected host failure never falls back to the M2 test window. Hosts must reject absent runtime dependencies during construction or `CreateMainForm()`; the loader cannot verify that arbitrary host services implement the game protocol correctly.

Run a deterministic loopback smoke test that creates a local TCP peer and checks the actual bytes exchanged:

```powershell
dotnet run --no-build -c Release --project apps/RunGate/RunGate.App.csproj -- --self-test-m2-link
```

Run the focused host-route validation with:

```powershell
dotnet run -c Release --project validation/wave26/rungate_host/RunGate.HostRoute.Check.csproj
```

The built-in window is **not a complete game gateway**. `MirClientContext.pas` contains roughly 11,000 lines of client packet handling, and the `TRunGateManager` / `TRunGate` gameplay, user tracking, filtering, database sockets, update download, compression, and client forwarding have not been migrated into that bounded runtime. It does not bind the public game-client port; if M2 sends a gameplay packet it logs the unavailable packet path and closes the control connection. Loading an external host does not provide these services automatically: the deployment assembly must implement and validate them. Do not deploy the built-in test window as a game gateway.
