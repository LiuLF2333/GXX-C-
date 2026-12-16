# Wave 33 / 029 — Aliyun SMS worker source audit

Compared `staged/M2Engine/uAliyunSendSMSThread.cs` with `GameOfGeeM2/M2Engine/uAliyunSendSMSThread.pas` and its `LoadSendSMSConfig` routine.

The audit covered INI path/key defaults and deletion of the obsolete `Endpoint` and `Topic` entries, FIFO dequeue of one request per auto-reset event wake, the iteration released by `Terminate`, early exits for null/unknown/ghost players and missing phone numbers, bound/unbound template selection, the code-only JSON payload, success field/tick/prompt ordering, failure logging only for NPC-associated requests, and the optional FunctionNPC failure-script sequence. The existing deterministic fake-request checks exercise these branches without contacting Aliyun or sending a real SMS.

No source-backed worker/configuration mismatch was found, so no production file was changed. The concrete Aliyun SDK/network request implementation is not represented by this unit's `ISendSmsRequest` interface and was not invoked by these checks. The Win32 Delphi worker also uses its process-global random generator, while the C# behavior exposes an injectable code source and defaults to `Random.Shared`; the audit preserves this explicit host boundary instead of claiming identical random sequences.

Release checks passed:

```powershell
dotnet run --project validation/port_035/Port035.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave9/039/Wave9_039.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_067/Manifest067.Check.csproj --configuration Release -p:NuGetAudit=false
```

No real SMS, external request, or credentials were used.
