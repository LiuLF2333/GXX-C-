The two hard-coded ciphertext/plaintext fixtures in `Program.cs` come from the RunGate Delphi units, not from the C# port. `DelphiDesVectorSource.dpr` calls the repository's `RunGate-NewIOCP2/DesUtils.pas` and `DesNew2.pas` with the exact test inputs and prints the reference outputs.

To regenerate the reference values with the installed Delphi 12 compiler, run from this directory:

```powershell
$delphi = 'C:\Program Files (x86)\Embarcadero\Studio\37.0\bin'
$temp = Join-Path $env:TEMP 'wave12_040_delphi_vectors'
New-Item -ItemType Directory -Force -Path $temp | Out-Null
$lib = 'C:\Program Files (x86)\Embarcadero\Studio\37.0\lib\win32\release'
$gameCommon = (Resolve-Path '..\..\..\Common').Path
$repoCommon = (Resolve-Path '..\..\..\..\Common').Path
$runGate = (Resolve-Path '..\..\..\RunGate-NewIOCP2').Path
$units = "$lib;$gameCommon;$repoCommon;$runGate"
& (Join-Path $delphi 'dcc32.exe') -B -Q '-NSSystem;Winapi' "-U$units" "-I$repoCommon" "-E$temp" "-N$temp" '.\DelphiDesVectorSource.dpr'
if ($LASTEXITCODE -ne 0) { throw "dcc32 failed: $LASTEXITCODE" }
& (Join-Path $temp 'DelphiDesVectorSource.exe')
```

The input has two full 20-byte chaining blocks. The expected values are captured from the Delphi compiler harness. The DesUtils key is the single ASCII byte `K`, which keeps the current Delphi compiler's Unicode `string` representation equivalent to the original byte-oriented key handling for this vector. Both DesUtils directions use fixed Delphi answers, and DesNew2 decryption uses its own fixed Delphi answer; the check does not rely on a round trip.

Run the C# check with `dotnet run --project .\DesCipherKnownAnswerCheck.csproj -c Release`.
