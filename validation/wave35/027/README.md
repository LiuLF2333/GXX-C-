# Wave 35 / 027 — Aliyun SMS worker cross-check

Rechecked the owned `uAliyunSendSMSThread.pas` source against `staged/M2Engine/uAliyunSendSMSThread.cs`, focusing on deterministic request formatting, FIFO event wake behavior, early exits, worker re-triggering, and INI configuration defaults.

The managed worker dequeues one task per wake, serializes verification codes as six decimal digits, sends only the `code` JSON property, chooses the bound/unbound template from the player's current state, updates the code/tick before the prompt, and triggers again from the request `finally` path. Null player entries return before that `finally` in both implementations. Termination wakes the wait and allows the current iteration to complete in both loop structures. Configuration reads the same INI path and keys, deletes the obsolete `Endpoint` and `Topic` keys, and preserves current defaults for missing values.

This cross-check found no additional source-backed correction. It does not claim identical random sequences because the C# code source is injectable and defaults to `Random.Shared`, while Delphi calls its process-global `Randomize`/`Random` functions. Aliyun request delivery and credentials remain behind interfaces. No SMS, external network request, or real configuration was used.

Release validators reused for this cross-check:

```powershell
dotnet run --project validation/port_035/Port035.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave9/039/Wave9_039.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_067/Manifest067.Check.csproj -c Release -p:NuGetAudit=false
```
