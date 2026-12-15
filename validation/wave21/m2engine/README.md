# Wave 21 M2Engine gameplay status

This note records the current integration boundary for the large gameplay units. It is intentionally separate from the focused behavior validators: the staged C# files preserve source-backed behavior where host contracts are available, while the full game hierarchy still requires composition work.

## Current boundary

- `staged/M2Engine/ObjDummy.cs` is a behavior slice. Its movement, auto-goto arrival clearing, tick-wrap arithmetic, and cooldown checks are covered by `validation/objdummy_fix/ObjDummyRegression.Check.ps1` and the Wave 13 task-061 manifest check. A full application build still needs the Delphi `TPlayObject` hierarchy, map/scene services, combat callbacks, and runtime globals.
- `staged/Client-HGE/CustomActor.cs` is covered by `validation/custom_actor/CustomActor.Check.csproj`. The validator exercises body/effect rendering, `Saying` target effects, Delphi `$` identifier parsing, and `SysUtils.Trim` behavior. Full integration still needs the custom magic-effect implementations, `PlayScene` effect-list lifecycle, image/resource host, and actor runtime composition.
- Related actor and pathfinding slices remain independently validated by `validation/wave13/manifest_061`, `manifest_062`, and `manifest_063`. These checks compare candidate mappings and source anchors and run injected host probes; they do not claim that the complete server/client process is wired.

## Known full-audit result

`StagedPortableAudit.csproj` builds the staged tree with the documented warnings. The unfiltered `StagedAudit.csproj` continues to report unresolved symbols when it reaches `ObjDummy` and `CustomActor`; these errors are expected integration gaps rather than behavior-validator failures. Do not replace them with no-op stubs: the remaining work is to provide the real shared records, map/renderer services, combat interfaces, and lifecycle adapters.

## Focused checks

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/custom_actor/CustomActor.Check.csproj -c Release --no-restore
dotnet run --project validation/wave13/manifest_061/Manifest061.Check.csproj -c Release --no-restore
dotnet run --project validation/wave13/manifest_062/Manifest062.Check.csproj -c Release --no-restore
dotnet run --project validation/wave13/manifest_063/Manifest063.Check.csproj -c Release --no-restore
powershell -ExecutionPolicy Bypass -File validation/objdummy_fix/ObjDummyRegression.Check.ps1
```

ClientBass/BASS projects and `ClientBass.ProjectAudit.Check.dll` remain outside this migration and are not part of these checks.
