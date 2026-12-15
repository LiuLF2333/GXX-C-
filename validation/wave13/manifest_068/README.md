# Wave 13 manifest task 068

Run `dotnet run --project Manifest068.Check.csproj -c Release` to validate the
exact task 068 audit mappings, compare its staged candidates with the Wave 12
and Wave 13 project coverage, and exercise source-backed behavior in the five
candidate units. The legacy shop record codec remains an explicit host boundary:
the checks use a test-only codec and do not claim compatibility with Delphi's
compiler-dependent packed records.
