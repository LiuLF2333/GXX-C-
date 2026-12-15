# Wave 13 manifest 065

This Release validator checks the exact wave 11 assignment mapping and the five Delphi sources, then exercises the assigned RunSock, SafeAreaManager, SellPlayer, SndaShop, and SqliteAuctionDB staged candidates. The `_snda_check` SndaShop candidate is built separately to avoid defining the same managed types in one assembly, and its focused checks are run by the main validator.

From the repository root, run:

```powershell
dotnet run --project CSharpPort/validation/wave13/manifest_065/Manifest065.Check.csproj -c Release
```

Both projects target .NET 10, use nullable analysis, and treat compiler warnings as errors. The checks use no database provider or other third-party package.
