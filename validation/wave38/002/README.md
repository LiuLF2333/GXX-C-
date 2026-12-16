# Wave 38 / 002 — Boxs numeric parsing and ShortString parity

Compared the special-reward parsing in `M2Engine/Boxs.pas` with
`staged/M2Engine/Boxs.cs`. Delphi first uses `CompareLStr` against `经验(`,
`声望(`, or `金刚石(`; that helper compares exactly the supplied prefix length
with ASCII-only `UpCase`. It then calls `ArrestStringEx` from
`Common/HUtil32.pas` using the first `(` and the next `)`, and parses the
extracted text with `Str_ToInt` and fallback zero. Without a closing delimiter
`ArrestStringEx` leaves its output empty, so a malformed value such as
`经验(250` still selects the special reward, normalizes its name to `经验`,
and stores quantity zero without consulting `UserEngine.GetStdItem`. The same
first-delimiter rule matters when the configured name itself contains `(`:
`A(B(7)` extracts `B(7`, whose parse fails and yields zero.

`BoxList.ParseInt` now follows `Common/HUtil32.pas` `Str_ToInt`. Its
first-character gate admits only an ASCII digit, `+`, or `-`; consequently
`$10`, `x10`, and any string with leading whitespace fall back before
`StrToInt64` is called. Values that pass the gate support decimal and the
Delphi `StrToInt64` hexadecimal forms such as `0x10`, `+$10`, `-$10`, and
`-x10`. Trailing spaces and other trailing non-terminating characters are
rejected, Int64 overflow uses the caller's fallback, and successful Int64
values narrow to an unchecked 32-bit `LongInt`. This affects box headers,
special quantities, standard quantities, categories, and the raw
`BoxsList.txt` source-number lines.

`TBoxItem.ItemName` is a Delphi `ShortString[50]`. Assignment converts the
Unicode input to the legacy ANSI code page, caps the stored payload at 50 ANSI
bytes, and reading the field decodes those bytes again.
`BoxShortString.Truncate` now always performs that decode, including when the
input is below the byte cap, so unrepresentable characters are canonicalized
instead of retaining their original Unicode text. On Windows the conversion
calls `WideCharToMultiByte` with flags zero, matching Delphi's best-fit
behavior: code page 1252 maps `AΩB` to `AOB` and `A中B` to `A?B`, while code
page 936 maps `A²B` to `A2B`. Non-Windows hosts fall back to the .NET encoding.
Characters representable in the selected ANSI code page, such as `屠龙` in code
page 936, are preserved. Cutting a multibyte sequence at the 50-byte boundary
decodes the partial byte with the replacement fallback.

The Release check uses isolated temporary files plus explicit code-page 1252
and 936 vectors and an ACP-relative assertion. It does not depend on the host
ACP for the fixed best-fit vectors, game data, services, databases, or native
libraries. It covers the malformed delimiter, the `Str_ToInt` first-character
gate, signed hexadecimal forms, narrowing and overflow, `CompareLStr` and
`ArrestStringEx` source anchors, best-fit short-string canonicalization and
byte-cap splitting, special reward materialization, save output, and raw
source-list parsing.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave38/002/BoxMalformedSpecialQuantity.Check.csproj --configuration Release -p:NuGetAudit=false
```
