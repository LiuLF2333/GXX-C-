# Wave 32 / 008 — PluginManager lifecycle audit

## Sources compared

- `E:/GxxSource/GameOfGeeM2/M2Engine/PluginManager.pas`
  - `TPlugin.UnLoad` and destructor, lines 369–499
  - `TPluginManager.Create`, `Destroy`, `Clear`, `Remove`, `AddPlugin`, and `SetPluginInitOK`, lines 560–647
  - lazy condition/action command registration, lines 867–1003
  - configured list loading and indexed plugin loading, lines 2277–2446
- `staged/M2Engine/PluginManager.cs`
  - `Plugin.TryLoad`, export binding and `Unload`, lines 503–683
  - `PluginManager.AddPlugin`, `Detach`, `Attach`, `Clear`, and `Remove`, lines 719–770
  - `LoadPluginList`, `LoadPlugin`, path resolution, and lazy command registration, lines 772–924

## Findings

- Plugin base codes advance by 500 and both implementations load configured entries in file order. Both trim lines and skip empty lines and semicolon comments.
- Failed loads remove the plugin from the loaded list and release resources. The C# implementation also disposes an AppFunc table if the runtime returns one while reporting failure.
- Successful initialization binds hooks and assigns the dedicated hook-plugin references. Unload removes hook references and command ownership, invokes `UnInit` when initialized, releases the module and AppFunc table, and removes plugin menus.
- `Remove` only removes the plugin from the manager list. It does not dispose it, matching Delphi `TPluginManager.Remove`.
- The empty C# `RegisterCommand` helper does not eagerly register NPC commands. Delphi also registers command names lazily from `HookNpcLoadConditionCmd` and `HookNpcLoadActionCmd` when scripts are parsed.
- C# rejects rooted paths, traversal, and reparse-point redirection beneath the plugin directory. Delphi concatenates the configured directory and entry directly. This is an intentional containment hardening in the C# loader.
- On `Clear`, C# detaches disposed entries by setting `PluginEntry.Plugin` to null. Delphi's `Clear` frees plugins then clears its owner list, leaving the `PlugList.Objects` references stale. In the Delphi source, `Clear` is called by the manager destructor only. C# avoids retaining freed references and permits the entry to be loaded again if the manager is reused.

No source change was justified by this audit.

## Release checks

Reuse the focused validators. They exercise ABI layout, path containment, failed-load cleanup, command dispatch, initialization and unload ordering, managed-plugin disposal, and native boundary behavior without loading GameOfGeeM2 or third-party Delphi plugins.

```powershell
dotnet run --project validation/plugin_manager/PluginManager.Loading.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/plugin_lifecycle/PluginLifecycle.Check.csproj --configuration Release -p:NuGetAudit=false
```

Results: both Release checks passed on the current Windows x64 host. `PluginManager.Loading` reported managed Init/export dispatch/unload and native module boundary checks passed. `PluginLifecycle.Check` reported managed registration, native ABI architecture guard, hook dispatch, and disposal ordering passed. The Win32-only native fake-plugin execution branch remains architecture-gated and did not run on x64.
