# Wave14 Common/SqliteCreateTableSql validation

Run the strict Release check from `GameOfGeeM2/CSharpPort`:

```powershell
dotnet run --project validation/wave14/common_sqlite_schema/SqliteCreateTableSql.Check.csproj -c Release
```

The check evaluates the active Delphi string constants, including `sLineBreak` and referenced constants, then compares their exact values with the compiled staged C# constants. This makes SQL ordering, identifier quoting, nullability, defaults, and index statements part of the parity check. Warnings are treated as errors.
