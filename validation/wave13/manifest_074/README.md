Build and run the strict task 074 manifest check with:

```powershell
dotnet run --project validation/wave13/manifest_074/Manifest074.Check.csproj -c Release
```

The Release build treats compiler warnings as errors and compiles both assigned C# candidates. The check verifies all five exact manifest entries and exercises the source-proven existing-directory guard in the client-path browse handler.
