# Wave 21 server host composition

Wave 21 completed the DBServer runtime boundary and added reusable configuration and transport adapters for LoginGate and SelGate. These components are intentionally injectable: the staged ports do not open sockets or select database credentials until the application host supplies those dependencies.

## DBServer

`DbServerRuntimeComposition` owns provider setup, HumanExport data-source creation, menu invocation, lifecycle hooks, and disposal. The MySQL path reuses `MySqlRoleDatabase` and `HumanExportMySqlDataSource`; callers provide the ADO.NET connection factory and optional initialization/diagnostic hooks. `HumanExportMenuAdapter` creates a fresh modal form for each menu invocation and forwards the DBServer owner.

Validated by `validation/wave21/dbserver_runtime/DbServerRuntimeComposition.Check.csproj`, `humanexport_errors/HumanExport.Errors.Check.csproj`, and `humanexport_menu/HumanExportMenu.Check.csproj`, plus a strict `DBServer.Setting.Port` Release build.

## LoginGate

`LoginGateConfigurationHostAdapter` now composes INI configuration, GeneralConfig presentation, IP-filter persistence, and acceptor-filter injection. The full `ILoginGateHost` contract in `staged/LoginGate/AppMain.cs` still requires the concrete protocol/session/IOCP/GameCenter IPC services and license verification policy; those remain explicit host seams.

## SelGate

`ManagedSelGateServerComposition` owns client-thread, game-server-manager, IOCP-manager, and IOCP-server wrappers. It forwards callbacks and reader acknowledgements, preserves connection status and traffic-counter reset semantics, and disposes owned resources in lifecycle order. Session/configuration/logging/IPC/dialog services are still supplied by the host through `ISelGateRuntime`.

No Pascal or BASS source is modified or built by these checks. The production host must still provide real network endpoints, credentials, and process lifetime policy.
