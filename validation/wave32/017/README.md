# Wave 32 / 017 — ObjPlayer internal experience audit

## Sources compared

- `GameOfGeeM2/M2Engine/ObjPlayer.pas`
  - `GetExpNG` declaration with `IsAdjustHero = True`, line 1208
  - `GetExpNG` hero-origin redirect and shared-experience branches, lines 2978–3009
  - internal-level cap and configured limit, lines 3012–3019
- `staged/M2Engine/ObjPlayer.cs`
  - `WinExpNG` dispatch, lines 309–331
  - `GetExpNG` and local level progression dispatch, lines 333–348
- `staged/M2Engine/RecoveredSlices/PlayerExperienceSharing.cs`
  - separate recovered helper includes the source hero-routing and split rules, but `TPlayObject.GetExpNG` does not call it.

## Findings

- The behavior in `ObjPlayer.cs` is a partial slice. Its internal-experience entry preserves the training gate, zero-award return, maximum-level award floor, configured level limit, local progression, and notification behavior covered by existing checks.
- A confirmed known gap remains in the `ObjPlayer` entry point. Delphi `GetExpNG` redirects hero-origin experience to the hero when the hero is on another map and cross-map sharing is disabled. With an eligible same-map hero, it shares all experience or the configured percentage, and may reduce the player's award according to `boHumanGetAllExp`. The current `ObjPlayer.cs` `GetExpNG(uint)` does none of these checks and always progresses the player's own internal experience. The separate recovered `PlayerExperienceSharing` helper models these rules, but is not wired into this entry point. This audit leaves the gap documented rather than expanding the partial port or changing production code.
- No additional production change was justified within the current slice.

## Reused Release checks

Run from the `CSharpPort` root:

```powershell
dotnet run --project validation/wave13/manifest_062/Manifest062.Check.csproj --configuration Release -p:NoWarn=CS0108
dotnet run --project validation/wave19/objplayer/ObjPlayer.Check.csproj --configuration Release -p:NoWarn=CS0108
dotnet run --project validation/m2engine_slices/071/PlayerExperienceSharing.Check.csproj --configuration Release
```

All three checks passed on this host. The first two exercise the current `ObjPlayer.cs` internal-experience gates and negative/positive multiplier behavior. The slice 071 check exercises the separate internal hero-sharing helper, including off-map redirection and same-map splits. Those helper checks do not demonstrate integration with `ObjPlayer.GetExpNG`.

The first two projects report CS0108 because their legacy `PlayerHostStub.cs` defines `TSmartObject.Gold` and `ObjPlayer.cs` defines `Gold`. They pass with `NoWarn=CS0108`. This is a validation-fixture warning and was not changed in this audit.
