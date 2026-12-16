# Wave 32 / 013 — hero behavior and path directions

This audit compared the self-contained `HeroBehavior` slice in `staged/M2Engine/ObjHero.cs` with its corresponding methods in `M2Engine/ObjHero.pas`, and reviewed the hero-specific path-direction policy against `M2Engine/PathFind_Hero.pas`.

## Source-backed behavior reviewed

- Quest flags use the 128-byte `TQuestFlag` record, one-based indices, and most-significant-bit-first ordering. The C# span helpers preserve these rules and return or leave unchanged for indices outside the represented range.
- Hero movement timing selects the class base interval, defaults unknown jobs to 500, and applies the configured speed reduction with a 50 minimum. Attack intervals select the class values, apply the appropriate speed reduction, and optionally apply weapon speed.
- The group-magic mapping matches all nine owner/hero job pairs. Unsupported job values produce 0, as they do in the Delphi case statements.
- Last-hitter range checks use an inclusive 10-tile bound on both axes and map-object identity. Master-range checks use the strict 20-tile per-axis bound only when the corresponding setting is enabled. The Delphi method dereferences `m_Master` when `CheckMaster` is true, while the policy returns false for a missing master. Normal hero ownership is assumed by the source call sites.
- Custom-magic conditions preserve Delphi's banker's rounding and the hero-MP rule that uses `MaxMP` as the guard and `MaxHP` as the percentage denominator. Target `UnPoisoning` retains the source OR condition. Friend and enemy checks require a count strictly greater than the configured value, and straight-line checks accept a shared axis or a diagonal.
- Hero path directions map 0 through 7 to up, up-right, right, down-right, down, down-left, left, and up-left. Wave expansion preserves that enumeration order, equal-cost insertion order, deferred residual costs, immediate target stop, and the 1,999-candidate inner-loop boundary. The host supplies map bounds and walkability.

The policy methods intentionally accept runtime and world inputs instead of creating an actor lifecycle or fabricating map, combat, or global-configuration services. `ObjHero.cs` documents this as a behavior slice. Negative custom-magic rates are rejected by C# because they are outside the supported configuration domain, and C# injects its random source instead of reproducing Delphi's per-call `Randomize` sequence. A zero `MaxHP` with positive `MaxMP` also returns a zero percentage in C#, while the Delphi expression divides by `MaxHP`. These cases are outside normal valid actor/configuration state. The audit found no `GetDefaultFrame` declaration in either `M2Engine` or `staged/M2Engine`, so no unsupported frame behavior was added. Remaining hero lifecycle, network, persistence, equipment, combat, drops, and path integration still require the shared runtime and actor hierarchy.

## Validation

The following Release checks passed:

```powershell
dotnet run --project validation/wave13/manifest_062/Manifest062.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/m2engine_slices/065/HeroLastHiterPolicy.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/m2engine_slices/091/HeroPathTiePolicy.Check.csproj -c Release -p:NuGetAudit=false
```

The manifest check verified the assigned Delphi-to-C# mapping and exercised hero quest flags and movement timing. The focused hero check compiled `ObjHero.cs` and exercised last-hitter side effects, range behavior, and the MaxMP/MaxHP percentage edge. The path check exercised direction ordering, cost ties, wave limits, differential distance maps, and the hero path entry point. The strict Release build of `GameOfGeeM2.CSharpApps.sln` also passed with zero warnings and errors.

No production source was changed for this audit.
