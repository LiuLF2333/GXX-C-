# Wave 27 actor and UIB cleanup

The Delphi `TActor.Finalize` method releases reusable graphics-cache references,
not the actor object itself. `TCentipedeKingMon`, `TCastleDoor`, `TWallStructure`,
and `TNewWallStructure` call inherited cleanup and clear their effect texture
references. The staged actors now override the protected
`FinalizeActorResources` hook; `TActor.FinalizeActor()` remains reusable after a
device reset, while deterministic object teardown is provided separately by
`IDisposable.Dispose()`.

`TUibImages.Finalize` similarly releases cached normal/gray/bright resources,
clears cache metadata and leaves the image list reusable. The C# equivalent is
now `ReleaseGraphicsResources()`. `Dispose()` invokes that operation and then
marks the instance terminal. The decoder and renderer remain host-owned; UIB
returns its cached resources through `IGameImageRenderer.DisposeResource` and
does not dispose the adapters.

Run the focused check with:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave27\finalize_herb_uib\FinalizeCleanup.Check.csproj -c Release
```

It verifies reusable actor cache clearing, actor `IDisposable` idempotence,
UIB three-variant release, reinitialization after graphics-resource release,
and terminal/idempotent UIB disposal.

Forced full staged audit used:

```powershell
dotnet build GameOfGeeM2\CSharpPort\StagedAudit.csproj -c Release --no-restore --no-incremental
```

Result after the cleanup: 0 errors and 5 existing `IntroScn.cs` CS0414 warnings.
There are no CS0465 warnings in the rebuilt staged audit. The complete output is
in `StagedAudit.no-incremental.log`.
