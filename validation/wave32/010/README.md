# Wave 32 / 010 — M2Threads CPU tick rollover parity

Compared `GameOfGeeM2/M2Engine/M2Threads.pas` with `staged/M2Engine/M2Threads.cs`, focusing on `TM2RunThread.ThreadCPUUsage`.

The Delphi source uses 32-bit `timeGetTime()` values widened to `Int64` before subtracting the saved baseline. At DWORD rollover, that elapsed calculation becomes non-positive and the source establishes a fresh tick and CPU baseline. The prior C# implementation used `Environment.TickCount64`, so it continued the measurement window across rollover. It also reused one CPU sample for both the elapsed delta and the replacement baseline, while Delphi calls its CPU-time helper again after the reset decision.

The C# implementation now obtains the interval and baseline ticks through the injected 32-bit runtime clock and follows the Delphi CPU sampling order. The isolated Release check drives deterministic tick and CPU sequences across wraparound without starting a worker or calling native thread APIs.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave32/010/M2ThreadsCpuTickWrap.Check.csproj --configuration Release -p:NuGetAudit=false
```

The test validates source anchors, the rollover baseline reset, fresh CPU samples, and the subsequent 700 ms usage calculation.
