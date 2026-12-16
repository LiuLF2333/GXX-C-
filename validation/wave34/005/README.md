# Wave 34 / 005 — StringListHelper encoding and stream parity

Compared `M2Engine/StringListHelper.pas` with `staged/M2Engine/StringListHelper.cs` and read the `Common/EncodingHelper.pas` routine that supplies the Delphi encoding-detection behavior. The shared `Common` source is linked read-only for source anchors. No Common or third-party implementation was changed.

The focused check anchors the Delphi load sequence to source, then verifies the C# slice with explicit encodings and in-memory or temporary-file inputs. Coverage includes the declared stream remainder, one read call, BOM-less multibyte UTF-8 detection, ASCII default selection, malformed UTF-8 fallback, UTF-16LE BOM handling, line delimiter splitting, starting at the stream's current position, and `LoadFromFile`.

This is a parity check for the behavior implemented in the helper. It does not imply that every `TStringList` feature or every production caller has been integrated into the C# runtime.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave34/005/StringListHelper.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/stringlisthelper/StringListHelperCheck.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave6/081/StringListLoadUpdatePolicy.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave13/manifest_066/Manifest066.Check.csproj -c Release -p:NuGetAudit=false
```
