# Wave 39 / 015 - Envir map decoding parity

Compared `M2Engine/Envir.pas` with `staged/M2Engine/Envir.cs`. The audit
covered:

- Packed map records and constants (`TMapHeader`, `TENMapHeader`,
  `TEIMapHeader`, `TMapUnitInfo`, `TNewMapUnitInfo`, `TReturnMapInfo`,
  `TENMapInfo`, `TEIMapTileInfo`, `TEIMapInfo`), lines 18-139.
- Creation, initialization, and cleanup paths (`Create`, `Destroy`,
  `Initialize`), lines 3506-3697 and 4173-4207.
- Binary detection, parsing, payload traversal, cell flags, and door collection
  (`DoLoadMapData`, `LoadMapData`, `LoadEIMapData`), lines 3699-4171.
- Coordinate bounds and column-major access (`GetMapCellInfo`), lines
  1612-1623, plus door proximity rules and the existing recovered coordinate
  policy slices.

`Envir.cs` intentionally owns only the host-independent map-file decoder. It
does not recreate `TEnvirnoment` object graphs, mutable map cells with object
lists, live `TDoorObject`/status reference counts, map initialization and
destruction, gates, quests, timers, or global M2 state. Existing
`RecoveredSlices` policies retain the host-coupled coordinate and routing
surfaces.

## Concrete fixes

1. **EI probing order:** Delphi calls `LoadEIMapData` before `LoadMapData`, based
   on a 28-byte probe. `Decode` previously rejected anything shorter than the
   52-byte ordinary header before probing EI. A valid 1x1 walkable EI file is
   only `28 + 0 + 14 = 42` bytes. EI detection now runs first, followed by the
   52-byte ordinary-header and 54-byte EN-header gates.
2. **EI exact-length classification and overflow order:** `DoLoadMapData`
   selects EI only when the file length exactly equals
   `28 + floor(3 * cells / 4) + 14 * cells`. The managed check now computes this
   in `long` and returns to ordinary-map dispatch on any mismatch before
   rejecting dimensions, narrowing to `int`, or calculating the loader offset.
   Valid EI maps remain exempt from the ordinary 1,000,000-cell cap while still
   rejecting lengths beyond signed 32-bit addressing. The source's distinct
   loader seek (`floor(cells / 4) * 3`) is deliberately preserved for cell
   counts not divisible by four.
3. **Defined EI prefix test:** the first 20 header bytes (`Desc[0..4]`) are now
   checked byte by byte. The previous `stackalloc byte[20]` comparison assumed
   zero-initialized stack memory, which C# does not guarantee.
4. **No mutable title static:** `Map 2010 Ver 1.0` is now an immutable UTF-8
   literal span. This removes the private writable `byte[]` static from the
   decoder and leaves no shared mutable state for concurrent calls.
5. **Diagnostic accuracy:** the ordinary-header error now states 52 bytes rather
   than 51, and the EN probe reports its actual 54-byte requirement.

## Verified parity

The validator compiles only `staged/M2Engine/Envir.cs` and asserts anchors in a
copy of the original Delphi `Envir.pas`. It covers:

- All five formats, header sizes 52/54/28, record strides 12/14/36/15/14,
  little-endian fields, XOR decoding, the EN `BkImgNot xor $AA38 == $2000`
  rule, foreground precedence, and exact EN short-string title matching.
- EI 1x1 short files, 16-bit little-endian dimensions, odd cell counts, the
  validation-versus-seek offset difference, exact-length rejection, the
  all-zero five-Integer `Desc` requirement, attribute independence, malformed
  zero/huge dimensions, and large EI maps above one million cells.
- Column-major `x * Height + y` flags, `GetCellFlag` negative/upper-bound
  checks, 1,000,000-cell inclusive ordinary limit, 1,000,001 rejection,
  per-axis dimensions above 1,000, and non-overflowing 65,535-square headers.
- Door scan order (x outer, y inner), high-bit plus nonzero low-seven-bit marker
  filtering, `0xFF` as ID 127, exclusion of `0x80`/`0x07`, inclusive `<= 10`
  and exclusive `11` Chebyshev boundaries, different-ID separation, and reuse
  of the first earlier matching status group.
- Truncated payload rejection, non-EI trailing-byte tolerance, exact EI trailing
  rejection, non-zero-based `ReadOnlySpan` slices, input immutability,
  independent decoded results, read-only door views, no mutable static decoder
  fields, no public result setters, and parallel decoding without cross-talk.

## Deliberate safety boundaries

- Delphi ignores `FileRead` counts and can read zeroed or stale local buffers
  from truncated files. The port rejects missing payload bytes.
- Delphi `Initialize` allocates `MapCellArray` only when both dimensions exceed
  one, leaving several narrow-dimension paths unsafe. The port safely accepts
  positive `1xN`/`Nx1` layouts covered by existing validators and rejects zero
  dimensions.
- Delphi uses unchecked 32-bit products and fixed one-million-entry buffers;
  the port uses `long`/`checked` calculations and rejects out-of-contract
  counts instead of reproducing memory corruption.
- Delphi's shared `TDoorStatus` pointer equality is represented by
  `SharedStateGroup` plus ordered `MapDoorMarker` records. Door objects,
  reference counts, timers, and mutations remain host-owned.
- Full `TEnvirnoment` runtime behavior, initialization/cleanup of live object
  lists, map configuration parsing, weather, gates/routes, and coordinate
  helper algorithms remain outside this decoder slice and are covered by their
  own host-injected validators.

## Release verification

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave39/015/EnvirParity.Check.csproj --configuration Release -p:NuGetAudit=false
```

The project sets `TreatWarningsAsErrors=true`. The focused checker and the
existing `port_052`, `wave13/manifest_042`, and `wave21/m2_map_scene`
validators pass in Release.
