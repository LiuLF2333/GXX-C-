# Wave 39 / 004 - fTxtEditor ACP, history, BOM, and line-ending parity

Compared `staged/M2Engine/Forms/fTxtEditor.cs` with:

- `M2Engine/Forms/fTxtEditor.pas`
- `M2Engine/Forms/fTxtEditor.dfm`
- `Component/SynEdit-master-XE10/Source/SynEditTextBuffer.pas`
- Delphi RTL `System.Classes.pas` and `System.SysUtils.pas` (`TStrings`,
  `TEncoding`, `TUTF8Encoding`, `TUnicodeEncoding`, and `TMBCSEncoding`)

## Delphi behavior

`fTxtEditor.pas` uses two default-encoded text file paths:

- History loads through `tmpStrs := TStringList.Create` and
  `tmpStrs.LoadFromFile(tmpFile)`, then saves through a fresh `TStringList` and
  `tmpStrs.SaveToFile(...EditorHisory.txt)` in `FormClose`.
- Scripts load and save through `syndtScriptEditor.Lines.LoadFromFile` and
  `syndtScriptEditor.Lines.SaveToFile`.

Neither path contains `StringListHelper` BOM-less UTF-8 detection. Delphi
`TStrings` defaults to `TEncoding.Default`, which is the active Windows ANSI
code page (ACP, CP936 on the checked zh-CN host), not UTF-8. On load, Delphi
recognizes the UTF-8, UTF-16LE, and UTF-16BE BOMs in that order; otherwise it
uses the ACP. BOM-less UTF-8 is therefore decoded as ACP bytes. A fresh
`TStringList` saves ACP, CRLF, a trailing CRLF, and no BOM; an empty list is a
zero-byte file.

The relevant RTL details are:

- `TUTF8Encoding` uses strict Windows UTF-8 decoding (`MB_ERR_INVALID_CHARS`);
  malformed bytes after a UTF-8 BOM fail instead of becoming U+FFFD.
- UTF-16 decoding copies complete 16-bit code units verbatim. It preserves
  unpaired surrogates, ignores one trailing odd byte when at least one code
  unit exists, and fails for a one-byte payload.
- `TMBCSEncoding` calls `WideCharToMultiByte` and `MultiByteToWideChar` with
  flags `0`. That includes Windows best-fit mappings, such as CP1252
  `AΩB -> AOB` and CP936 `A²B -> A2B`, with `?` for unmappable characters.
- `THistory.FileName` and `THistory.FilePath` are Delphi `string`
  (`UnicodeString`), not `ShortString`. History storage has no 255-byte
  truncation in the source.

`fTxtEditor.dfm` does not set `FileFormat` or `AppendNewLineAtEOF` on
`syndtScriptEditor`. SynEdit's `TSynEditStringList.Create` therefore selects
`sffDos` (CRLF). Its `SetTextStr` chooses U+2028 if any line separator exists,
otherwise Mac CR for CR-only, Unix LF for LF-only, and DOS CRLF for CRLF or
mixed CR/LF. `GetTextStr` normalizes all separators to the selected format
without adding a final terminator that was not present.

The DFM's `actSaveAs` action has no `OnExecute` handler. The managed SaveAs
dialog is a WinForms extension, not a Delphi behavior being claimed as parity.
Its new-document output still follows Delphi's fresh-editor defaults: ACP, no
BOM, and CRLF.

## Managed fix

`staged/M2Engine/Forms/fTxtEditor.cs` now uses the private
`TxtEditorFileCodec` for history and script files:

- Editor state starts with `DefaultAnsiEncoding`, no BOM, and CRLF. The default
  encoding comes from process `GetACP()` rather than `CurrentCulture` or
  `Encoding.Default` (which is UTF-8 on modern .NET).
- Windows multibyte conversion uses `WideCharToMultiByte` /
  `MultiByteToWideChar` with flags `0` for supported ANSI/DBCS code pages,
  preserving Delphi best-fit mappings instead of .NET's replacement-only
  default.
- Script BOM detection and preservation cover UTF-8, UTF-16LE, and UTF-16BE.
  UTF-8 decoding is strict, and UTF-16 encoding/decoding preserves individual
  code units, including unpaired surrogates and odd-byte boundaries.
- History load detects BOMs once, then parses with `TStringList` CRLF/LF/CR
  rules. History save always rebuilds a fresh ACP, BOM-less, CRLF-terminated
  list with a trailing CRLF after every record, even when the file just loaded
  had a BOM or another line ending.
- Script load records and script save reapplies the SynEdit format (DOS CRLF,
  Unix LF, Mac CR, or Unicode U+2028). Missing or present final terminators
  are retained.
- RichTextBox converts U+2028 to VT in its text view; the codec restores VT to
  U+2028 only when the document's selected SynEdit format is U+2028.
- Reads open with `FileShare.Read` (equivalent to Delphi
  `fmShareDenyWrite`), allowing readers while rejecting writers. Writes open
  with `FileShare.None` and truncate only after an exclusive handle is
  acquired, matching `TStrings.SaveToFile`'s in-place stream creation.
- `LoadScriptTxt` catches strict decode failures with the same user-visible
  open-failure path as other I/O failures.

## Focused Release validation

The standalone `TxtEditorAcpParity.Check.csproj` targets
`net10.0-windows`, sets `TreatWarningsAsErrors=true`, compiles the staged form
and its direct search-dialog dependencies, and copies the Delphi and SynEdit
sources into its output for anchor checks. It creates a unique directory under
`%TEMP%` for all file tests and removes it in `finally`.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/004/TxtEditorAcpParity.Check.csproj --configuration Release --artifacts-path validation/wave39/004/.artifacts -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Expected output:

```text
Wave 39 / 004 fTxtEditor ACP, history, BOM, and line-ending checks passed.
```

The validator covers:

- Source anchors for history/script calls, `THistory` string fields, DFM
  defaults and unhandled `actSaveAs`, and SynEdit's four line formats.
- Process ACP selection independent of `CurrentCulture`, empty/truncated BOM
  prefixes, full UTF-8/UTF-16 BOMs, UTF-32LE prefix classification, and
  BOM-only documents.
- CP1252/CP936 best-fit byte vectors, representable DBCS round-trips,
  unmappable `?`, and history path canonicalization.
- A history path over 255 bytes, `TStringList` CRLF/LF/CR parsing, trailing
  terminator handling, empty history output, and BOM removal when a loaded
  history file is rewritten.
- BOM-less UTF-8 must remain ACP, UTF-8/UTF-16 BOM save round-trips, strict
  malformed UTF-8 failures, odd-byte UTF-16 behavior, unpaired surrogates, and
  ACP no-BOM saving.
- DOS/Unix/Mac/Unicode normalization, mixed-ending precedence, preservation
  or absence of final terminators, and RichTextBox U+2028/VT conversion.
- Form-level reflection and integration checks for a fresh editor, first save,
  CRLF/LF/CR reload-save, UTF-8 BOM/LF retention, ACP persistence, and U+2028
  restoration.
- Missing paths, directory targets, read-only targets, locked files,
  concurrent-reader acceptance, writer rejection, and no truncation of a
  target when opening for save fails.

## Remaining boundaries

- The production API is Windows-targeted. Outside Windows it uses CP1252 and
  managed fallbacks; those cannot reproduce Win32 `TMBCSEncoding` best-fit or
  invalid-DBCS details.
- `SaveFileDialog` itself is not automated. The new-document test supplies the
  selected path and invokes the same `SaveCurrentFile` path after the dialog.
  The form's real `EditorHisory.txt` lifecycle beside the executable is also
  not exercised; history persistence is tested through the production codec
  and temporary files.
- Saving remains an in-place exclusive create/truncate without a temporary
  file or atomic rename. A failed open leaves the target untouched, but a
  disk-full or mid-write failure can leave a partially written file, as in
  Delphi.
- The managed `AddHistory` still caps the visible history at 100 entries;
  Delphi has no such cap. This predates the encoding fix and is separate from
  `THistory` record length, which is not shortened.
- RichTextBox cannot distinguish a literal VT from its U+2028 display
  surrogate once the handle has converted the text. For a file using
  `sffUnicode`, all such VT code points are written back as U+2028.
- The checked host uses ACP 936. Other ACPs are covered through explicit codec
  tests and the shared Win32 conversion path, not by changing the machine-wide
  system locale.
