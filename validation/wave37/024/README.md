# Wave 37 / 024 — SellPlayer host-contract cross-review

Compared the currently implemented `TSellPlayerList` slice in `staged/M2Engine/SellPlayer.cs` with `M2Engine/SellPlayer.pas`, including its offline login queue handoff. No production change was justified in this review.

The source-anchored Release check verifies the Delphi short-string field declarations and the order of startup-state reset, diagnostic lock acquisition, per-record tick sampling and queue insertion, `finally` unlock, pending-count state update, and user message. Runtime fakes verify the exact lock ID, request fields, per-record tick samples, preservation of preexisting queue entries, propagation of lock/add failures, and the corresponding unlock boundary.

The existing slice keeps player-name comparison behind `ISellPlayerHost.ComparePlayerNames`, which allows the Windows host to provide Delphi-compatible ANSI case comparison. These tests use an ASCII ordinal-ignore-case fake and do not establish the behavior of an absent production host adapter. The 100,000-row INI load cap is a managed safety limit that has no direct equivalent in the Pascal loop. No live configuration, database, game service, or plugin is used.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave37/024/SellPlayerHostContract.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave2_100/SellPlayer.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave33/013/SellPlayerQueueLock.Check.csproj -c Release -p:NuGetAudit=false
```
