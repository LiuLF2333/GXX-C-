# Wave 35 / 018 — ItemDropLog coordinate hex boundaries

Compared `TFrmItemDropLog.LoadLog` in `M2Engine/Forms/uFrmItemDropLog.pas` with the C# `ItemDropLogParser` slice. The source parses the two coordinate tokens with `StrToIntDef(..., 0)`. The managed parser already accepted decimal, `$`-prefixed values, a leading sign, and Delphi's ASCII trim characters.

The hex path previously interpreted the digits as an unsigned 32-bit number and rejected values outside the signed `Int32` range. Delphi Win32 `StrToIntDef` instead preserves the 32-bit bit pattern, including `$80000000` as `Int32.MinValue` and `$FFFFFFFF` as `-1`. A leading minus then negates that 32-bit value with wraparound, so `-$80000000` remains `Int32.MinValue` and `-$FFFFFFFF` becomes `1`. The C# implementation now uses explicit unchecked 32-bit sign application.

The focused Release test anchors the coordinate fields to the Delphi source and covers positive, negative, and overflow-bit-pattern values plus the over-width default. It calls only the pure parser and reads the checked-in Pascal source. It does not open log or game data files.

Run from `CSharpPort` with:

```powershell
dotnet run --project validation/wave35/018/ItemDropLogHexBoundary.Check.csproj -c Release -p:NuGetAudit=false
```

This review covers coordinate conversion in the existing managed slice. The rest of the M2Engine unit and application integration remain outside the scope of this check.
