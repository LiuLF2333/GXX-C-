# Wave 35 / 054 — independent integer-parser review

Read-only cross-review of the Wave 35/053 integer parser changes in `ItemDropLimit` and `ItemDropLogParser` against `ItemDropLimit.pas`, `uFrmItemDropLog.pas`, `Common/HUtil32.pas`, and the shared `Common/FastIniFile/FastIniFile.pas` implementation.

The parser paths align with the source behavior checked here. Drop-limit fields call Delphi `StrToIntDef` directly after the tab-field split. The drop-log loader extracts seven fields with `GetValidStr3(..., [' ', #9])`; that routine skips repeated leading delimiters and returns each token without trimming unrelated control characters. It then calls `StrToIntDef` on the coordinate tokens. The C# `TakeToken` preserves this distinction, so ordinary spaces/tabs delimit tokens while vertical tab and other embedded controls remain in the value and are rejected.

The managed integer parsers accept `$`, `0x`/`0X`, and `x`/`X` forms with optional signs. Hexadecimal values use Win32 32-bit bit-pattern interpretation followed by unchecked sign negation. Decimal parsing accepts `Int32.MinValue` and falls back on overflow. The Delphi 37.0 Win32 probe recorded in task 053 found that a leading ASCII space is accepted, while leading tab/control characters and all tested trailing whitespace are rejected.

`TFastIniFile` normalizes the outer line/value whitespace when it reads an INI entry. Tabs inside the stored rule value remain as the field separators. This means the direct-parser whitespace cases are most relevant to the log tokenizer and direct helper tests, while the INI adapter supplies already-normalized outer text for drop-limit rules.

One adjacent adapter edge remains outside the focused parser update: `DropLimitIniFile.Load` uses .NET `string.Trim()` on the whole line and value, while the Delphi `TFastIniFile` parser trims characters in its ASCII control/space range. A file value padded with NBSP or other Unicode whitespace can therefore be normalized differently before `TDropLimitItem.Load` sees it. This does not invalidate the tab-delimited internal-field checks, but it is a source-backed INI-adapter compatibility boundary worth addressing separately if this adapter becomes a production host.

No production files were changed by this independent review. The following focused and legacy Release checks passed:

```powershell
dotnet run --project validation/wave35/053/IntegerParsingBoundaries.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave34/002/ItemDropLimitRemoveFailure.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave9/073/Wave9_073.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/018/ItemDropLogHexBoundary.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/itemdroplog/ItemDropLog.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_051/Manifest051.Check.csproj -c Release -p:NuGetAudit=false
```
