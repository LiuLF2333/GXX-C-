# Wave 32 — Delphi parity and slice audit

Wave 32 reviewed 23 self-owned C# slices against their Delphi sources. Third-party `Common` and `Component` code was outside this wave. The audit produced ten focused production corrections and recorded the validation scope and remaining slice boundaries below.

## Audits

| Task | Area | Result |
| --- | --- | --- |
| [001](001/README.md) | M2DataCommon | Source comparison, no production change |
| [002](002/README.md) | GameEvent | Source-anchor regression, no production change |
| [003](003/README.md) | Guild ranks | Corrected rank validation and offline-chief handling |
| [004](004/README.md) | M2Share | Source comparison, no production change |
| [005](005/README.md) | NPC condition commands | Existing 12 behavior checks passed |
| [006](006/README.md) | NPC action commands | Existing execution and policy checks passed |
| [007](007/README.md) | Plugin interface | 739 declarations and Win32 ABI layout checked |
| [008](008/README.md) | Plugin manager | Lifecycle checks passed; native plugins were not loaded |
| [009](009/README.md) | Map decoding | Corrected fixed-buffer cell limits and EI length handling |
| [010](010/README.md) | M2Threads | Corrected 32-bit tick-wrap sampling behavior |
| [011](011/README.md) | Cross-checks | Re-ran Envir, Guild, and M2Threads Release validators |
| [012](012/README.md) | ObjBase | Corrected default direction and extended-hide movement check |
| [013](013/README.md) | ObjHero and hero path directions | Documented slice coverage and boundary assumptions |
| [014](014/README.md) | ObjFireDragon | Avoided consuming randomness for an empty guard list |
| [015](015/README.md) | ObjMon2 | Removed the duplicate base-run call after attacks |
| [016](016/README.md) | ObjCustomMon | Recorded host responsibilities and unported effects |
| [017](017/README.md) | ObjPlayer experience | Recorded the unintegrated hero-sharing behavior gap |
| [018](018/README.md) | ObjNpc interactions | Source comparison and existing Release checks passed |
| [019](019/README.md) | ObjGuard patrol arithmetic | Preserved Delphi unchecked 32-bit arithmetic |
| [020](020/README.md) | ObjMon | Source comparison of implemented behavior slices |
| [021](021/README.md) | PathFind | Corrected `Stop` synchronization and tested map boundaries |
| [022](022/README.md) | ObjSmartMon inherited stats | Modeled Win32 Extended intermediate rounding |
| [023](023/README.md) | ObjAxeMon direction | Preserved unchecked arithmetic at Int32 boundaries |

## Focused Release checks

Run from the `CSharpPort` repository root. These checks cover the production corrections introduced in this wave.

```powershell
dotnet run --project validation/wave32/003/UpdateRanks.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/port_052/Envir.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave32/010/M2ThreadsCpuTickWrap.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave19/objbase/ObjBaseVisibility.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave32/014/ObjFireDragonGuardSelection.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave32/015/ObjMon2StickMonsterBaseRun.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave32/019/ObjGuardPatrolBounds.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave32/021/M2EnginePathFind.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave32/022/ObjSmartMonInheritedPercent.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave32/023/AxeDirectionBoundary.Check.csproj -c Release -p:NuGetAudit=false
```

The strict application-solution Release build was also checked during this wave. ObjPlayer manifest checks need `-p:NoWarn=CS0108` for the pre-existing `Gold` hiding warning in the validation host/staged slice. The warning is noted in [017](017/README.md) and [018](018/README.md).

## Recorded scope limits

Several files are behavior slices backed by runtime interfaces. These checks do not establish full application, network, persistence, combat, or native-plugin integration. In particular, `TPlayObject.GetExpNG` still lacks the Delphi hero-sharing branches even though a separate helper models those rules. ObjCustomMon also leaves persistent combat effects and host-owned movement behavior outside its current slice. See the linked audits for exact coverage and assumptions.
