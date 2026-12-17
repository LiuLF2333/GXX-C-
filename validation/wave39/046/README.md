# Wave 39 / 046 - RunSock lifecycle, framing, and send parity

This task compares `staged/M2Engine/RunSock.cs` with Delphi `M2Engine/RunSock.pas`, focusing on connection lifecycle, receive framing, partial sends, reconnect cleanup, and stale socket callbacks. The production write scope for this task is only `staged/M2Engine/RunSock.cs`.

## Parity decisions

- `TSocketThread.Add` drops output for a stopped gate. `RunGateConnection.QueueMessage` now ignores output after disconnect and drops the queue when the writer is already closed.
- `TRunSocket.AddGate` allocates fresh receive and send state, while `CloseGate` waits for the old worker and frees its buffers before reusing the gate slot. `RunGateConnection` now exposes `OnConnected` and `OnDisconnected`; reconnect increments `ConnectionGeneration`, clears the decoder and send queue, and starts with `boCanSend` reset.
- Delphi `SocketRead`, `SocketWrite`, and `CloseGate` check `Gate.Socket = Socket` so late callbacks cannot affect a replacement socket. The generation-aware `OnReceived`, `OnWritable`, and `OnDisconnected` overloads provide the same guard. A connection created directly starts at generation 1 to retain compatibility with earlier callers.
- `SendBuffer` advances only by the accepted byte count, blocks only when a would-block result is for a partial block, and retries only after `tick - blockedTick > 100`. `SocketWrite` clears the blocked flag immediately. `RunGateSendQueue` now mirrors those rules through `SendPending`, `MarkWritable`, and `Clear`; `RunGateConnection.OnWritable` models `SocketWrite`, while `RunGateConnection.SendPending` models the periodic `SendBuffer` pump.
- `RunGateFrameDecoder` keeps the Wave 34 / 004 bounded absolute-length framing behavior: valid total frame sizes are strictly below `0x8000`, bytewise scanning retains the tail, and negative raw bodies consume their absolute extent. It intentionally does not reproduce Delphi's inconsistent signed cursor update for negative lengths.
- `ExecGateMsg` catches handler failures per message. A host callback exception in `RunGateConnection` is reported without resetting the receive decoder or dropping later complete frames and buffered tails.
- Receive, lifecycle, and send operations are serialized by the connection monitor. Reentrant host/socket callbacks on the same thread remain supported, and a queue clear during `Send` invalidates the in-flight suffix update.

## Validation

The project is an independent Release executable with nullable analysis and `TreatWarningsAsErrors=true`. It references no packages and uses only deterministic fake `IRunGateSocketWriter` instances; it does not open a socket or contact any external service. It copies the Delphi `RunSock.pas` into its output to anchor the reviewed source rules, then checks wire layouts, compression, frame boundaries and resynchronization, send blocking/retry/writable recovery, disconnect/reconnect cleanup, stale-generation isolation, callback failure isolation, reentrancy, and concurrent receive/send operations.

From the repository root:

```powershell
dotnet run --project validation/wave39/046/RunSockLifecycleParity.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

## Remaining boundary

`RunSock.cs` is a transport-facing slice, not a Winsock implementation. A real adapter must invoke `OnConnected`, pass the returned generation to its callbacks, invoke `OnDisconnected` on close, and use `OnWritable` for `SocketWrite` notifications and `SendPending` for periodic send attempts. OS socket contention, live network timing, game-message dispatch, and the peer's handling of negative-length frames remain outside this fake-socket validator.
