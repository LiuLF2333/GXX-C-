# Wave 13 manifest 005

This strict Release validator compiles the five staged candidates listed for task
`005` in `validation/wave11/audit-assignments.json`. Wave 12 has no validator or
fixture for these five units.

The check compares all `DXConsts` identifiers and values, checks the Delphi
`TDxCaptionColor` defaults used by `TDxComboBox`, and exercises the retained
inclusive rectangle boundaries. It also extracts the real 40-byte
`TGuiHeader` preceding `DLoginDlg` from `Client-HGE/DxComponent/GUI_Backup/Mir.GUI`.
That fixture establishes geometry at offsets 4/8/12/16, six flags at 20..25,
the mouse-event set value at bytes 26..27, and name/background/child count at
28/32/36. `DxComponents.cs` and `Main.cs` now match those bytes; the validator
checks a writer byte-for-byte against the fixture and reads it back with its
children.

The clipboard candidate remains a facade over the equivalent `StreamClipbrd`
implementation and is compiled here; `validation/wave8/062` separately checks
its serialized clipboard behavior.

Run with:

```powershell
dotnet run --project validation/wave13/manifest_005/Manifest005.Check.csproj -c Release
```
