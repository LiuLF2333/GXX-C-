# Wave 34 / 004 — RunSock signed-length parser boundary

Reviewed `M2Engine/RunSock.pas` and `staged/M2Engine/RunSock.cs`, focusing on the M2-to-RunGate frame extent and the `ExecGateBuffers` incremental receive parser.

The Delphi parser validates each frame using `Abs(nLength) + SizeOf(TM2MsgHeader)`, then advances its buffer pointer and decreases the remaining byte count using the signed `nLength`. For a negative raw-body frame, those expressions use different lengths. The C# decoder uses the absolute body extent consistently and therefore keeps a following frame aligned in the bounded managed adapter.

This pass did not change the production decoder. The Delphi signed cursor update appears inconsistent with the preceding absolute-length validation and can leave an invalid tail for negative frames. Whether a deployed RunGate sends negative-length frames back into this parser was not established from this source-only task. Copying the signed cursor update into the C# decoder would introduce stream misalignment, so the behavior remains an explicit compatibility boundary pending confirmation against the peer protocol.

The focused Release check source-anchors both Delphi expressions and the C# cursor update, then feeds a negative raw frame followed by a normal default-message frame to the managed decoder. It does not open a socket or contact a service.

```powershell
dotnet run --project validation/wave34/004/RunSockNegativeFrameBoundary.Check.csproj -c Release -p:NuGetAudit=false
```

Existing RunSock checks are `validation/port_044/RunSock.Check.csproj`, `validation/m2engine_slices/039/RunSockFrameEdge.Check.csproj`, and `validation/wave13/manifest_065/Manifest065.Check.csproj`.
