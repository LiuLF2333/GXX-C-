# Wave 13 manifest 041

This warnings-as-errors Release validator compiles all seven staged candidates
listed by Wave 11 task `041`: the three `AsyncCalls.cs` copies, `Boxs.cs`,
`Castle.cs`, `ClientPickItemsCfg.cs`, and `DataEngn.cs`. It reads the assignment
manifest at runtime, checks that its five Pascal sources and seven mapped
candidates exist, and exercises source-defined behavior against the Pascal
units.

Wave 12 task `041` is a DES stack-overread observation for `DesUtils.pas`; it
does not cover this assignment. Wave 13 `manifest_001` already compiles the
three `AsyncCalls` candidates and checks basic call completion. The existing
`validation/port_054` and `validation/client_pick_items` checks cover portions
of `Boxs` and `ClientPickItemsCfg`; this validator adds their Delphi source
cross-checks and exercises the other assigned units together in a strict
Release build.

The source comparison confirmed and the candidates now preserve these defined
details:

- All three async wait helpers reject empty and over-limit wait sets, use the
  Delphi 61-object limit, and return `WAIT_TIMEOUT` (`258`) for timed-out waits.
  `M2Engine/AsyncCalls.cs` checks already-signaled handles synchronously,
  including zero-timeout waits. Infinite wait-all on a non-UI thread syncs calls
  inline when possible, as the Pascal implementation does. `RunGate` keeps its
  event handle and infinite wait-all optimization.
- Box special-item prefixes use Delphi's case-insensitive `CompareLStr`
  behavior both when parsing counted special names and when writing them.
- `DataEngn.DeleteHuman` scans the queued task list from the tail and removes
  only the last matching human-login request, matching `DataEngn.pas`.

The checks also cover box prize categories and number gaps, castle war-area
boundaries and capture eligibility, pickup bit masks and odd-length input, DB
task queue/save counts, packed header fields, and CRC corruption rejection.
The database codec and game actor integration remain explicit host adapters;
this check does not claim full transport or server integration coverage. The
source `StopWallconquestWar` has a likely list-population defect, so no behavior
was inferred from that path or used to alter the port. No Pascal or third-party
files are changed.

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave13/manifest_041/Manifest041.Check.csproj -c Release -p:TreatWarningsAsErrors=true
```
