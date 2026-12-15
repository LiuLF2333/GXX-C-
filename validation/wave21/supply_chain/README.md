# Wave 21 supply-chain audit

`SupplyChain.Check.csproj` performs a read-only audit of every source `.csproj` under `CSharpPort`, excluding generated `bin` and `obj` trees. It does not restore, build, load, or execute any application project.

The migration currently allow-lists the framework references and `Microsoft.Data.Sqlite` used by the SQLite validation slices. It rejects package IDs and MSBuild command/target text associated with obfuscators, packers, binary weavers, post-build loaders, or similar tooling. `ClientBass`, BASS-bearing projects, and the quarantined `ClientBass.ProjectAudit.Check.dll` remain outside the supported build matrix; this audit never builds them.

Run from `E:\GxxSource`:

```powershell
dotnet run --project GameOfGeeM2/CSharpPort/validation/wave21/supply_chain/SupplyChain.Check.csproj -c Release --no-restore
```
