# Wave 13 manifest 086

Run from the workspace root:

```powershell
dotnet run --project GameOfGeeM2/CSharpPort/validation/wave13/manifest_086/Manifest086.Check.csproj -c Release
```

The Release build treats warnings as errors, checks every task 086 source-to-candidate mapping in `audit-assignments.json`, compiles all six listed candidate files (including both packet-rule alternatives), and exercises the SelGate message, protocol layout, queueing, socket-helper, and packet-rule contracts against source anchors from the five assigned Pascal units. The queue and socket checks use fakes and do not open network connections.
