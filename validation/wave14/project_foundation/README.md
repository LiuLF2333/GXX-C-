# Wave14 Foundation project integration

`M2Server.dpr` lists shared Common dependencies used by the M2Engine program. Foundation already compiled the staged `Common`, `SDK`, `Grobal2`, `HUtil32`, `EncryptUnit`, `EDcode`, `MudUtil`, `CheckUnit`, `MD5Util`, `HashList`, and `EncryptUnit_LF` ports, but omitted other staged files. This wave integrates the ready common/core candidates `HardInfo.cs`, `UnitPath.cs`, `DragFromShell.cs`, `MySqlCreateTableSql.cs`, and `MsSqlCreateTableSql.cs`; it also adds `GrobalItemRecords.cs` and `M2DataCommon.cs` so the staged M2 database abstractions and packed item records compile into the shared assembly.

The Foundation manifest has 101 explicit Compile items, all resolve to existing paths, with no duplicate entries. The isolated integration check verifies the newly integrated public types, checks for duplicate fully qualified types, and pins `UnitPath`'s Delphi enum width and `TTerrainParam` size. `MemoryStreamEx` and `EncodingHelper` are also direct entries in `M2Server.dpr`, but neither has a staged C# counterpart, so those remain exact shared-dependency gaps. This is still a buildable compatibility subset, not the complete M2Engine application: many application units require its broad VCL, database, networking, and runtime host.

Run from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet build Foundation.csproj -c Release --no-restore -p:TreatWarningsAsErrors=true
dotnet run --project validation/wave14/project_foundation/ProjectIntegration.Check.csproj -c Release -p:TreatWarningsAsErrors=true
```

Both checks pass with warnings treated as errors; the integration check reports 101 valid, unique Compile items and 14 required types present.
