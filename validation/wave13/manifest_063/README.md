# Wave 13 manifest task 063

Run the strict Release validator with:

```powershell
dotnet run --project validation/wave13/manifest_063/Manifest063.Check.csproj -c Release
```

The check pins task 063's exact five source-to-candidate assignments from the wave 11 audit manifest and confirms that each source and candidate exists. It compares the relevant Delphi source contracts against the existing isolated ports, exercises robot scheduling, smart-monster ability/range behavior, both M2 pathfinding cores, and the PathFindClient facade with injected collision hosts. No full Delphi runtime or third-party code is compiled.
