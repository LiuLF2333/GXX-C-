# Wave 31 / 003 — DataEngn source review

Compared `GameOfGeeM2/M2Engine/DataEngn.pas` with `staged/M2Engine/DataEngn.cs`, focusing on task IDs and save counts, task removal order, message field widths, frame serialization, CRC handling, and frame parsing.

No new production change was warranted. `GetTaskID` wraps to 1 after `High(Word)`, matching `GetTaskId`. `IsFull` uses the same strict greater-than 1000 threshold, save counts follow queued save-task additions/removals, and `DeleteHuman` removes the last matching queued login. The packed `TDBMsgHeader` layout is 28 bytes with a 16-byte `TDefaultMessage`; the C# serializer writes the same little-endian field order and the legacy CRC seed/table variant.

The existing `validation/wave13/manifest_041/Manifest041.Check.csproj` exercises this candidate in a warnings-as-errors Release build. Its DataEngine checks cover queued-save counts, login deletion order, task-ID initialization, packed header fields, payload round trips, CRC rejection, initial list ordering, keepalive traffic, and the five-second send throttle.

The C# frame reader explicitly rejects negative or oversized lengths, bad run-gate codes, and CRC failures. The Delphi receive loop checks payload CRC for positive lengths but does not validate the run-gate code and can mis-handle negative lengths. The negative-length difference is already documented in the migration overview as an open captured-protocol compatibility item. This review leaves the C# validation behavior intact and makes no claim that malformed-frame behavior is equivalent.

Run the reused strict validator from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave13/manifest_041/Manifest041.Check.csproj --configuration Release -p:TreatWarningsAsErrors=true -p:NuGetAudit=false
```

Result: `Wave13 manifest_041 checks passed.` NuGet advisory lookups were disabled because their feed is unavailable in this environment.
