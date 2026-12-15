# Wave 13 manifest task 036

Run `dotnet run --project Manifest036.Check.csproj -c Release` to validate the
five task 036 source-to-candidate mappings and behavior covered by the LoginGate
protocol, send queue, socket helpers, collection helpers, and synchronization
wrapper. The manifest maps LoginGate's shared protocol and socket units to the
SelGate candidates; the login-specific protocol captions and declarations are
checked against the existing recovered LoginGate protocol slice so the distinct
gateway identity is retained.
