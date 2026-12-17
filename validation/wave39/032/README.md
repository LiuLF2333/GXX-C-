# Wave 39 / 032 - NpcConditionCmd token, comparison, and list parity

Compared `staged/M2Engine/NpcConditionCmd.cs` with:

- `GameOfGeeM2/M2Engine/NpcConditionCmd.pas`
- `GameOfGeeM2/M2Engine/StringListHelper.pas`
- `GameOfGeeM2/Common/HUtil32.pas`
- `Common/EncodingHelper.pas` in the workspace root
- Embarcadero Delphi 37.0 RTL sources (`System.pas`, `System.Classes.pas`,
  and `System.SysUtils.pas`)

## Delphi behavior

`ConditionOfCheck` and its helpers have several non-obvious RTL dependencies:

- The no-comma/no-dash path directly queries `nParam1`; only an expression
  containing `,` or `-` is passed to `ExtractStrings`.
- `ExtractStrings([','], [' '], PChar(S), SL)` skips only initial whitespace,
  adds CR, LF, NUL, and both quote characters to its separator set, tracks
  quotes while retaining the quote characters in emitted tokens, and stops at
  the first NUL in the `PChar` input. A space inside a token is not a
  separator.
- `TryStrToInt` delegates to `_ValLong`. It skips only leading U+0020 spaces,
  accepts one sign before decimal or hexadecimal input, accepts
  `$`, `x`, `X`, `0x`, and `0X` hexadecimal prefixes, uses unchecked 32-bit
  hexadecimal arithmetic, rejects decimal overflow and trailing non-NUL
  characters, and accepts a NUL after at least one digit.
- A range splits at the first `-`. Endpoints are inclusive and can be
  ascending, descending, equal, or signed on the right side. Empty separators
  produce no list entries. No entries returns `False` without a script error;
  any malformed token reports one script error before any flag lookup.
- `Trim` removes UTF-16 code units at or below U+0020 only. `CompareText`,
  `UpperCase`, `LowerCase`, `UpCase`, and `CompareLStr` fold ASCII `A-Z` and
  `a-z` only. NBSP and non-ASCII case pairs are not folded.
- `Random(0)` is zero. `Random(Range)` computes the high 32 bits of the
  unsigned 32-bit range multiplied by the 32-bit random sample.
- List helpers concatenate `g_Config.sEnvirDir` directly rather than
  normalizing through a path API. `CheckAnsiContainsTextList` always prefixes
  that directory. Pair-list helpers trim each line, call
  `GetValidStr3_Ex(..., ' ')` twice, and retain Delphi's duplicated
  first-field emptiness check, which allows a missing second field to match an
  empty second value.
- `StringListHelper.LoadFromFile` detects UTF-8, UTF-16LE, and UTF-16BE BOMs,
  then permissive BOM-less UTF-8, and otherwise uses the configured ANSI
  fallback. `SetTextStr` splits CRLF, LF, and CR, retains interior blank rows,
  and does not append a row after a trailing terminator.
- `GetTxtFileObject` uppercases cache keys with ASCII-only `UpperCase`,
  attempts to create a missing file, and lets read failures on an existing
  cached file propagate.

## Managed fixes

`staged/M2Engine/NpcConditionCmd.cs` now:

- Reproduces `ExtractStrings`, `_ValLong`, range expansion, empty-token
  handling, script-error boundaries, and first-mismatch lookup order.
- Uses Delphi-compatible ASCII-only `Trim`, case folding, `CompareText`
  equality, and `CompareLStr` length/prefix checks across gender, game time,
  job/hero job, day-of-week, equal, contains-text, and pair-list paths.
- Reproduces BOM/permissive UTF-8/ANSI detection and CR/LF/CRLF line
  splitting for list files.
- Preserves direct path concatenation, exact missing/load-failure logs,
  `GetValidStr3_Ex` pair extraction, the legacy empty-second-field behavior,
  and rejection of an empty contains-text needle.
- Uses an ASCII-only ordinal cache key, creates missing cached files, retains
  loaded snapshots until `CloseTextFileObjects`, and propagates existing-file
  read failures just like `GetTxtFileObject`.
- Returns zero for `Random(0)` and maps a uniform 32-bit CLR sample to Delphi's
  unsigned-range high-product distribution.

## Release validator

`NpcConditionParity.Check.csproj` compiles the linked production file directly
with `Nullable=enable` and `TreatWarningsAsErrors=true`. It copies the source
anchors into the output directory; at runtime its only writes are to a unique
temporary directory under the system temp folder.

The validator covers:

- Source anchors for `ExtractStrings`, `TryStrToInt`, `Random`, `CompareText`,
  `CompareLStr`, `Trim`, `GetValidStr3_Ex`, file loading, encoding detection,
  and ASCII-uppercase cache keys.
- Decimal/hex signs and prefixes, unchecked 32-bit hex values, decimal
  overflow, leading ASCII spaces, tab/NBSP/Unicode whitespace rejection,
  trailing spaces, missing digits, and embedded NUL termination.
- Ascending, descending, single, repeated, signed, and hexadecimal ranges;
  zero-token expressions; quotes; CR/LF; empty separators; malformed tokens;
  the no-comma/no-dash direct path; race/parameter guards; and the retained
  range-size safety cap.
- Random zero-range behavior, gender game-time ASCII folding, job/hero-job
  prefixes and Chinese values, day-of-week prefixes, hour/minute ranges, luck
  operators, equal resolution, large/small comparisons, permission thresholds,
  item checks, and banker's rounding.
- UTF-8 BOM, UTF-16LE/BE BOM, BOM-less UTF-8, invalid UTF-8 ANSI fallback,
  CR/LF/CRLF splitting, interior blank rows, Delphi `Trim`, ASCII-only case,
  ordinal comparisons, pair-field extraction, whitespace and embedded NUL
  behavior, contains-text matching, missing files, invalid paths, locked-file
  logging, cache creation/failure/snapshot/clear, and non-ASCII cache keys.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/032/NpcConditionParity.Check.csproj `
  -c Release -p:NuGetAudit=false
```

Expected output:

```text
Wave 39/032 NpcConditionCmd token, integer, case, whitespace, NUL, and list parity checks passed.
```

The standalone Release build completed with 0 warnings and 0 errors under
`TreatWarningsAsErrors=true`. The existing `npc_condition_lists` and
`wave13/manifest_060` validators also pass. The existing
`npc_condition_behavior` validator builds cleanly with 0 warnings, but its old
assertion that `","` reports a script error is stale: Delphi produces zero
tokens, so parity requires `False` with no error.

## Remaining boundaries

- The managed code intentionally retains a 1,000,000-entry range safety cap.
  Delphi has no cap and can allocate or loop until failure on a huge range.
  The existing pathological-range validator depends on rejecting that input.
- Random conditions use the CLR random source and match the one-condition
  mapping, including zero and negative ranges, but they do not reproduce the
  Delphi LCG sequence or share `RandSeed`.
- Embedded NUL in a list filename is rejected by managed path APIs and logged
  as not found. Delphi's Win32 file calls receive a `PChar` and can truncate
  such names at NUL.
- File sharing and rare platform/filesystem exceptions use .NET's
  `File.ReadAllBytes`/`File.Create` surfaces rather than Delphi
  `TFileStream` flags directly.
- The permissive legacy 5/6-byte UTF-8 detector mirrors
  `EncodingHelper.IsBufferUTF8`, but exact replacement output for invalid
  Unicode scalar values remains dependent on the .NET UTF-8 decoder.
- This validates `NpcConditionCmd` and its list helpers in isolation. Outer NPC
  script parsing and a live M2Engine host were not exercised.
