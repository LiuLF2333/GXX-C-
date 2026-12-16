# Wave 35 / 032 — custom item-property dialog layout

Compared `M2Engine/Forms/uFrmCustomItemProperty.pas` and its DFM with the staged WinForms form.

The DFM gives all 60 property checkboxes a `116 × 17` size. The C# form previously used a 20-pixel height. Since the final row is at y=462 and the binding tab reserves a bottom panel, the extra height could push the last controls outside the intended client region. The C# checkbox height now matches the DFM. WinForms `TextBox.AutoSize` also overrode the requested 20-pixel edit height to 25 pixels, so automatic sizing is disabled to preserve the DFM bounds.

The focused Release check verifies the 60 one-based checkbox/name pairs, all three column positions, checkbox dimensions, edit dimensions and maximum lengths, representative generated captions, and the initial text-variable line counter. It uses a fake host and does not load engine state or contact services.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/032/CustomItemPropertyFormLayout.Check.csproj -c Release -p:NuGetAudit=false
```

The broader custom-item save sequence remains covered by the existing Wave 9 and Wave 12 validators. This task addresses the DFM layout boundary and does not claim full server/client runtime integration.
