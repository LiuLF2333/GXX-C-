# Wave 39 / 010 - DropLimit map ShortString, best-fit, and byte truncation

This check compares `staged/M2Engine/ItemDropLimit.cs` and
`staged/M2Engine/RecoveredSlices/Wave9_073_DropLimitMapShortStringPolicy.cs`
with `M2Engine/ItemDropLimit.pas`, `Common/Grobal2.pas`, and the Delphi
Unicode-to-`ShortString` assignment path.

## Source findings

- `ItemDropLimit.pas` declares `TDropItemRule.MapName: string[MAP_NAME_LEN]`
  and `Common/Grobal2.pas` fixes `MAP_NAME_LEN = 30`. In this Unicode Delphi
  build, assigning a Unicode `string` to that field calls `_UStrToString` with
  `MaxLen = 30`: it clamps the source to 30 UTF-16 units, converts through
  `WideCharToMultiByte(DefaultSystemCodePage, 0, ...)`, and finally clamps the
  destination to 30 ANSI bytes. Reading the field decodes those retained bytes.
- `LoadConfig` uses a `TStringList` only to enumerate INI sections. Each
  section name is passed to `AddItem`, then `TDropLimitItem.Load` assigns `S1`
  to `ItemRule.MapName` and calls `Add`, which copies the record. The C#
  `LoadConfig -> Add -> UseMapNameEncoding -> MapName` path keeps that order
  and applies the runtime legacy encoding at insertion.
- The previous managed policy only decoded after truncation and called
  `Encoding.GetBytes`. Consequently it skipped round-trip canonicalization
  when the input fit, used .NET's fallback instead of Windows ACP/CP936
  best-fit, and did not follow Delphi's 30-unit source clamp.

## Implementation

`Wave9_073_DropLimitMapShortStringPolicy.Store` now:

- keeps the existing `(string?, Encoding)` signature and nil/empty behavior;
- clamps the Unicode source to `CapacityBytes = 30` UTF-16 units;
- on Windows calls `WideCharToMultiByte` for the supplied encoding's code page
  with flags zero, so both explicit CP936/CP1252 test encodings and the host
  ACP get the same best-fit behavior as Delphi;
- falls back to the supplied `Encoding.GetBytes` outside Windows or when Win32
  rejects the code page;
- always decodes the retained prefix, even when it is shorter than 30 bytes,
  so best-fit and fallback conversions become the canonical stored string
  rather than retaining the original Unicode spelling;
- cuts at byte 30 after conversion. If a CP936 double-byte character straddles
  byte 30, its retained lead byte is decoded through the configured decoder
  fallback (`?` for normal CP936 encodings), the result re-encodes to 30 bytes,
  and storing it again is idempotent.

CP936 best-fit aliases `É` and `é` to the same `A8 A6` bytes and decodes both
as `é`; the stored rule therefore uses `école` just as Delphi's ShortString
field does. The old `validation/wave9/073` assertion that preserved the
original `École` spelling was updated to match that legacy round-trip rather
than retaining an unverified compatibility exception.

`staged/M2Engine/ItemDropLimit.cs` did not need modification. `TDropItemRule`
still retains raw caller text before attachment, `TDropLimitItem.Add` still
copies the rule and activates the runtime encoding on the copy, and later
`MapName` edits on the stored rule go through the same policy.

## Focused validation

The isolated Release check anchors the Delphi field width, `TStringList`
section path, record copy, and assignment. It covers:

- null, empty, 29/30/31 ASCII bytes, 15/16 CP936 Chinese characters, and a very
  large Unicode tail;
- CP936 `A²B -> A2B` and `A¦B -> A|B`, CP1252 `AΩB -> AOB` and unmappable
  `A中B -> A?B`, plus the active Windows ACP variant;
- fitting `École` canonicalization through CP936 best-fit and the same alias
  crossing the 30-byte boundary;
- a CP936 character split at byte 30 (`D6` retained, `D0` dropped), verifying
  replacement decoding, the 30-byte output bound, and idempotence;
- caller-owned rule preservation, manager `Add` copying, stored-rule setter
  canonicalization, and the `LoadConfig` section load path;
- UTF-8 caller compatibility and the existing null-encoding exception contract.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave39/010/DropLimitMapShortStringParity.Check.csproj `
  --configuration Release `
  -p:NuGetAudit=false `
  -p:TreatWarningsAsErrors=true
```

Also rerun the existing Wave 9 / 073 check:

```powershell
dotnet run --project validation/wave9/073/Wave9_073.Check.csproj `
  --configuration Release `
  -p:NuGetAudit=false `
  -p:TreatWarningsAsErrors=true
```

## Remaining boundaries

- Win32 best-fit requires a Windows host. Non-Windows hosts use the supplied
  .NET encoding and therefore do not reproduce Windows CP936/ACP best-fit
  tables.
- A .NET `string` cannot retain a raw incomplete trailing byte. A split CP936
  lead byte is represented through the encoding's decoder fallback (`?` with
  the normal replacement fallback); a caller-supplied exception decoder
  fallback will still throw on that invalid prefix.
- `TDropItemRule` created outside a manager has no runtime encoding and keeps
  its Unicode input until `Add` or `UseMapNameEncoding` attaches one. This is
  the existing caller-compatibility contract rather than an encoding-policy
  bypass.
