# Wave 36 / 005 — ViewLevel grid and form defaults

Compared `M2Engine/Forms/ViewLevel.pas` and its DFM with the implemented WinForms slice in `staged/M2Engine/Forms/ViewLevel.cs`.

The review found several concrete DFM mismatches. The managed form inherited WinForms' default font instead of the DFM's 9-point Songti font, and its two top-level mode radio buttons were not bold and had different bounds. Both level lists omitted the DFM's 12-pixel item height. The statistics grid used different column widths, left out the final blank data row, used default row heights, and marked both columns read-only even though the DFM enables `goEditing`. It set column names but did not explicitly set the visible header text. The C# slice now preserves those source properties and the DFM row/cell projections.

The focused Release validator inspects a real WinForms form instance and source-anchors the expected DFM/Pascal settings. It verifies form and radio fonts/bounds, both list item heights, grid headers, 50/157 column widths, 13 total displayed rows (column-header row plus 12 data rows), 18-pixel row heights, and editable cells. It does not create preview actors, recalculate game abilities, or load configuration.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave36/005/ViewLevelGridParity.Check.csproj -c Release -p:NuGetAudit=false
```

This is a UI/default and projection check. `IViewLevelHost` still must be integrated with the actual M2 share configuration, player/hero implementations, map lookup, and ability-recalculation routines before this form can preview live engine values.
