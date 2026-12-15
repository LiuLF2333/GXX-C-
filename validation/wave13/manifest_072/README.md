# Wave 13 / manifest 072

Run the strict Release validator from the repository root:

```powershell
dotnet run --project GameOfGeeM2/CSharpPort/validation/wave13/manifest_072/Manifest072.Check.csproj -c Release
```

The check verifies the exact task 072 source/candidate mapping in `wave11/audit-assignments.json`, confirms all four staged candidates are present, and exercises cache CRC/format behavior, directory-walk recursion and order, and both input dialogs. The Delphi source `uFrmAddProtectFile.ports.pas` intentionally has no staged candidate in the assignment and is preserved as source-only coverage.

The validators use Delphi `SysUtils.Trim`, whose source-backed behavior removes edge UTF-16 code units through U+0020. The two C# input validators now match that rule, including control characters beyond the six conventional whitespace characters and excluding Unicode whitespace above U+0020.
