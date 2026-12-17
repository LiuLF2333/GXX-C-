# Wave 39 / 002 - PowerBase64 ANSI encoding parity

Compared `staged/M2Engine/PowerBase64.cs` with
`M2Engine/PowerBase64.pas`, with emphasis on the encoding boundary left open by
Wave 38.

## Source finding and fix

Delphi exposes four `AnsiString` string overloads (`EncodeBase64String`,
`DecodeBase64String`, `EncryptAndEncodeBase64String`, and
`DecryptAndDecodeBase64String`) beside raw pointer/length byte overloads.
Unicode-to-`AnsiString` conversion therefore follows the active Windows ANSI
code page. The managed slice previously defaulted all string APIs to Latin-1,
and `ToAnsiBytes` converted each UTF-16 code unit directly to one byte
(`0x00..0xFF`, otherwise `0x80`). That bypassed the system ACP and also lost
multibyte encodings and code-page replacement behavior.

`PowerBase64` now resolves one effective ANSI encoding for every string-facing
API:

- On Windows, it registers `CodePagesEncodingProvider`, calls `GetACP()`, and
  uses replacement encoder/decoder fallbacks. On the checked Windows host this
  is CP936.
- On non-Windows hosts, it uses deterministic Latin-1 (`28591`), matching the
  repository's nearby ACP fallback strategy.
- An explicitly supplied `Encoding` overrides the default for both converting
  encoded input text and decoding output text.
- `ToAnsiBytes` now calls `Encoding.GetBytes`; it no longer performs
  per-code-unit narrowing or substitutes `0x80`.

Binary overloads remain intact and unchanged:
`EncodeBase64(ReadOnlySpan<byte>)`,
`EncodeBase64(ReadOnlySpan<byte>, int dataSize)`, `EncodeBase64Bytes`,
`DecodeBase64(ReadOnlySpan<byte>, Span<byte>)`, `EncryptAndEncodeBase64`, and
`XorEncrypt`. The custom alphabet, little-endian 6-bit packing, padding, decode
sizing, unsupported-ASCII zero mapping, high-byte rejection, and XOR sequence
are unchanged.

## Focused Release validation

`PowerBase64AnsiEncoding.Check.csproj` compiles the production slice with
`TreatWarningsAsErrors=true` and copies `PowerBase64.pas` for source anchors.
The validator covers:

- Default policy code page: `GetACP()` on Windows, Latin-1 elsewhere, including
  replacement fallback for unrepresentable text.
- `ToAnsiBytes` directly, comparing default and explicit CP936/CP1252 mappings
  and verifying that an unmappable character uses the code-page replacement
  byte instead of `0x80`.
- Explicit CP936 Chinese bytes `D6 D0 CE C4 41 42 43`, custom-Base64 vector
  `W7FL8/kQ7544++`, plain and encrypted string roundtrips, and CP1252/CP936
  encoding selection symmetry.
- Default-encoding string encode/decode/decrypt paths, ASCII `Man` -> `t9mb`,
  empty inputs, malformed lengths, misaligned input, unsupported ASCII digits,
  high bytes above `0x7F`, and undersized buffers.
- Byte truncation of a CP936 character (`W7FL` -> `U+4E2D` followed by `?`) and
  complete-character prefix roundtrips using replacement decoding.
- Existing binary vectors for one-, two-, and three-byte groups, padding,
  decode sizing, XOR cipher, encrypted zero bytes, `dataSize`, and binary
  roundtrips from 0 through 64 bytes.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/002/PowerBase64AnsiEncoding.Check.csproj -c Release -p:NuGetAudit=false
```

Expected output:

```text
Wave 39 / 002 PowerBase64 ANSI encoding checks passed.
```

## Remaining boundaries

- Non-Windows hosts cannot exercise `GetACP`; they use the deterministic
  Latin-1 fallback unless an explicit encoding is supplied.
- .NET code-page replacement can differ from every Win32
  `WideCharToMultiByte` best-fit mapping on a real Delphi host.
- A multibyte ANSI sequence cut at an arbitrary byte boundary decodes its
  incomplete tail to a replacement character; the raw partial byte is not
  retained in the managed string.
- This is a focused codec check, not live M2Engine host or caller integration
  coverage.
