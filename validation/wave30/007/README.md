# Wave 30 / 007 — SDK UI loader parity audit

Compared `staged/Client-HGE/ClientSdkUiLoader.cs` with the `TryLoadUIFile` implementation in `../../../../Client-HGE/SDK.pas`.

The candidate extension and directory order, executable-directory skip, stream clearing and rewind, per-candidate exception handling, loaded-file reset, and custom-UI fallback flag match the Delphi implementation. No application code change was needed. The existing Wave 23 validator provides sufficient coverage, so no new validator or changes to Wave 23 were made.

Validation reused `validation/wave23/sdk_ui_loader/SdkUiLoader.Check.csproj`:

```powershell
dotnet restore 'validation/wave23/sdk_ui_loader/SdkUiLoader.Check.csproj' --ignore-failed-sources -p:NuGetAudit=false
dotnet run --project 'validation/wave23/sdk_ui_loader/SdkUiLoader.Check.csproj' --configuration Release --no-restore
```

Result: passed with `Wave23 SDK UI loader checks passed.` The restore disables NuGet vulnerability auditing because its online metadata endpoint was unavailable in this environment.
