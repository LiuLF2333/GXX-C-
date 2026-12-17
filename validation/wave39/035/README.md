# Wave 39 / 035 - ObjCustomMon parity

This standalone Release validator compares `staged/M2Engine/ObjCustomMon.cs`
with the matching Delphi monster behavior and supporting M2Engine policies.
It compiles the production C# source directly and drives deterministic rules
with fake runtime collaborators.

The focused scenarios cover configuration and inheritance, target selection,
attack timing, damage/effects, area behavior, protection rules, and Delphi
integer narrowing. The validator passed as part of the full 50-task Wave 39 run
on 2026-12-17.

Run it independently from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave39/035/ObjCustomMonParity.Check.csproj `
  --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

This check covers the deterministic object slice and fake-host contract. It
does not instantiate the full game object hierarchy or a production map,
combat, configuration, or script runtime.
