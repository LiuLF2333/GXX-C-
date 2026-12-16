# Wave 35 / 015 — InterMsgClient decode failure boundary

Compared the implemented `InterMsgClient` slice with `M2Engine/Forms/InterMsgClient.pas`, including its parenthesized frame loop and the source anchors in `HUtil32` used to extract fields.

The production behavior already matches the Delphi handler for the paths examined. Both copy the receive buffer and clear the live buffer before parsing. If decoding then raises, the exception handler logs `[Exception] FrmIdSoc.DecodeSocStr`, while the consumed text stays cleared. The C# XML comment said the unconsumed receive buffer remained available after such a failure. That description was incorrect and is now corrected.

The focused Release check source-anchors the clear-before-parse order and injects a deterministic decode exception. It verifies that the consumed text is not restored and that the Delphi log marker is emitted. It uses no socket or live service.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/015/InterMsgClientBufferFailure.Check.csproj -c Release -p:NuGetAudit=false
```

This check covers one failure boundary in the staged message-client slice. It does not claim that the Delphi message switch's intentionally empty branches provide runtime message handling.
