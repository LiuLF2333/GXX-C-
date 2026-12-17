# Wave 39 / 038 - ObjMon2 parity

This standalone Release validator compares `staged/M2Engine/ObjMon2.cs` with
Delphi `ObjMon2.pas` and the supporting `ObjBase.pas`, `Envir.pas`,
`M2Share.pas`, and `Grobal2.pas` behavior. It compiles the production C# source
directly and uses deterministic actors and fake runtime dependencies.

Coverage includes stick and centipede-king monsters, explosion spiders,
delayed-heart effects, queen/spider child messages, guard and archer-guard
branches, target and last-hitter rules, movement and search timing, guild-map
branches, castle door and wall messages, soccer-ball behavior, experience
awards, 32-bit tick wrap, and reentrant callbacks. The validator passed as
part of the full 50-task Wave 39 run on 2026-12-17.

Run it independently from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave39/038/ObjMon2Parity.Check.csproj `
  --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

This check validates the listed behavior slice with fake hosts. It does not
prove integration with production maps, real game services, or the full
`TPlayObject` hierarchy.
