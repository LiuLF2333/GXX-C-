# Wave 33 / 026 — custom NPC configuration audit

Compared `staged/M2Engine/uCustomNpcUtils.cs` with `M2Engine/uCustomNpcUtils.pas`, including the `TNpcBaseConfig`, `TNpcDirActions`, and client-record layout dependencies used by the source unit.

The C# loader preserves the source's INI defaults, accepted draw-mode ranges, direction-section order, 16-bit truncation for `Word`/`SmallInt` assignments, and the commented-out effect count/time fields. Export places enabled directions first, records their count, retains all eight direction entries, writes the packed record fields explicitly in little-endian order, and computes the CRC over the record payload. The configured smart-NPC directory is concatenated verbatim with the decimal appearance and `.ini` suffix. The focused source comparison found no additional deterministic production difference, so this audit changed no production code.

The existing Release checks cover INI round-trip/spacing and packed output, all 256 enabled-direction arrangements, and the assigned Delphi mapping and source anchors:

```powershell
dotnet run --project validation/u_custom_npc/Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave33/026/CustomNpcDirectionExport.Check.csproj --configuration Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_068/Manifest068.Check.csproj --configuration Release -p:NuGetAudit=false
```

The 256-arrangement validator reuses the Wave 6 test program through explicit compile inputs. Its older project omits the required `IniFilesEx.cs` and `CustomNpcIniPathPolicy.cs` inputs and therefore does not build in the current tree. These checks exercise only temporary files and managed buffers. They do not validate a production custom-NPC host or client process.
