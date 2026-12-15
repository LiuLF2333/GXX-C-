# Client-HGE SDK status (Wave 23)

The SDK port is intentionally staged. The integrated
`Client-HGE.SDK.Port.csproj` currently compiles the source-backed state,
view, action-speed, fog, hash, PE build-time, path, string-list and sorted-list
slices. Wave 21–22 also added the following bounded compatibility surfaces:

- WinSock2 address conversion, async/blocking calls, send/receive imports,
  protocol flags, QoS/`FlowSpec`, service discovery, and error constants;
- UI resource loading with Delphi clear-before-read behavior;
- GameImages full reverse-order stale-resource sweeping with Delphi tick-wrap;
- update transport scheduling, reconnect/requeue, heartbeat, timeout and
  partial-send buffering;
- ACP/NUL handling for `WM_COPYDATA` and legacy `AnsiString` payloads.

Focused validators live under `validation/wave20`, `validation/wave21`, and
`validation/wave22`. They compile explicit source lists and should be run in
Release with warnings treated as errors. No SDK validator builds ClientBass or
loads the quarantined ProjectAudit checker.

The complete `SDK.pas` unit still requires an application host for renderer
ownership, resource archive handles, texture invalidation, socket lifetime,
clock/timer dispatch, and the WinForms/native message loop. A new slice is
promoted only when its Delphi behavior can be tested through injected seams;
the staged project does not provide fake production defaults for those hosts.
