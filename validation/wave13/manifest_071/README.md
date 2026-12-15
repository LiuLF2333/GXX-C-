# Wave 13 manifest 071 check

Run from the repository root:

```powershell
dotnet build GameOfGeeM2/CSharpPort/validation/wave13/manifest_071/Manifest071.Check.csproj -c Release
dotnet run --project GameOfGeeM2/CSharpPort/validation/wave13/manifest_071/Manifest071.Check.csproj -c Release --no-build
```

The check has nullable analysis enabled and treats compiler warnings as errors. It reads the Wave 11 assignment manifest and Delphi text as evidence; it never invokes a Pascal compiler. Its executable checks cover the exact five source-to-staged mappings, the login-config keys and resource-list matching, integration file-edit behavior, designer INI round trips, the skin file header/CRC/round trip, and the cache builder's eleven scan categories, filters, log headings, progress counts, shared-resource kinds, and backend boundaries.

Before adding this check, a search of the source and project files in `validation/wave12` and `validation/wave13` found no coverage for these four MakeGameLogin forms or `MircroServer/DelphiSource/uCacheBuild.cs`.

The source-proven implementation corrections are limited to two details: the default Delphi `TStringList.IndexOf` matching used to prevent duplicate directory/file filters is case-insensitive, and the JSY designer's nested split controls need their source-sized bounds set before applying split distances and minimum pane sizes. The latter bounds are based on the form's Delphi DFM dimensions and its existing WinForms client size.
