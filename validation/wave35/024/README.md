# Wave 35 / 024 — custom hero magic residual coverage

Revisited `M2Engine/uCustomHeroMagic.pas` and `staged/M2Engine/uCustomHeroMagic.cs` after the broader persistence audit in Wave 33/023. That earlier record already covers every manager method and the legacy duplicate-key write. This follow-up adds an independent whole-table check for the default skills and regression coverage for collection behavior that was only partially exercised previously.

The focused Release check parses all 69 Delphi `AddDefMagic` declarations and all C# `AddDefaults` tuples, then compares type, ID, use rate, range, target, and declaration order. It also materializes every default through a fake host, checks zero-initialized nested record state, verifies first-match lookup and object-identity removal, and confirms that repeated `LoadFromFile` calls append persisted custom entries while reusing existing default entries.

The check uses an in-memory INI and fake skill catalog. It does not open the game environment, load a Lua/native plugin, or claim that the custom-hero-magic policy has been integrated into the gameplay runtime.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/024/DefaultSkillsAndCollection.Check.csproj -c Release -p:NuGetAudit=false
```

The existing [Wave 33/023 record](../../wave33/023/README.md) documents the persistence field mapping and the `TargetHPCheckType` duplicate-key compatibility behavior.
