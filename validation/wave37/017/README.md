# Wave 37 / 017 — hero-magic settings form

Compared the implemented `staged/M2Engine/Forms/uFrmHeroMagicSetting.cs` slice with `M2Engine/Forms/uFrmHeroMagicSetting.pas/.dfm` and the Delphi `TSpinEditEx.CheckValue` implementation.

Form behavior now follows the Delphi control rules in the reviewed paths. The UseRate editor sets both endpoints to zero, which means unrestricted signed `Integer` input because `TSpinEditEx` only clamps when `MaxValue <> MinValue`. `GetValue` uses `StrToIntDef(Text, 0)`, and an empty spin edit is reset to its zero minimum on exit. AttackRange is clamped to 0 through 20. The WinForms grid now permits negative rates, maps empty or invalid spin text to zero, and applies the AttackRange bounds. The Delphi target editor offers Enemy, Self, and Master on the wizard tab, while warrior and taoist tabs include Partner. The managed form previously offered all four targets in every tab. It now restricts the wizard cell while editing and restores the full display list afterward so an existing Partner setting remains visible.

The C# form and help label now preserve their explicit DFM font choices. The help text geometry and font, client size, button size and position, grid header/default row heights, common column widths, and expanding condition column are checked by the focused test. A layout check also caught and corrected the Save button's right-anchor shift when its bottom panel was resized during layout.

Run the isolated Release check from `CSharpPort`:

```powershell
dotnet run --project validation/wave37/017/HeroMagicSettingParity.Check.csproj -c Release -p:NuGetAudit=false
```

It passed with warnings treated as errors. Its source anchors read the Delphi form, DFM, and shared spin control. Runtime checks instantiate the WinForms form with in-memory manager data and a fake catalog host, then exercise the editor choices and integer boundaries. No production INI files, database, game service, or native plugin are used.

This remains a form slice. The three Delphi `TVirtualStringTree` controls are represented by WinForms grids; their paint, keyboard editing, sorting, and accessibility behavior are not pixel- or event-identical. The form's magic catalog and condition modal are supplied by the host. This check does not verify live catalog classification, persistent hero-magic integration, or game runtime behavior.
