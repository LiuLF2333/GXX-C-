# Wave 35 / 026 — custom-magic INI integer reads

Compared `MagicIniDocument.GetInteger` and `GetBoolean` in `staged/M2Engine/uCustomMagicUtils.cs` with `TCustomIniFileEx.ReadInteger` and `ReadBool` in `Common/IniFilesEx.pas`, which are the underlying source calls used by `TCustomMagicConfig.LoadFromIniFile`.

The C# document previously accepted only decimal integers, whereas Delphi's custom INI reader normalizes `0x`/`0X` hexadecimal notation and delegates integer conversion to `StrToIntDef`. Integer reads now accept Delphi `$`, `0x`/`0X`, and `x` hexadecimal forms and preserve signed 32-bit bit patterns with unchecked sign negation. Direct `StrToIntDef` parsing accepts leading ordinary spaces and an optional sign, rejects trailing whitespace and tabs, and stops at the first NUL. The INI-file layer has a separate trim operation. `TMemIniFileEx.SetStrings` calls `SysUtils.Trim` on each line, key, and value, which removes characters through U+0020 but retains NBSP and other Unicode spacing. The managed editor still accepts textual `True`/`False` as an editing compatibility extension in Boolean reads.

The focused Release check uses a temporary UTF-8 INI and source anchors. It checks decimal and hexadecimal inputs, `Int32.MinValue`, signed `$FFFFFFFF`, leading-space-only parser behavior, tab/NBSP/trailing-space rejection, outer INI trim behavior, zero/nonzero Boolean reads, textual editor values, and malformed Boolean fallback. A temporary Delphi 37.0 Win32 probe confirmed the whitespace and signed-hex rules plus `0x` normalization. No live configuration or game service is used.

`uCustomHeroMagic.pas` uses `TFastIniFile`, not `TMemIniFileEx` or `MagicIniDocument`. The third-party FastIniFile source has its own `PChar`-based line, identifier, and value trimming in `TIniItems.SetTextStr` and `SplitStrings`. Its read path is represented by the separate `IHeroMagicIniFile` host adapter in the staged port. This task does not change or claim parity for that separate adapter.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/026/CustomMagicIntegerFormat.Check.csproj -c Release -p:NuGetAudit=false
```
