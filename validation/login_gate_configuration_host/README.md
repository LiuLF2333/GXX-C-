`LoginGate.ConfigurationHost.Check.csproj` is a warnings-as-errors Release validator for the concrete LoginGate configuration/IP-filter composition seam. It audits why the staged application cannot yet provide a complete `ILoginGateHost`, then exercises live settings, persistent exact/range block-list updates, and dialog routing through injected storage and presenters.

Run it from the repository root:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\login_gate_configuration_host\LoginGate.ConfigurationHost.Check.csproj -c Release
```
