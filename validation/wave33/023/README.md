# Wave 33 / 023 — custom hero magic manager audit

Compared `staged/M2Engine/uCustomHeroMagic.cs` with `M2Engine/uCustomHeroMagic.pas`. The manager currently ports INI persistence, default skill registration, lookup, mutable record state, and the enum ordinals. This pass found no source-backed production difference that justified changing the C# file.

The compared behavior includes the following:

- `Add` zero-initializes the record, while `FindMagic` returns the first matching type and ID. Indexed access returns nil for an invalid Delphi index and null for an invalid C# index.
- `Remove` only removes the identical object instance, and `Clear` removes all entries.
- `AddDefMagic` only inserts a missing standard hero skill, preserves the existing use rate when updating a match, resets `IsChanged`, and writes the source's range and target values.
- `LoadFromFile` does not clear the existing list. It reads `MagicCount` entries in order, skips non-positive or unavailable IDs, reads custom fields only for custom magic, and then registers default skills.
- `SaveToFile` writes sections in list order, resets `IsChanged`, and writes custom-only fields only for custom skills. It retains the Delphi duplicate `TargetHPCheckType` key write, so the subsequent value overwrites the comparison type and the loader still reads `TargetHPCheckValue`. This legacy INI round-trip defect is verified by the new isolated persistence check and is not silently corrected here.
- The C# manager remains an injected host slice. File existence, directory creation, INI parsing, and standard/custom skill lookup are supplied by `ICustomHeroMagicHost`.

The new persistence validator uses an in-memory INI host, so no environment files are created. The existing UI-library project was built with warnings treated as errors. It is a library project, so `dotnet run` is not applicable. The standalone condition-dialog and Wave13 manifest validators ran successfully.

```powershell
dotnet run --project validation/wave33/023/HeroMagicManagerPersistence.Check.csproj -c Release -p:NuGetAudit=false
dotnet build validation/hero_magic_setting/HeroMagicSetting.Check.csproj -c Release -p:NuGetAudit=false -warnaserror
dotnet run --project validation/port_069/HeroMagicCondition.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_067/Manifest067.Check.csproj -c Release -p:NuGetAudit=false
```

No production source was changed in this audit.
