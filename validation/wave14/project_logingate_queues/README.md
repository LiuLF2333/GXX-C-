# Wave 14: LoginGate send queue and thread pool projects

Audited only `SendQueue.LoginGate.Port.csproj` and `ThreadPool.LoginGate.Port.csproj` against `LoginGate.dpr`, `LoginGate.dproj`, the Delphi `SendQueue.pas` and `ThreadPool.pas` interfaces, and their staged C# candidates. `ThreadPool.LoginGate.Port.csproj` now explicitly compiles the staged `SimpleClass.cs` candidate, corresponding to the Delphi `ThreadPool` unit's `SimpleClass` dependency. This is compile-only coverage; the staged `ThreadPool.cs` intentionally ports the active `TBaseThread` surface and leaves Delphi's commented-out `TThreadPool`, `TPoolThread`, and `TAPCThreadPool` APIs out of scope. No other definite missing candidate source was found for these two project scopes.

The SendQueue project compiles eight staged LoginGate files; the ThreadPool project compiles five. These are utility/port subsets, not complete builds of `LoginGate.dpr`. For example, there are no staged C# candidates for Delphi's `MemPool` or `Protocol` units, and the staged send queue uses a managed transport boundary instead of the Delphi socket globals. The project manifests and Delphi sources remain otherwise unchanged.

The public API surfaces differ as follows:

| Delphi API | Staged C# API | Exact divergence |
| --- | --- | --- |
| `TSendQueue.Create(MaxUser)` | `TSendQueue(int maxUser, ILoginGateSendQueueTransport transport)` | C# requires an injected transport; Delphi obtains socket/log behavior from units/globals. |
| `GetSendQueue(PIOCPCommObj): PIOCPCommObj` | `GetSendQueue(object? socket = null): SendQueueNode?` | C# returns a managed queue node, not the shared IOCP record pointer. |
| `FreeSocket(PIOCPCommObj)`, `FreeSendQueue(PIOCPCommObj)` | `FreeSocket(SendQueueNode)`, `FreeSendQueue(SendQueueNode)` | Both accept the queue node rather than the enclosing Delphi communication record; C# transport owns socket disposal. |
| `GetDynPacket(...): pTDynPacket` (`Pos`, `Len`, `Buf`) | `GetDynPacket(...): ReadOnlyMemory<byte>?` | The C# API exposes a read-only payload memory; the mutable Delphi packet record is not exposed. |
| `TSendQueueNode` exposes `CommObj`, critical section, pool ID, pointer positions/buffers, guarded `Buffer[0..8191+63]`, and `DynSendList` fields | `SendQueueNode` exposes only `MemIndex`, `Socket`, sending/count state, and `CurrentSendBuffer` publicly | The C# queue is a managed state object, not a layout-compatible replacement for the Delphi record; its storage is an 8192-byte managed array without the Delphi record's extra 64 bytes. |
| `MemPool: TMemPool` | No corresponding property; C# exposes `CurrentQueueCount` | Delphi callers can lock/query the pool (`InUseBlock`, `LockMemPool`, `UnLockMemPool`); the managed owner does not expose those pool operations. |
| `AddBuffer`, `AddBuffer2`, `GetBuffer` take `PIOCPCommObj` and raw pointer/length pairs | The same method names take `SendQueueNode` plus `ReadOnlySpan<byte>` | C# removes raw pointer/length pairing and represents the transport range through `CurrentSendBuffer`/`PostSend`. |
| `IBaseThread.BaseThreadRun(var Terminated: BOOL)` | `IBaseThread.BaseThreadRun(ref bool terminated)` | Managed Boolean is used for the Delphi `BOOL` reference parameter. |
| `TBaseThread.Handle: THANDLE` | `TBaseThread.Handle: Thread?` | Native handle is replaced by the managed thread object. |
| Public `AfterConstruction` override | No public equivalent | C# performs the optional start in its constructor; it relies on normal .NET construction rather than Delphi's post-construction hook. |
| `WaitFor(var hThread: THANDLE; WaitTime: DWORD): procedure` | `ThreadPoolWait.WaitFor(TBaseThread, int waitTime = 4000): bool` | The helper takes a worker rather than a native handle and returns whether it joined; it does not close a Win32 handle. |
| `TBThreadPriority` and `EBaseThread = Exception` | `TBaseThreadPriority` and `EBaseThread = InvalidOperationException` | The enum and exception are renamed/rebased; .NET has five thread-priority levels, so Delphi `bpIdle`/`bpLowest` and `bpHighest`/`bpTimeCritical` map to the same managed priority values. |

The staged thread port also uses cooperative suspension at explicit safe points, whereas Delphi calls `SuspendThread`. Its default C# constructor starts the worker from the constructor, while Delphi starts the already-created suspended worker through `AfterConstruction`; stop and disposal also follow managed-thread lifecycle rules. The commented-out Delphi pool classes have no C# counterparts by design. The C# send queue retains the numeric `ADD_BUFFER_TO_QUEUE_*` constants, including the source spelling `FULL_BUFFRE`.

Validation from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build SendQueue.LoginGate.Port.csproj -c Release -warnaserror
dotnet build ThreadPool.LoginGate.Port.csproj -c Release -warnaserror
```

Both Release builds succeeded with 0 warnings and 0 errors. The existing send-queue FIFO/chunk validator also passed (`PASS chunks=10 bytes=9500`).
