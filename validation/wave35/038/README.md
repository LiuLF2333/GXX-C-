# Wave 35 / 038 — ActionSpeedConfig parity

Compared `M2Engine/Forms/ActionSpeedConfig.pas` and `ActionSpeedConfig.dfm` with the staged WinForms controller and form. The implemented C# slice matches the Delphi defaults from `M2Share.pas`, the 10–2000 spin bounds, default restoration values, checkbox dependency sequence, modified-state prompts, and `Setup` persistence key order. The DFM frame and control placement are covered by the existing `port_077` focused program, which is reused here with explicit compile items.

No production change was warranted. The staged form remains a managed UI adapter. It does not claim to replace the Delphi `M2Share` host or its real INI object.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave35/038/ActionSpeedConfig.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/port_077/ActionSpeedConfig.Check.csproj -c Release -p:NuGetAudit=false
dotnet run --project validation/wave6/001/ActionSpeedDefaultsPolicy.Check.csproj -c Release -p:NuGetAudit=false
```
