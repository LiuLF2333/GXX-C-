# Wave 38 / 015 - GameCommand Trim, ShortString, and spin parsing checks

Compared `staged/M2Engine/Forms/GameCommand.cs` with
`M2Engine/Forms/GameCommand.pas`, its DFM, `M2Engine/M2Share.pas`, and the
owned `Component/Mir2Ctrls/source/SpinEditEx.pas` dependency.

## Source findings

- `M2Share.pas` declares `TGameCmd.sCmd: string[25]`; in this Win32 ANSI build
  that capacity is 25 bytes in the active Windows code page. `GameCommand.pas`
  trims the command-name edit before assigning it to `sCmd`. The grid and
  editor format strings use `Format('%s %s', ...)` / `Format('@%s %s', ...)`
  without trimming, so a command with an empty parameter list retains its
  trailing separator; the managed display/apply paths no longer call
  `TrimEnd`.
- Delphi `SysUtils.Trim` removes and keeps code units by comparison with
  `' '` (U+0020). The managed policy now removes only U+0000 through U+0020
  at both ends and retains NBSP, U+3000, and other Unicode spacing.
- Delphi `_UStrToString` first clamps `SourceLen` to `MaxLen` (25 UTF-16
  units), then calls `WideCharToMultiByte` into an internal 512-byte buffer,
  and finally clamps the converted byte length to 25. `FitShortString` now
  truncates the managed string to 25 UTF-16 units before invoking any encoder,
  so an unmappable 26th character cannot throw under strict fallback and a
  large tail is not encoded.
- The default ACP encoding uses the registered `CodePagesEncodingProvider`
  with `Encoding.GetEncoding(0, ...)`. On Windows, conversion of the
  25-code-unit prefix calls `WideCharToMultiByte` with the selected code page
  and flags zero, matching Delphi's best-fit behavior, such as CP936
  `A¦B -> A|B` and CP1252 `AΩB -> AOB`. Explicitly injected test encodings
  continue to use their configured encoder fallback. The decoded prefix still
  uses the managed replacement fallback when byte 25 splits a multibyte
  character.
- `TSpinEditEx.GetValue` calls `StrToIntDef(Text, 0)`, while `SetValue` writes
  `IntToStr(CheckValue(Value))` and the inherited `CMExit` clamps only when
  needed. The port keeps a `NumericUpDown` subclass so existing tests and host
  code retain the `NumericUpDown` type contract, while parsing raw edit text
  with Delphi `Val`/`StrToIntDef` rules: leading ASCII spaces only, optional
  sign, `$`/`0x`/`X` hex prefixes, unchecked 32-bit hex bit patterns, full
  input consumption, and fallback on overflow or malformed text.
- Delphi `System._ValLong` treats a NUL after at least one digit as a
  successful terminator, so `12\0tail` returns `12`; a NUL before the first
  digit remains invalid.

## Focused validation

The Release check covers:

- Delphi Trim over all U+0000..U+0020 code units, NBSP, U+3000, and U+200B.
- 25/26 ASCII, 12/13 Chinese in CP936, Windows best fit under the host ACP,
  an unmappable 25th character under strict injected fallback, and a large
  unmappable tail after UTF-16 position 25.
- Decimal and hexadecimal `StrToIntDef` boundaries, signs, overflow, leading
  whitespace, trailing garbage, embedded NUL after digits, leading NUL, and
  malformed prefixes.
- `GameCommandSpinEdit` raw text retention, exit clamping, up/down buttons,
  and form apply integration, including the legacy `NumericUpDown` lookup and
  trailing separators in both the editor label and applied grid format.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave38/015/GameCommandShortStringTrim.Check.csproj -c Release -p:NuGetAudit=false
```

## Remaining boundary

Cutting a multibyte ANSI sequence at byte 25 stores a partial trailing byte in
Delphi and decodes that incomplete sequence to `?` in the managed string; the
raw partial byte is not retained. Non-Windows hosts retain the Latin-1
encoding fallback and cannot exercise Win32 best-fit conversion.
