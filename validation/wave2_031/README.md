# Common DES migration note

`staged/Common/DES.cs` covers `Common/DES.pas`'s standard 16-round DES primitive and its `EncryStr`, `DecryStr`, `EncryStrHex`, and `DecryStrHex` byte-string wrappers.

The existing DES-related ports are different formats and cannot be substituted:

- `Common/UnitDes.pas` and `Launcher/ClientDatBuilder/UnitDes.pas` derive a key and 20-byte chain from SHA-1 and apply the legacy chained format.
- `Launcher/ClientDatBuilder/DesUtils.pas` provides another `UnitDes` block/chaining format, not the `Common/DES.pas` block API.
- `Common/DesUnit.pas` is a separate eight-round format with marker/random padding.

The C# wrapper uses the .NET DES primitive for standard block transformation and explicitly retains the source's byte-string behavior: take each UTF-16 code unit's low byte, zero-pad keys shorter than eight bytes, ignore key bytes after the first eight, zero-pad plaintext to full blocks, ignore incomplete ciphertext suffixes, trim all trailing zero bytes after decrypt, and ignore non-hex digits when reading each complete hex pair.

Run `dotnet run --project CSharpPort/validation/wave2_031/DES.Verify.csproj` for the FIPS 46-3 known vector `133457799BBCDFF1 / 0123456789ABCDEF -> 85E813540F0AB405`, decryption, wrapper, padding, incomplete-suffix, and hex checks.
