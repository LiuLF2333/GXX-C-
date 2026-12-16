# Wave 36 / 007 — DummySetting behavior and control bounds

Compared `M2Engine/Forms/uFrmDummySetting.pas` and its DFM with the staged C# form. The focused pass corrected three behavior differences. Editing the birth-map text no longer marks the form dirty by itself. Dummy login reads the committed `sDummyHomeMap` configuration, matching the Delphi handler. Numeric controls now preserve the DFM bounds for birth coordinates, login interval, attack and movement intervals, percentages, and unbounded recovery values.

The check anchors the ranges to the original DFM and exercises the form with a fake environment. It verifies that login uses the committed map while the text field contains another valid map and that Save later commits the edited value. It does not connect to a game server or production configuration.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave36/007/DummySettingBehavior.Check.csproj -c Release -p:NuGetAudit=false
```

This is a behavior-focused slice. The managed form still uses a reorganized four-tab, 660×455 layout, while the DFM has five tabs and a 451×371 client area. This check does not claim visual parity or full host integration.
