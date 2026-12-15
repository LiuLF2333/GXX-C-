# Wave 13 manifest 081

This strict Release validator compiles all five staged candidates listed by
`validation/wave11/audit-assignments.json` for task `081`. It checks the exact
source-to-candidate mapping, anchors the interval, item cooldown, packet
logging, and magic cooldown rules to their Delphi sources, and exercises those
candidate rules.

The final manifest entry maps `RunGate-NewIOCP2\uFrmMain.pas` to
`CSharpPort\staged\DBServer\uFrmMain.cs`. Those files identify different forms:
the Delphi source declares `TFrmMain`, while the C# candidate declares
`GameOfGeeM2.CSharp.DBServer.DbServerMainForm`. The validator preserves and
compiles the assigned candidate, but does not treat its separate DBServer
behavior checks as evidence of RunGate form parity. The DBServer candidate is
also checked under its `DBServer\uFrmMain.pas` assignment in manifest 025.

Wave 12 has no task 081 validator. Earlier focused validators cover the four
matching RunGate candidates in wave 9 (`043`, `062`), wave 8 (`077`), and
`port_018`–`port_021`; this task validator adds the manifest-level mapping and
single strict Release build across the full assigned candidate set.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave13/manifest_081/Manifest081.Check.csproj -c Release
```
