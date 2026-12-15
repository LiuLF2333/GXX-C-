# LoginGate session adapter validation

`LoginGate.Session.Check.csproj` verifies the concrete `TSessionObj`/`TUserObj`
bridge used by the host-facing `ILoginGateSession` contract. It covers user
identity binding, capability flags, Delphi `ReCreate` and `DelayClose` state,
and game-server metadata/keep-alive forwarding.
