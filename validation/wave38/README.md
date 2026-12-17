# Wave 38 - M2Engine parity checks

Wave 38 contains 15 numbered M2Engine parity tasks (001-015). Each task has a
focused validator and a README describing its Delphi comparison, production
changes, and remaining boundaries. Tasks 001-011 and 013-015 live under
`validation/wave38/`; task 012 is the existing Castle lifecycle slice under
`validation/m2engine_slices/castle/`.

The validators use isolated fake hosts, temporary local files, Windows system
APIs, local loopback sockets, and an in-memory SQLite database as appropriate.
They do not connect to real services or game databases and do not depend on
external databases, plugins, BASS/ClientBass, MemoryModule, ProjectAudit, or
third-party native plugins. No Delphi `Common` or `Component` implementation was
modified.

| Task | Coverage |
| --- | --- |
| 001 | JClasses `CList` capacity bands, notification order, nil extraction, equal-index `Move`, and legacy overload anchors. |
| 002 | Boxs malformed special rewards, Delphi `Str_ToInt` gating, signed hexadecimal parsing, narrowing, and ANSI ShortString best-fit/byte truncation. |
| 003 | Hero path cancellation visibility, cancel-gate generation ordering for queued searches, singleton routes, negative starts, map right-edge rejection, and map-consumption behavior. |
| 004 | AttackSabukWall Delphi `Trim` semantics and ItemEffects 32-bit signed/hexadecimal integer parsing including NUL termination. Stored in `validation/wave38/004/`. |
| 005 | IdSrvClient ACP/ANSI framing and INI loading, stateful split-character decoding, reconnect reset, reentrant dispatch, close/connect ordering, and single receive pump. |
| 006 | GameEvent derived tick shadowing, wrapping time arithmetic, Delphi Extended steal rounding/narrowing, unsigned comparisons, attack intervals, and event-manager cleanup. |
| 007 | DES initialization and block masks, full/partial chaining, known-answer vectors, and intended `KeyA || KeyB` layout. |
| 008 | SQLite auction attention-before-bid ordering, active/seller/winner/count queries, attention lifecycle, bid/buy-now updates, cancellation, and expiry sweep SQL. |
| 009 | M2DataCommon packed declarations, owned record-list mutation semantics, copy isolation, and wrapper contracts. This review identified a `GetAllHumans` storage-ID gap subsequently closed by Wave 39/001. |
| 010 | GamePetEditor tab order, defaults, save-button states across reopen, duplicate-name checking, hexadecimal/NUL experience parsing, scheme cancellation, scoped modal dialog handling, and Delphi suffix trimming. |
| 011 | DataEngn CRC finalization, keepalive opcode, send-gate recovery, rename opcodes, rank-cache throttling, connection generations/cancellation, and cleanup ordering. |
| 012 | Castle lifecycle, date formatting, integer-day rollover, non-leap month table, attacker preservation, wall repair, and calendar-day income/war selection. Stored in `validation/m2engine_slices/castle/`. |
| 013 | Guild master count selection, war reload behavior, join-request tokenization/narrowing/lifetime, rank parsing and trim order, and diplomacy append/pair consumption. |
| 014 | GroupItems Delphi trim, `ExtractStrings` quoting/delimiters, NUL truncation, pure-whitespace handling, and direct `_ValLong` integer rules. |
| 015 | GameCommand Delphi trim, 25-unit/25-byte ShortString conversion, ACP best fit, `StrToIntDef` spin parsing with NUL termination, and untrimmed display/apply formats. |

## Validation result

The 14 focused Release projects under `validation/wave38/` and the Castle
project under `validation/m2engine_slices/castle/` all passed in one sequential
run (15 total). Twenty-five affected existing regression projects plus the
updated `validation/wave12/037` pet-editor validator passed in Release (26
total). Each task README records its exact invocation and checks.

## Production corrections

The wave updates staged M2Engine production code in 15 files:

- Text and numeric boundaries: Boxs, AttackSabukWallConfig, ItemEffects,
  GameCommand, GroupItems, Guild, and uFrmMainGamePets.
- Runtime and transport behavior: PathFind_Hero, GameEvent, IdSrvClient, and
  DataEngn.
- Crypto, storage, and castle state: DesUtils, SqliteAuctionDB,
  M2DataCommonOwnedRecordList, and Castle.

The fixes cover Delphi ACP best-fit and byte-cap behavior, strict integer and
whitespace rules, cancellation and connection-generation ordering, stateful
stream decoding, event timestamp wrapping and Extended rounding, DES mask
selection, bid attention ordering, mutable owned-list cells, and castle
calendar logic. Existing validators for the affected paths were updated where
their old expectations encoded the prior managed behavior.

## Known boundaries

- Wave 38/009 found that `M2DataCommon.GetAllHumans` projected names only and
  dropped the `StorageID` stored in `TStringList.Objects`. Wave 39/001 closes
  the gap with a structured hook, MySQL/SQLite provider projections, and a
  concrete `TStorageDB` bridge. Host-level provider construction and live
  database integration remain outside the validator boundary.
- DataEngn deliberately keeps the five-second send throttle for partial or
  missing frames. Response decoding and UserEngine mutations remain host
  responsibilities, and cancellation during a partial socket write keeps the
  managed at-most-once and partial-write safety boundary.
- The Delphi DES code passes `KeyB` to `DoInit`, which reads past that
  four-byte local. The stack out-of-bounds read is not portable; this port
  retains the intended `KeyA || KeyB` bytes. String key overloads use Latin-1
  for deterministic vectors, while callers needing a specific ACP should use
  the byte-key overloads.
- Castle INI/attacker file parsing and persistence formatting remain at the
  host and `ICastleRepository` boundary; the staged model consumes and emits
  typed dates and attacker lists.
- Guild does not reproduce Delphi `s20` reuse for a nonstandard Allies-before-
  Wars section order. Join-date parsing covers two fixed padded formats rather
  than the full locale-dependent `StrToDateTime` grammar.
- SQLite auction coverage is a query/update slice, not the full `DoRun`
  settlement or add/delete item lifecycle. `PageSize` remains a managed
  extension to the Delphi seven-row default.
- Boxs and GameCommand use their `.NET` encoding fallback outside Windows.
  Cutting a multibyte ANSI sequence at a ShortString byte boundary decodes the
  partial trailing byte as `?`; the raw partial byte is not retained.
- Other encoding audit findings remain open outside this wave: PowerBase64
  string defaults and `ToAnsiBytes` bypass the ACP, NpcActionCmd file I/O uses
  UTF-8, fTxtEditor new-document/history paths use UTF-8, EHookLIB's
  `Encoding.Default` is UTF-8, and the ShortString policies in
  `uFrmClientPlugManager`, `Wave9_073_DropLimitMapShortStringPolicy`, and
  `SndaShop` are not yet unified on CP936/Acp best-fit and byte truncation.

Passing these slice-level checks does not establish a complete playable
client-to-M2 stack or a full Delphi replacement.
