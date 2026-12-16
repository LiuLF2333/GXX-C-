# Wave 35 / 050 — HeroMagicCondition independent review

Independently reviewed the enum-narrowing change in `staged/M2Engine/Forms/uFrmHeroMagicCondition.cs` against `M2Engine/Forms/uFrmHeroMagicCondition.pas`, its DFM, `uCustomHeroMagic.pas`, and `M2Server.cfg`.

The compiler settings include `-$Z1`, which makes Delphi enumerations one byte. The form's OK handler directly casts each `ComboBox.ItemIndex` to the corresponding enum. For an unmatched VCL combo selection, `ItemIndex` is `-1`; the C# form first represents this as `SelectedIndex == -1` and now narrows it through `unchecked((byte)index)`, storing ordinal `255`. The same helper is applied to all five comparison-symbol fields and all five comparison-type fields. The enum declarations and name tables begin at ordinal zero in the same order as the managed arrays.

The DFM declares a 618 × 306 dialog, initializes the `LongWord` spin controls to zero, wires `FormCreate`, the OK button, and the hero-level type-change event, and orders the comparison values as represented in the C# form. The focused validator checks these anchors and the STA WinForms behavior, including zero-valued defaults, control visibility, and unmatched selection narrowing. Existing validators also pass. No production change was needed in this independent review.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/035/HeroMagicConditionEnumNarrowing.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/port_069/HeroMagicCondition.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_050/Manifest050.Check.csproj -c Release -p:NuGetAudit=false
```

All three Release checks passed during this review. This is a dialog-slice review only. It does not claim migration of the complete hero-magic manager or game runtime.
