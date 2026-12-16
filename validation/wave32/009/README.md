# Wave 32 / 009 — Envir map dimensions

## Sources compared

- `E:/GxxSource/GameOfGeeM2/M2Engine/Envir.pas`
  - `TMap`, `TNewMap`, `TReturnMap`, and `TENMap` are each declared with `1,000,000` entries, lines 60, 78, 97, and 115.
  - `TEnvirnoment.LoadMapData` reads and indexes data using `m_nWidth * m_nHeight`, lines 3773, 3843, 3907, and 3971.
  - `TEIMap` is a separate dynamically sized format with a much larger declared array range, line 139. `TEnvirnoment.LoadEIMapData` sizes its byte buffer with the width-by-height product, lines 4078 and 4080.
- `staged/M2Engine/Envir.cs`
  - `EnvirMapDecoder.ValidateDimensions` previously restricted each axis to 1,000.

## Finding and change

The Delphi source does not establish a one-thousand limit for each dimension. For legacy, NewMap, ReturnInternational, and EnMap2010, it declares fixed map buffers with one million entries. The C# decoder now rejects non-positive dimensions and total cell counts above one million for these formats, calculating the product as `long` before allocation. A 1001×2 map fits and the source loader traverses it using the width-by-height product.

EI maps use a separate `TEIMap` declaration and dynamically sized buffers. Their valid file length is determined by the EI header and payload sizes. The C# decoder therefore does not apply the fixed-map one-million-cell limit to EI data. It checks the computed file length against the signed integer-offset boundary used by the Delphi path before allocation.

The focused validator covers successful decoding and final-cell access for a 1001×2 legacy map, rejection of a 1001×1000 legacy map, and successful decoding of a 1001×1000 EI map. No other map format behavior was changed.

## Release check

```powershell
dotnet run --project validation/port_052/Envir.Check.csproj --configuration Release -p:NuGetAudit=false
```

Result: passed on the current Windows host. The project explicitly lists its compile inputs so generated files under its nested `obj` directory do not get included as source.
