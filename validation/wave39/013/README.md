# Wave 39 / 013 - M2Engine AsyncCalls parity

This independent Release validator compares `staged/M2Engine/AsyncCalls.cs`
with Delphi's `M2Engine/AsyncCalls.pas`. It links the production source into a
standalone console project and exercises it with a virtual millisecond clock,
an injected wake signal, and a queued `SynchronizationContext`. No test
assertion uses a sleep or wall-clock delay.

## Parity fixes and anchors

### Inline calls, cancellation, Forget, and exceptions

- Delphi executes `AsyncCall` directly on the caller and returns `TSyncCall`
  when `MaxThreads = 0` (`M2Engine/AsyncCalls.pas:1102-1124` and
  `3178-3269`). The managed `QueueCall` releases its lock before the inline
  callback and returns `CompletedAsyncCall`
  (`staged/M2Engine/AsyncCalls.cs:480-506`). `CompletedAsyncCall` implements
  only `IAsyncCall`, and its `Forget`, `ForceDifferentThread`, and
  `CancelInvocation` methods are no-ops, matching `TSyncCall`
  (`M2Engine/AsyncCalls.pas:1991-2027`;
  `staged/M2Engine/AsyncCalls.cs:398-411`).
- A captured callback exception is stored once and cleared before rethrow in
  `ReturnValue`/`Sync` (`M2Engine/AsyncCalls.pas:2155-2197`), so only the first
  consumer sees it. `AsyncCallWork.GetResult` now swaps `_error` to null under
  its lock (`staged/M2Engine/AsyncCalls.cs:306-325`). Inline execution has no
  `except` storing the error in Delphi
  (`M2Engine/AsyncCalls.pas:2126-2146`); `ExecuteClaimedInline` lets the first
  exception escape and records a completed zero result
  (`staged/M2Engine/AsyncCalls.cs:234-265`).
- `CancelInvocation` on a queued call makes `Finished` true immediately but
  leaves `Canceled` false and the completion event signaled only after a
  worker consumes the request. Canceling a running or completed callback has
  no effect (`M2Engine/AsyncCalls.pas:2070-2124`). The managed state machine
  preserves those observations, including `Sync`/`ReturnValue` returning zero
  before the event is signaled while multi-waits still wait on the event
  (`staged/M2Engine/AsyncCalls.cs:106-176`, `294-325`, `342-370`).
- `AsyncCallHandle.Forget` requests a different thread, disconnects the
  interface, leaves the work in the pool, and makes every later interface
  operation, including `IAsyncCallEx.Completion`, throw `RsForgetWasCalled`
  (`M2Engine/AsyncCalls.pas:3352-3415`;
  `staged/M2Engine/AsyncCalls.cs:328-396`).
- Exact resource texts are used for `RsAsyncCallNotFinished`,
  `RsForgetWasCalled`, and `RsNoVclSyncPossible`
  (`M2Engine/AsyncCalls.pas:726-732`;
  `staged/M2Engine/AsyncCalls.cs:47-54`).

### Thread pool, reentrancy, and shutdown

- Negative thread limits are ignored and values are capped at 256
  (`M2Engine/AsyncCalls.pas:1102-1113`). Existing workers are retained when
  the limit is lowered, including lowering to zero; they continue draining the
  FIFO queue. Raising the limit does not preallocate workers; a subsequent
  enqueue allocates on demand when sleeping workers cannot cover queued calls
  (`M2Engine/AsyncCalls.pas:1694-1745`, `1815-1924`). The managed pool follows
  the same allocation condition and keeps workers persistent
  (`staged/M2Engine/AsyncCalls.cs:418-568`).
- Callbacks execute outside the scheduler lock, so a callback may call
  `AsyncCall`, `Sync`, and `SetMaxAsyncCallThreads` reentrantly. Queue insertion
  and wake signaling occur under the scheduler lock, and shutdown cannot
  dispose the wake primitive until every worker has joined
  (`staged/M2Engine/AsyncCalls.cs:480-499`, `522-568`, `619-659`).
- Delphi `TThreadPool.Destroy` stops allocating, wakes and joins every worker
  while allowing queued work to drain, then releases handles
  (`M2Engine/AsyncCalls.pas:1769-1807`). Managed `Shutdown` mirrors that order,
  drains canceled calls, permits a worker callback to enqueue and `Sync`
  reentrantly during destruction, rejects external enqueues, and is idempotent
  (`staged/M2Engine/AsyncCalls.cs:487-498`, `619-659`). Calling `Shutdown` from
  a worker callback throws instead of joining itself.

### Wait sets, mapping, and tick timing

- Empty sets and sets larger than 61 objects return `WAIT_FAILED`
  (`M2Engine/AsyncCalls.pas:1626-1639`; `staged/M2Engine/AsyncCalls.cs:908-910`,
  `978-980`). Wait-set construction checks `IAsyncCallEx`/`GetEvent` entries
  before appending caller handles; a `null` or non-`IAsyncCallEx` entry is
  skipped for wait-all and returns its list index immediately for wait-any.
  A non-main infinite wait-all fast path calls `Sync` on every non-null call
  (`M2Engine/AsyncCalls.pas:1541-1635`;
  `staged/M2Engine/AsyncCalls.cs:912-964`, `1006-1029`).
- `WaitHandle` validation rejects null, closed/invalid, and duplicate handles
  as `WAIT_FAILED` in finite wait-any and finite/main wait-all sets without
  consuming earlier signals. Validation occurs after call-event extraction and
  after the wait-any non-`IAsyncCallEx` shortcut, preserving Delphi ordering
  (`M2Engine/AsyncCalls.pas:1541-1594`;
  `staged/M2Engine/AsyncCalls.cs:944-960`, `1301-1324`). The non-main infinite
  wait-all fast path intentionally ignores `WAIT_FAILED` from its handle wait
  and returns `WAIT_OBJECT_0`, like `InternalWaitAllInfinite`
  (`M2Engine/AsyncCalls.pas:1607-1624`;
  `staged/M2Engine/AsyncCalls.cs:912-939`).
- Delphi's main-thread wait-all helper changes the underlying wait to
  `WaitAll=False`, accumulates ready objects, consumes auto-reset handles one
  at a time, and returns the mapping of the first object that completed the
  set (`M2Engine/AsyncCalls.pas:1476-1513`, `1573-1601`).
  `WaitAllOnMainThread` models that accumulation for both blocking and
  message-aware waits (`staged/M2Engine/AsyncCalls.cs:1006-1117`). It also
  preserves Delphi's compacted-index lookup against the original `Mapping`
  when a mutex is abandoned. The non-main finite path keeps wait-all atomic:
  early auto-reset handles stay signaled until the whole set is ready, and
  maps `WAIT_OBJECT_0` through the first included mapping
  (`M2Engine/AsyncCalls.pas:1582-1601`;
  `staged/M2Engine/AsyncCalls.cs:1129-1256`).
- Delphi's `MsgAsyncMultiSync*` always takes `InternalWait` rather than the
  non-message infinite fast path, so calls are not blindly `Sync`ed and
  invalid handles report `WAIT_FAILED` (`M2Engine/AsyncCalls.pas:1629-1662`).
  With no idle callback, the managed path polls completion/handle state on the
  injectable clock without calling `Sync`
  (`staged/M2Engine/AsyncCalls.cs:970-1004`).
- The message return index is Delphi's internal included-object `Count`
  (`M2Engine/AsyncCalls.pas:1537-1589`), not the raw input count when null or
  non-`IAsyncCallEx` calls were skipped. Managed waits return that included
  count (`staged/M2Engine/AsyncCalls.cs:1001-1003`, `1119-1127`).
- With an idle callback, one invocation represents one message opportunity.
  The main-thread wait-all path accumulates signaled handles first, invokes
  the callback once, scans again, and returns either the mapped object result
  or the included-object message index. On timeout zero it does not synthesize
  a message opportunity, but it still consumes currently signaled handles as
  Delphi's main-thread accumulation loop does
  (`M2Engine/AsyncCalls.pas:1476-1513`;
  `staged/M2Engine/AsyncCalls.cs:1095-1110`).
- Non-message and no-callback waits take time from `IAsyncCallClock`.
  Timeout zero checks current state without a tick; later polls advance one
  virtual tick and return at the exact deadline. The production clock uses
  `Stopwatch` and a 1 ms tick request, while the validator injects a virtual
  clock (`staged/M2Engine/AsyncCalls.cs:57-69`, `1112-1116`, `1171-1175`).

### AsyncExec, MsgExec, and VCL dispatch

- `AsyncExec` releases its local handle on every exit, which in Delphi calls
  `TAsyncCall.Destroy.Sync` and waits/propagates a captured callback exception
  (`M2Engine/AsyncCalls.pas:1287-1299`, `3339-3347`). Managed `AsyncExec` waits
  with `Sync` when there is no idle callback and uses `try/finally` around the
  idle pump so the handle is still released and synced if `idleAction` throws
  (`staged/M2Engine/AsyncCalls.cs:795-817`).
- Main-thread `MsgExec` does nothing without an idle callback; otherwise it
  forces a different thread and pumps until the completion event, without
  calling `Sync`, leaving a captured callback exception for the caller.
  Non-main `MsgExec` delegates directly to `Sync`
  (`M2Engine/AsyncCalls.pas:3310-3324`;
  `staged/M2Engine/AsyncCalls.cs:819-833`, `1206-1217`).
- Main-thread `VclSync` and `VclInvoke` execute inline; main-thread
  `VclInvoke` returns a `TSyncCall`-equivalent handle without checking the
  destroying flag. Non-main dispatch checks destruction before posting, and
  queued `VclInvoke` cancellation is consumed when the posted callback runs
  (`M2Engine/AsyncCalls.pas:1926-1934`, `3271-3308`;
  `staged/M2Engine/AsyncCalls.cs:835-881`).

## Managed boundaries and remaining differences

- Main-thread branching depends on `CaptureMainThread`. Until it is called,
  `MainThreadId` is zero, so wait-all takes the non-main path, `MsgExec`
  behaves as non-main, and VCL methods throw the capture error. Delphi's
  `MainThreadID` is initialized by the runtime.
- There is no Win32 message queue, hidden HWND, `dwWakeMask`, `SyncEvent`, or
  `MainThreadSyncEvent`. `idleAction` is an explicit adapter: it does not pump
  a real window queue, and main-thread waits do not synchronously pump the
  captured `SynchronizationContext`. Non-main `MsgAsyncMultiSync` with
  `waitAll=True` uses a managed zero-time probe plus one message opportunity,
  not the exact `MsgWaitForMultipleObjects` `bWaitAll`/input-queue behavior.
- Managed polling cannot atomically select a completion task and a Win32
  handle at the same OS instant. Timeouts are driven by the clock tick, and
  `.NET WaitHandle.WaitAll` is unsupported on STA threads; finite waits report
  `WAIT_FAILED`, the infinite fallback waits sequentially, and the captured
  main-thread accumulation path uses `WaitOne(0)`.
- There is no GC/finalizer equivalent of `TAsyncCall.Destroy`. Dropping an
  unfinished managed handle without `Forget` does not synchronously wait or
  throw. A forgotten call's exception stays with the work object until GC;
  there is no `ApplicationHandleException` main-window re-post.
- The process scheduler has no unit-finalization hook. `Shutdown` and
  `ShutdownForValidation` provide explicit drain/join, reject external
  enqueues while destroying, and do not emulate Delphi callbacks that enqueue
  from an external thread racing unit finalization.
- A posted `VclInvoke` exception is captured by the returned managed handle
  and observed by `Sync`/`ReturnValue`. Delphi's posted window callback routes
  an exception through `ApplicationHandleException` instead.
- COM apartment initialization, thread priority changes, x86 local-function
  stack switching, raw `TVarRec`/cdecl calls, and by-reference record adapters
  are not emulated. The generic `AsyncCall`/`TAsyncCalls.Invoke` facade exposes
  the managed delegate forms rather than every Delphi pointer/method overload.
- The timeout is a managed `int` with `Timeout.Infinite` or a non-negative
  millisecond value; values below `-1` throw `ArgumentOutOfRangeException`.
  Null delegates and null list/interface arguments throw
  `ArgumentNullException` rather than causing access violations. A null
  element inside a `WaitHandle` array is treated as an invalid wait handle and
  returns `WAIT_FAILED` where Delphi reaches `WaitForMultipleObjects`.

## Deterministic validation

`AsyncCallsParity.Check.csproj` links `staged/M2Engine/AsyncCalls.cs` and
copies `M2Engine/AsyncCalls.pas` for source-anchor checks. It targets `net10.0`
with `TreatWarningsAsErrors=true` and `NuGetAudit=false`. `Program.cs` uses:

- `FakeClock`: virtual milliseconds, scheduled actions, and exact tick counts;
- `FakeSignal`: a lock/pulse wake primitive injected into the scheduler;
- `QueuedUiContext`: a queued `SynchronizationContext` pumped explicitly;
- `ManualAsyncCall` and `PlainAsyncCall`: controlled `IAsyncCallEx` and
  non-`IAsyncCallEx` wait subjects;
- event/gate handshakes for worker coordination. Five-second waits and
  `SpinWait.SpinUntil` calls are deadlock guards, not timing assertions. There
  is no `Thread.Sleep` or `Task.Delay` in the validator.

The checks cover Delphi source anchors; exact messages; one-shot and inline
exceptions; queued versus running cancellation; `Forget` and post-Forget wait
ordering; zero-thread mode; lazy worker allocation, limit lowering/raising, and
shutdown drain/join; worker reentrancy during shutdown; main-thread incremental
wait-all consumption and first-signaled mapping; non-main atomic wait-all;
invalid/duplicate handles; abandoned-mutex mapping; wait-any shortcuts; exact
virtual deadlines; message index filtering; message/no-callback ordering;
`MsgExec` exception ownership; `AsyncExec` finally-release and exception
precedence; main and posted VCL dispatch; and post-shutdown rejection rules.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build validation/wave39/013/AsyncCallsParity.Check.csproj `
  --configuration Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true --no-incremental
dotnet validation/wave39/013/bin/Release/net10.0/AsyncCallsParity.Check.dll
```

Expected output:

```text
Wave 39 / 013 AsyncCalls parity Release checks passed.
```
