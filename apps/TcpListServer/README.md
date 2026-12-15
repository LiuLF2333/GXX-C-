# TcpListServer app

This target starts the staged WinForms list server for local protocol/client testing. It reads/writes `Setup.ini` and file-list assets under its application directory. The app target explicitly binds to `127.0.0.1`; the reusable `TcpListServer.Port` form retains the Delphi all-interface default.

Build:

```powershell
dotnet build apps/TcpListServer/TcpListServer.App.csproj -c Release -p:TreatWarningsAsErrors=true
```

This target does not include BASS or native audio/plugin loading.
