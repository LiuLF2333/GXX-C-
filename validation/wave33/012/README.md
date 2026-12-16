# Wave 33 / 012 - M2Engine DES transform audit

Compared `M2Engine/DesUtils.pas` with `staged/M2Engine/DesUtils.cs` and reran the existing Delphi/C# observation harness in `validation/wave12_041`.

The Pascal implementation constructs `Key64` by writing little-endian `KeyA` to offsets `0..3` and little-endian `KeyB` to offsets `4..7`, but calls `DoInit(@KeyB, ...)` rather than `DoInit(@Key64, ...)`. `KeyB` is only a four-byte `LongWord`: `DoInit` reads `KeyB^[0..3]` in bounds and `KeyB^[4..7]` across the declaration boundary from adjacent stack storage. For `KnownAnswerKey`, the intended derived key is `0F0184D6DBF2D628` (`KeyA_LE || KeyB_LE`). In the tested Win32 `dcc32` 37.0 layout the adjacent word happened to be `KeyA`, so the effective over-read key was `DBF2D6280F0184D6` (`KeyB_LE || KeyA_LE`) and the exact-source 48-byte vector produced ciphertext `4D809290...DE3DE37729E11DB2`. That layout is a compiler observation, not part of the format contract.

The Pascal routine deliberately uses two bit-permutation masks: `0x33333333` for chain initialization and `0x33333331` for every 20-byte data block and the final tail block. The staged C# port preserves that split while deterministically using the intended `KeyA_LE || KeyB_LE` key.

Exact managed fixtures with `KnownAnswerKey` are:

```text
48-byte input 00..2F:
  Intended key: 0F0184D6DBF2D628
  EncryptDesNew: DF7405CDB877025187868584838281809F9E9D9CFD0DECAF8E0CE6BA9B9B9B9BA3A3A3A3BBBBBBBB7DD2E4A95018054F
  DecryptDesNew: 000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F

20-byte all-zero input:
  EncryptDesNew: 17F8DF940719FC7E8F8F8F8F8F8F8F8F8F8F8F8F

Raw block 0123456789ABCDEF with diagnostic key DBF2D6280F0184D6:
  mask 0x33333331: 4D981C497F824695
  mask 0x33333333: A5D1927A221771B9
```

The Delphi mismatch therefore remains confined to the four-byte stack over-read; the C# port does not claim parity with whatever bytes follow `KeyB` on a given compiler stack. The focused Release validator anchors the key construction, the exact `0..3`/`4..7` read boundary, the Pascal mask counts and locations, the intended and diagnostic key-byte fixtures, the 48-byte and 20-byte mask-sensitive ciphertext fixtures, payload lengths around 8-byte DES and 20-byte chain boundaries, key lengths around the 12-byte mixer boundary, zero-length/in-place operations, untouched output suffixes, and invalid buffer arguments. The companion `wave12_041` check additionally asserts both raw-block mask oracle values and reproduces the recorded stack-layout Delphi ciphertext with the diagnostic key.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave33/012/DesUtils.Compatibility.Check.csproj --configuration Release -p:NuGetAudit=false
```

The focused validator passed. The direct Delphi vector in `validation/wave12_041` records the separately rebuilt `dcc32.exe` 37.0 observation; it is not treated as a stable cross-compiler oracle.
