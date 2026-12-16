# Wave 35 / 053 — Delphi integer parsing boundaries

Compared `TDropLimitItem.Load`, `TFrmItemDropLog.LoadLog`, and the `TCustomIniFileEx.ReadInteger` adapter with their staged C# parsers.

A temporary Win32 probe compiled with the installed Delphi 37.0 `dcc32` showed that `StrToIntDef` accepts `$`, `0x`/`0X`, and `x`/`X` hexadecimal prefixes with an optional leading sign. Hex values are interpreted as 32-bit patterns, then a negative sign is applied with unchecked 32-bit negation. Decimal overflow returns the provided default. The same probe checked all leading characters `U+0000` through `U+0020`; only ordinary ASCII space is skipped. A trailing space, tab, NUL, or other control character causes the default value.

The C# implementations now follow those observed rules. `ItemDropLimit` preserves its existing culture-specific float/date parsing while integer fields use Delphi's integer syntax. The drop-log parser no longer trims numeric values before parsing, so non-delimiter control characters remain visible to the integer parser. The source tokenizer still splits on ordinary spaces and tabs before passing coordinate tokens, matching `GetValidStr3`.

The focused Release check compiles only the two staged slices and explicit source dependencies. It uses fake INI/runtime boundaries and in-memory log lines. No production files, services, or user data are accessed.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/053/IntegerParsingBoundaries.Check.csproj -c Release -p:NuGetAudit=false
```
