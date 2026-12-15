# TcpListServer project integration audit (Wave 14)

## Result

`TcpListServer.Port.csproj` now compiles every staged TcpListServer-owned C# source that is ready in `staged/TcpListServer`, including its recovered handler and policy slices, and treats compiler warnings as errors. The Release build passes with 0 warnings and 0 errors.

## Delphi project comparison

`TcpListServer.dpr` names `uMainForm` as its sole application unit and includes `TcpListServer.res` and `GameCenter.res`. `TcpListServer.dproj` explicitly references `uMainForm.pas`, `WinSRWLock.pas`, `ServerListData.pas`, and `TcpServer.pas`. All four have corresponding staged C# files and are included in the managed project. The additional `uMainForm.ports.pas` source has no assigned staged candidate; its bytes are identical to `uMainForm.pas`, so it is not compiled a second time.

The project also includes all seven ready C# slices under `RecoveredSlices` and `RecoveredHandlers`: `RunStopButtonPolicy`, `TcpListServerPortPolicy`, `Wave7ServerPortChangePolicy`, `OpenDirectoryShellExecutePolicy`, `TcpServerListReadListClick`, `AutoReadTimerPolicy`, and `MaxSilenceTimeChangePolicy`. Their isolated checks remain the source of behavioral validation for those slices.

Managed dependencies needed by these source files are available from the Windows Forms target, .NET networking/crypto/code-page APIs, and the Windows `kernel32` SRW-lock imports. No additional first-party project reference or source-backed compile item was missing.

## Remaining integration slices

- This project remains a class library and does not translate the Delphi `.dpr` startup sequence (`Application.Initialize`, form creation, and `Application.Run`) into a managed executable entry point.
- The Delphi `.res` resources and `.dfm` design-time resource are not included as managed resources; the staged form constructs its current UI in C#.
- The Delphi-only duplicated `uMainForm.ports.pas` has no candidate and is intentionally excluded; the matching `uMainForm.pas` is the compiled counterpart.

These are application/resource or unconverted-source boundaries, not missing ready C# compile items, and were not altered in this project-file-only audit.

## Validation

- `dotnet build GameOfGeeM2/CSharpPort/TcpListServer.Port.csproj --configuration Release --no-restore -warnaserror` — passed, 0 warnings, 0 errors.
- `dotnet run --project GameOfGeeM2/CSharpPort/validation/wave11/088/TcpListServerForm.Check.csproj --configuration Release -warnaserror` — passed.
- `dotnet run --project GameOfGeeM2/CSharpPort/validation/wave13/manifest_088/Manifest088.Check.csproj --configuration Release -warnaserror` — passed.
