# Wave 37 / 015 — FireDragon Win32 absolute-value overflow

Compared the visible-target range checks in `TFireDragon.CheckAttackTarget` with `staged/M2Engine/FireDragon.cs`. The Delphi project sets `-$Q-`, so subtraction and integer absolute value use unchecked Win32 `Integer` behavior. A temporary Embarcadero Delphi 37.0 Win32 probe confirmed `Abs(Int32.MinValue)` returns `Int32.MinValue` under those settings.

The C# implementation used `Math.Abs(X - target.X)`. That method throws for `Int32.MinValue`, changing `AttackTarget` into its exception/logging path where Delphi's comparison continues. The port now wraps coordinate subtraction and negation explicitly. The focused validator enables checked arithmetic and drives the production attack method with the boundary coordinate to ensure the compatibility operation remains unchecked.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/015/FireDragonAbsOverflow.Check.csproj -c Release -p:NuGetAudit=false
```

This covers the existing managed `FireDragonMonster` slice only. It does not integrate the Delphi monster hierarchy, map service, or live game targets, and makes no changes to the separate `ObjFireDragon.cs` unit.
