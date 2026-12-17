# Wave 39 / 031 - NoticeM cache, encoding, and cleanup parity

Compared `M2Engine/NoticeM.pas` with `staged/M2Engine/NoticeM.cs`, including the
`M2Engine/StringListHelper.pas` helper that supplies `TStringList.LoadFromFile`.

`NoticeM.pas` owns only a 100-slot named file cache. It has no queue, timer,
priority ordering, scrolling, or expiry state. Those behaviors live outside
this unit in callers such as `UsrEngn` and `ObjPlayer`. The managed port keeps
that same boundary: entries remain ordered by cache slot, lookup is synchronous,
fake-clock advancement does not expire or reload anything, and only an explicit
`LoadingNotice` call refreshes named files. Cache matches append to the caller's
list without replacing existing contents or consuming the notice.

Two concrete parity mismatches were fixed:

- **ASCII-only `CompareText`:** Delphi folds only ASCII `a-z` when comparing a
  cached notice name with the requested name. The previous
  `StringComparison.OrdinalIgnoreCase` also folded non-ASCII pairs such as
  `É`/`é`, causing an incorrect cache hit. `NoticeManager` now uses ordinal
  ASCII folding for equality.
- **Delphi file encoding and line parsing:** `TStringListHelper.LoadFromFile`
  detects UTF-8, UTF-16LE, and UTF-16BE BOMs, treats syntactically valid
  BOM-less multibyte UTF-8 as UTF-8, and otherwise falls back to the configured
  ANSI encoding. It then splits CRLF, LF, and CR without adding an extra row
  after a final terminator. `NoticeFileHost` previously used a fixed encoding,
  so BOM-less UTF-8 announcements decoded as ANSI. It now follows the helper's
  detection and splitting rules; its optional encoding overrides the fallback,
  not Delphi's BOM/UTF-8 detection.

The validator uses a fake clock and fake notice host to cover cache hits,
ASCII and non-ASCII case boundaries, source-slot ordering, append/no-consumption
behavior, known slots with null line lists, time-independent caching, manual
refresh, failed-read logging and preservation, recovery, 100-slot capacity,
overflow, and disposal cleanup. Temporary files exercise `NoticeFileHost`
encoding fallback, BOM-less UTF-8, UTF-8/UTF-16 BOMs, CRLF/LF/CR boundaries,
interior blank lines, trailing terminators, malformed UTF-8 fallback, and empty
files.

Remaining boundary: notice substitution, packet compression, client display,
line-notice timing/scrolling, and server configuration of refresh intervals are
outside `NoticeM.pas` and are not changed by this validator.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/031/NoticeManagerParity.Check.csproj -c Release -p:NuGetAudit=false
```
