# Wave 35 / 052 — SafeAreaManager case-comparison cross-review

Independently rechecked the `DelphiSameText` helper added in task 033 against the three Delphi `SameText` call sites in `TSafeAreaManager` and the installed Delphi 37.0 Win32 RTL.

The initial probe attempt was invalid because its source file was written as ASCII, replacing non-ASCII test characters with question marks. After writing a UTF-8-with-BOM Delphi source file, the Win32 probe confirmed `SameText` returned false for `É/é`, `Ā/ā`, `Σ/σ`, Turkish dotted/dotless I paired with ASCII `i/I`, and the ligature `ﬀ/FF`. A supplementary-plane Deseret pair was also false. ASCII `map/MAP` remains case-insensitive. These results match the RTL's default `CompareText` implementation, which folds only UTF-16 code units `a` through `z`; the separate locale-aware overload follows a different API path and is not used by these calls.

The existing `DelphiSameText` loop matches that source implementation. The focused `validation/port_043/SafeAreaManager.Check.csproj` passed in Release and covers all three map-lookup entry points with ASCII and non-ASCII examples. No production changes were needed.

This review covers key comparison only. It does not assert compatibility outside the Win32 Delphi compiler/runtime used by the source project and probe.

```powershell
dotnet run --project validation/port_043/SafeAreaManager.Check.csproj -c Release -p:NuGetAudit=false
```
