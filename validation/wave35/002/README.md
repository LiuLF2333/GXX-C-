# Wave 35 / 002 — ConfigMonGen panel caption alignment

Compared `M2Engine/Forms/ConfigMonGen.pas`, its DFM, and the managed form. The DFM assigns a caption to `pnl: TPanel` and does not set caption alignment. VCL `TCustomPanel.Alignment` defaults to `taCenter`, and `VerticalAlignment` defaults to `taVerticalCenter`. The C# form represented the panel caption with a label, but explicitly set `MiddleLeft` and a five-pixel left padding. The managed caption now uses `MiddleCenter` without the extra offset.

The focused Release check source-anchors the DFM panel and caption, inspects the managed label properties, the DFM's 12-pixel list item height, and list-before-panel tab order, and builds with warnings treated as errors. Existing `validation/config_mon_gen/ConfigMonGen.Check.csproj` and `validation/wave13/manifest_044/Manifest044.Check.csproj` cover the scan-lock, row formatting, clipboard, append, and modal-order behaviors.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/002/ConfigMonGenPanelParity.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/config_mon_gen/ConfigMonGen.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_044/Manifest044.Check.csproj -c Release -p:NuGetAudit=false
```

The test uses an idle fake host and does not open a live game list. The VCL panel's default raised bevel is not reproduced by this WinForms slice. WinForms `Fixed3D` draws a recessed border and would be visibly different, so this remains a documented visual boundary.

The default alignments are documented in the Embarcadero API references for [`TCustomPanel.Alignment`](https://docwiki.embarcadero.com/Libraries/Athens/en/Vcl.ExtCtrls.TCustomPanel.Alignment) and [`TCustomPanel.VerticalAlignment`](https://docwiki.embarcadero.com/Libraries/Florence/en/Vcl.ExtCtrls.TCustomPanel.VerticalAlignment).
