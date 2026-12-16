# Wave 35 / 051 — independent dialog UI cross-review

Read-only cross-review of tasks 004, 006, 010, and 013 against their Delphi forms, DFM resources, and existing focused validators. No production code was changed.

The custom-magic copy buttons measured at the expected DFM bounds, and the confirm-replace dialog matched the DFM's `Microsoft Sans Serif` font and 328×98 client size. The confirm dialog also retains the screen-centered startup, modal-result values, and tested `MulDiv` positioning. Its C# prompt label explicitly sets `UseMnemonic = false`, while Delphi VCL `TCustomLabel.Create` initializes `ShowAccelChar = true`. Therefore input containing `&` is rendered differently. The source is SynEdit SearchReplaceDemo code under MPL/GPL, so this review does not change the port.

The review initially found two issues in the first-party combat-power dialog slice. The DFM explicitly sets the form font to Tahoma, and the DFM's `seVarIndex` uses equal zero endpoints. In the owned component dependency `Component/Mir2Ctrls/source/SpinEditEx.pas`, `TSpinEditEx.CheckValue` applies a bound only when `MaxValue <> MinValue`; equal zero endpoints leave the signed integer unrestricted. Wave 35/010 corrected the managed font and preserves the full signed integer range, including negative indices. Its focused check now covers those source-derived defaults and bounds.

The replace-dialog DFM inherits five option checkboxes with explicit 133×17 bounds. The staged C# form sets each checkbox to `AutoSize = true` and gives it only a top coordinate. On this Windows run, their measured bounds were 85×20 or 122×20. That changes the controls' hit regions and does not reproduce the inherited DFM layout. The new case-insensitive replacement-history logic itself passed its focused and existing regression checks.

The diagnostic project records the original runtime font and control bounds while checking the DFM and component-source anchors. It was diagnostic-only and did not alter production files. The first-party combat-power findings above were corrected in Wave 35/010. The replace-dialog checkbox size and confirm-dialog ampersand findings remain documented boundaries in the SynEdit sample-derived UI. No third-party production code was changed.

Commands run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/051/DialogCrossReview.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/004/CustomMagicCopyDialog.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/006/ConfirmReplaceDialogBoundary.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/010/CombatPowerAddVarDialog.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/013/ReplaceHistoryCaseMatching.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/replace_dialog/Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_049/Manifest049.Check.csproj -c Release -p:NuGetAudit=false
```

All seven commands passed. The diagnostic output confirmed the combat form's inherited font was `Microsoft YaHei UI` on this machine, and showed the checkbox bounds noted above. A machine-default font is environment-dependent, which is why the absence of the DFM's explicit Tahoma assignment remains the portability concern.
