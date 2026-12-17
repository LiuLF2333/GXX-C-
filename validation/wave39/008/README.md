# Wave 39 / 008 - Castle file parsing and persistence boundary

This task closes the Wave 38 host-owned file boundary for `TUserCastle` by adding
an independently testable file codec, encoding policy, and repository in
`staged/M2Engine/Castle.cs`. The existing `ICastleRepository` contract remains
available for hosts that own their own storage; `ICastleStateRepository` and
`CastleFileRepository` provide the full `SabukW.txt` /
`AttackSabukWall.txt` implementation.

## Delphi anchors

The focused validator links and checks the following source anchors:

- `M2Engine/Castle.pas`, `TUserCastle.LoadConfig`:
  - `ChangeDate`, `WarDate`, and `IncomeToday` use
    `ReadDateTime(..., Now)` when the raw value contains `-`.
  - Values without `-` replace `/` with `-` and use strict
    `StrToDateTime`, so failure aborts the remaining `try` block.
  - `CastleName`, `OwnGuild`, `TotalGold`, `TodayIncome`, the defense
    coordinates/names, `CastlePlaceMap`, and the 12 archer / 4 guard slots
    are read through `TIniFile`.
  - `CastleMapList` is split with `GetValidStr3(..., [','])`, appended to
    `m_EnvirList`, and de-duplicated with `CompareText` while retaining the
    later spelling. An empty key does not clear existing maps.
  - Main door and wall non-positive HP values reset to 2000; defender HP is
    retained as read (zero skips spawning).
- `M2Engine/Castle.pas`, `TUserCastle.SaveConfigFile`:
  - Dates are always written; names, maps, coordinates, gold, and open status
    are only written when their Delphi `if` gate allows it.
  - `MainDoorOpen` / `MainDoorHP` require a live `MainDoor.BaseObj`; walls
    only write HP with a live object; every archer/guard writes live HP or `0`.
  - `CastleMapList` writes each entry followed by a trailing comma.
- `M2Engine/Castle.pas`, `LoadAttackSabukWall` / `SaveAttackSabukWall` and
  `TUserCastle.Save`:
  - A missing attacker file preserves the in-memory list; an existing empty
    file clears it.
  - Guild names are split on space and tab through `GetValidStr3`;
    `ArrestStringEx` captures the first double-quoted token; `StrToDate`
    failure falls back to `Now`; unknown guilds are skipped.
  - Output is `<guild>` plus seven spaces plus a quoted `DateToStr` date.
  - `Save` writes `SabukW.txt` before `AttackSabukWall.txt`.
- `Common/HUtil32.pas`: `GetValidStr3` and `ArrestStringEx` delimiter/quote
  behavior.
- `Common/IniFilesEx.pas` and Delphi `TCustomIniFile`: `ReadInteger` treats
  `0x` / `0X` as `$`, `StrToIntDef` handles signed decimal and hexadecimal
  values and NUL termination, `ReadBool` tests an integer against zero, and
  `WriteInteger` / `WriteBool` emit decimal and `0` / `1`.
- `M2Engine/StringListHelper.pas`: `TStringList.LoadFromFile` selects BOM
  UTF-8/UTF-16 or syntactically valid BOM-less UTF-8, otherwise uses the ACP
  fallback; `SetTextStr` splits CR, LF, and CRLF.

## Adapter and strategy

Public API added in `Castle.cs`:

- `CastlePersistedState`, `CastleDefenseSlotState`, `CastleAttackerRecord`
  carry the full persisted model without leaking runtime objects.
- `ICastleStateRepository` returns `CastleLoadResult` and accepts
  `CastleSaveResult`; errors are data, not exceptions, so file failures can
  be logged by `UserCastle` while preserving unaffected in-memory state.
- `CastleFileOptions` injects `Encoding`, `CultureInfo`, date/time format
  strings, `Now`, line ending, and BOM-less UTF-8 probing.
- `CastleFileEncoding` performs strict BOM decoding, UTF-16LE/BE decoding,
  Delphi-compatible BOM-less UTF-8 detection, configured ANSI fallback, and
  configured encoding on write.
- `CastleFileCodec` exposes independently testable `ParseSabukW`,
  `UpdateSabukW`, `ParseAttackers`, and `FormatAttackers` operations.
- `CastleFileRepository` maps a castle key to a subdirectory under its root,
  resolves `SabukW.txt` and `AttackSabukWall.txt`, reports independent
  per-file errors, and performs atomic per-file replacement.

Behavior details:

- Dates follow both Delphi branches. A failed no-hyphen `StrToDateTime`
  stops later fields and reports the completed Setup date count. `UserCastle`
  applies only the dates that completed before the failure, preserves all
  later fields/maps, and logs the error. A failed first date (including an
  empty file) changes nothing.
- `UpdateSabukW` edits an existing document incrementally, preserving unknown
  sections, keys, comments, and unrelated lines. Missing keys are inserted
  into the existing section. It does not recreate the whole file from a
  fixed template.
- Map names are merged across successful reloads with ASCII
  case-insensitive de-duplication keeping the later occurrence. Unknown map
  names are retained for persistence even when the runtime cannot resolve
  them as active castle maps. Missing or failed config loads preserve maps.
- Attacker dates fall back to the supplied `Now` (including time) on invalid
  or absent quoted dates; valid `StrToDate` values are normalized to
  midnight. Duplicate attackers are preserved in file order.
- Reading accepts BOM UTF-8, BOM UTF-16LE/BE, and valid BOM-less UTF-8 with
  strict failure for malformed bytes after a BOM. Otherwise it uses the
  configured fallback encoding. Writing uses the configured encoding and
  `NewLine`; an input BOM is decoded but is not preserved unless the write
  encoding emits its own preamble. CR, LF, and CRLF input are accepted.
- Each file is written to a unique same-directory `.tmp`, flushed with
  `Flush(flushToDisk: true)`, and moved over the target with overwrite.
  Temporary files are cleaned in `finally` on both success and failure.
- Config and attacker saves are attempted independently in Delphi `Save`
  order. A failure leaves that target's prior bytes intact and does not stop
  the other file from being attempted. Saving is not a cross-file
  transaction.

## Focused validation

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/008/CastleFilePersistence.Check.csproj --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

To isolate build output under this task directory:

```powershell
dotnet run --project validation/wave39/008/CastleFilePersistence.Check.csproj --configuration Release --artifacts-path validation/wave39/008/.artifacts -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

The check creates a unique directory under `Path.GetTempPath()`, writes only
temporary fixture files there, verifies cleanup of `.tmp` files, and removes
the root directory in `finally`. It covers:

- Delphi source anchors and `Save` ordering;
- date branches, partial date application on parse errors, gold/income,
  HP gates, map append/de-duplication, unknown map-name preservation;
- Delphi `Trim` (code units through U+0020), `GetValidStr3`, quoted-date
  capture, signed/decimal/hex integer edge cases, NUL termination, and
  malformed INI lines;
- attacker parsing, unknown-guild filtering, invalid-date fallback, duplicate
  preservation, seven-space formatting, and empty-list output;
- BOM/UTF-8/UTF-16/ANSI decode selection, strict malformed BOM payloads, BOM
  output, CR/LF/CRLF rendering, and mixed newline input;
- incremental unknown-key/section preservation, skipped-write gates, atomic
  failure preservation, independent config/attacker failure, path traversal
  rejection, `UserCastle` integration, and no leftover temporary files.

## Remaining boundaries

- The repository uses a managed line-preserving INI strategy, not Win32
  `GetPrivateProfileString` / `WritePrivateProfileString`. Exact Windows
  profile API quirks for quote/escape handling, inline comments, duplicate
  records, case-collation edge cases, and file caching are not claimed to be
  byte-for-byte identical. `CastleFileOptions` chooses the encoding and
  culture strategy explicitly.
- `GetDefaultAnsiEncoding` follows the process ACP on Windows via `GetACP`
  and uses the current-culture ANSI code page elsewhere. .NET code-page
  fallback/best-fit behavior for unrepresentable or malformed bytes can
  differ from direct Win32 `MultiByteToWideChar` / `WideCharToMultiByte`.
- Date parsing is culture-configurable and accepts the configured pattern plus
  culture separator variants; it is not a complete reimplementation of every
  locale-dependent Delphi `StrToDateTime` grammar. Callers needing a specific
  wire format should inject `CultureInfo`, `DateFormat`, and `TimeFormat`.
- Per-file replacement is atomic, but the two files are not committed as one
  transaction. There is no cross-process merge lock around the read-modify-
  write cycle; concurrent writers keep last-writer-wins semantics, and a hard
  process kill between temp creation and move can leave an orphan `.tmp`.
- Legacy `ICastleRepository` implementations still own their own format.
  Runtime map/guild lookup, exact monster-class validation, defender spawn
  adapters, and script/broadcast hooks remain host/runtime responsibilities.
