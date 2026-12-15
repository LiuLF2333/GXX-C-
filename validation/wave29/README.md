# Wave 29 Delphi parity and host integration

Wave 29 reviewed 50 staged files against their first-party Delphi units. Existing behavior was retained where source and validators matched. Source-backed fixes covered the following boundaries.

- `uIpFilter` now stops at the first Winsock-compatible ASCII whitespace byte, including tabs and line separators. Its validator compares the managed parser with `ws2_32!inet_addr` and verifies that the Delphi loader trims complete lines before parsing.
- `IODataPool` removes the first idle buffer, preserving Delphi list traversal and reuse order.
- The RunGate process-blacklist and SelGate General Options forms now preserve their DFM font family, size, and charset.
- GameCenter's directory button now uses `GameCenterPathSetupController`. The production Win32 INI adapter enumerates section keys, allowing the existing path policy to rewrite ClearServer entries alongside SQLite, BackList, and available server INI paths.

Run the focused Wave 29 checks from `GameOfGeeM2/CSharpPort`.

```powershell
$projects = @(
  'validation/wave29/041/IpFilterInetAddrWhitespace.Check.csproj',
  'validation/wave29/042/IODataPoolReuseOrder.Check.csproj',
  'validation/wave29/046/ProcessBlacklistFont.Check.csproj',
  'validation/wave29/047/SelGateGeneralOptionsFont.Check.csproj',
  'validation/wave29/051/GameCenterPathSetupHost.Check.csproj'
)
foreach ($project in $projects) {
  dotnet run --project $project -c Release -p:TreatWarningsAsErrors=true
  if ($LASTEXITCODE -ne 0) { throw "Failed: $project" }
}
dotnet build apps/GameCenter/GameCenter.App.csproj -c Release -m:1 -p:TreatWarningsAsErrors=true
```

All five focused checks passed with warnings treated as errors. The GameCenter WinExe also built with zero warnings and errors. `StagedPortableAudit.csproj` reports five existing CS0414 warnings for Delphi-compatible IntroScn fields when `TreatWarningsAsErrors=true`; the normal Release build succeeds. The full safe application solution remains the strict build entry point. ClientBass, BASS-bearing projects, MemoryModule, and the quarantined ProjectAudit DLL remain outside build and runtime validation.
