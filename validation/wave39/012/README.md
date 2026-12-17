# Wave 39 / 012 - StringListHelper Delphi parity

Compared `M2Engine/StringListHelper.pas` and `Common/EncodingHelper.pas` with
`staged/M2Engine/StringListHelper.cs`. No shared encoding-layer file was
modified. This Release validator links only the staged helper and copies the
two Delphi source files into its output for source anchors.

## Production fixes

- **Strict UTF-8 decoding:** Delphi's `TUTF8Encoding` and BOM-less
  `TUTF8NoBomEncoding` use Windows `MB_ERR_INVALID_CHARS`; decode failures
  raise `EEncodingError`. The helper previously used a replacement fallback and
  silently emitted U+FFFD. Detected UTF-8 encodings are now strict, and
  `LoadFromStream` throws `DecoderFallbackException` without modifying the
  destination. Detection remains two-stage: the Delphi byte-pattern probe still
  recognizes overlong and obsolete five/six-byte forms as UTF-8, then strict
  decoding rejects them, matching the Pascal sequence.
- **Exact UTF-16 behavior:** Delphi's
  `TUnicodeEncoding`/`TBigEndianUnicodeEncoding` copy
  `floor(ByteCount / 2)` code units verbatim. A trailing odd byte is ignored
  when at least one code unit exists, a one-byte payload raises a decode error,
  and unpaired surrogate code units are preserved. .NET's default UTF-16
  decoder previously emitted replacement characters for those cases.
- **Windows ANSI, DBCS, and ASCII:** Delphi's `TMBCSEncoding` calls
  `MultiByteToWideChar` with flags `0`. On Windows the helper now uses that same
  API (and `MB_ERR_INVALID_CHARS` only for UTF-8). This preserves Delphi's
  behavior for an invalid DBCS lead followed by NUL (for example CP936
  `81 00` decodes as `?` plus a retained NUL, whereas the .NET code-page
  decoder drops the NUL), and for CP20127 where high bytes map as
  `byte and $7F` instead of producing `?`.

## Checklist And Boundaries

- **Trim / SameText / case:** this helper never calls `Trim`, `SameText`,
  `AnsiSameText`, or a case-folding routine. Default `TStringList` is unsorted,
  so loading appends text unchanged without invoking `CompareStrings`. The
  validator checks that leading/trailing spaces, tabs, NUL, NBSP (`U+00A0`), and
  em space (`U+2003`) are preserved.
- **Quotes and delimiters:** `SetTextStr` does not parse `DelimitedText`;
  `QuoteChar`, `Delimiter`, quotes, commas, semicolons, and pipes are ordinary
  characters. Only the line delimiter participates in parsing. With the default
  `LineBreak = sLineBreak`, Delphi recognizes CR, LF, and CRLF, retains interior
  empty lines, and does not create an extra line after a terminal delimiter.
  The C# implementation matches that default.
- **Custom LineBreak:** `TStrings.SetTextStr` uses the instance's `LineBreak`
  property verbatim when it is nondefault (when `LineBreak` is empty, non-empty
  input is added as one line). The C# API accepts
  `IList<string>`, which carries no `LineBreak`; custom line-break behavior is
  therefore a documented interface boundary rather than claimed parity.
- **NUL and whitespace:** decoded NUL code units remain inside lines, do not
  terminate parsing, and do not become default line breaks. Windows legacy
  decode follows Win32 conversion at explicit byte lengths, including NULs
  after malformed DBCS leads.
- **ShortString and sorting:** modern Delphi `TStrings` stores `string`
  (`UnicodeString`), not `ShortString`, so there is no 255-byte or ANSI-byte
  truncation; long multibyte lines remain intact. For an unsorted default
  `TStringList`, input order and duplicates are preserved. `Sorted`,
  `CaseSensitive`, `UseLocale`, and `Duplicates` live on `TStringList` and are
  not represented by `IList<string>`; loading into a preconfigured sorted list
  (which sorts and may ignore/raise on duplicates using locale-sensitive
  `AnsiCompareText`) is outside this API's contract.
- **Null, range, and lifecycle:** null filenames, destinations, and streams
  raise `ArgumentNullException`; an empty filename raises `ArgumentException`;
  non-readable or non-seekable streams raise `ArgumentException`. The Delphi
  helper narrows the 64-bit remainder to `Integer`; the C# helper intentionally
  rejects values outside `0..Int32.MaxValue` with `IOException` before
  allocation or `Read` rather than reproducing unchecked narrowing. It performs
  one `Stream.Read` and ignores the returned count, leaving unread tail bytes
  zeroed. Decoding completes before `Clear`/`Add`, so a decode failure preserves
  the previous destination; mutation itself is not transactional if a custom
  `IList` throws during `Clear` or `Add`.
- **Notifications / stored encoding:** `IList<string>` has no
  `BeginUpdate`/`EndUpdate`, `OnChanging`/`OnChange`, or `Encoding` property.
  `StringListLoadUpdatePolicy` separately models Delphi's update-event order,
  but it calls `Encoding.GetString` on the returned encoding and therefore does
  not exercise `StringListHelper`'s Win32 ANSI/ASCII decode path. `LoadFromStream`
  returns the selected encoding; `LoadFromFile` remains `void` and therefore
  does not expose the encoding Delphi stores on the list.
- **Shared encoding layer:** `staged/Common/EncodingHelper.cs` was not changed.
  Its replacement-fallback UTF-8 object and culture-derived ANSI fallback remain
  separate shared-layer limitations. `StringListHelper` keeps its local strict
  UTF-8 objects and `GetACP`-based fallback. On non-Windows hosts the helper
  falls back to managed encodings and `CurrentCulture.TextInfo.ANSICodePage`,
  which cannot reproduce Win32 `TMBCSEncoding` exactly. Callers that customise
  `TStrings.DefaultEncoding` must pass the corresponding `defaultEncoding`;
  custom `Encoding` implementations reuse Win32 decoding when their code page
  is Windows-supported, and fall back to the managed decoder when
  `MultiByteToWideChar` reports an invalid parameter. On Windows, explicit .NET
  `Encoding.Default` keeps its non-strict replacement fallback.
- **File sharing:** Windows `FileShare.Read` corresponds to Delphi
  `fmShareDenyWrite` (`FILE_SHARE_READ`), allowing concurrent readers while
  denying writers. The file stream is disposed on both success and decode
  failure.

## Validation

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/012/StringListHelperParity.Check.csproj --configuration Release -p:NuGetAudit=false
```

The project targets `net10.0-windows` and sets `TreatWarningsAsErrors=true`.
The validator uses no game data or external services; its temporary file is
created under the OS temp directory and deleted in `finally`.
