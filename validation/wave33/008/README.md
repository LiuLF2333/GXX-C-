# Wave 33 / 008 — NoticeM cache and file-loading audit

Compared `GameOfGeeM2/M2Engine/NoticeM.pas` with `staged/M2Engine/NoticeM.cs`, including the existing NoticeM checks in Wave 8/044 and Wave 13/manifest 059.

The 100 cache slots start with empty names and null line lists. `GetNoticeMsg` scans the full cache before reading a file, appends every matching populated slot in source order, and does not fall through to disk for a known slot whose list is null. A new file is loaded into the first empty slot. A read exception is logged, while the slot name is still cached and the method still reports success, matching the Pascal `try/except` and assignments after it. `LoadingNotice` reloads only named entries and replaces their lines. File names concatenate the configured directory, notice name, and `.txt` suffix, as the source does.

The file host selects the process ANSI code page by default and delegates BOM detection to `File.ReadAllLines` when an encoding is supplied. The manifest check covers the process code-page selection, cache lookup and refresh, failed reads, missing files, and the 100-entry limit. The Wave 8 check covers the Delphi empty-string behavior.

No source-backed production mismatch was confirmed, so this audit made no production changes.

Both existing Release checks passed:

```powershell
dotnet run --project validation/wave13/manifest_059/Manifest059.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave8/044/Wave8_044.Check.csproj --configuration Release -p:NuGetAudit=false
```
