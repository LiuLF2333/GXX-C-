# Common Grobal2 Release contract check

This targeted check compares explicit integer constants shared by
`Common/Grobal2.pas` and `CSharpPort/staged/Common/Grobal2.cs`, after removing
Pascal comments so inactive historical values do not count. It also anchors the
bag extent expression, merchant alias, login marker, and active protocol IDs to
the Common source directly; the neighboring wave manifest's `Grobal2.pas`
entry describes the separate GameCenter unit.

Run from the workspace root:

```powershell
dotnet run --project GameOfGeeM2\CSharpPort\validation\wave14\common_grobal2\CommonGrobal2.Check.csproj --configuration Release
```

The project compiles the staged candidate with nullable analysis enabled and
`TreatWarningsAsErrors=true`.
