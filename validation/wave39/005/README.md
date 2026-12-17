# Wave 39 / 005 - EHookLIB ANSI code-page parity

Compared `staged/M2Engine/EHookLIB.cs` against `M2Engine/EHookLIB.pas`.

## Source findings and repair

- In `EHookLIB.pas`, the PE import descriptor name is used directly as
  `PChar(Base) + NameRVA` (`CurrName`, lines 756 and 817-818) and compared with
  `PChar(ExportModule)` through `StrIComp`. In the ANSI Delphi build this is a
  NUL-terminated byte string in the system ANSI code page.
- Module and procedure names are passed as Delphi `string`/`PChar` operands to
  `GetModuleHandle` and `GetProcAddress` (lines 864, 868, 886, and 900-902).
  The ANSI Win32 entry points consume system-ACP bytes.
- The unit declares no `ShortString` or `PAnsiChar` fields. Other `PChar`
  uses are pointer arithmetic for x86 instruction scanning, not text
  conversions. `PShortInt` and `PByte` likewise operate on raw code bytes.
- The managed `ReadAnsiZ` (`EHookLIB.cs`, lines 408-420) previously used
  `Encoding.Default`, which is UTF-8 (code page 65001) on .NET Core rather than
  the Delphi/Windows ACP. The replacement now selects `GetACP()` on Windows
  after registering `CodePagesEncodingProvider`, using replacement
  encoder/decoder fallbacks (`EHookLIB.cs`, lines 48-51 and 428-463). Non-Windows
  hosts and unavailable/unsupported ACPs fall back to byte-preserving Latin-1.
- PE import names are read through a bounded NUL-terminated path (`DecodeAnsiZ`),
  with a 260-byte ceiling for the managed memory probe (`EHookLIB.cs`, lines 36
  and 326). Existing `GetModuleHandleA`/`GetProcAddress` P/Invoke signatures
  (`EHookLIB.cs`, lines 502-509) retain
  `CharSet.Ansi`; native calls remain gated to Windows x86, where .NET marshals
  ANSI strings through the Windows ACP instead of Unix UTF-8.

## Validation

`Program.cs` compiles `EHookLIB.cs` directly in an isolated Release executable
with `TreatWarningsAsErrors=true`. It checks:

- Delphi and C# source anchors, absence of `ShortString` in the Delphi unit,
  absence of `Encoding.Default` in the managed candidate, and the 260-byte
  import-name cap;
- explicit CP936 Chinese and ASCII decoding, Windows `GetACP` selection,
  `CharSet.Ansi` marshaling via `lstrlenA`, and the production
  `LegacyAnsiEncoding` property;
- empty spans, empty/NUL-only inputs, embedded NUL termination, a null encoding
  argument, and empty native reads;
- invalid CP936 trails, truncated double-byte sequences, byte `FF`, and
  comparison against Windows `MultiByteToWideChar` on a CP936 host;
- byte-bound truncation inside CP936 characters and the 260-byte module-name
  limit, plus rejection of negative bounds;
- non-Windows Latin-1 selection without calling the ACP getter, simulated
  Windows ACP selection, and fallback for invalid code pages,
  `ArgumentException`, `NotSupportedException`, `DllNotFoundException`, and
  `EntryPointNotFoundException`;
- direct reflection calls to the production `ReadAnsiZ` against process memory
  on Windows, covering null addresses, embedded NUL, ACP decoding, and the
  260-byte cap.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/005/EHookLIBAnsiParity.Check.csproj --configuration Release -p:NuGetAudit=false
```

The Release run passed on this Windows ACP 936 host:

```text
Wave 39 / 005 EHookLIB ANSI parity checks passed (Encoding.Default=CP65001, LegacyAnsiEncoding=CP936, host=Windows).
```

## Remaining boundaries

- Native import/VMT patching still requires Windows x86. This validator exercises
  the managed codec and Windows ANSI marshaling, but does not mutate a loaded
  PE import table or invoke inline hooks.
- Latin-1 is a deterministic byte-preserving fallback for non-Windows or failed
  ACP discovery, not a claim that another platform has the Windows system ACP.
  EHookLIB's native patching path is unavailable there in any case.
- Malformed CP936 bytes use the runtime's replacement fallback, matching
  `MultiByteToWideChar` on the tested Windows CP936 host; strict decoding errors
  are intentionally not raised.
- The managed 260-byte read ceiling protects against walking unmapped memory.
  Delphi's direct `PChar` scan has no explicit ceiling, so an import name longer
  than 260 bytes is truncated by the managed probe.
- Module-name matching continues to use `OrdinalIgnoreCase`. The original
  `StrIComp` call and Windows loader naming rules remain the native reference
  for exotic non-ASCII module names.
