# M2Engine DES key-layout and stack-overread boundary

The Pascal source builds an eight-byte `Key64` with little-endian `KeyA` at offsets `0..3` and little-endian `KeyB` at offsets `4..7`, but does not pass `@Key64` to `DoInit`. It calls `DoInit(@KeyB, ...)` instead. `KeyB` is only a four-byte `LongWord`, so the initializer's eight-byte read has this boundary:

- `KeyB^[0..3]`: inside the declared four-byte `KeyB` local, in bounds;
- `KeyB^[4..7]`: four bytes past the declared local, read from adjacent stack storage.

The intended eight-byte key layout is `KeyA_LE || KeyB_LE`, but the fourth through seventh bytes of the effective DES key are whatever happens to follow `KeyB` on the stack. That out-of-bounds read can vary with compiler, target, optimization, and local layout.

For `KnownAnswerKey`, the intended derived key bytes are:

```text
Intended KeyA_LE || KeyB_LE: 0F0184D6DBF2D628
```

The diagnostic `dcc32` 37.0 layout placed `KeyA` immediately after `KeyB`, yielding effective bytes:

```text
Observed KeyB_LE || adjacent KeyA_LE: DBF2D6280F0184D6
```

That second value describes one recorded stack layout only; it is not an intended key layout or a portable format contract.

The Pascal transform uses `0x33333333` to initialize the 20-byte chain and `0x33333331` for every full 20-byte data block and for the tail block. The managed candidate preserves both masks while deterministically using the intended `KeyA_LE || KeyB_LE` key.

For input bytes `00..2F` (48 bytes) and key `KnownAnswerKey`, the direct `M2Engine/DesUtils.pas` build with Embarcadero Win32 `dcc32` 37.0 reads the diagnostic over-read key `DBF2D6280F0184D6` and produces:

```text
Delphi EncryptDes_New: 4D809290555952EB87868584838281809F9E9D9CA620982CB540FF219B9B9B9BA3A3A3A3BBBBBBBBDE3DE37729E11DB2
Delphi DecryptDes_New: 000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F
```

The staged C# candidate uses the intended key `0F0184D6DBF2D628` and the Pascal mask split. Its exact managed vectors are:

```text
48-byte input 00..2F, KnownAnswerKey:
  Candidate EncryptDesNew: DF7405CDB877025187868584838281809F9E9D9CFD0DECAF8E0CE6BA9B9B9B9BA3A3A3A3BBBBBBBB7DD2E4A95018054F
  Candidate DecryptDesNew: 000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F

20-byte all-zero input, KnownAnswerKey:
  Candidate EncryptDesNew: 17F8DF940719FC7E8F8F8F8F8F8F8F8F8F8F8F8F

Raw block 0123456789ABCDEF with diagnostic key DBF2D6280F0184D6:
  mask 0x33333331: 4D981C497F824695
  mask 0x33333333: A5D1927A221771B9
```

The managed check asserts both eight-byte key fixtures, the 48-byte and 20-byte full-format vectors, and both raw-block mask outputs. It also feeds the diagnostic stack-layout key `DBF2D6280F0184D6` into the same block primitive with the Pascal mask split and verifies that the complete encryption reproduces the recorded Delphi ciphertext `4D809290...DE3DE37729E11DB2`. This isolates the remaining C#/Delphi ciphertext difference to the four-byte stack over-read rather than the data-block, tail-block, or chain-initialization mask.

The direct Delphi output repeated across four full rebuilds and eight executions with the tested compiler setup, and also after compiling with optimization disabled. That repeatability records one Win32 compiler/build observation; it does not make the out-of-bounds stack read a portable format contract. No strict cross-implementation ciphertext assertion is made for unspecified over-read bytes; the asserted Delphi vector is explicitly tied to the recorded `dcc32` stack layout.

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
