# Wave13 manifest 028 validation

This folder reviews the five candidates assigned by `validation/wave11/audit-assignments.json` manifest `028`:

- `GameCenter/GLoginServerRouteSet.pas` → `staged/GameCenter/GLoginServerRouteSet.cs`
- `GameCenter/GMain.pas` → `staged/GameCenter/GMain.cs`
- `GameCenter/Grobal2.pas` → `staged/GameCenter/Grobal2.cs`
- `GameCenter/GShare.pas` → `staged/GameCenter/GShare.cs`
- `GameCenter/ParadoxConv.pas` → `staged/GameCenter/ParadoxConv.cs`

The Pascal `TfrmMain.FormCloseQuery` starts the close-cleanup timer when closing is otherwise allowed and backup tasks remain. Only the confirmation prompt is conditional on `g_boHeroDBOK`. `GameCenterMainForm.CanClose` had also gated cleanup on database readiness, so it skipped task cleanup after an unsuccessful database check. The staged implementation now follows the Pascal condition; confirmation remains conditional on readiness.

The Release check compiles all five candidate files together with nullable analysis and warnings as errors. Its behavior checks cover route dialog layout/modal mode, close cleanup and confirmation branches, GShare INI/RunGate/process/WM_COPYDATA adapters, GameCenter constants/packed layouts/feature extraction, and representative ParadoxConv byte conversions and exception fields.

Run from the workspace root:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave13\manifest_028\Manifest028.Check.csproj --configuration Release
```

Result: passed; zero compiler warnings (warnings are errors).

Existing adjacent coverage also passed for `wave9/001` route layout and `wave12_011` ParadoxConv differential behavior. `wave12/028` checks a custom-item text-variable save flow and is unrelated to this manifest group.

Remaining scope gap: `GMain.pas` is a 7,060-line VCL application unit. The staged `GMain.cs` ports selected lifecycle and backup-list behavior behind host interfaces; setup wizard event handlers, process orchestration, and message dispatch still belong to application integration and are not claimed as fully ported by this validation. OS process launching and native window messaging are adapter-contract checked, not exercised against live game services.
