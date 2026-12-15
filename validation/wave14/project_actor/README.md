# Wave14 actor project integration audit

## Scope and source evidence

Compared `ClientActor.Core.Port.csproj` with the actor units listed in `GameOfGeeM2/Client-HGE/Client.dpr` and the Wave11 actor assignments in `validation/wave11/audit-assignments.json` (tasks 001, 002, 003, 014, and 016).

`Client.dpr` includes the actor units `Actor`, `HerbActor`, `AxeMon`, and `CustomActor`. The manifest maps these to `staged/Client-HGE/{Actor,AxeMon,HerbActor,CustomActor}.cs`; it separately assigns `ClFunc.pas` and `magiceff.pas` to `ClFunc.cs` and `MagicEff.cs`. The project already compiled `Actor.cs`, `Engine/TActor.cs`, and `HerbActor.cs`, but did not compile `AxeMon.cs`, `CustomActor.cs`, or their compile-time config/effect/helper dependencies. Added those explicit compile entries: `AxeMon.cs`, `CustomActor.cs`, `CustomMonsterConfig.cs`, `CustomMonEffects.cs`, `MagicEff.cs`, and `ClFunc.cs`. `CustomMonsterConfig.cs` was already present; its newly added duplicate was removed after the compiler reported CS2002.

Because these staged files are now owned by the production project reference, removed their redundant direct Compile entries from the focused validators `custom_actor`, `custom_mon_effects`, `wave3_012/integration`, and `wave3_025`. This prevents duplicate-type CS0436 conflicts and makes the validators exercise the production assembly.

## Behavior slices compiled and exercised

- `Actor.cs` contains the independently usable 65-slot health-number pool and animation policy; its source-backed behavior is exercised by `wave13/manifest_001`.
- `AxeMon.cs` is a selected action-frame calculator for the actor subclasses in `AxeMon.pas`; the manifest validator checks the selected strategies and frame behaviors.
- `HerbActor.cs` contains action/frame and effect state for killing herbs, bee queen, doors, walls, soccer ball and dragon body actors. It now compiles in the same assembly as `TActor`; this check establishes compile integration, not a full scene/render runtime.
- `CustomActor.cs`, `CustomMonsterConfig.cs`, `CustomMonEffects.cs`, `MagicEff.cs`, and `ClFunc.cs` compile together. Strict custom-actor checks pass for body/effect image selection and target effect setup. Custom-monster effect checks pass for constructors, locking, rendering, callbacks, and lifecycle. The focused magic effect validator passes initialization, frame, movement, adapter, and tick-wrap checks.
- Shared `Engine/TActor.cs` includes the actor state/frame machine and typed host-runtime boundaries for images, map, scene, canvas, sound, and effect dispatch; these compile with the concrete actor units.

## Remaining integration limits

This is source/project integration, not a claim that the complete Delphi client application is migrated. `Actor.pas` is 732 KB and the current `Actor.cs` is explicitly scoped to its health-number subsystem; movement, network-message processing, sprite composition and DirectX rendering remain uncovered by that file. `AxeMon.cs` is a selected pure frame-calculation slice rather than all concrete monster subclasses and effects from `AxeMon.pas`. The actor runtime still requires a host `IClientActorRuntime`; VCL text surfaces still require the host renderer. End-to-end scene scheduling, real map/image/audio services, DirectX output, and application-level network actor behavior were not exercised here.

## Validation

All commands used Release configuration and warnings-as-errors (`-warnaserror` or `-p:TreatWarningsAsErrors=true`).

- `dotnet build ClientActor.Core.Port.csproj -c Release -warnaserror --no-restore` — passed, 0 warnings / 0 errors.
- `dotnet build validation/custom_actor/CustomActor.Check.csproj -c Release -warnaserror --no-restore` and `dotnet run ...` — passed; `CustomActor strict behavior checks passed.`
- `dotnet build validation/custom_mon_effects/CustomMonEffects.Check.csproj -c Release -warnaserror --no-restore` and `dotnet run ...` — passed; custom monster effect checks passed.
- `dotnet build validation/wave3_012/integration/IntegrationCompile.csproj -c Release -warnaserror` — passed, 0 warnings / 0 errors.
- `dotnet run --project validation/wave3_025/MagicEff.Check.csproj -c Release -warnaserror --no-restore` — passed.
- `dotnet run --project validation/wave13/manifest_001/Manifest001.Check.csproj -c Release -p:TreatWarningsAsErrors=true --no-restore` — passed; production-linked Wave13 actor checks passed.
