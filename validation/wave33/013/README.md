# Wave 33 / 013 — SellPlayer queue lock contract

Compared the portions of `M2Engine/SellPlayer.pas` not covered by the existing ACP and list/INI checks, focusing on the offline sale-login handoff.

In Delphi, `AutoLoadSellPlayer` calls `m_AutoLoadSellPlayerList.LockW(2)`. The `2` is the diagnostic lock ID accepted by `M2Locker.LockW`, not a timeout duration. The C# host interface had named the same argument `timeoutMilliseconds`, which could lead an adapter to implement the wrong contract. It is now named `lockId`; the call still passes 2 and preserves source behavior. No production queue host implementation is currently present in this slice.

The focused check anchors the Delphi call, verifies the C# contract's lock-ID name, and checks queue handoff order, per-entry tick sampling, and `finally` unlock when enqueue throws.

```powershell
dotnet run --project validation/wave33/013/SellPlayerQueueLock.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/sellplayer_acp/SellPlayerAcp.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave2_100/SellPlayer.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_065/Manifest065.Check.csproj --configuration Release -p:NuGetAudit=false -p:NoWarn=CS0108
```

The check does not claim to provide a production `UsrEngn` queue adapter or exercise actual server login workers.
