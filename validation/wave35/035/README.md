# Wave 35 / 035 — Hero magic condition enum narrowing

Compared `M2Engine/Forms/uFrmHeroMagicCondition.pas` with the staged WinForms candidate and checked the dialog DFM plus `M2Server.cfg`.

The Delphi dialog writes comparison enum fields by casting `TComboBox.ItemIndex` directly. An unmatched value is `-1`. The M2Server project uses one-byte enum storage (`-$Z1`), so accepting an unmatched combo selection stores byte ordinal `255`. The C# form displayed invalid enum values as an unselected `SelectedIndex` but previously copied `-1` back into its int-backed enums. The form now explicitly narrows each comparison selection to an unchecked byte before assigning the managed enum.

The strict Release validator anchors the behavior to the Delphi event source, DFM, and project setting. On an STA thread it checks the DFM dimensions and event wiring, symbol/type order, zero-valued defaults, the level-value visibility event, and invalid-enum behavior. It confirms unmatched selections write ordinal `255` for both level and HP checks. It does not open configuration files or connect to a game runtime.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/035/HeroMagicConditionEnumNarrowing.Check.csproj -c Release -p:NuGetAudit=false
```

This covers the dialog's initialization and condition editing paths. It does not review the complete custom hero magic manager or claim full unit migration.
