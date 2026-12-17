# Wave 39 / 011 - DataEngn response and host boundary checks

This standalone Release validator checks `staged/M2Engine/DataEngn.cs` against
the Delphi database worker without connecting to a real database service.
All socket tests use local loopback peers.

## Delphi parity scope

Compared behavior against:

- `../../../../M2Engine/DataEngn.pas`: constructor/connect/disconnect state (`262-382`),
  send framing and 60-second send watchdog (`1137-1219`), worker timers and
  send gate (`1221-1288`), task envelope fields (`1299-1532`), response
  dispatch (`1534-2034`), and initial list exchange (`2063-2105`).
- `../../../../Common/Common.pas`: request/response opcodes and `DB_CHECKCONNECT=1014`
  (`55-106`).
- `../../../../Common/Grobal2.pas`: `TDefaultMessage` and packed `TDBMsgHeader`
  layouts (`3218-3224`, `5980-5985`).
- `../../../../DBServer/ServerClient.pas`: asynchronously produced response shapes,
  including initial-list acknowledgements (`473`, `498`), cache-rank
  sentinel/tick (`1114`, `1140`), rank failures (`1166`, `1172`, `1305`),
  and status-bearing query/buy/sell payloads (`1295-1463`).

## Production behavior covered

1. **Structured wire parsing.** `DataEngine.TryParseWireFrame` now reports
   `NeedMoreData`, `InvalidLength`, `CodeMismatch`, or `CrcMismatch` while
   retaining the Wave 38 string-error overload. Complete rejected frames
   report their consumed length so stream resynchronization is explicit.
2. **Response envelope decoding.** `DataEngine.DecodeResponse` models every
   Delphi `ProcessRecv` branch: `Recog`/payload length checks, slash
   delimiter requirements, `Series` versus `Param` status sources, and
   `DBR_M2CACHERANKDATA`'s `Recog=-1` sentinel. `GetRankData` keeps `Series`
   as result count and preserves `Param`; `CacheRankData` preserves the tick
   words in `Param`/`Tag`; `ChangeGold` deliberately ignores length/payload.
   Unknown opcodes map to `DbResponseKind.Unknown` with `Unsupported`
   disposition. `DBR_FAIL` and initial-list acknowledgements are visible
   without inventing `UserEngine` actions.
3. **Host-owned dispatch boundary.** Legacy hosts still receive one raw
   `OnWireMessage` per valid frame. A host implementing the optional
   `IDbEngineResponseHost` instead receives one decoded `DbResponse` with
   wire, status, semantic disposition, record/result slices, and local
   request context. The callback observes the send gate still closed; the
   gate reopens only after the callback returns, matching Delphi's
   post-dispatch `FIsCanSend := True`.
4. **Connection/request identity and timeout visibility.** Connections and
   receive buffers carry generations. Outbound requests get monotonic local
   sequence tokens, expected response opcodes, and host-clock send times.
   Disconnect/reconnect clears tracked requests and invalidates old readers
   and buffers. `DbResponseContext` exposes current-generation state,
   matched request age, and opt-in `IsRequestOlderThan(timeoutMs)`; it does
   not synthesize a Delphi response timeout. Tracking is bounded to 1024
   FIFO tokens because the legacy wire format has no echoed request id.
5. **Teardown, cancellation, and callback order.** Disconnect cleanup is
   single-flight: concurrent `DisconnectAsync` callers wait for the same
   resource cleanup and `OnDisconnected` callback, and reconnects wait for
   that completion before publishing a new connection. Reentrant
   `DisconnectAsync` inside `OnConnected` preserves
   `Connected -> Disconnected` ordering without deadlock. Background
   protocol-error and socket-reader failures cannot poison worker cleanup;
   explicit `DisconnectAsync` propagates `OnDisconnected` errors after
   cleanup. `DisposeAsync` is concurrently idempotent, clears queues and
   save counters, and rethrows the first callback/worker failure only after
   all teardown completes.

## Validator coverage

`Program.cs` covers:

- Delphi/managed source anchors for opcodes, timers, send gate, rank cache,
  and response boundaries.
- Valid, incomplete, negative-length, oversized, wrong-code, bad-CRC, and
  zero-payload wire frames.
- Per-opcode decode/status/delimiter rules, unknown opcodes, `DBR_FAIL`,
  initial-list acknowledgements, `GetRankData`, `QueryStorageHero`,
  `QueryHumanInfo`, `ChangeGold`, `BuyPlayer`, `SellPlayerDelegator`, and
  `CacheRankData`.
- Raw legacy host fallback versus typed `OnResponse` delivery once.
- Fragmented header/payload reassembly and coalesced response ordering.
- Semantic length/delimiter rejection without protocol errors or premature
  gate release.
- Host-clock request age/timeout predicate and generation/request reset on
  reconnect.
- Distinct 10-second keepalive and 5-second send-throttle timers.
- Throwing protocol/response/disconnect callbacks, explicit disconnect
  cleanup order, `DisposeAsync` cleanup, reentrant `OnConnected`, shared
  concurrent disconnect, reconnect-after-disconnect callback ordering, and
  concurrent disposal.

## Intentional managed safety differences

- Delphi does not validate `dwCode`; the managed parser requires
  `RunGateCode` and rejects mismatches.
- Delphi's signed length arithmetic accepts or mis-slices some malformed
  negative lengths. The managed parser rejects negative and oversized
  lengths and clears the receive buffer.
- Delphi skips CRC calculation for `nLength=0`; the managed parser requires
  the empty-payload CRC to be zero.
- Delphi's `ProcessRecv` exits its frame loop and still sets
  `FIsCanSend := True` even when only a partial header/payload is buffered.
  The managed worker keeps the throttle closed until a complete or rejected
  frame is consumed.
- Delphi has no response timeout. The managed layer exposes age/policy data
  rather than dropping late current-generation responses by default.
- Delphi's 60-second send watchdog logs and breaks without explicitly
  calling `DoDisconnect`. The managed write timeout throws to the worker,
  reports a protocol error, and disconnects. Cancellation or timeout can
  leave a partial frame on the old socket because the socket is discarded,
  never reused.
- Callback failures are isolated by lifecycle context: background
  diagnostic/socket callbacks are swallowed, explicit disconnect propagates
  the callback failure after cleanup, and disposal preserves the first
  failure while still completing teardown.

## Remaining real host/UserEngine boundaries

- Decoding legacy 6-bit byte streams, ZLib records, and packed Delphi record
  layouts (`TDBLoadHuman`, `THumData`, `TDBLoadHero`, `THeroData`,
  `TDBRenameChr`, rank/query rows, and buy/sell records).
- Constructing and owning `TDBResult` equivalents and calling
  `UserEngine.AddDBResult` with the exact M2-side ordering and lifetime.
- Mutating M2 global rank state: tick update, four rank-list locks,
  clearing, per-row slash decoding, filtering invalid indices, and
  per-list commits.
- Implementing a concrete `IDbEngineResponseHost` that maps decoded
  dispositions to UserEngine/log behavior and chooses any timeout policy
  using `DbResponseContext`.
- Real DB server transport compatibility: process ANSI code page, 6-bit
  codec, ZLibEx framing, network failure behavior, and end-to-end message
  shapes beyond the loopback validator.

## Files

- `staged/M2Engine/DataEngn.cs`
- `validation/wave39/011/DataEngnResponseBoundary.Check.csproj`
- `validation/wave39/011/Program.cs`
- `validation/wave39/011/README.md`

## Run

```powershell
dotnet run --project validation/wave39/011/DataEngnResponseBoundary.Check.csproj `
  -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

Wave 38 regression:

```powershell
dotnet run --project validation/wave38/011/DataEngnParity.Check.csproj `
  -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```
