# Wave 14 UnitExpCalc checks

The tax fixtures in `Program.cs` are independent values derived from the 3500
starting threshold, the marginal-rate bracket cut points, and the inverse
branches in `Common/UnitExpCalc.pas`. The test invokes the staged C# public
methods and expression wrappers; it does not run or compile Pascal code.

`stddev(...)` has a surprising legacy behavior. Pascal's `CalcExp` initializes
its local result to zero before calling `My_stdDev`, and that routine computes
the deviation but never assigns its `out ARes` parameter. As a result, the
expression returns zero; the staged port now keeps that observed behavior.

Run with:

```powershell
dotnet run -c Release --project CSharpPort/validation/wave14/common_unitexpcalc/CommonUnitExpCalc.Check.csproj
```
