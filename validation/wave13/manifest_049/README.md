# Wave 13 manifest task 049

`Manifest049.Check.csproj` is a strict Release validator for the five candidates assigned to task 049 in `wave11/audit-assignments.json`. It compiles each candidate (plus their staged support files) with warnings treated as errors, verifies the exact source-to-candidate manifest, and checks source-grounded form and behavior contracts against the Delphi units and DFM files.

Existing focused coverage is in `validation/wave12/008` (combat-power form), `validation/wave9/087` and `validation/wave12/028` (custom-item-property save paths), `validation/port_071` (custom-magic editor session), `validation/magic_copy_dialog` (copy choices), and `validation/custommoney` (empty form). This task adds manifest-specific mapping and source-to-port checks for all five candidates.

Run from this directory:

```powershell
dotnet run --project Manifest049.Check.csproj -c Release
```
