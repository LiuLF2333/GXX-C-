# Wave 32 / 012 — ObjBase defaults and movement

Compared `TBaseObject.Create` in `GameOfGeeM2/M2Engine/ObjBase.pas` with the C# `TBaseObject` defaults. Delphi explicitly initializes `m_btDirection` to 4. The C# property now initializes to `DirectionDown` (also 4), so a newly constructed object has the same direction before any movement or actor-specific initialization.

The existing ObjBase behavior check was extended to assert that default and to exercise the Delphi extended-hide condition in `WalkTo`. A player with extended hide retains the transparent state after walking, while ordinary transparent hide is canceled.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave19/objbase/ObjBaseVisibility.Check.csproj --configuration Release -p:NuGetAudit=false
```

The Release check passed on the current host.
