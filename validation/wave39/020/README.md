# Wave 39 / 020 - LocalDB persistence parity

This validator compares `staged/M2Engine/LocalDB.cs` with the local persistence
slice of Delphi `M2Engine/LocalDB.pas`, `ObjNpc.pas`, `StringListHelper.pas`,
`HUtil32.pas`, `Common/EncodingHelper.pas`, `Common/CheckCrc.pas`, and
`Common/CheckUnit.pas`. It is an independent Release executable targeting
`net10.0`, has nullable analysis and `TreatWarningsAsErrors=true`, uses no NuGet
packages, and writes only inside a unique temporary directory.

## Source anchors

- `LocalDB.pas:298-429`: `GetFieldInfo` creates widths with `StrToInt`, applies
  the `text`/Unicode multipliers, and compares names with `LowerCase` plus
  `SameText`.
- `LocalDB.pas:5802-5824`, `5852-5876`, `6151-6172`, `7300-7364`:
  `GetScriptFileCRC`, call-file registration, and `CheckScriptFileChanged`.
- `LocalDB.pas:7366-7449`, `7832-7898`, `7900-7990`: save/load behavior for
  good, price, and upgrade-weapon records.
- `ObjNpc.pas:27-47`: `TUpgradeInfo` and `TItemPrice` layouts; `TItemPrice`
  has a 16-bit index, two padding bytes, and an `Integer` price.
- `StringListHelper.pas:22-51` and `Common/EncodingHelper.pas:48-188`:
  load sharing, BOM precedence, legacy UTF-8 probing, and strict decoding.
- `HUtil32.pas:810-822`: `Str_ToInt` first checks the first character and then
  parses an `Int64` before narrowing to `LongInt`.
- `Common/CheckCrc.pas`: the project-specific `$DBC66688` CRC seed;
  `Common/CheckUnit.pas` `BufferCrc` delegates to it.

## Parity repairs in `LocalDB.cs`

- `LocalDbDelphiText.SameText` reproduces Delphi `CompareText` / `SameText`:
  ordinal UTF-16 code-unit comparison with only ASCII `a-z` folded. Null and
  empty strings compare equal; non-ASCII case distinctions stay significant.
  `LocalDbSchema.ParseFieldInfo` and `LocalDbScriptCache.FindCallFile` use this
  helper instead of broader Unicode/culture case comparisons.
- `LocalDbDelphiText` implements `Trim`, `StrToInt`, `TryStrToInt`,
  `StrToIntDef`, and `HUtil32.Str_ToInt` with Delphi's U+0020 trim boundary,
  leading-space/sign/radix rules, 32-bit and 64-bit wrapping, NUL termination,
  and decimal overflow failure.
- `LocalDbTextFile.Read` matches `fmOpenRead or fmShareDenyWrite`
  (`FileAccess.Read` plus `FileShare.Read`), probes BOMs in
  UTF-8/UTF-16LE/UTF-16BE order, reproduces the permissive legacy UTF-8 probe,
  rejects malformed decoded UTF-8, handles the UTF-16 odd-tail rule, and falls
  back to Windows ACP ANSI.
- `LocalDbTextFile.Write` matches `TStrings.SaveToFile`/`FileCreate`: create or
  truncate with read/write access and no sharing, emit the encoding preamble
  when present, append CRLF by default, and omit the final terminator only when
  requested.
- New/truncated market files use `FileCreate` semantics
  (`FileAccess.ReadWrite`, `FileShare.None`). Existing files reopen at offset
  zero with `fmOpenWrite or fmShareDenyNone` (`FileAccess.Write`,
  `FileShare.ReadWrite`) or read with `fmOpenRead or fmShareDenyNone`
  (`FileAccess.Read`, `FileShare.ReadWrite`). Existing targets are not
  truncated, so shorter rewrites retain trailing bytes as in Delphi.
- `LoadGoodRecord` returns `-1` and leaves the destination untouched when the
  1012-byte header is incomplete. `LoadGoodPriceRecord` returns `1` and leaves
  the destination untouched for the same short-header condition, matching its
  `Result := 1` after the header block.
- `LocalDbScriptCache.EnsureCallFileRegistered` rejects a missing file and does
  not add it, matching the `if FileExists(...)` guard in `LoadCallScript` and
  `LoadDefineInfo`. A previously registered file that is later deleted still
  changes the timestamp CRC from its stored nonzero value to zero.
- `LocalDbScriptFile.GetTimestampCrc` hashes the raw 16-byte creation/last-write
  `FILETIME` pair, uses the project's CRC seed, ignores file contents and
  last-access time, and returns zero for a missing file.

## Managed hardening boundaries

`LocalDbKeyedLock` and `LocalDbAtomicFile` are explicit managed additions, not
Delphi parity claims. The atomic writer uses a temporary sibling file, calls
`Flush(flushToDisk: true)`, replaces or moves the destination, and removes
temporary/backup files in `finally`. The keyed lock serializes managed writers
for one path. Failure before commit leaves the original target unchanged.

## Coverage

The validator anchors the reviewed Delphi source text, then exercises:

- `Trim`, `SameText`, `StrToInt`, `TryStrToInt`, `StrToIntDef`, and
  `Str_ToInt` across signs, ASCII spaces, `$`/`0x`/`x`/`X`, NUL termination,
  32-bit/64-bit limits, hex wrapping, overflow, empty input, and non-ASCII
  digits and whitespace;
- `GetFieldInfo` widths, radix forms, wraparound, `text`/`nvarchar` multipliers,
  numeric precision, malformed parentheses, mixed-case names, and non-ASCII
  lookalike type names;
- ANSI, UTF-8 BOM/no-BOM, malformed and overlong UTF-8, UTF-16LE/BE, odd UTF-16
  tails, one-byte UTF-16 payloads, embedded NULs, CR/LF/CRLF splitting, exact
  save bytes, preamble order, trailing line breaks, and file-share conflicts;
- all three market formats: header sizes/counts/zeroed reservations, little
  endian `TItemPrice` padding, verbatim relative paths, recursive directory
  creation, existing-file non-truncation, missing/blocked targets, short
  headers (`0` and `1011` bytes), partial trailing records, negative counts,
  good-record grouping, upgrade return-tick reset, and read/write sharing;
- script timestamp CRC fixtures, content-only changes with restored timestamps,
  last-access exclusion, missing files, ASCII and non-ASCII call-file identity,
  deleted registered call files, `stopRun`, and concurrent registration;
- keyed-lock serialization, cancellation/double-dispose/exception release, and
  atomic-write creation/replacement/failure rollback/temporary-file cleanup and
  concurrent same-path writes.

## Verification

Run from the `CSharpPort` directory:

```powershell
dotnet build validation/wave39/020/LocalDbPersistenceParity.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
dotnet run --project validation/wave39/020/LocalDbPersistenceParity.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Verified result:

```text
0 warnings, 0 errors
Wave 39 / 020 LocalDB parity checks passed (357 checks).
```

The validator creates `%TEMP%\wave39-020-<pid>-<guid>`, restores the original
current directory in `finally`, recursively removes the temporary root, and
checks that it no longer exists.

## Remaining boundaries

- This is the local persistence/memory-slice counterpart. FireDAC/SQLite table
  ownership, schema transactions, SQL error recovery, and the complete large
  script parser are not ported here; SQLite metadata and native record layouts
  enter through injected interfaces/codecs.
- Delphi leaves `nRecordCount` uninitialized when an upgrade file is shorter
  than four bytes. The managed loader deterministically returns `1` with no
  records instead of reproducing undefined stack data.
- Delphi ignores `FileWrite` return values and direct market/text saves are
  in-place, non-atomic, and unrolled back on failure. .NET write/encoding
  failures propagate; `LocalDbAtomicFile` and `LocalDbKeyedLock` are opt-in
  hardening without multi-file transactions, directory fsync, or cross-process
  locking.
- `TryStrToInt` failure output is undefined/partially written in Delphi RTL.
  The C# helper sets the output to zero, while callers rely only on its Boolean
  result or use `StrToIntDef`.
- Windows ANSI decoding calls `MultiByteToWideChar`, but writes use .NET
  `Encoding.GetBytes`; extreme best-fit or unmappable-character mappings can
  differ from `WideCharToMultiByte`. Non-Windows hosts cannot reproduce Windows
  ACP, share-mode, or `FILETIME` behavior exactly.
- `LocalDbTextFile.Read` rejects files beyond the `Integer` byte-count range.
  Delphi performs the same size calculation in an `Integer` and can overflow.
- The script cache lock protects only in-memory fields. Target lists, external
  file mutation/replacement, open-handle races, symlink aliases, and concurrent
  writers that bypass `LocalDbKeyedLock` remain caller/filesystem boundaries.
