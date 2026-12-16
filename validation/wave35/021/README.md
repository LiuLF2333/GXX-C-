# Wave 35 / 021 — InterServerMsg socket-slot boundary

Compared `M2Engine/Forms/InterServerMsg.pas` with `staged/M2Engine/Forms/InterServerMsg.cs`.

The managed slice retains the source-visible behavior that a new connection is assigned to every currently empty slot because the Delphi loop has no `Break`. Its socket index ends at the last assigned slot. Disconnect clears every matching slot, send wraps payloads in parentheses only for connected sockets, server-start exceptions are logged in order, and the two decode/dispatch methods remain empty. Existing `validation/port_074` and `validation/wave28/040` checks exercise the broader behavior and form appearance.

One invalid-input boundary is deliberately safer in managed code. Delphi's client-read callback checks only `nC <= High(SrvArray)`, then indexes the array. `M2Server.cfg` disables Delphi range checks with `-$R-`, so negative values enter unchecked native-memory access whose outcome is undefined or process-dependent. The C# callback throws `IndexOutOfRangeException` for a negative index. This audit records that deterministic fail-fast boundary and does not attempt to mimic unsafe memory access.

`DecodeSocStr` and `MsgGetUserServerChange` are empty in the Delphi source. The form currently owns an injected host interface and no real socket listener is connected by this check. No network service is contacted.

Run the source-boundary check from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/021/InterServerMsgBoundary.Check.csproj -c Release -p:NuGetAudit=false
```
