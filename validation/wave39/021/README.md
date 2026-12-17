# Wave 39 / 021 - M2Locker packed-state, timeout, and lifecycle parity

Compared `staged/M2Engine/M2Locker.cs` with `M2Engine/M2Locker.pas`.
The Delphi unit defines `USE_SPINLOCK`, so `TSafeList`, `TSafeStringList`, and
`TM2CriticalSection` all synchronize through one packed `Integer` rather than a
platform reader/writer lock.

## Source findings and repairs

- The production wrappers previously used
  `ReaderWriterLockSlim(LockRecursionPolicy.SupportsRecursion)`. Delphi's
  `$FFFFFFFC` reader mask makes a second reader or re-entrant read time out,
  permits only a thread-independent packed-state protocol, and does not track
  lock ownership. The wrappers now call the same `M2Locker.BeginRead`,
  `EndRead`, `BeginWrite`, and `EndWrite` operations as the source.
- Delphi returns from `LockR`/`LockW` after a one-second failed attempt and
  continues fail-open. Its callers still invoke `UnLockR`/`UnLockW`
  unconditionally: `EndRead` subtracts two and `EndWrite` writes zero even when
  acquisition failed. The managed wrappers now preserve those exact packed-state
  and lock-id consequences, including the extra one-second retry period in
  `BeginWrite`.
- Call-site diagnostics remain type-specific. `TSafeList` suppresses failed-read
  diagnostics and retains `FLockerID` after `UnLockR`; `TSafeStringList` and
  `TM2CriticalSection` report read timeouts and clear the id on read unlock.
  All three report write timeouts and clear the id on write unlock.
- `SpinLock`/`SpinUnLock` now try their compare-exchange before checking the
  timeout, matching the source loop order (compare-exchange, yield, elapsed
  check). The managed optional timeout is retained for controlled validation;
  production defaults remain three seconds.
- Wrapper disposal now uses atomic once-only completion. Concurrent `Dispose`
  callers wait for completion, in-flight acquisition attempts are drained before
  the packed state is reset, and subsequent lock/unlock calls fail with
  `ObjectDisposedException`. `TSafeList` and `TSafeStringList` clear contents
  after their lock state is closed; no disposable `ReaderWriterLockSlim`
  instance remains to race with a concurrent exit.

## Validation

`Program.cs` is a dependency-free Release executable that compiles the production
`M2Locker.cs` directly and copies `M2Locker.pas` for source-anchor checks. It
uses fixed packed-state fixtures, short bounded timeouts, events, and controlled
threads instead of probabilistic stress loops. It checks:

- packed writer/reader bits, `$FFFFFFFC` mask outcomes, source state-four/six
  edge cases, unchecked counts, and `EndWrite` clearing arbitrary state;
- read and write re-entry, first and second `BeginWrite` waits, fail-open
  wrappers, diagnostics, and locked-id lifetimes for all three wrapper types;
- failed read/write followed by unconditional unlock, including the source's
  negative packed state, and cross-thread release without ownership checks;
- caller `finally` cleanup, throwing diagnostic callbacks, active-operation
  balance, reusable lock state, and concurrent/idempotent disposal.

Two older validators encode superseded behavior and are not compatibility
oracles for this change. `validation/port_050` expects recursive reads to
succeed, although `$FFFFFFFC` makes a second read fail. `validation/wave33/007`
invokes `UnLockR` in its timeout worker before checking the owner id, then
expects the prior id to remain; Delphi clears `FLockerID` unconditionally in
`TSafeStringList.UnLockR` and `TM2CriticalSection.UnLockR`. Those validation
directories were left unchanged under the Wave 39 / 021 write scope.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/021/M2LockerParity.Check.csproj --configuration Release -p:NuGetAudit=false
```

## Remaining boundaries

- Delphi uses wrap-prone 32-bit `MyGetTickCount` and `Sleep(0)`; the managed port
  uses monotonic `Stopwatch` and `Thread.Yield()`. Tick-counter wraparound and
  exact Windows scheduler delay are intentionally not reproduced.
- Delphi destruction while another thread is using the object is undefined.
  The managed wrappers provide an idempotent disposal boundary and throw after
  disposal, but concurrent collection mutation still requires the caller's
  external `LockW`/`LockR` protocol, as in Delphi.
- Fail-open acquisition and corrupting state after unlocking a failed lock are
  dangerous legacy behavior intentionally preserved for parity. Callers must
  continue to follow the original lock/unlock pairing contract.
