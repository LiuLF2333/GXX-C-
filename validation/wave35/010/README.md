# Wave 35 / 010 — Combat-power variable dialog

Compared `M2Engine/Forms/uFrmCombatPowerAddVar.pas` and its DFM with `staged/M2Engine/Forms/uFrmCombatPowerAddVar.cs`.

The selector starts with `D`, `M`, `N`, `U`, `J`, and `N$`; the first-character rule already accepts every `N`-prefixed name, which makes the source's later `N$` fallback unreachable. The batch checkbox starts checked and enables both index controls. The quantity uses the DFM's 1–600 bounds. Although `seVarIndex` declares both `MinValue` and `MaxValue` as zero, the shared `TSpinEditEx.CheckValue` only clamps when those endpoints differ, so this control accepts the full signed Integer range. The Delphi OK handler does not validate or reject a negative index. The C# NumericUpDown now models this as `Int32.MinValue..Int32.MaxValue`, and selection validation leaves the index unrestricted. The DFM also explicitly sets the form font to Tahoma, which is now reflected in C#.

The focused Release check anchors the Pascal event contract, DFM settings, and read-only shared `SpinEditEx.pas` implementation. It tests the C# defaults, Tahoma font, prefix validation, trim behavior, negative and extreme index values, quantity bounds, and batch-control enablement. It does not open a modal window or claim broader form integration.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/010/CombatPowerAddVarDialog.Check.csproj -c Release -p:NuGetAudit=false
```
