# Wave 38 / 010 - GamePetEditor parity

Compared `staged/M2Engine/Forms/uFrmMainGamePets.cs` with
`M2Engine/Forms/uFrmMainGamePets.pas` and
`M2Engine/Forms/uFrmMainGamePets.dfm`. The parity fixes are implemented in the
staged form, and this focused Release check is now a regression test.

## Production fixes covered

- The tab order and control ownership follow the DFM: basic settings, upgrade
  experience, then parameter settings, with the fixed-experience controls on
  the experience page. `DoOpen` resets the active page to zero.
- New and empty pets use the DFM defaults `LevelDifference = 2` and
  `HPScale = 50`, and the four documented experience controls allow values up
  to `2100000000`.
- `AddPet` and `EditPet` enable only the pet-save button, while `DeletePet`
  enables neither save button.
- `DoOpen` resets only the pet and parameter save buttons. `btnSaveExp` starts
  enabled from the DFM, is disabled by saving, and stays disabled when the same
  form is reopened because Delphi does not reassign it in `DoOpen`.
- Duplicate pet names use a case-insensitive check for the covered ASCII
  vectors (`Wolf` / `wolf`).
- Experience cells accept Delphi `StrToInt64Def` decimal and hexadecimal forms.
  Hexadecimal input is limited to 64 bits instead of wrapping, so
  `$10000000000000001` saves as zero. An embedded NUL after at least one digit
  terminates the value successfully. Saving writes exactly `Level1` through
  `Level1000`.
- Declining the experience-scheme confirmation preserves the selected scheme.
  Pet-suffix trimming follows `SysUtils.Trim`, which trims characters through
  U+0020 and preserves NBSP.

## Boundaries

- The WinForms form keeps its rebuilt dimensions, labels, layout, and control
  types (`NumericUpDown` / `CheckBox` in place of `TSpinEditEx` / DFM widgets);
  this check verifies functional projection rather than pixel-identical DFM
  layout.
- Duplicate-name matching uses `StringComparison.OrdinalIgnoreCase`, an
  approximation of locale-sensitive VCL `TStrings.IndexOf`
  (`AnsiCompareText`), so non-ASCII locale-specific collation is not claimed
  equivalent.
- The check covers the listed functional regressions but does not exhaustively
  apply all 19 experience schemes, all setup fields, the
  `ClientPickItemsKeyEnabled = false` branch, or every post-delete control state.

The validator uses an isolated in-memory `IPetEditorHost`, real WinForms
controls, and Win32 dialogs only to answer confirmation/error prompts. It does
not open project data or connect to game services. Its dialog watcher is scoped
to the test process and UI thread, validates visible enabled Button-class child
controls, uses a bounded synchronous button click, and cancels and joins its
watcher in `finally` so a failed assertion cannot leave a modal automation task
running. Modal test callbacks close their forms in `finally`.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave38/010/GamePetEditorParity.Check.csproj --configuration Release -p:NuGetAudit=false
```
