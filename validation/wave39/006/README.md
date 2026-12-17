# Wave 39 / 006 - SndaShop ShortString and file-format checks

Compared `staged/M2Engine/SndaShop.cs` with `M2Engine/SndaShop.pas` and the
legacy tab/pipe shop-list format.

## Source findings and fix

- `TShopItem` declares `Memo1: string[18]` and `Memo2: string[150]` in
  `SndaShop.pas`. In this Win32 Delphi build those are ANSI ShortStrings: an
  assignment converts Unicode through the active ANSI code page with Windows
  flags-zero best-fit, truncates to 18/150 bytes, and reading the field decodes
  those bytes again. The loader previously truncated only rows read from disk,
  while `Add`, direct property edits, and `SaveToFile` could bypass the
  capacities; the truncation also used the .NET replacement encoder instead of
  Win32 best-fit.
- `SndaShopItem.Memo1` and `Memo2` now store their source prefix and normalize
  through one `SndaShopShortString` policy using `WideCharToMultiByte` with
  flags zero on Windows and the selected ANSI code page (Windows ACP by
  default, including CP936). Source length is clamped to 18/150 UTF-16 units,
  encoded to ANSI, capped at 18/150 bytes, and decoded back with the same
  encoding. `Add`, `ParseLine`, property setters, and `SaveToFile` all use this
  policy.
- `GetValidStr3` parses the memo field with `#9` only, so spaces in `Memo2`
  survive; other scalar fields accept space/tab delimiters as a legacy
  fallback. `SaveToFile` writes canonical tabs, replaces CRLF in `Memo2` with
  `|`, and `LoadFromFile` expands every pipe in the memo remainder back to
  CRLF before assigning the ShortString field. Blank and `;` comment lines are
  skipped; the whole file is read before any row is parsed.
- A multibyte CP936 character cut at byte 18 or 150 leaves one trailing lead
  byte. Decoding the exact ShortString bytes maps that incomplete tail to `?`,
  so `18/150` encoded bytes remain bounded and the next `|` field marker is not
  swallowed on save. Raw invalid CP936 pairs decoded by `TStringList` likewise
  become `?`; saving writes canonical `0x3F` bytes, and a dangling EOF byte
  becomes an ignored invalid row rather than aborting a valid record.

## Validation

The standalone Release validator compiles the staged `SndaShop.cs` with
`TreatWarningsAsErrors=true` and uses only a temporary directory under
`%TEMP%/wave39-006-<guid>` (removed in `finally`). It checks:

- Delphi source anchors for `string[18]`, `string[150]`, pipe/CRLF conversion,
  tab-only memo parsing, and `TStringList` load/save calls.
- CP936 Win32 best-fit (`A²B -> A2B`, `A¦B -> A|B`), the default ACP path, and
  best-fit mapping before the final byte cap.
- 18/150-byte ASCII limits, 9/75 versus 10/76 CP936 Chinese boundaries,
  split multibyte characters at bytes 18/150, and direct property reassignment
  after `Add`.
- Canonical save/load bytes, CRLF round-trips at 150 bytes, old
  space-delimited scalar rows with a tab-delimited memo, spaces in `Memo2`,
  defaults, comment/blank lines, missing catalog rows, invalid CP936 tail
  pairs, a dangling EOF byte, and byte-stable reload/save.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/006/SndaShopShortString.Check.csproj -c Release -p:NuGetAudit=false
```

## Remaining boundaries

- The raw partial ANSI byte produced by a byte-boundary cut is not retained in
  the managed string; it decodes to `?` (the same boundary documented for
  `Boxs` and `GameCommand` in Wave 38). If a legacy file is so malformed that a
  raw dangling lead byte immediately precedes `|` or a tab, CP936 can combine
  it with that byte (for example `D6 7C` is a valid GBK character); the whole
  file is decoded by the host before field parsing, matching the managed file
  I/O model but not a byte-level ANSI parser.
- Non-Windows hosts have no Win32 best-fit conversion and use the .NET encoder
  fallback of the selected/default encoding; CP936 best-fit assertions are
  gated on Windows.
- Two pre-existing `ParseLine` differences outside this ShortString-focused
  wave remain: `Take` does not mirror `GetValidStr3`'s all-delimiter edge, and
  `ParseInt` uses decimal `int.TryParse(Trim())` rather than the full Delphi
  `StrToIntDef`/`Val` grammar (for example `$`/`0x` hexadecimal forms). Other
  `TStdItem` fields such as `Name` are not normalized by this change.
