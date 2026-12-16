# Wave 35 / 055 — DropLimitIniFile whitespace semantics

Compared the managed `DropLimitIniFile.Load` adapter with `TFastIniFile`'s parser in `Common/FastIniFile/FastIniFile.pas`, the Delphi unit selected by the M2Server project search path. The Delphi parser trims line-edge characters in the ASCII range `#1..' '`, trims section names against ASCII space, and trims the name/value edges using the same control/space range. Unicode whitespace such as NBSP remains part of an identifier or value.

The managed adapter used .NET `string.Trim()`, which removes additional Unicode whitespace and could change section/key identity or numeric values. It now uses the source's ASCII control/space range for physical lines, section labels, identifiers, and values. A UTF-8 temporary-file check anchors these behaviors to the checked-in Delphi FastIniFile implementation. It does not edit or compile the Delphi/Common implementation.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/055/DropLimitIniWhitespace.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave34/002/ItemDropLimitRemoveFailure.Check.csproj -c Release -p:NuGetAudit=false
```

This check is limited to INI whitespace parsing. It does not claim complete `TFastIniFile` compatibility for duplicate keys, inline comments, encoding defaults, or unrelated parser behavior.
