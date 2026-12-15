# Client host readiness diagnostic

`ClientHostReadiness.App.csproj` is a real Windows executable target for the staged Client-HGE port, but it is deliberately a diagnostic rather than a playable game client. It inspects managed assemblies for concrete main-form, actor, renderer, map, scene, image, and audio host implementations. If required hosts are absent, it displays the missing list and exits with code 2.

The target does not load BASS, native plug-ins, game DLLs, or create fake renderer/network services. It references only the approved `ClientActor.Core.Port` library and the source-backed `ClMain` lifecycle contract. Build with:

```powershell
dotnet build apps/ClientHostReadiness/ClientHostReadiness.App.csproj -c Release -p:TreatWarningsAsErrors=true
```

The diagnostics themselves are checked by `validation/client_host_readiness/ClientHostReadiness.Check.csproj`.
