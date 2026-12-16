# Wave 33 / 012 — M2Engine DES transform audit

Compared `M2Engine/DesUtils.pas` with `staged/M2Engine/DesUtils.cs` and reran the existing Delphi/C# observation harness in `validation/wave12_041`.

The Pascal implementation constructs `Key64` by writing little-endian `KeyA` followed by `KeyB`, but calls `DoInit(@KeyB, ...)`. `DoInit` reads eight bytes from the address of a four-byte local. A direct run of the repository's exact unit using Delphi Win32 compiler 37.0 produced ciphertext `4D809290...DE3DE37729E11DB2` for the test input and key. The staged C# port deterministically uses the explicit `Key64` contents (`KeyA || KeyB`) and produces `15F5A4B0...AC2D387B5877761E`.

The Delphi observation depends on out-of-bounds stack data, so it is tied to the tested compiler/build layout rather than a reliable format contract. This audit leaves the C# deterministic key interpretation unchanged and records the mismatch clearly. It does not claim cross-implementation ciphertext parity for this undefined source behavior. No encryption algorithm or padding rule was changed.

The focused Release validator anchors the source-level key-buffer/address discrepancy, checks the C# candidate ciphertext fixture, round-trips payload lengths around both 8-byte DES blocks and 20-byte chain blocks, tests key lengths around the 12-byte mixer boundary, verifies zero-length/in-place operations and untouched output suffixes, and checks invalid buffer arguments.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave33/012/DesUtils.Compatibility.Check.csproj --configuration Release -p:NuGetAudit=false
```

The focused validator passed. The direct Delphi vector was independently rebuilt and run during this audit with `dcc32.exe` 37.0.
