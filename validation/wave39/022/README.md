# Wave 39 / 022 - M2Threads lifecycle, reentrancy, and tick parity

Compared `staged/M2Engine/M2Threads.cs` with `GameOfGeeM2/M2Engine/M2Threads.pas`
and the Delphi `TThread` lifecycle used by `TM2RunThread`.

## Production corrections

1. `WindowsM2ThreadRuntime.GetTickCount32` now calls winmm `timeGetTime` on
   Windows. Delphi uses `timeGetTime` directly in `ThreadCPUUsage` and through
   `MyGetTickCount` (also imported from `mmsyst` as `timeGetTime`) in `Execute`.
   Non-Windows builds retain the managed fallback.
2. `Execute` again makes one tick read before the callback and two afterward.
   It compares the first post-callback sample with the start sample, then uses
   Delphi's exact DWORD subtraction or `High(Cardinal) - Start + Tick`
   expression. This includes the source's one-millisecond wrap boundary quirk
   rather than silently changing observable `RunTick` values.
3. Worker startup, waiting, disposal, and manager shutdown are serialized
   without holding a lock across `Thread.Join`. `WaitFor` returns immediately
   when called by the worker itself (the managed counterpart of `TThread.WaitFor`'s
   current-thread guard), so `Dispose` and `manager.Clear` are reentrant from a
   worker callback.
4. A rejected second `Start` validates lifecycle state before mutating
   `ThreadDesc` or the callback. `Dispose` no longer returns early while another
   caller is still joining the worker.
5. `TM2RunThreadMgr.Clear` keeps the worker list populated while it signals and
   waits for every worker, then removes the entries at the end, matching
   `M2Threads.pas` lines 190-204. `Dispose` always participates in `Clear`
   instead of returning early during another shutdown.
6. `AddThread` accepts a nil callback, matching the `Assigned(FRunProc)` guard in
   `Execute`. A nil-callback worker still loops, samples ticks, and sleeps 1 ms.
7. Callback exceptions and injected runtime failures are captured from the whole
   worker body in a volatile `UnhandledException` property, and the worker stops
   instead of letting an unhandled background exception terminate the process.

## Validation strategy

The validator is source-linked and has no database or service dependency. It
uses scripted tick/CPU sequences and `ManualResetEventSlim` barriers rather than
long sleeps. The only waits are bounded event/join timeouts used to fail cleanly
if a self-join regression would otherwise hang.

Covered paths:

- source anchors for `timeGetTime`, the two post-callback tick reads, DWORD wrap
  arithmetic, optional callbacks, and Clear's final list removal;
- normal, zero, pre-comparison wrap, and post-comparison wrap tick sequences,
  including exact tick-call counts, `RunTick`, `MinRunTick`, `MaxRunTick`, and
  the 1 ms sleep;
- callback exception capture and runtime tick-failure capture;
- rejected reentrant `Start` without callback or description mutation;
- `WaitFor`/`Dispose` from the worker, `manager.Clear` from the worker, and
  two-worker external `Clear` signal-before-wait ordering and list visibility
  while both workers are still blocked;
- CPU sampling at 699 ms, exactly 700 ms, DWORD rollover, decreasing CPU time,
  ties-to-even rounding, fresh baseline sampling, and call counts;
- pre-terminated workers, delayed `IsTerminated` visibility, nil callbacks,
  invalid indexes, post-dispose rejection, and repeated disposal.

## Run

```powershell
dotnet run --project validation/wave39/022/M2ThreadsLifecycleAndTick.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

## Remaining boundaries

- Managed `ThreadCPUUsage` computes the source ratio with `double`; 32-bit Delphi
  evaluates `/` with 80-bit `Extended`. Normal and tie boundary cases are checked,
  but a rare midpoint whose double rounding differs from Extended is not
  emulated bit-for-bit.
- `WindowsM2ThreadRuntime` queries a thread by native ID because managed threads
  do not expose Win32 thread handles. CPU sampling after that OS thread has
  exited depends on Windows retaining the ID; active workers are unaffected.
- Calling `Clear` from one of its own workers necessarily returns to that callback
  before the callback frame and its trailing tick/sleep can finish. External
  callers still join the complete worker loop.
