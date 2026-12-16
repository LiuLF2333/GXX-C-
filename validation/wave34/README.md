# Wave 34 — M2Engine source-parity review

Wave 34 completed seven focused comparisons between staged M2Engine C# slices and their first-party Delphi sources. The records are grouped under `001` through `007`.

| Task | Slice | Result |
| --- | --- | --- |
| 001 | `ItmUnit` item-affix arithmetic | Corrected `Int32` overflow, absolute-value, and packed `Word` narrowing behavior. A temporary Delphi Win32 probe checked the edge values. |
| 002 | `ItemDropLimit` load and remove behavior | Corrected disabled-load preservation, INI reopen failure state, remove exception propagation, and signed hexadecimal parsing. A temporary Delphi Win32 `StrToIntDef` probe checked signed hex boundaries and leading whitespace. |
| 003 | `SndaShop` file operations | Aligned save exception suppression and read-before-parse behavior. The staged `ViewList2` slice still has no SNDA save-button or dirty-state integration. |
| 004 | `RunSock` negative frame length | Recorded a source-level cursor-length discrepancy. No production decoder change was made because the peer's negative-length frame behavior has not been confirmed. |
| 005 | `StringListHelper` encoding and streams | Added source-anchored checks for the behaviors implemented in the existing slice. |
| 006 | `UserCmds` save path | Removed automatic environment-directory creation to preserve the Delphi file-operation failure boundary. |
| 007 | `UsrEngn` map-range arithmetic | Aligned unchecked subtraction and `Abs(Int32.MinValue)` behavior with the M2Server build settings. |

The seven focused Release projects and the affected legacy regression projects passed. The validation uses explicit source anchors, fakes, in-memory data, and temporary files. It does not connect to a game service, use production configuration, or claim whole-unit migration.

Run the focused Wave 34 checks from `CSharpPort`:

```powershell
dotnet run --project validation/wave34/001/ItmUnitUncheckedArithmetic.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave34/002/ItemDropLimitRemoveFailure.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave34/003/SndaShopSaveParity.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave34/004/RunSockNegativeFrameBoundary.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave34/005/StringListHelper.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave34/006/UserCmdSaveDirectory.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave34/007/UsrEngnRangeArithmetic.Check.csproj -c Release -p:NuGetAudit=false
```

Individual source comparisons, boundaries, and known integration gaps are recorded in each task's README.
