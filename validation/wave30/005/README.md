# Wave 30 task 005 validation

This isolated validator checks `ClFunc.GetNextDirection` against the Delphi
implementation's direct coordinate comparisons, including full `Int32` boundary
values where subtracting coordinates would overflow. Delphi overflow checking is
off by default (`{$Q-}`), so `Abs(Int32.MinValue)` retains the wrapped negative
value. The C# implementation models that behavior because `Math.Abs` throws for
`Int32.MinValue`. See [Embarcadero's overflow-checking documentation](https://docwiki.embarcadero.com/RADStudio/Alexandria/en/Overflow_checking_%28Delphi%29).

Run from `GameOfGeeM2/CSharpPort` with:

```powershell
dotnet run --project validation/wave30/005/ClFuncDirectionParity.csproj --configuration Release -p:NuGetAudit=false
```

The audit flag avoids a restore-time warning in offline environments. This
validator has no external package references.
