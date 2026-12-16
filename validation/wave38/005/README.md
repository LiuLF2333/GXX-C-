# Wave 38 / 005 - IdSrvClient encoding, framing, and connection race checks

Compared `staged/M2Engine/Forms/IdSrvClient.cs` with
`M2Engine/Forms/IdSrvClient.pas`, `M2Engine/Forms/IdSrvClient.dfm`,
`M2Engine/M2Definition.pas`, `Common/Common.pas`, and `Common/Grobal2.pas`.

## Source comparison and fixes

- **ANSI encoding default and injection.** Delphi `AnsiString`/short-string
  conversions use the process Windows ANSI code page. The managed client now
  registers `CodePagesEncodingProvider`, requests `GetACP()` on Windows, and
  falls back to Latin-1 only when Windows/ACP is unavailable. An explicitly
  injected `Encoding` is still stored and used unchanged.
- **`NewSession` short-string capacities.** Delphi declares
  `TSessInfo.sAccount: string[ACCOUNT_LEN]` (`ACCOUNT_LEN = 10`) and
  `sIPaddr: string[15]`, whose capacities count ANSI bytes. `NewSession` now
  encodes with `_ansiEncoding`, takes at most 10 or 15 bytes, and decodes that
  prefix. The incoming (untruncated) account parameter still drives the
  existing-session lookup, preserving the Delphi duplicate-record behavior
  around fixed-length storage.
- **Reentrant dispatch snapshot.** Delphi `Run` copies and clears
  `Config.sIDSocketRecvText` before dispatching the batch and restores the
  remainder only on normal completion. The C# path clears `_receiveText`
  before dispatch, so a host callback that calls `Run()` on the same thread
  cannot replay the same frames. A handler exception drops the old batch, logs
  `[Exception] TFrmIdSoc.DecodeSocStr`, and leaves new buffered input intact.
- **Empty frame does not stall async receive.** Delphi `Run` stops when
  `ArrestStringEx` extracts an empty `()` frame and leaves later frames for a
  future `Run`; the managed async loop has no guaranteed future read. Empty
  frames are now consumed and parsing continues with any following complete
  frames in the same batch.
- **Close versus in-flight connect.** Socket publication, host connection
  state, disconnect cleanup, and `Close` are serialized by `_connectionLock`
  with a sticky `_closed` gate. If an in-flight connect completes after
  `Close`, its socket is disposed instead of published and the host never
  receives `SetConnected(true)` after close. A minimal internal connector
  constructor overload makes this race deterministic in tests; the public
  constructor surface is unchanged.
- **Single receive pump.** `ReconnectLoopAsync`/`ReceiveSocketAsync` is the
  only socket reader. `RunAsync` now observes the reconnect task and honours
  its caller cancellation token without starting a competing receive loop.
- **Stateful ANSI decoding and reconnect reset.** Socket chunks are decoded
  through a per-client `Decoder` owned by `_receiveLock`, so a double-byte ANSI
  character split across TCP reads is retained until its second byte arrives.
  Disconnect and `Close` reset the decoder, clear its socket identity, and
  discard any incomplete receive text before a replacement connection is read.
- **ANSI INI loading.** `Initialize` now reads the IDS configuration with the
  client ANSI encoding (`File.ReadLines(path, _ansiEncoding)`) instead of the
  UTF-8 default used by parameterless `File.ReadLines`.

## Focused Release checks

The check combines Delphi source anchors, an in-memory fake host, reflection
backed receive injection, and one loopback socket test:

- Default encoding code page equals `GetACP()` on Windows (or Latin-1 on other
  hosts), and a constructor-injected code page 936 encoding is retained.
- Code page 936 vectors verify byte-based truncation: a 12-byte account is cut
  to 10 bytes (five double-byte characters), a 17-byte IP is cut to 15 bytes
  (seven double-byte characters plus `X`), and the stored session remains
  addressable through `GetAdmission`.
- A `TotalHumanCount` host setter re-enters `client.Run()` during a batch of
  two frames; the host observes exactly `[1, 2]` writes with no duplicate
  dispatch.
- Synchronous checks cover incomplete and split frames, leading noise,
  trailing partial text, same-batch `()(1040/15)` continuation, session
  open/close/kick behavior, test-server kick suppression, server-load fields,
  and recovery after a synthetic handler failure.
- A real loopback `TcpListener` accepts the reconnect, receives one
  `"()(1040/12)"` write, and verifies the host observes count 12 without any
  follow-up socket write. A concurrent `RunAsync` observer is cancelled and a
  subsequent write confirms the reconnect pump remains the sole reader.
- A loopback CP936 frame is split between the two bytes of `甲`; the first
  read produces no session, and the second completes the character and session
  fields without a replacement character.
- A loopback connection sends only the first byte of a CP936 character and
  disconnects. The check observes the receive buffer cleared, then verifies a
  second connection and frame are decoded through a fresh decoder state.
- A CP936 INI fixture containing a non-ASCII `IDSAddr` is read by `Initialize`
  through a fake connector, proving the configured address reaches the
  connector rather than UTF-8 replacement text.
- A blocked fake connector completes with a socket only after `Close()`.
  The reconnect task finishes without the host ever seeing `connected=true`,
  and the late socket handle is closed.

Affected older validations also remain green without adapting
`validation/wave13/manifest_041` or `validation/wave13/manifest_053`:

```powershell
dotnet run -c Release -p:NuGetAudit=false --project validation/wave38/005/IdSrvClient.Check.csproj
dotnet run -c Release -p:NuGetAudit=false --project validation/id_srv_admission/IdSrvAdmission.Check.csproj
dotnet run -c Release -p:NuGetAudit=false --project validation/wave13/manifest_047/Manifest047.Check.csproj
dotnet run -c Release -p:NuGetAudit=false --project validation/wave13/manifest_041/Manifest041.Check.csproj
dotnet run -c Release -p:NuGetAudit=false --project validation/wave13/manifest_053/Manifest053.Check.csproj
```

## Remaining boundaries

- Truncating an ANSI-encoded short string at a raw 10- or 15-byte boundary can
  cut through a multibyte character. Decoding that prefix replaces the
  incomplete trailing sequence (for example with `?`); the raw partial byte is
  not preserved in the managed `string`.
- `Close()` is non-blocking. It cancels the stop token and gates publication,
  but a connector that ignores cancellation may remain pending until
  `DisposeAsync()` awaits the reconnect task.
