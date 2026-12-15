# Wave 13 manifest 084

This strict Release validator checks task `084` from `validation/wave11/audit-assignments.json`. It references the existing task `032` and `046` validators and the SelGate port project so both LoginGate/SelGate alternatives, the shared FuncForComm candidate, and the assigned M2Engine GeneralConfig candidate are compiled. It directly compiles and exercises the fixed memory pool. The checks cover LoginGate gateway persistence, address-list behavior, rate formatting, both client-thread startup contracts, and fixed-pool identity/disposal.

Task `084` maps `SelGate\GeneralConfig.pas` to `CSharpPort\staged\M2Engine\Forms\GeneralConfig.cs`. The validator records the source-backed attribution collision: the SelGate form edits `m_xGameGateList` and saves the SelGate configuration; the mapped M2Engine form edits M2Share network/server settings. The candidate remains unchanged, and neither the SelGate nor M2Engine Delphi source is compiled.

Wave 12 has no task `084` validator. Existing wave 13 coverage compiles the LoginGate task candidates in manifest `032`, the shared GeneralConfig candidate in manifest `046`, and SelGate transport/configuration through the SelGate port. This validator joins those checks with direct source mapping and behavioral checks.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave13/manifest_084/Manifest084.Check.csproj -c Release
```
