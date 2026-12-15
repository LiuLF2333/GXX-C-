# Wave 31 / 010 — `ItemEvent` parity audit

Compared `GameOfGeeM2/M2Engine/ItemEvent.pas` with `CSharpPort/staged/M2Engine/ItemEvent.cs`.

No concrete behavior gap was found that justified a production edit. In the reviewed paths, the port preserves the strict `>` elapsed-time checks, unsigned tick wraparound, the two-stage ghost/update cleanup flow, map deletion before identify-item logging, live-item filtering and identity comparisons, insertion-order result accumulation, incremental manager scan cursor, deferred disposal order, and the source's exception boundary around the active-item scan. Runtime interfaces stand in for the original Delphi globals and base-object types.

Existing isolated validators cover lookup bounds and identity behavior, as well as pickup-owner timeout and ghost-owner cleanup:

```powershell
dotnet run --project validation/wave6/028/recheck_b/event/ItemEventResidual.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave6/028/recheck_b/pickup/ItemPickupClaim.Check.csproj --configuration Release -p:NuGetAudit=false
```

Both Release checks passed. No production C# files were changed for this audit.
