# Wave 39 / 044 - PluginImplement bridge parity

Compared `staged/M2Engine/PluginImplement.cs` with the declarations in
`M2Engine/PluginImplement.pas` (lines 49-111) and implementations (memory
870-897, list 903-966, string list 972-1153, memory stream 1159-1222),
cross-checking collection and stream edge cases against the installed Delphi
`System.Classes` implementation.

## Production changes

All production edits are confined to `staged/M2Engine/PluginImplement.cs`.

### Export shapes, pointers, and ownership

- Added the missing `TMemoryAlloc`, `TMemoryFree`, and `TMemoryRealloc` helpers.
  Allocation is zero-initialized like `AllocMem`, non-positive sizes return nil,
  and allocation failures return nil instead of escaping. Free accepts nil.
- `TListAdd`, `TStringListAdd`, and `TStringListAddObject` now return `void`,
  matching the Delphi `procedure` declarations instead of leaking the internal
  `Add` index. Managed callers that need an insertion index use `PluginTList`
  or `PluginStringList` directly.
- `TListFree`, `TStringListFree`, and `TMemoryStreamFree` accept nil and no-op,
  matching Delphi's nil-safe `.Free`. Collection disposal and `Clear` drop
  handles without freeing the pointed-to memory; callers retain ownership.
- The managed facade exposes Pascal `BOOL` as C# `bool`; the native ABI
  declarations remain the 4-byte `int` delegates in `PluginInterface.cs`.

### TStringList conversion, encoding, and file boundaries

- Added the parameterless `TStringListCreate()` overload. Its default ANSI
  encoding is resolved through `CodePagesEncodingProvider` and
  `Encoding.GetEncoding(0)`, matching the Windows active ANSI code page rather
  than modern .NET's UTF-8 `Encoding.Default`.
- Separated the injected bridge ANSI encoding (`PAnsiChar`/`AnsiString`
  conversions in `_TStrList_*`) from the file encoding held by `TStrings`.
  Loading a UTF-8 or UTF-16 BOM file no longer changes the code page used by
  `GetText`, `GetItem`, and `SetText`.
- `LoadFromFile` now detects the UTF-8, UTF-16LE, and UTF-16BE BOMs, skips the
  preamble, and otherwise uses the default ANSI encoding. It does not
  heuristically treat BOM-less bytes as UTF-8. `SaveToFile` writes the selected
  encoding's preamble and CRLF text with exclusive `FileShare.None`, matching
  `TFileStream.Create(..., fmCreate)`.
- `Assign` copies strings, object handles, case/sort/duplicate options, and both
  default and file encodings. A disposed source fails before clearing the
  destination.
- `TStringList.Put` now rejects replacement while `Sorted` is true.
  `Duplicates` checks disposal like the other properties.
- `Find` uses Delphi's exact binary-search termination rules: `dupIgnore`
  stops at the matched midpoint, while `dupAccept` converges on the lower
  bound. Sorted `IndexOf` delegates to `Find`, and sorted `Add` therefore
  inserts at the same position as Delphi.
- `Sorted` and `CaseSensitive` update their flags in the same order as Delphi,
  so a comparer failure during sorting does not leave the list marked sorted.

### TMemoryStream buffer and lifecycle

- Replaced the `MemoryStream` wrapper with a byte buffer matching
  `TCustomMemoryStream`/`TMemoryStream` behavior:
  - unknown `TSeekOrigin` ordinals are ignored and return the unchanged
    position instead of throwing;
  - `Position` may be negative or beyond the end, `Read`/`Write` at negative
    positions return zero, and `Seek` returns the low 32 bits of the 64-bit
    position;
  - `SetSize` clamps a position above the new size; `Clear` and `SetSize(0)`
    release the buffer;
  - writing zero bytes at a positive position extends the size as Delphi's
    `Write` does.
- `Memory` now pins and returns the stream's actual backing buffer, so writes
  through the pointer are visible to the stream. The pin survives ordinary
  reads, seeks, in-capacity writes, and failed file operations, and is released
  before reallocation, replacement, clear, or disposal. A finalizer releases an
  abandoned pin if the caller forgets `Free`.
- `LoadFromFile` replaces the bytes only after the file has been read
  successfully. On success it retains an in-range position and clamps a
  position beyond the new size, matching `TMemoryStream.LoadFromStream`.
- `SaveToFile` writes the whole buffer independently of `Position` and never
  changes `Position`, including when opening or writing fails.

## Validator coverage

`Program.cs` compiles the production file directly and does not load any
third-party DLL or invoke the real plugin manager. It covers seven groups:

1. Reflection shape of memory/list/string-list/stream wrappers, zero-filled
   allocation, nil handling, and realloc-to-zero.
2. Nil-safe free, idempotent disposal, post-disposal rejection, caller
   ownership of pointer handles, and failed assign preserving the destination.
3. TList operations, ANSI item buffers with trailing NUL and in/out capacity,
   CR/LF/CR text splitting, empty text, and the no-argument constructor.
4. Case/sort changes, sorted `Put` rejection, exact `dupAccept`/`dupIgnore`
   `Find` positions, sorted `IndexOf`, and `Assign` option/encoding copying.
5. UTF-8/UTF-16 BOM load and save, ANSI and BOM-less UTF-8 behavior,
   bridge-vs-file encoding isolation, missing-file load failure, and exclusive
   save failure.
6. Memory stream read/write/seek, negative and 64-bit positions, invalid seek
   origin, zero-length write extension, resize/clamp/clear, live `Memory`
   backing writes, and re-pin after growth.
7. Memory stream file load/save, retained/clamped position, failed load/save
   preserving bytes/position/pin, empty-file load, and disposal boundaries.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/044/PluginImplementParity.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected result: seven PASS lines and
`Wave 39 / 044 Release validator passed: 7 groups.`

## Remaining risks and boundaries

- This file is a managed compatibility slice, not a native `stdcall` export
  table. `PluginInterface.cs` owns the unmanaged delegate layout. Managed
  `Span<byte>`/`string` parameters cannot distinguish nil from an empty value
  when a nonzero length is asserted; the native export shim must enforce those
  pointer/length preconditions.
- Delphi's `_TMemory_Realloc(P: Pointer; Size: Integer)` passes `P` by value and
  discards the updated pointer returned by `ReallocMem`. The managed
  `TMemoryRealloc` preserves that void contract, so callers must not rely on
  the old pointer after a growing realloc. Fixing the Delphi API would require
  an ABI change. The managed memory helpers use the process heap via `Marshal`,
  so memory allocated by Delphi's memory manager must not be passed to them or
  vice versa.
- Collection ordering currently uses `StringComparer.OrdinalIgnoreCase` and
  `StringComparer.Ordinal`. Delphi's default `UseLocale=True` uses
  `AnsiCompareText`/`AnsiCompareStr` (`CompareString` with the user's locale),
  whose linguistic collation can differ for punctuation and non-ASCII text.
  Hosts needing exact locale behavior can inject a `StringComparer` when
  constructing `PluginStringList`.
- Delphi raises `EListError`, `EStringListError`, and file-stream exceptions;
  this slice throws standard .NET exceptions (`ArgumentOutOfRangeException`,
  `InvalidOperationException`, `IOException`, and so on). The memory helpers
  swallow failures after cleanup as Delphi does, but there is no `MainOutMessage`
  log sink for those exceptions. Unmanaged export adapters must catch managed
  exceptions before returning across a native boundary.
- `Memory()` pointers are valid only while the managed stream remains alive and
  its buffer is not reallocated, replaced, cleared, or disposed. The native host
  must retain the managed stream handle for as long as a plugin keeps the raw
  pointer.
- `validation/port_049` was intentionally not modified because it is outside
  this task's write scope and encodes the old non-Delphi assumptions
  (`TListAdd` returning an index and an invalid seek origin throwing). This
  validator supersedes those checks.
