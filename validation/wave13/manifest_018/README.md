# Wave13 manifest 018

This validator is scoped to Wave11 task 018 in [`../../wave11/audit-assignments.json`](../../wave11/audit-assignments.json). Its Release project explicitly compiles all ten staged candidates: the four single-candidate PlayScn, PlugEngine, Progress and QR units, plus all six `DesUtils.cs` candidates listed for `Client-HGE/ReadResources/DesUtils.pas`.

`Program.cs` checks the mapped PlayScn coordinate, actor-order, fallback-hit and drop-item paths; the Progress timer, screen-depth and tip-selection behavior; and the PlugEngine load/error/unload lifecycle. It also round-trips all six DES candidates across lengths on both sides of the 8-byte DES and 20-byte chaining boundaries. QR matrix SHA-256 fixtures were printed by the repository's exact `DelphiZXIngQRCode.pas` compiled as Win32 Delphi 37.0; `reference/DelphiQrVectorSource.dpr` and its minimal `Graphics.pas` compile shim reproduce those matrix-only references. The shim is only for satisfying the unit's unused `TBitmap` signatures. Bitmap rendering is checked separately against the staged C# wrapper.

The DES candidates are all included in this strict warnings-as-errors Release build. Source and runtime cross-checks already in the preceding waves cover Launcher ClientDatBuilder (`wave13/manifest_029`), LoginGate (`wave13/manifest_030`), RunGate (`wave12_040`), and the M2Engine compiler-layout observation (`wave12_041`). The Client-HGE and MicroServer source units also pass compilation here; their `DoInit(@KeyB, ...)` reads eight bytes from the address of a four-byte local, so no portable cross-compiler ciphertext contract is asserted for that out-of-bounds stack read.

Run the validator from any directory with:

```powershell
dotnet run --project .\Manifest018.Check.csproj -c Release
```

To regenerate the QR reference vectors with the installed Delphi 37.0 compiler, run from this directory:

```powershell
$delphi = 'C:\Program Files (x86)\Embarcadero\Studio\37.0\bin'
$lib = 'C:\Program Files (x86)\Embarcadero\Studio\37.0\lib\win32\release'
$out = Join-Path $env:TEMP 'wave13_manifest018_qr_vectors'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$source = (Resolve-Path '..\..\..\..\Client-HGE\QRCode').Path
$reference = (Resolve-Path '.\reference').Path
& (Join-Path $delphi 'dcc32.exe') -B -Q '-NSSystem;Winapi' "-U$lib;$source;$reference" "-I$source;$reference" "-E$out" "-N$out" '.\reference\DelphiQrVectorSource.dpr'
if ($LASTEXITCODE -ne 0) { throw "dcc32 failed: $LASTEXITCODE" }
foreach ($case in @(@('HELLO',0),@('#EMPTY',0),@('0123456789',0),@('AB 12',0),@('hello',0),@('A1B2',1),@('A!B',2),@('HELLO',3),@('HELLO',4),@('HELLO',5))) {
  & (Join-Path $out 'DelphiQrVectorSource.exe') $case[0] $case[1]
}
```
