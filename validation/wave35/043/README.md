# Wave 35 / 043 — ConfigMonGen independent appearance review

Independently reviewed `M2Engine/Forms/ConfigMonGen.dfm`, `ConfigMonGen.pas`, and the managed form after the Wave 35/002 caption-alignment change. The client size and docked control rectangles match the DFM at the current Windows DPI: 578×326 client area, a 578×300 list, and a 578×26 lower panel.

The source and runtime inspection found these control-property differences:

| Property | Delphi source/default | Managed runtime before correction |
| --- | --- | --- |
| ListBox item height | DFM explicitly sets 12 pixels | WinForms reports 20 pixels at 9-point SimSun |
| ListBox/Panel tab order | DFM `TabOrder` 0 / 1 | WinForms `TabIndex` 1 / 0 |
| Panel outer bevel | `Vcl.ExtCtrls.TCustomPanel.BevelOuter` defaults to `bvRaised` | WinForms `Panel.BorderStyle` is `None` |

The item-height measurement was cross-checked with a temporary Delphi 37.0 Win32 VCL probe. A standard list box reports 16 pixels with `Font.Height = -12`, and explicitly assigning `ItemHeight := 12` makes its runtime height 12. The first review run failed on the uncorrected 20-pixel height. The follow-up correction in Wave 35/002 set the item height to 12 and aligned list-before-panel tab order. The appearance review and the Wave 35/002 focused and legacy regressions now pass.

The panel bevel remains an unresolved rendering difference. WinForms `Fixed3D` draws a sunken border, so it is not an equivalent of VCL's raised bevel. This review does not substitute an opposite bevel or add custom drawing. The centered child label and bevel inset should be considered together if this UI slice receives a visual follow-up.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/043/ConfigMonGenAppearanceReview.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave35/002/ConfigMonGenPanelParity.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/config_mon_gen/ConfigMonGen.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_044/Manifest044.Check.csproj -c Release -p:NuGetAudit=false
```

This is a control-property cross-check, not a claim of full form migration or pixel-identical rendering.
