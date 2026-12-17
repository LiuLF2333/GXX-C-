# Wave 39 / 003 - NpcActionCmd ANSI and TStringList file I/O parity

Compared `staged/M2Engine/NpcActionCmd.cs` with `M2Engine/NpcActionCmd.pas`,
`M2Engine/StringListHelper.pas`, `Common/EncodingHelper.pas`, and the Delphi
RTL sources `System.Classes.pas` and `System.SysUtils.pas`.

## Delphi behavior

`NpcActionCmd.pas` implements `AddList` and `DelList` through `TStringList`:

- `LoadList := TStringList.Create;`
- `LoadList.LoadFromFile(sListFileName);`
- `LoadList.SaveToFile(sListFileName);`

The unit uses `StringListHelper`, so the one-argument `LoadFromFile` call
resolves to its class helper. That helper reads the raw bytes and executes:

```pascal
Size := TEncoding.GetBufferEncoding(Buffer, Encoding, DefaultEncoding);
SetEncoding(Encoding); // Keep Encoding in case the stream is saved
SetTextStr(Encoding.GetString(Buffer, Size, Length(Buffer) - Size));
```

`Common/EncodingHelper.pas` checks the UTF-8, UTF-16LE, and UTF-16BE BOMs in
that order, then runs `IsBufferUTF8(Buffer)` (including its accepted legacy
5/6-byte forms) and selects `TEncoding.NoBomUTF8` before falling back to the
list's `DefaultEncoding`. `TStrings.Create` initializes that default with
`FDefaultEncoding := TEncoding.Default`, which is the active Windows ANSI code
page (CP936 on the checked zh-CN host), not UTF-8.

Two RTL details matter for persistence:

- `TStrings.SetEncoding` clones non-standard encodings with `Value.Clone`.
  `TUTF8Encoding.Clone` returns `TUTF8Encoding.Create(FUseBOM)` with its default
  BOM flag set. Consequently, a BOM-less UTF-8 file is decoded as UTF-8, but a
  changed list is saved as UTF-8 **with** a BOM. Duplicate/no-op operations do
  not save and therefore preserve the original BOM-less bytes.
- `TStrings.SaveToFile` uses the encoding retained from the load, or
  `FDefaultEncoding` when no load selected one. `SaveToStream` writes the
  encoding preamble when `WriteBOM` is set (the default, even for an emptied
  list) and serializes `GetTextStr` with `sLineBreak` (`#13#10` on Windows) and
  a trailing line break. `SetTextStr` recognizes CRLF, LF, and CR as line
  breaks without creating an extra row after a trailing terminator.

`TStringStream` is not used by `NpcActionCmd.pas`, but its RTL behavior was
checked to avoid conflating the two APIs:

- `TStringStream.Create(AString)` calls `Create(AString, TEncoding.Default,
  False)`, so it encodes a Unicode string with the active ACP and writes no
  BOM. A Delphi 37 probe on zh-CN produced CP936 `D6 D0 CE C4` for `中文`.
- `TStringStream.Create(ABytes)` calls the RTL `TEncoding.GetBufferEncoding`,
  which recognizes BOMs but does **not** run `EncodingHelper.IsBufferUTF8`.
  BOM-less UTF-8 bytes therefore fall back to the ACP when read through
  `DataString`.
- `TStringStream.WriteString` only calls `FEncoding.GetBytes`; an explicit UTF-8
  encoding is required for UTF-8 output, and no preamble is added.

The validator uses byte vectors confirmed against Embarcadero Delphi 37.0 on
the zh-CN host (ACP 936), including:

- no-BOM UTF-8 `中文` -> save `EF BB BF E4 B8 AD E6 96 87 0D 0A`
- BOM-less UTF-8 after removing the only item -> `EF BB BF`
- ACP936 `中文` -> `D6 D0 CE C4 0D 0A`
- UTF-16LE -> `FF FE 2D 4E 87 65 0D 00 0A 00`
- UTF-16BE -> `FE FF 4E 2D 65 87 00 0D 00 0A`

## Managed fix

`NpcActionCmd.UpdateList` no longer calls `File.ReadAllLines` or
`File.WriteAllLines`:

- Reads the file as bytes with `FileShare.Read`, using the same BOM and
  permissive BOM-less UTF-8 detection order as `EncodingHelper`.
- Falls back to the active Windows ACP through the registered
  `CodePagesEncodingProvider` and `Encoding.GetEncoding(0, ...)`; no new
  `GetACP` or other P/Invoke was added to `NpcActionCmd.cs`.
- Preserves the selected encoding for save, including Delphi's observed
  BOM-emitting UTF-8 behavior after loading BOM-less UTF-8 and UTF-16 BOM
  preservation.
- Saves with the selected encoding or ACP default, emits the encoding preamble
  when present (including for an emptied list), and writes CRLF-delimited lines
  with a trailing CRLF.
- Retains the existing no-rewrite behavior for duplicates and absent removals,
  preserves the existing read/save failure log strings, and keeps directory
  creation in the add path.
- Adds an optional `Encoding? defaultEncoding = null` parameter to the public
  `AddListEntry` and `RemoveListEntry` methods. Existing four-argument callers
  use the active ACP; tests can supply CP936 deterministically on any host.

## Focused Release validation

The standalone validator uses a temporary local directory and removes it in a
`finally` block. It covers:

- Source anchors in `NpcActionCmd.pas`, `StringListHelper.pas`,
  `EncodingHelper.pas`, and the managed no-P/Invoke policy.
- Missing-file and nested-directory creation using the default ACP, including
  the zh-CN CP936 `D6 D0 CE C4` vector and no UTF-8 BOM.
- An empty file, LF/CRLF/CR input, interior empty lines, trailing-CRLF output,
  and CP936 preservation.
- Trimmed duplicate no-ops that do not rewrite bytes or normalize LF.
- CP936 add/remove, including a zero-byte file after removing the last ACP
  entry, and missing-file removal logging.
- BOM-less UTF-8 detection followed by a BOM-emitting save, duplicate no-op
  preservation, UTF-8 BOM retention, and BOM-only output after removing the
  last UTF-8 entry.
- UTF-16LE and UTF-16BE BOM roundtrips through add/save.
- Invalid-path, blocked-directory, and (on Windows) locked-file read/save
  failure logging without modifying the original file.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/003/NpcActionCmdFileEncoding.Check.csproj -c Release -p:NuGetAudit=false
```

Expected output:

```text
Wave 39 / 003 NpcActionCmd ANSI file I/O checks passed.
```

## Remaining boundaries and shared-layer notes

- The managed implementation uses .NET code-page replacement fallbacks.
  Windows `WideCharToMultiByte(ACP, flags=0)` best-fit mappings and invalid
  DBCS replacement details can differ; that belongs to the shared encoding
  layer and was not modified under this task's strict write scope.
- `staged/M2Engine/StringListHelper.cs` was not edited. It models the encoding
  selected by `LoadFromStream`, but does not itself model
  `TStrings.SetEncoding`'s `TUTF8Encoding.Clone` BOM-on-save behavior.
  `NpcActionCmd.cs` keeps a private focused codec so standalone validators that
  compile only `NpcActionCmd.cs` continue to build; consolidating this into the
  shared helper is a follow-up.
- `EncodingHelper.IsBufferUTF8` is intentionally permissive: some legacy ACP
  byte sequences that satisfy its UTF-8 shape test are classified as UTF-8.
  The managed detector reproduces that heuristic rather than improving it.
- On non-Windows hosts the production fallback is `Encoding.Default` unless an
  explicit encoding is supplied. The primary target is the Windows M2Engine
  runtime.
- This validates the standalone list file operations, not a live M2Engine host
  or all other `TStringList` consumers in `NpcActionCmd.pas`.
