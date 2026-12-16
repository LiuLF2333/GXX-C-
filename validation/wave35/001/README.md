# Wave 35 / 001 — Custom-money form shell

Compared `M2Engine/Forms/uFrmCustomMoney.pas` and its DFM with `staged/M2Engine/Forms/uFrmCustomMoney.cs`. The Delphi unit contains no event handlers or business methods. Its DFM defines an empty 635 by 299 client area at the origin, system button-face and window-text colors, and a Tahoma 8.25-point font at 96 DPI.

The C# form matches that shell and exposes no controls. No production change was justified. This task covers the form declaration only. Custom-money data and editing behavior remain outside this Delphi form's implementation.

The isolated Release check source-anchors the behavior and instantiates the WinForms projection:

```powershell
dotnet run --project validation/wave35/001/CustomMoneyForm.Check.csproj -c Release -p:NuGetAudit=false
```
