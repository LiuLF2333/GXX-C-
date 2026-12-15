# Wave 31 / 006 — FilterTexts parity audit

Compared `GameOfGeeM2/M2Engine/FilterTexts.pas` with `CSharpPort/staged/M2Engine/FilterTexts.cs`, including `M2Share.CanFilterMsg` and `Common/HUtil32.GetValidStr3` where the unit delegates behavior.

No source-backed production mismatch was found. Both implementations normalize Add/Find/Filter inputs by trimming edge whitespace and removing UTF-16 characters outside U+0020–U+00FF. They compare filter keys without case sensitivity, keep the first configured duplicate on Add, preserve duplicate rows and file order when loading, and process replacements in list order. Delphi `Delete` does not call `TrimAll`, which the C# port documents and preserves. `LoadFromFile` delegates file encoding and path access to its host adapter, as described in the C# source.

The isolated Release check links the staged implementation and exercises normalization, duplicate insertion, ordered replacements, dollar filtering, duplicate file rows, and Delete normalization behavior:

```powershell
dotnet run --project validation/wave31/006/FilterTextsParity.Check.csproj --configuration Release -p:NuGetAudit=false
```

Result: `FilterTexts parity checks passed.`
