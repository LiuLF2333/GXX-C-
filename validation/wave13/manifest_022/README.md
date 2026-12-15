# Manifest 022 checks

`Manifest022.Check.csproj` compiles all staged candidates assigned to manifest task 022 and exercises representative behavior in Release with warnings treated as errors. It covers the managed WinSock compatibility subset, the DBServer forms, and source-derived DBShare boundaries.

The three `WinSock2.pas` files identify the JEDI/Alex Konshin API translation and its MPL notice. The candidates are compatibility subsets and managed wrappers, so the checks do not claim parity with every WinSock provider API. `AddrEdit.pas` identifies itself as DeDe-generated; its port follows the form and route-file behavior. The other DBServer units contain application-specific behavior.

Compared with Wave12 validation sources and project files, no Wave12 validator names any of these five manifest-022 units. Existing Wave9 validators do cover the CreateChr and CreateId dialogs. This project adds strict Release coverage for all five assigned sources and pins source-confirmed edge cases: Delphi integer/date semantics, `StrToIntDef` gate IDs, missing IP-table append behavior, Delphi trimming, form modal results, and the declared socket wrapper subset.

Run from the repository root:

```powershell
dotnet run --project .\GameOfGeeM2\CSharpPort\validation\wave13\manifest_022\Manifest022.Check.csproj --configuration Release -p:TreatWarningsAsErrors=true
```
