# Wave 36 / 008 — CombatPowerSetting copy-menu scope

Compared `TFrmCombatPowerSetting` in `M2Engine/Forms/uFrmCombatPowerSetting.pas/.dfm` with the implemented C# form.

The Delphi DFM assigns `pmCopy` to the `Header.PopupMenu` property of both `vstDefPower` and `vstVarPower`. The form's popup handler reads the clicked header column to choose a source job column. The C# form had assigned the menu to each entire `DataGridView` and its mouse handler accepted data rows, which exposed the header-only copy command on ordinary cells and allowed a body-cell click to replace the source column.

The managed form now assigns the shared menu only to default-grid value headers 1–3 and variable-grid value headers 2–4. Its click handler ignores right-clicks outside the header row. The focused Release check inspects the DFM source anchors and instantiated control properties, then exercises the handler with header and body click arguments. It uses a fake settings backend and does not open live game data.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave36/008/CombatPowerCopyHeaderScope.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave12/008/CombatPowerSetting.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_049/Manifest049.Check.csproj -c Release -p:NuGetAudit=false
```

This corrects the context-menu activation boundary. The WinForms grid remains an adapter slice and does not reproduce the full VirtualTreeView rendering and editing surface.
