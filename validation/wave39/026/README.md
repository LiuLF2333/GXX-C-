# Wave 39 / 026 - MySqlAuctionResultMapper parity audit

Audited `staged/M2Engine/MySqlAuctionResultMapper.cs` against:

- `M2Engine/MySqlAuctionDB.pas` (`Auction_QueryOneItem`, `DoGetAuctionInfo`, `DoGetAuctionRecord`)
- `M2Engine/M2DataCommon.pas` (`TAuctionInfo`, `TAuctionRecord`, `AUCTION_ITEM_TYPE`)
- `Common/MySqlCreateTableSql.pas` (`AuctionData` column types and nullability)
- `Component/MySqlWrap/MySqlDataBase.pas` (prepared-statement binding and all column accessors)
- `M2Engine/M2Server.cfg` (`-$R-`, `-$Q-`, `-$Z1`)

## Proven deviations fixed

1. **Boolean conversion read all 32 bits instead of Delphi's low byte.**
   `AuctionData.IsItemGive` is a signed `INTEGER` column. `BindAllResultFields`
   binds it through `BindFieldInt` as `bt_Int` into a four-byte
   `MYSQL_TYPE_LONG` buffer, but `TMySqlStatement.GetColumnValueBool` returns
   `PBoolean(BindValue.Buf)^`. In the Win32 Delphi build a `Boolean` is one
   byte, so only the least-significant byte of the bound integer participates:
   `256`, `512`, `65536`, and `-256` are false, while `1`, `257`, `-1`, and
   `0xFFFFFFFF` are true. The port's previous `Int(...) != 0` returned true for
   all nonzero 32-bit values. The mapper now tests the low byte. Normal
   application writes use only 0 or 1, so this changes only unexpected or
   externally modified database values.

2. **Unsigned 64-bit values above `Int64.MaxValue` overflowed before 32-bit narrowing.**
   `OrderGetColumnValueInt` reads `PInteger(BindValue.Buf)^`, i.e. the low 32
   bits of an `Int64`/unsigned 64-bit binding. `LongWord` prices preserve that
   bit pattern because the server is built with range checking and overflow
   checking disabled (`-$R-`, `-$Q-`). The mapper already used unchecked
   64-to-32 and `int`-to-`uint` casts, but `Convert.ToInt64` threw for CLR
   `ulong` values above `long.MaxValue`. Those values now narrow directly to
   their low 32-bit pattern before the existing unsigned conversion.

## Audited semantics retained

- **Column order and names:** Delphi selects 11 expressions in a fixed order
  (`HumanName`, `AddDateTime`, `AuctionTime`, `TimeLeft`, `StartingPrice`,
  `SellingPrice`, `CurrencyType`, `LastBidPrice`, `LastBidder`,
  `TradingStatus`, `IsItemGive`) and reads them only through the incrementing
  `OrderGetColumnValue*` accessors. Column names are never inspected, extra
  columns are ignored, and `AuctionID` comes from the requested index rather
  than the result set. The port keeps ordinal access and does not add
  name-based validation that would diverge from Delphi.
- **NULL values:** Delphi checks the bound `is_null` flag before every
  accessor. SQL NULL therefore produces `0`, `False`, `0.0`/zero `TDateTime`,
  or `""` without invoking any conversion. The mapper preserves those defaults;
  notably a NULL `AddDateTime` never calls the hosted date converter.
- **Integer and money narrowing:** all integer fields read the low 32 bits of
  the bound value. `StartingPrice` and `SellingPrice` are `LongWord` fields,
  so signed negative 32-bit values are reinterpreted rather than clamped.
  Tests cover 64-to-32 truncation, high discarded bits, signed bit 31,
  `uint.MaxValue`, and `ulong.MaxValue`.
- **No row and multiple rows:** `DoGetAuctionInfo` and `DoGetAuctionRecord`
  execute `if Query and Fetch then`, map the first fetched row once, set
  `Result := True`, and reset the statement. With no row the `Fetch` is false
  and the caller returns `False` without touching the output. If a query
  returns several rows, only the first row is read. This mapper retains the
  current-row contract: the host must call `Read()` once and invoke the mapper
  only on success; the mapper maps only the current row, never calls `Read()`,
  never loops, and never advances the reader. The host must stop after the
  first row when reproducing `DoGetAuction*`.
- **Time:** `AddDateTime` is nullable `datetime(0)`. Delphi converts MySQL
  datetime components to `TDateTime` using `EncodeDate` plus `EncodeTime` with
  zero milliseconds. ADO.NET providers expose dates differently (for example
  `DateTime`, provider-specific date values, or strings), so the mapper passes
  the raw non-NULL provider value to the injected converter. A converter using
  `DateTime.ToOADate()` matches the Delphi day epoch for ordinary values;
  zero/invalid-date policy stays with the converter, as with other registry
  ports in this repository.
- **Text and encoding:** SQL NULL and an empty non-NULL value both become
  `""`. Delphi does not trim, normalize, or locally re-encode inside
  `GetColumnValueText`: with `ecANSI` it returns the fetched bytes directly,
  and with `ecUTF8` it calls `Utf8Decode` and assigns the result back to the
  Delphi 7 `AnsiString` result. The ADO.NET provider owns character-set
  decoding before this mapper sees a `string`; the mapper deliberately passes
  the resulting .NET string through without re-encoding, so CJK, emoji,
  combining sequences, embedded NULs, and spaces remain exact. A host that
  needs the legacy ANSI/ACP lossy round-trip must perform it at the encoding
  adapter boundary.
- **Record side effects:** `TAuctionRecord.IsAttention` is always set to
  `False`. Item loading occurs only after all metadata fields have been mapped,
  once, with `requestedAuctionId` (the host callback supplies
  `AUCTION_ITEM_TYPE=5`, `ItemIndex=0`).

## Validation coverage

The standalone Release validator checks:

- Delphi source anchors for query order, single `Fetch`, field accessor order,
  record loading, schema types, `PBoolean`/`PInteger` dereferences,
  `EncodeDate`/`EncodeTime`, text null/empty/encoding paths, and compiler
  options.
- Normal info and record mapping, requested-id ownership, DBNull defaults,
  converter invocation, `IsAttention=false`, and one item-loader call.
- Signed/unsigned 32-bit narrowing, negative prices as `LongWord`, `ulong`
  values above `Int64.MaxValue`, `IsItemGive` low-byte cases such as 256/257
  and -256/-255.
- Misleading and reordered column names, extra trailing columns, a column named
  `AuctionID`, and a missing eleventh column.
- Empty result `Read() == false`, multiple rows without reader advancement or
  looping, raw provider dates/zero-date delegation, Unicode/NUL/combining
  string preservation, and exception propagation ordering.

Run from `CSharpPort`:

```powershell
dotnet run --project validation/wave39/026/MySqlAuctionResultMapperParity.Check.csproj -c Release -p:NuGetAudit=false -p:TreatWarningsAsErrors=true
```

## Remaining boundaries

- Result-set lifetime and row selection remain the host's responsibility. The
  pure mapping API returns a record and cannot reproduce Delphi's `Boolean`
  failure result or preserve an untouched caller output variable when no row
  exists. The host must gate on a successful single `Read()` and stop after
  the first row.
- Provider-specific date types, zero dates, and fractional-second truncation
  are delegated to the injected date converter. The source schema uses
  `datetime(0)`.
- Connection character-set decoding and Windows ANSI code-page behavior are
  upstream provider/adapter concerns. Raw binary columns are rejected by the
  Delphi binding layer (`BindAllResultFields`) and are outside this query's
  contract.
- Delphi wraps the public calls in `try/except`, logs, and returns `False`;
  the pure mapper propagates converter/loader exceptions after the same
  operation order, allowing the host adapter to implement that policy without
  returning a partially populated value as success.
