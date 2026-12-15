# Wave 28 Delphi parity fixes

Wave 28 audited 50 staged files against their first-party Delphi sources. It corrected verified behavior gaps in LoginGate buffering and message widths, WinSock error-state isolation, LoginSrv session routing and INI error reporting, RunGate configuration event order, M2 verification-code defaults, and several UI and data-format boundaries.

The focused fixes cover empty deferred-position batches, both visible hero-state dialogs, DBServer captions and mobile-radio geometry, launcher and inter-server form appearance, byte-delimiter cleanup, CreateChr check-project inputs, `ShortString` payload length, empty-list sort behavior, custom-magic boolean conversion, and note-editor dirty state. Existing checks were updated where their expectations contradicted Delphi behavior. Three older check projects now disable implicit source discovery so generated files under nested `bin` and `obj` directories are excluded.

Run the new Wave 28 checks from `GameOfGeeM2/CSharpPort` with the following PowerShell commands. All listed projects passed Release with warnings treated as errors, except the note-editor check. That check passed in Release, while forcing warnings-as-errors through its `StagedPortableAudit` project reference reports five existing CS0414 warnings for Delphi-compatible fields retained in `IntroScn.cs`.

```powershell
$projects = @(
  'validation/wave28/005/MagneticEmptyDefer.Check.csproj',
  'validation/wave28/007/MirNewUI205HostBehavior.Check.csproj',
  'validation/wave28/018/HUtil32ByteDelimiter.Check.csproj',
  'validation/wave28/020/DbServerMainFormDesigner.Check.csproj',
  'validation/wave28/023/HumanExportLayout.Check.csproj',
  'validation/wave28/027/RunGateStartTogglePolicy.Check.csproj',
  'validation/wave28/028/LauncherDesignerFont.Check.csproj',
  'validation/wave28/030/ClientThread.ReceiveBuffer.Check.csproj',
  'validation/wave28/031/LoginGateRecognitionInt64.Check.csproj',
  'validation/wave28/032/LoginGateProtocolAbi.Check.csproj',
  'validation/wave28/033/WinSock2ThreadLastError.Check.csproj',
  'validation/wave28/034/LoginSrv.CloseSession.Check.csproj',
  'validation/wave28/035/LoginSrvProfileWriteError.Check.csproj',
  'validation/wave28/040/InterServerMsg.FormAppearance.Check.csproj',
  'validation/wave28/041/CustomMagicBooleanIni.Check.csproj',
  'validation/wave28/043/GrobalShortString.Check.csproj',
  'validation/wave28/044/JClassesWave28_044.Check.csproj',
  'validation/wave28/045/M2VerifyCodeDefault.Check.csproj'
)
foreach ($project in $projects) {
  dotnet run --project $project -c Release -p:TreatWarningsAsErrors=true
  if ($LASTEXITCODE -ne 0) { throw "Failed: $project" }
}
dotnet run --project validation/wave28/039/NoteSelectionModified.Check.csproj -c Release
dotnet run --project validation/wave27/m2_verify_code/M2.VerifyCode.Check.csproj -c Release -p:TreatWarningsAsErrors=true
dotnet run --project validation/wave6/services/024/RunGateStartTogglePolicy.Check.csproj -c Release -p:TreatWarningsAsErrors=true
dotnet run --project validation/createchr/CreateChr.Check.csproj -c Release -p:TreatWarningsAsErrors=true
dotnet run --project validation/port_066/UserShopMoneyTotal.Check.csproj -c Release -p:TreatWarningsAsErrors=true
dotnet run --project validation/port_071/Port071.Check.csproj -c Release -p:TreatWarningsAsErrors=true
dotnet run --project validation/port_074/InterServerMsg.Check.csproj -c Release -p:TreatWarningsAsErrors=true
dotnet build GameOfGeeM2.CSharpApps.sln -c Release -m:1 -p:TreatWarningsAsErrors=true
dotnet build StagedPortableAudit.csproj -c Release -m:1
```

The safe application solution built with zero warnings and zero errors. The staged portable audit also built successfully. ClientBass, all BASS-bearing projects, MemoryModule, and the Huorong-quarantined `ClientBass.ProjectAudit.Check.dll` were not built or loaded.
