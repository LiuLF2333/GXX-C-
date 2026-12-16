# Wave 33 / 010 — HTTPService source audit

Compared the implemented command handler in `staged/M2Engine/HTTPService.cs` with `M2Engine/HTTPService.pas`.

The four command values and their active branches match. Payment handling resolves account before character name, updates integer slots in source order, invokes `@PayMentSuccessful`, sends the supplied payment ID and type, then clears slot zero. The offline payment path preserves all pending fields, including Delphi's nonzero-to-Boolean conversion. Online-list handling reports the unfiltered player-list count, preserves dummy-mode and account/name/level/job filters, maps normal/offline/dummy states, and emits JSON as UTF-8. The view-player branch retains the source's second assignment of `page` over `name`, and the kick route delegates the host kick action. The level-range parser's token/remainder ordering is covered by the existing checks.

No source-backed behavior mismatch was found in this implemented slice, so no production code was changed. This audit cannot verify a concrete HTTP listener, Indy request decoding, M2 player-list locking, or the exact engine effects of `RequestKick`. Those remain explicit host-adapter responsibilities. Query/body duplicate precedence is tested as the normalized request contract, but is not asserted here as an Indy implementation guarantee.

## Validation

The Release validators passed:

```powershell
dotnet run --project validation/wave33/010/HttpService.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_054/Manifest054.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave9/065/Wave9_065.Check.csproj --configuration Release -p:NuGetAudit=false
```

`HttpService.Check.csproj` uses explicit compile inputs and reuses the behavior program from `validation/port_056`. The older `validation/port_056/Port056.Check.csproj` failed in the current tree because its default compile glob picked up generated files under its nested `obj` directory, producing duplicate assembly attributes. Its test program passed when compiled through the isolated explicit-input project above. The unrelated legacy project file was left unchanged.
