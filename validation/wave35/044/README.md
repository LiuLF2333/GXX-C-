# Wave 35 / 044 — Global variable hexadecimal prefix review

This independent review revisits the `GlobalVarEditSession` parser and dirty-button mapping covered by Wave 35/034. The Pascal `strngrdVarSetEditText` branch and C# session state agree after the 034 correction. The existing 034 Release check, the global-session concurrency check, and `manifest_046` all pass.

A temporary Delphi 37.0 Win32 probe exposed an additional `StrToIntDef` gap in the C# integer parser. The Delphi results were `0x10 = 16`, `x10 = 16`, `X10 = 16`, leading-space `x10 = 16`, and `-0xFFFFFFFF = 1`. At review time, the production parser handled signed `$` notation but not these accepted `0x`/`x` aliases.

Follow-up status: Wave 35/053 added the missing prefixes, sign/wrap behavior, and source-backed whitespace handling. The focused regression in this directory now passes along with the related parser checks. The initial finding is resolved within the parser slices it covered.

Run the regression from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/044/GlobalVarHexPrefixes.Check.csproj -c Release -p:NuGetAudit=false
```

No production files were changed in this independent review. The prefix discrepancy was reported to the migration owner for a narrow correction.
