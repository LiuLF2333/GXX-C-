# Wave 39 / 016 - GrobalItemRecords packed-layout parity

Compared `staged/M2Engine/GrobalItemRecords.cs` with the packed item-record
declarations in `Common/Grobal2.pas`, plus the compiler settings in
`DBServer/DBServer.cfg` and `M2Engine/M2Server.cfg`. Both configurations
select `-$A8`, `-$R-`, and `-$Z1`: records marked `packed` have no field
padding, range checks are off, and enums occupy one byte.

## Verified Delphi layout

The current source declares these sizes. The checker pins every record size,
every field offset, every `ByValArray` length, and every one-byte Boolean
(`I1`). All scalar fields use their Delphi widths: `Byte` is one byte,
`SmallInt`/`Word` are two, `Integer`/`LongWord` are four, `Int64`/`TDateTime`
are eight, and `Boolean` is one. Strings are `ShortString[N]` with a one-byte
length prefix and `N` payload bytes.

| Record | Packed size | Key layout / boundaries |
| --- | ---: | --- |
| `TStdItemEffect` | 14 | `FileIndex` 0..1, `ImageCount` 4, Booleans 5..7, `Time` 12..13 |
| `TStdItem` | 329 | `Name` 0..60, `DBName` 61..121, `Elements[25]` 235..284, `BagEffect` 293, `BodyEffect` 307, `Effect: Int64` 321..328 |
| `TCustomProperty` | 17 | Five bytes 0..4, `Values[3]: Integer` 5..16 |
| `TUserItemProgress` | 42 | `Open` 0, `Name[32]` 10..41 |
| `TUserItemProperty` | 470 | `Text[129]` 0..128, `TextColor` 129, `Properties[20]` 130..469 |
| `TUserItemFrom` | 96 | `ItemForm` 0, `MapName[31]` 1..31, `MonsterName[41]` 32..72, `MakerName[15]` 73..87, `DateTime` 88..95 |
| `TFluteInfo` | 4 | Two `Word` fields 0..3 |
| `TUserItem` | 998 | `MakeIndex` 0, `wIndex` 4, `Name[61]` 6..66, `btValue[14]` 71..126, `Flutes[8]` 204..235, `Progress[2]` 236..319, `CustomProperty` 320..789, `ItemFrom` 790..885, `btAddDataByte[20]` 896..915, `nAddDataInt[10]` 916..955, `sAddDataText[42]` 956..997 |

`TItemFormType` contains the ten ordinals 0..9 (`Unknown` through
`CaptureMonster`) and `TItemGroup` contains the thirteen ordinals 0..12
(`All` through `Other`). Both are C# `: byte` enums, matching Delphi `-$Z1`.

## Production changes

`staged/M2Engine/GrobalItemRecords.cs` keeps all public fields, field order,
marshalling attributes, and packed sizes unchanged. It fixes two managed
semantics gaps:

- Added deep `Clone()` methods for `TStdItem`, `TCustomProperty`,
  `TUserItemProgress`, `TUserItemProperty`, `TUserItemFrom`, and `TUserItem`.
  Every direct and nested managed array is copied, including `Progress[i].Name`,
  `CustomProperty.Properties[i].Values`, and the origin strings. The
  `PTUserItem` and `PTStdItem` constructors now snapshot their input with
  `Clone()`, so a wrapper no longer shares mutable arrays with the value passed
  to it.
- Added `AddDataTextCount` (2), `AddDataTextLength` (20), and
  `AddDataTextSlotSize` (21), plus `GetAddDataText`/`SetAddDataText`. They
  address the two inline 21-byte `ShortString[20]` slots inside the existing
  flat 42-byte `sAddDataText` field, retain the packed layout, enforce index
  0..1 and exact 42-byte backing-array checks, truncate raw payload bytes to
  20, clear the unused tail, and reject a null `Encoding`.

## Validation coverage

`Program.cs` is a standalone executable check linked only to
`staged/M2Engine/GrobalItemRecords.cs` and the copied Delphi/CFG source
anchors. It covers:

- Delphi constants, packed-record declarations, field anchors, and both
  `-$A8`/`-$R-`/`-$Z1` configuration anchors.
- Enum underlying types, ordinals, one-byte storage, unchecked low-byte
  narrowing, unnamed enum round-trip, and `Word`/`Integer` narrowing.
- `Marshal.SizeOf`, `Marshal.OffsetOf` for every field, `ByValArray`
  `SizeConst`, and `UnmanagedType.I1` on every Boolean.
- Default scalar values, zero-image marshalling of `default(TUserItem)` and
  `default(TStdItem)`, and materialization of every fixed array after
  deserialization.
- `GrobalShortString` length byte, payload truncation, tail clearing, corrupt
  length clamping, and raw multi-byte UTF-8 truncation.
- Full `StructureToPtr`/`PtrToStructure` round-trips with raw little-endian
  byte assertions for every record, including unaligned scalars, nested
  records, and the final byte of `TUserItem`.
- Deep copy isolation for every `Clone()` level and for `PTUserItem`/`PTStdItem`
  construction, including mutation of nested arrays.
- Add-data text slot 0/1 reads and writes, 20-byte truncation, slot isolation,
  clearing, invalid indices, null encoding, and malformed 41-byte backing
  arrays.

## Run

Run from the `CSharpPort` root:

```powershell
dotnet run --project validation/wave39/016/GrobalItemRecordsParity.Check.csproj -c Release -p:NuGetAudit=false
```

`TreatWarningsAsErrors` is enabled in the project file. The run passed and
printed:

```text
Wave 39/016 GrobalItemRecords packed-layout and record-semantics checks passed.
```

Related checks that compile the same production file also passed in Release:

- `validation/wave38/009/M2DataCommonParity.Check.csproj`
- `validation/wave28/043/GrobalShortString.Check.csproj`

## Remaining boundaries

- C# struct assignment (`var copy = original;`) still copies only the managed
  array references. Delphi record assignment copies inline arrays by value.
  Because the public array fields must remain `ByValArray` fields for
  marshalling, the language cannot intercept plain struct assignment. Callers
  must use `Clone()` or the existing copy helpers when taking an owning copy;
  `PTUserItem`/`PTStdItem` constructors only protect their initial snapshot.
- `default(T)` leaves managed array fields `null`, whereas Delphi's inline
  packed record always occupies its fixed bytes. On the tested .NET runtime,
  marshalling a default struct with null `ByValArray` fields produces an
  all-zero packed image and deserialization materializes arrays at their
  declared lengths; behavior on other runtimes/hosts is not asserted here.
- `ShortString` encoding is caller-supplied. The check uses ASCII and UTF-8
  raw-byte boundaries, but does not validate a specific Windows ANSI code page
  (for example the production Chinese code page) or round-trip through a real
  database or network host.
- The checked configurations have range checks disabled (`-$R-`) and one-byte
  enums (`-$Z1`). C# `unchecked` casts reproduce low-byte truncation for these
  enums, but this check does not claim Delphi behavior for builds compiled with
  range checks enabled or with a different enum-size directive.
- No live DB, `IUserShopBinaryCodec`, or historical binary fixture is loaded;
  this validator pins the source-derived packed layout and managed record
  semantics only.
