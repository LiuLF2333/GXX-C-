# Wave 31 / 016 — PowerBase64 parity audit

Compared `GameOfGeeM2/M2Engine/PowerBase64.pas` with `CSharpPort/staged/M2Engine/PowerBase64.cs`.

The 64-character mutable alphabet and little-endian 6-bit packing match. Both implementations append `+` padding after a four-character final group and derive decoded length from the same trailing-padding rule. Both initialize unsupported ASCII decode entries to zero, reject bytes above ASCII `0x7F`, report required output size before decoding, and leave an undersized output buffer untouched. The XOR byte sequence in C# matches the Delphi `BASE_CIPHER`/`CIPHER_INDEX` composition. The existing `validation/port_045/PowerBase64.Check.csproj` covers vectors, padding, malformed/unsupported characters, buffer sizing, XOR, byte-length round trips, and AnsiString code-page round trips.

No source-backed behavior mismatch was found, so no production code change was made.

Validation passed with:

```powershell
dotnet run --project validation/port_045/PowerBase64.Check.csproj --configuration Release -p:NuGetAudit=false
```

Output: `PowerBase64 custom alphabet, padding, decode sizing, cipher, and AnsiString checks passed.` NuGet audit metadata was disabled to avoid an unavailable online vulnerability feed.
