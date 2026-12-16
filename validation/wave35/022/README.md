# Wave 35 / 022 — siege guild dialog selection events

Reviewed `TFrmAttackSabukWall` event handlers in `M2Engine/Forms/AttackSabukWallConfig.pas`, its DFM event wiring, and `AttackSabukWallConfigForm`.

The Delphi list box uses `OnClick`, while the WinForms port wires `SelectedIndexChanged`. Clearing or rebuilding a previously selected WinForms list can raise `SelectedIndexChanged` and clear `EditGuildName`. In particular, `Prepare(false)` sets the selected attacker's guild name before rebuilding the list. The change guards only list-reload notifications, so explicit user selection continues to update the editor.

The focused Windows Release check instantiates the managed dialog with fake guild, attacker, and castle adapters. It checks explicit selection, a prepare/reload sequence for edit mode, the checkbox behavior, and Delphi source/DFM event anchors.

Run from `CSharpPort` on Windows with:

```powershell
dotnet run --project validation/wave35/022/AttackSabukWallConfig.Check.csproj -c Release -p:NuGetAudit=false
```

The test does not connect to the game or read production configuration. Castle-manager integration and modal UI behavior in the complete application remain outside this dialog-level check.
