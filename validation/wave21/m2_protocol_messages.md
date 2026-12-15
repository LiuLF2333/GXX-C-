# M2Engine protocol-message boundary

Wave 21 adds `ObjectMessageQueue` as a bounded managed adapter for the
message operations that gameplay objects call through `TBaseObject`:

| Delphi operation | Managed adapter | Behavior covered |
| --- | --- | --- |
| `SendMsg` | `ObjectMessageQueue.Send(..., delay: 0)` | Offline/dummy filtering, ghost filtering, native-sized parameters, ACP payload bytes, queue insertion. |
| `SendDelayMsg` | `ObjectMessageQueue.Send(..., delay)` | Tick capture, unsigned delivery-time wraparound, late-delivery marker. |
| `SendUpdateDelayMsg` | `SendUpdateDelay` | Removes an existing message with the same identifier and `nParam1` before enqueueing the replacement. |
| `SendUpdateMsg` / `SendUpdateBaseObject` | `SendUpdate` / `SendUpdateBaseObject` | Removes matching queued entries and preserves whether a late-delivery replacement is required. |
| `GetMessage` due check | `TryDequeue` | Keeps not-yet-due delayed entries in queue order and removes only a due message. |

The source anchors are:

- `GameOfGeeM2/M2Engine/M2Definition.pas:262` (`TSendMessage` record).
- `GameOfGeeM2/M2Engine/ObjBase.pas:30339` (`SendMsg`).
- `GameOfGeeM2/M2Engine/ObjBase.pas:30405` (`SendDelayMsg`).
- `GameOfGeeM2/M2Engine/ObjBase.pas:30498` (`SendUpdateMsgA` and update helpers).
- `GameOfGeeM2/M2Engine/ObjBase.pas:30653` (`GetMessage` due-time processing).

The managed file is
`staged/M2Engine/RecoveredSlices/ObjectMessageQueue.cs`. Its default text
encoding follows the process/system legacy encoding boundary; callers can
inject a specific encoding for tests or a host with an explicit ACP policy.
`ObjectProcessMessage.BaseObject` remains an opaque managed reference rather
than a native pointer; socket framing, player visibility, and actual network
delivery stay with the application host.

Run the focused check from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave21/object_messages/ObjectMessages.Check.csproj -c Release
```

It validates replacement and due-time semantics, offline/dummy forced-send
behavior, ghost suppression, payload encoding, and the Pascal source anchors.
This adapter does not claim that the full `ObjDummy`/`CustomActor` hierarchy
or the production IOCP/session composition is complete.
