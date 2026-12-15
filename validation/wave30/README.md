# Wave 30 — Client-HGE parity and regression checks

This stage completed source comparisons for Client-HGE and added narrowly scoped fixes where the C# behavior differed from the Delphi implementation. The migrated applications remain incomplete, as documented in the root README.

## Changes

- `001` fixes wait-all handling so an early auto-reset event stays signaled until all async calls and handles are ready.
- `002` reviewed `AxeMon.GetDefaultFrame`. No discrepancy was found, and the existing `wave3_024` check passed.
- `003` opens module files with shared read/write access, matching Delphi `MD5File` behavior during updates.
- `004` preserves the `-1` custom-effect file-index sentinel even when the effect-image collection is empty.
- `005` matches Delphi's direct direction comparisons and unchecked 32-bit arithmetic at integer boundaries.
- `006` verified that `ClientBuff` preserves its two mutable integer fields. No production code change was needed.
- `007` reviewed the SDK UI-loader candidate order and stream handling. No production code change was needed.
- `008` matches the exact `SC_RESTORE` comparison used by Delphi and tests adjacent system-command values.
- `009` exposes the Delphi build-mode choice for whether the main timer participates in the client-exit guard. The default remains compatible with existing callers.
- `010` places `Saying` target effects under the same target-configuration gate as Delphi. The existing broader check was updated to match.
- `013` reviewed `DrawScrn` behavior and found no source-backed low-risk change. The existing `port_081` check passed.
- `014` reviewed `DropItemsMgr` clearing and reuse-pool behavior. No production change was needed, and `port_082` passed.

Several additional audits confirmed existing parity without requiring production edits, including the `AxeMon`, `ClientBuff`, SDK UI-loader, `DrawScrn`, and `DropItemsMgr` slices.

## Run focused checks

Run the isolated Wave 30 checks and the affected existing regressions from the `CSharpPort` directory:

```powershell
pwsh -NoProfile -File validation/wave30/Validate-Wave30.ps1
```

The script disables NuGet audit metadata lookups for restore. The projects do not add external package dependencies. Several audit tasks also reused existing Release checks rather than copying them into this stage. All 15 checks passed in this environment.

## Build matrix

The safe application solution and portable staged-source audit are separate from the focused checks:

```powershell
dotnet build GameOfGeeM2.CSharpApps.sln -c Release -m:1 -p:TreatWarningsAsErrors=true -p:NuGetAudit=false
dotnet build GameOfGeeM2.CSharpPort.sln -c Release -m:1 -p:NuGetAudit=false
dotnet build StagedPortableAudit.csproj -c Release -m:1 -p:NuGetAudit=false
```

The `GameOfGeeM2.CSharpApps.sln` strict Release build passed with zero warnings and errors. `GameOfGeeM2.CSharpPort.sln` and `StagedPortableAudit.csproj` also passed, each with five CS0414 warnings for retained fields in `staged/Client-HGE/IntroScn.cs`. These state fields were left in place. NuGet audit metadata was disabled because the remote advisory feed is unavailable in this environment.

Do not add `ClientBass.Port.csproj`, `MemoryModule.Port.csproj`, BASS-bearing projects, or the quarantined Huorong checker to this verification matrix.
