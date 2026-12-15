# Wave 30 / 003 — CheckProcessModules file sharing

Compared `staged/Client-HGE/CheckProcessModules.cs` with `Client-HGE/CheckProcessModules.pas` and `Common/MD5Util.pas`.

Result: `WindowsProcessModuleApi.GetFileMd5` now opens files with `FileShare.ReadWrite`, matching the Delphi `CreateFile` flags `FILE_SHARE_READ or FILE_SHARE_WRITE`. The prior `File.OpenRead` shared only reads, so an in-progress module updater holding a write handle could cause hashing to fail and return the empty-file digest.

Validation: `dotnet run --project validation/wave30/003/CheckProcessModulesShareMode.Check.csproj --configuration Release -p:RestoreIgnoreFailedSources=true` passed. The test holds a compatible write handle while hashing and verifies that the actual lowercase MD5 is returned.

Sources: `Client-HGE/CheckProcessModules.pas`, `Common/MD5Util.pas`
Target: `staged/Client-HGE/CheckProcessModules.cs`
