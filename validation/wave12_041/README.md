# M2Engine DES stack-overread observation

This is an observation harness, not a known-answer test. The source constructs an eight-byte `Key64`, but calls `DoInit(@KeyB, ...)`; `KeyB` is only a four-byte local and `DoInit` reads eight bytes. The last four input bytes therefore come from adjacent stack storage. That read is outside the declared local, so the observed encryption result depends on compiler, target, optimization, and local layout.

For input bytes `00` through `2F` and key `KnownAnswerKey`, the direct `M2Engine/DesUtils.pas` build with Embarcadero Win32 `dcc32` 37.0 produced:

```text
Delphi EncryptDes_New: 4D809290555952EB87868584838281809F9E9D9CA620982CB540FF219B9B9B9BA3A3A3A3BBBBBBBBDE3DE37729E11DB2
Delphi DecryptDes_New: 000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F
```

The staged C# candidate, using its apparent intended key buffer (`KeyA` little-endian followed by `KeyB` little-endian), produced:

```text
Candidate EncryptDesNew: 15F5A4B0EA51FEB687868584838281809F9E9D9C0A29D74C0255570A9B9B9B9BA3A3A3A3BBBBBBBBAC2D387B5877761E
Candidate DecryptDesNew: 000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F
```

The direct Delphi output repeated across four full rebuilds and eight executions with the tested compiler setup, and also after compiling with optimization disabled. This repeatability records one Win32 compiler/build observation; it does not make the out-of-bounds stack read a stable format contract. Both decrypt outputs above simply show each implementation reversing its own corresponding ciphertext. No strict cross-implementation ciphertext assertion is provided, and the staged cipher source remains on its original `KeyA || KeyB` interpretation.

A diagnostic copy of the Pascal unit confirmed that this dcc32 build supplied `KeyB`'s four little-endian bytes followed by the adjacent `KeyA` local's four little-endian bytes to `DoInit`. That describes this compiled stack layout only; the diagnostic copy did not replace or alter the exact-source vector harness.

`DelphiM2EngineDesVectorSource.dpr` compiles and runs the repository's exact Pascal unit. Run the managed vector printer with:

```powershell
dotnet run --project .\M2EngineDesUtils.Check.csproj --configuration Release -p:TreatWarningsAsErrors=true
```

To regenerate the direct-source observation with dcc32 from this directory:

```powershell
$delphi = 'C:\Program Files (x86)\Embarcadero\Studio\37.0\bin'
$lib = 'C:\Program Files (x86)\Embarcadero\Studio\37.0\lib\win32\release'
$out = Join-Path $env:TEMP 'm2engine_desutils_vectors'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$units = "$lib;..\..\..\M2Engine;..\..\..\Common"
& (Join-Path $delphi 'dcc32.exe') -B -Q "-U$units" '-NSSystem;Winapi' "-E$out" "-NU$out" '.\DelphiM2EngineDesVectorSource.dpr'
if ($LASTEXITCODE -ne 0) { throw "dcc32 failed: $LASTEXITCODE" }
& (Join-Path $out 'DelphiM2EngineDesVectorSource.exe')
```
