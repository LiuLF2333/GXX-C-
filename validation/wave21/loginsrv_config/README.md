# LoginSrv config loader validation

`LoginSrv.ConfigLoader.Check.csproj` validates the staged C# `Logsrv.ini` loader against `LoginSrv/LMain.pas`: initialization and teardown ownership, default materialization of missing `Server`/`DB`/`DataSaveDB` keys, Delphi `ReadInteger`/`ReadBool` fallback semantics, existing-value retention, and nonzero `EnabledL2Password` handling.

```text
dotnet run --project LoginSrv.ConfigLoader.Check.csproj -c Release --no-restore
```
