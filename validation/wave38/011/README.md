# Wave 38 / 011 - DataEngn parity checks

Compared `staged/M2Engine/DataEngn.cs` with `M2Engine/DataEngn.pas`,
`Common/Common.pas`, `Common/Grobal2.pas`, and
`E:\GxxSource\Common\CheckCrc.pas` / `CheckUnit.pas`.

## Production fixes covered

1. `LegacyBufferCrc` now applies CheckCrc's final `xor $FFFFFFFF`, so the
   `123456789` vector is `0xD7C97410` and frames with nonempty payloads match
   Delphi and DBServer.
2. The 10-second keepalive uses `DB_CHECKCONNECT` (`1014`) instead of `1`.
3. Consuming a complete inbound frame, including a CRC/code rejection or the
   managed invalid-length guard, reopens `_canSend`. Reconnecting also reopens
   it while resetting `_lastSend`, matching Delphi's receive and connect paths.
4. `IRenameCharacterOperation.IsHuman` selects `DB_HUMANCHANGENAME` (`1002`) or
   `DB_HEROCHANGENAME` (`1009`); records without the metadata retain `1002`.
   The invalid `HeroLoadOperation.Save` enum value was removed.
5. Rank-cache requests record `_lastRankCache` when enqueued as well as when
   sent, preventing a queued request from flooding once per 1 ms while the send
   gate is closed.
6. Connection generations and a per-connection cancellation source prevent an
   old socket reader's `finally` block from tearing down a newer connection.
   Explicit disconnect cancels an in-flight connect/read, suppresses protocol
   errors from that cancellation, and `DisposeAsync` awaits the worker and
   reader and clears queued tasks and save counters.
7. `DeletePending` evaluates its predicate before rebuilding the queue, so a
   throwing predicate leaves every task and both save counters unchanged.
8. `DisconnectCoreAsync` publishes the disconnected state, cancels/disposes the
   socket resources, and awaits the reader outside `_stateLock`; a throwing
   `OnDisconnected` host callback therefore cannot skip resource cleanup.

## Boundary behavior

The managed reader deliberately rejects negative or oversized declared lengths
and clears its receive buffer. Delphi's signed `nLength` arithmetic has quirky
malformed-input behavior for negative lengths; this port keeps the strict
guard. The managed parser also requires `RUNGATECODE` and validates empty-frame
CRC, which is stricter than Delphi's permissive malformed-input handling.

Delphi's `ProcessRecv` loop sets `FIsCanSend := True` after it exits even when
the buffer held only a partial frame or no frame at all. The managed worker
keeps the five-second throttle unless a complete or rejected frame is consumed,
which is a deliberate protection against unrestricted send loops on a silent
connection.

The 60-second write timeout in `SendMessageAsync` throws to the worker, which
reports the protocol error and disconnects the connection. A .NET cancellation
during a partial `WriteAsync` can leave a partial frame, so this safety
boundary is intentional rather than copying Delphi's log-and-break behavior on
a live socket.

The engine still transports inbound frames through `OnWireMessage`; response
decoding and UserEngine mutations remain host responsibilities. Record
serialization, compression, and the concrete record shapes are supplied by
`IDbDataCodec`. Loopback sockets in this check are local test peers, not real
database connections.

## Run

```powershell
dotnet run --project validation/wave38/011/DataEngnParity.Check.csproj -c Release -p:NuGetAudit=false
```
