# Manifest 016 checks

Manifest task 016 maps exactly these Wave11 sources to staged candidates:

| Pascal source | Staged C# candidate |
| --- | --- |
| `Client-HGE/Login.pas` | `staged/Client-HGE/Login.cs` |
| `Client-HGE/magiceff.pas` | `staged/Client-HGE/MagicEff.cs` |
| `Client-HGE/MagicImageOffset.pas` | `staged/Client-HGE/MagicImageOffset.cs` |
| `Client-HGE/MapUnit.pas` | `staged/Client-HGE/MapUnit.cs` |
| `Client-HGE/Mpeg.pas` | `staged/Client-HGE/Mpeg.cs` |

The project compiles all five candidates (directly or through the client-core/foundation references) with nullable analysis and warnings treated as errors. Runtime checks cover source-backed launcher defaults, packed map record/header boundaries, special magic IDs 81/82/83, and DirectShow call order, child-window setup, return value, and stop/close lifecycle.

The source comparison found one directly supported behavior difference in `magiceff.pas`: ID 83 adjusts `sx`/`sy` once in the constructor's shared `bt80 = 1` section after its case branch. `MagicEff.cs` also adjusted the same coordinates inside the ID 83 case, applying the shift twice. That redundant branch adjustment was removed; the test pins the resulting single shift. IDs 81 and 82 are included to ensure their distinct source behavior remains intact.

Wave12 and other Wave13 manifests do not assign or directly validate these five units. Existing focused validators cover additional behavior for Login, MagicEff, MagicImageOffset, MapUnit, and Mpeg. Run the manifest validator from the repository root:

```powershell
dotnet run --project .\GameOfGeeM2\CSharpPort\validation\wave13\manifest_016\Manifest016.Check.csproj --configuration Release -p:TreatWarningsAsErrors=true
```
