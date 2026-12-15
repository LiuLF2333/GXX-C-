# Wave 11 manifest task 064

Run `dotnet run --project CSharpPort/validation/wave13/manifest_064/Manifest064.Check.csproj -c Release` from the workspace root. The Release validator treats warnings as errors, checks the exact five source-to-candidate assignments from `audit-assignments.json`, compiles all five staged candidates, and exercises their ABI, encoding, helper, manager-lifecycle, and painter contracts.

Earlier focused validation already exists for PowerBase64 (`port_045`), PluginInterface layout (`port_048`), PluginImplement helpers (`port_049`), and the search highlighter (`wave3_001`). The checked wave12 tree had no PluginManager-specific validator; this batch adds a focused embedded-plugin hook and cleanup check for that candidate.
