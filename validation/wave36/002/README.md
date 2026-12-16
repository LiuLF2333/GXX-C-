# Wave 36 / 002 — ViewHeroRcd DFM layout

Compared the binary `M2Engine/Forms/ViewHeroRcd.dfm` layout with `staged/M2Engine/Forms/ViewHeroRcd.cs`. The C# form previously used placeholder dimensions and grid sizes. It now preserves the DFM client size and font, each grid's row and column counts, row heights, explicit column widths, and fixed-row/fixed-column behavior. Fixed cells use the VCL button-face color.

The focused Release check instantiates the form and verifies the layout for the human, equipment, bag, skill, and successive-skill grids. It does not access game services or production data.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave36/002/ViewHeroRcdDfmLayout.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave9/080/Wave9_080.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_052/Manifest052.Check.csproj -c Release -p:NuGetAudit=false
```

The Delphi hero-record population procedures remain commented out. This check covers the form shell and grid layout only.

At the time of this check, `validation/wave13/manifest_052/Manifest052.Check.csproj` fails in its unrelated ViewKernelInfo assertion because `ThreadRows.Single()` is applied to the five-row initialization snapshot. The ViewHeroRcd-specific Release check and `validation/wave9/080` pass.
