using System.Data;
using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;

internal static class Program
{
    private static readonly string[] ExpectedQueryColumns =
    [
        "HumanName, ",
        "AddDateTime, ",
        "AuctionTime, ",
        "as TimeLeft, ",
        "StartingPrice, ",
        "SellingPrice, ",
        "CurrencyType, ",
        "LastBidPrice, ",
        "LastBidder, ",
        "TradingStatus, ",
        "IsItemGive "
    ];

    private static void Main()
    {
        CheckDelphiAnchors();
        CheckMappingsAndDBNulls();
        CheckIntegerAndUnsignedNarrowing();
        CheckBooleanLowByte();
        CheckOrdinalNamesExtraAndMissingColumns();
        CheckNoRowAndMultipleRows();
        CheckDatesStringsAndFailures();

        Console.WriteLine("Wave 39 / 026 MySqlAuctionResultMapper parity checks passed.");
    }

    private static void CheckDelphiAnchors()
    {
        string auction = Normalize(ReadOutputFile("MySqlAuctionDB.pas"));
        string wrapper = Normalize(ReadOutputFile("MySqlDataBase.pas"));
        string records = Normalize(ReadOutputFile("M2DataCommon.pas"));
        string schema = Normalize(ReadOutputFile("MySqlCreateTableSql.pas"));
        string compilerOptions = Normalize(ReadOutputFile("M2Server.cfg"));

        int queryStart = auction.IndexOf("FStatementQueryOneItem.Sql :=", StringComparison.Ordinal);
        Check(queryStart >= 0, "Auction_QueryOneItem is initialized in MySqlAuctionDB.pas");
        int queryEnd = auction.IndexOf("'from AuctionData '", queryStart, StringComparison.Ordinal);
        Check(queryEnd > queryStart, "Auction_QueryOneItem selects from AuctionData");
        string queryProjection = auction[queryStart..queryEnd];
        CheckSequence(queryProjection, ExpectedQueryColumns);
        Check(!queryProjection.Contains("AuctionID", StringComparison.Ordinal),
            "Auction_QueryOneItem does not select AuctionID; the requested id supplies AuctionID");

        string infoMethod = Slice(auction,
            "function TMySqlAuctionDB.DoGetAuctionInfo",
            "finally FStatementQueryOneItem.Reset;");
        Check(Count(infoMethod, "FStatementQueryOneItem.Fetch") == 1 &&
              !infoMethod.Contains("while ", StringComparison.Ordinal),
            "DoGetAuctionInfo fetches once and never loops over additional rows");
        CheckSequence(infoMethod,
        [
            "if FStatementQueryOneItem.Query and FStatementQueryOneItem.Fetch then begin",
            "AuctionInfo.AuctionID := Index;",
            "AuctionInfo.HumanName := FStatementQueryOneItem.OrderGetColumnValueText;",
            "AuctionInfo.AddDateTime := FStatementQueryOneItem.OrderGetColumnValueDateTime;",
            "AuctionInfo.AuctionTime := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionInfo.TimeLeft := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionInfo.StartingPrice := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionInfo.SellingPrice := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionInfo.CurrencyType := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionInfo.LastBidPrice := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionInfo.LastBidder := FStatementQueryOneItem.OrderGetColumnValueText;",
            "AuctionInfo.TradingStatus := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionInfo.IsItemGive := FStatementQueryOneItem.OrderGetColumnValueBool;",
            "Result := True;"
        ]);

        string recordMethod = Slice(auction,
            "function TMySqlAuctionDB.DoGetAuctionRecord",
            "finally FStatementQueryOneItem.Reset;");
        Check(Count(recordMethod, "FStatementQueryOneItem.Fetch") == 1 &&
              !recordMethod.Contains("while ", StringComparison.Ordinal),
            "DoGetAuctionRecord fetches once and never loops over additional rows");
        CheckSequence(recordMethod,
        [
            "if FStatementQueryOneItem.Query and FStatementQueryOneItem.Fetch then begin",
            "AuctionRecord.AuctionID := Index;",
            "AuctionRecord.HumanName := FStatementQueryOneItem.OrderGetColumnValueText;",
            "AuctionRecord.AddDateTime := FStatementQueryOneItem.OrderGetColumnValueDateTime;",
            "AuctionRecord.AuctionTime := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionRecord.TimeLeft := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionRecord.StartingPrice := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionRecord.SellingPrice := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionRecord.CurrencyType := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionRecord.LastBidPrice := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionRecord.LastBidder := FStatementQueryOneItem.OrderGetColumnValueText;",
            "AuctionRecord.TradingStatus := FStatementQueryOneItem.OrderGetColumnValueInt;",
            "AuctionRecord.IsItemGive := FStatementQueryOneItem.OrderGetColumnValueBool;",
            "AuctionRecord.IsAttention := False;",
            "Owner.LoadItemFromDB(@AuctionRecord.ActionItem, AuctionRecord.AuctionID, AUCTION_ITEM_TYPE, 0);",
            "Result := True;"
        ]);

        Check(Count(records, "AddDateTime: TDateTime;") >= 2 &&
              Count(records, "StartingPrice: LongWord;") >= 2 &&
              Count(records, "SellingPrice: LongWord;") >= 2 &&
              Count(records, "IsItemGive: Boolean;") >= 2,
            "TAuctionInfo and TAuctionRecord use TDateTime, LongWord prices, and Boolean flags");

        Check(schema.Contains("CREATE TABLE `AuctionData` (", StringComparison.Ordinal) &&
              schema.Contains("`HumanName` VARCHAR(14) NOT NULL,", StringComparison.Ordinal) &&
              schema.Contains("`AddDateTime` datetime(0) NULL DEFAULT CURRENT_TIMESTAMP,", StringComparison.Ordinal) &&
              schema.Contains("`AuctionTime` INTEGER DEFAULT 0,", StringComparison.Ordinal) &&
              schema.Contains("`StartingPrice` INTEGER DEFAULT 0,", StringComparison.Ordinal) &&
              schema.Contains("`SellingPrice` INTEGER DEFAULT 0,", StringComparison.Ordinal) &&
              schema.Contains("`CurrencyType` INTEGER,", StringComparison.Ordinal) &&
              schema.Contains("`LastBidder` VARCHAR(14),", StringComparison.Ordinal) &&
              schema.Contains("`LastBidPrice` INTEGER,", StringComparison.Ordinal) &&
              schema.Contains("`TradingStatus` INTEGER NOT NULL DEFAULT 0,", StringComparison.Ordinal) &&
              schema.Contains("`IsItemGive` INTEGER NOT NULL DEFAULT 0,", StringComparison.Ordinal),
            "AuctionData schema anchors fixed column types and nullability");

        string bindFieldInt = Slice(wrapper,
            "function TMySqlStatement.BindFieldInt",
            "function TMySqlStatement.BindFieldUInt");
        Check(bindFieldInt.Contains("BufType^ := MYSQL_TYPE_LONG;", StringComparison.Ordinal) &&
              bindFieldInt.Contains("BindValue.BufType := bt_Int;", StringComparison.Ordinal),
            "signed INTEGER fields bind as bt_Int into a four-byte MYSQL_TYPE_LONG buffer");

        string getBool = Slice(wrapper,
            "function TMySqlStatement.GetColumnValueBool",
            "function TMySqlStatement.GetColumnValueDateTime");
        Check(getBool.Contains("Result := PBoolean(BindValue.Buf)^;", StringComparison.Ordinal),
            "Delphi GetColumnValueBool dereferences a one-byte Boolean over the bound buffer");

        string getInt = Slice(wrapper,
            "function TMySqlStatement.GetColumnValueInt",
            "function TMySqlStatement.GetColumnValueUInt");
        Check(getInt.Contains("Result := PInteger(BindValue.Buf)^;", StringComparison.Ordinal),
            "Delphi GetColumnValueInt reads the low 32 bits of the bound buffer");

        string getDate = Slice(wrapper,
            "function TMySqlStatement.GetColumnValueDateTime",
            "function TMySqlStatement.GetColumnValueDouble");
        Check(getDate.Contains("EncodeDate(Time0506.year, Time0506.month, Time0506.day)", StringComparison.Ordinal) &&
              getDate.Contains("EncodeTime(Time0506.hour, Time0506.minute, Time0506.second, 0)", StringComparison.Ordinal),
            "Delphi dates map MySQL datetime components to TDateTime with zero milliseconds");

        string getText = Slice(wrapper,
            "function TMySqlStatement.GetColumnValueText",
            "function TMySqlStatement.OrderGetColumnValueBool");
        Check(getText.Contains("Result := '';", StringComparison.Ordinal) &&
              getText.Contains("not FFieldNullValues[Index]", StringComparison.Ordinal) &&
              getText.Contains("FFieldLength[Index] > 0", StringComparison.Ordinal) &&
              getText.Contains("Result := Utf8Decode(S)", StringComparison.Ordinal) &&
              getText.Contains("Result := S;", StringComparison.Ordinal),
            "Delphi text accessors default null/empty fields to an empty string and decode via connection encoding");

        Check(compilerOptions.Contains("-$R-", StringComparison.Ordinal) &&
              compilerOptions.Contains("-$Q-", StringComparison.Ordinal) &&
              compilerOptions.Contains("-$Z1", StringComparison.Ordinal),
            "M2Server disables range/overflow checks and uses one-byte minimum enum storage");
    }

    private static void CheckMappingsAndDBNulls()
    {
        DateTime when = new(2024, 2, 3, 4, 5, 6, DateTimeKind.Unspecified);
        string human = "\u62cd\u5356\0A\U0001F600e\u0301";
        DataTable table = CreateStandardTable();
        table.Rows.Add(
            human,
            when,
            24,
            4294967297L,
            -1,
            unchecked((int)3500000000u),
            2,
            -7,
            "Bidder",
            2,
            1);

        using (DataTableReader reader = table.CreateDataReader())
        {
            Check(reader.Read(), "mapping fixture has a first row");
            int dateCalls = 0;
            object? receivedDate = null;
            TAuctionInfo info = MySqlAuctionResultMapper.MapAuctionInfo(reader, 1234, value =>
            {
                dateCalls++;
                receivedDate = value;
                return ((DateTime)value).ToOADate();
            });

            Check(info.AuctionID == 1234, "info uses the requested auction id rather than a result column");
            Check(string.Equals(info.HumanName, human, StringComparison.Ordinal),
                "HumanName preserves CJK, embedded NUL, emoji, and combining sequences byte-for-byte in UTF-16");
            Check(info.LastBidder == "Bidder", "LastBidder maps from ordinal 8");
            Check(dateCalls == 1 && receivedDate is DateTime received && received == when,
                "the date converter receives the provider's AddDateTime once");
            Check(info.AddDateTime == when.ToOADate(), "AddDateTime maps to Delphi TDateTime day units");
            Check(info.AuctionTime == 24 && info.TimeLeft == 1,
                "AuctionTime maps directly and 64-bit TimeLeft keeps its low 32 bits");
            Check(info.StartingPrice == uint.MaxValue && info.SellingPrice == 3500000000u,
                "signed/negative price patterns become Delphi LongWord bit patterns");
            Check(info.CurrencyType == 2 && info.LastBidPrice == -7 &&
                  info.TradingStatus == 2 && info.IsItemGive,
                "remaining fields map in Delphi query order");
        }

        using (DataTableReader reader = table.CreateDataReader())
        {
            Check(reader.Read(), "record mapping fixture has a first row");
            int loadCalls = 0;
            int loadedId = -1;
            TAuctionRecord record = MySqlAuctionResultMapper.MapAuctionRecord(
                reader,
                4321,
                value => ((DateTime)value).ToOADate(),
                id =>
                {
                    loadCalls++;
                    loadedId = id;
                    return new TUserItem { MakeIndex = 77, wIndex = 88 };
                });

            Check(record.AuctionID == 4321 && record.HumanName == human &&
                  record.AddDateTime == when.ToOADate() && record.TimeLeft == 1 &&
                  record.StartingPrice == uint.MaxValue && record.SellingPrice == 3500000000u &&
                  record.CurrencyType == 2 && record.LastBidPrice == -7 &&
                  record.LastBidder == "Bidder" && record.TradingStatus == 2 && record.IsItemGive,
                "TAuctionRecord maps the same eleven ordinals as TAuctionInfo");
            Check(!record.IsAttention, "DoGetAuctionRecord always initializes IsAttention to False");
            Check(loadCalls == 1 && loadedId == 4321 && record.ActionItem.MakeIndex == 77 &&
                  record.ActionItem.wIndex == 88,
                "item loading runs once with the requested id after metadata is mapped");
        }

        DataTable nullTable = CreateStandardTable();
        nullTable.Rows.Add(
            DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value,
            DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value);

        using (DataTableReader reader = nullTable.CreateDataReader())
        {
            Check(reader.Read(), "all-null fixture still has a selected row");
            int dateCalls = 0;
            TAuctionInfo info = MySqlAuctionResultMapper.MapAuctionInfo(reader, 9, _ =>
            {
                dateCalls++;
                return -1;
            });
            Check(info.AuctionID == 9 && info.HumanName == "" && info.LastBidder == "" &&
                  info.AddDateTime == 0d && info.AuctionTime == 0 && info.TimeLeft == 0 &&
                  info.StartingPrice == 0 && info.SellingPrice == 0 && info.CurrencyType == 0 &&
                  info.LastBidPrice == 0 && info.TradingStatus == 0 && !info.IsItemGive,
                "SQL NULL maps to Delphi accessor defaults: zero, False, and empty string");
            Check(dateCalls == 0, "NULL AddDateTime never invokes the hosted date converter");
        }

        using (DataTableReader reader = nullTable.CreateDataReader())
        {
            Check(reader.Read(), "all-null record fixture has a selected row");
            int loadCalls = 0;
            TAuctionRecord record = MySqlAuctionResultMapper.MapAuctionRecord(
                reader,
                10,
                _ => throw new InvalidOperationException("null date must not invoke converter"),
                id =>
                {
                    loadCalls++;
                    Check(id == 10, "item loader receives the requested id");
                    return new TUserItem { MakeIndex = 99 };
                });
            Check(loadCalls == 1 && record.ActionItem.MakeIndex == 99 && !record.IsAttention &&
                  record.AuctionID == 10 && record.HumanName == "" && record.AddDateTime == 0d,
                "a selected row still loads its item after NULL metadata maps to defaults");
        }
    }

    private static void CheckIntegerAndUnsignedNarrowing()
    {
        DataTable table = CreateObjectTable(null);
        AddObjectRow(table, "ulong-low32", 0d, 0x1_0000_0005UL, -2147483649L,
            ulong.MaxValue, 0x80000000L, -1L, uint.MaxValue, "x", 2, 1);
        AddObjectRow(table, "negative-low32", 0d, uint.MaxValue, long.MinValue,
            -1, 4294967295u, short.MinValue, long.MaxValue, "y", 0, 1);
        AddObjectRow(table, "boundary-low32", 0d, long.MaxValue, 4294967296L,
            4294967296L, -4294967295L, int.MinValue, ulong.MaxValue, "z", 0, 1);

        using DataTableReader reader = table.CreateDataReader();

        Check(reader.Read(), "first narrowing row exists");
        TAuctionInfo first = MySqlAuctionResultMapper.MapAuctionInfo(reader, 1, value => (double)value);
        Check(first.AuctionTime == 5 && first.TimeLeft == int.MaxValue,
            "OrderGetColumnValueInt retains the low 32 bits of unsigned/signed 64-bit values");
        Check(first.StartingPrice == uint.MaxValue && first.SellingPrice == 0x80000000u,
            "LongWord prices retain low 32 bits, including ulong values above Int64.MaxValue");
        Check(first.CurrencyType == -1 && first.LastBidPrice == -1,
            "other integer fields retain the same 32-bit bit pattern");

        Check(reader.Read(), "second narrowing row exists");
        TAuctionInfo second = MySqlAuctionResultMapper.MapAuctionInfo(reader, 2, value => (double)value);
        Check(second.AuctionTime == -1 && second.TimeLeft == 0,
            "bit 31 and 64-to-32 truncation match Delphi PInteger reads");
        Check(second.StartingPrice == uint.MaxValue && second.SellingPrice == uint.MaxValue &&
              second.CurrencyType == short.MinValue && second.LastBidPrice == -1,
            "all integral CLR widths narrow without checked conversion");

        Check(reader.Read(), "third narrowing row exists");
        TAuctionInfo third = MySqlAuctionResultMapper.MapAuctionInfo(reader, 3, value => (double)value);
        Check(third.AuctionTime == -1 && third.TimeLeft == 0,
            "Int64.MaxValue and 2^32 narrow to -1 and 0 respectively");
        Check(third.StartingPrice == 0u && third.SellingPrice == 1u &&
              third.CurrencyType == int.MinValue && third.LastBidPrice == -1,
            "negative and extreme 64-bit patterns preserve the low 32-bit LongWord/Integer value");
        Check(!reader.Read(), "narrowing fixture ends after three rows");
    }

    private static void CheckBooleanLowByte()
    {
        (object Value, bool Expected)[] cases =
        [
            (0, false),
            (1, true),
            (2, true),
            (255, true),
            (256, false),
            (257, true),
            (512, false),
            (65536, false),
            (65537, true),
            (0x01000000, false),
            (0x01000001, true),
            (-1, true),
            (-255, true),
            (-256, false),
            (0x1_0000_0100L, false),
            (0x1_0000_0101L, true),
            (0xFFFF_FFFF_FFFF_FF01UL, true),
            (ulong.MaxValue, true)
        ];

        DataTable table = CreateObjectTable(null);
        foreach ((object value, bool _) in cases)
            AddObjectRow(table, "bool", 0d, 0, 0, 0, 0, 0, 0, "b", 0, value);

        using DataTableReader reader = table.CreateDataReader();
        for (int index = 0; index < cases.Length; index++)
        {
            Check(reader.Read(), "boolean fixture row " + index.ToString(CultureInfo.InvariantCulture) + " exists");
            TAuctionInfo info = MySqlAuctionResultMapper.MapAuctionInfo(reader, index, value => (double)value);
            Check(info.IsItemGive == cases[index].Expected,
                $"IsItemGive={FormatObject(cases[index].Value)} must match Delphi PBoolean low-byte nonzero semantics");
        }

        Check(!reader.Read(), "boolean fixture has no trailing row");
    }

    private static void CheckOrdinalNamesExtraAndMissingColumns()
    {
        string[] misleadingNames =
        [
            "IsItemGive",
            "TradingStatus",
            "LastBidder",
            "LastBidPrice",
            "CurrencyType",
            "SellingPrice",
            "StartingPrice",
            "TimeLeft",
            "AuctionTime",
            "AddDateTime",
            "HumanName",
            "IgnoredTail",
            "AuctionID"
        ];

        DataTable table = CreateObjectTable(misleadingNames);
        AddObjectRow(table, "ordinal-zero", 12.5d, 3, 4, 5u, 6u, 7, 8, "ordinal-eight", 9, 1);
        table.Rows[0][11] = "tail-column-ignored";
        table.Rows[0][12] = 999999;

        using (DataTableReader reader = table.CreateDataReader())
        {
            Check(reader.Read(), "ordinal fixture has a row");
            TAuctionInfo info = MySqlAuctionResultMapper.MapAuctionInfo(reader, 777, value => (double)value);
            Check(info.AuctionID == 777 && info.HumanName == "ordinal-zero" &&
                  info.AddDateTime == 12.5d && info.AuctionTime == 3 && info.TimeLeft == 4 &&
                  info.StartingPrice == 5u && info.SellingPrice == 6u && info.CurrencyType == 7 &&
                  info.LastBidPrice == 8 && info.LastBidder == "ordinal-eight" &&
                  info.TradingStatus == 9 && info.IsItemGive,
                "mapping uses ordinals 0..10 and ignores column names, the extra tail, and column-named AuctionID");
        }

        DataTable shortTable = CreateObjectTable(null);
        for (int index = shortTable.Columns.Count - 1; index >= 10; index--)
            shortTable.Columns.RemoveAt(index);
        AddObjectRow(shortTable, "missing-last-column", 0d, 0, 0, 0, 0, 0, 0, "b", 0, 1);

        using (DataTableReader reader = shortTable.CreateDataReader())
        {
            Check(reader.Read(), "short fixture has a row");
            bool threw = false;
            try
            {
                _ = MySqlAuctionResultMapper.MapAuctionInfo(reader, 1, value => (double)value);
            }
            catch (ArgumentOutOfRangeException)
            {
                threw = true;
            }
            Check(threw, "a missing eleventh column fails instead of silently supplying a default");
        }
    }

    private static void CheckNoRowAndMultipleRows()
    {
        DataTable emptyTable = CreateStandardTable();
        using (DataTableReader reader = emptyTable.CreateDataReader())
        {
            Check(!reader.Read(), "Auction_QueryOneItem Fetch/Read returns False when no row exists");
        }

        DataTable table = CreateStandardTable();
        DateTime firstDate = new(2024, 1, 1, 1, 0, 0);
        DateTime secondDate = new(2024, 1, 2, 2, 0, 0);
        DateTime thirdDate = new(2024, 1, 3, 3, 0, 0);
        table.Rows.Add("First", firstDate, 10, 20, 30, 40, 50, 60, "A", 70, 1);
        table.Rows.Add("Second", secondDate, 11, 21, 31, 41, 51, 61, "B", 71, 0);
        table.Rows.Add("Third", thirdDate, 12, 22, 32, 42, 52, 62, "C", 72, 1);

        using (DataTableReader reader = table.CreateDataReader())
        {
            Check(reader.Read(), "multi-row fixture has a first row");
            TAuctionInfo first = MySqlAuctionResultMapper.MapAuctionInfo(
                reader, 1, value => ((DateTime)value).ToOADate());
            Check(first.HumanName == "First" && first.StartingPrice == 30u,
                "one mapping call consumes only the already-selected first row");
            Check(reader.Read(), "mapping does not advance the reader past the first row");
            TAuctionInfo second = MySqlAuctionResultMapper.MapAuctionInfo(
                reader, 2, value => ((DateTime)value).ToOADate());
            Check(second.HumanName == "Second" && second.StartingPrice == 31u,
                "the next mapped row reflects the reader's current row when the caller advances it");
            Check(reader.Read() && reader.GetString(0) == "Third",
                "later rows remain available to the caller");
            Check(!reader.Read(), "mapping never loops through the remaining rows");
        }
    }

    private static void CheckDatesStringsAndFailures()
    {
        const string RawDate = "0000-00-00 00:00:00";
        DataTable rawDateTable = CreateObjectTable(null);
        AddObjectRow(rawDateTable, "  spaced  ", RawDate, 0, 0, 0, 0, 0, 0, "", 0, 0);

        using (DataTableReader reader = rawDateTable.CreateDataReader())
        {
            Check(reader.Read(), "raw date fixture has a row");
            object? received = null;
            TAuctionInfo info = MySqlAuctionResultMapper.MapAuctionInfo(reader, 5, value =>
            {
                received = value;
                return 123.25d;
            });
            Check(received is string raw && raw == RawDate && info.AddDateTime == 123.25d,
                "the hosted converter receives provider-specific raw dates without mapper guessing");
            Check(info.HumanName == "  spaced  " && info.LastBidder == "",
                "text is neither trimmed nor normalized; non-null empty text stays empty");
        }

        DataTable stringTable = CreateStandardTable();
        DateTime stringDate = new(2024, 1, 2, 3, 4, 5);
        stringTable.Rows.Add("", stringDate, 0, 0, 0, 0, 0, 0, "e\u0301", 0, 0);
        stringTable.Rows.Add("\u00e9", stringDate, 0, 0, 0, 0, 0, 0, "\u62cd\u5356", 0, 0);
        using (DataTableReader reader = stringTable.CreateDataReader())
        {
            Check(reader.Read(), "empty-string row exists");
            TAuctionInfo info = MySqlAuctionResultMapper.MapAuctionInfo(
                reader, 1, value => ((DateTime)value).ToOADate());
            Check(info.HumanName == "" && info.LastBidder == "e\u0301",
                "empty strings and combining sequences pass through unchanged");
            Check(info.LastBidder.Length == 2, "combining sequences are not normalized to a precomposed code point");
            Check(reader.Read(), "precomposed-string row exists");
            TAuctionInfo second = MySqlAuctionResultMapper.MapAuctionInfo(
                reader, 2, value => ((DateTime)value).ToOADate());
            Check(second.HumanName == "\u00e9" && second.LastBidder == "\u62cd\u5356",
                "precomposed characters and CJK text pass through unchanged");
        }

        DataTable exceptionTable = CreateStandardTable();
        exceptionTable.Rows.Add("Hero", new DateTime(2024, 1, 2, 3, 4, 5), 1, 2, 3, 4, 5, 6, "Bidder", 7, 1);

        using (DataTableReader reader = exceptionTable.CreateDataReader())
        {
            Check(reader.Read(), "exception fixture has a row");
            bool converterThrew = false;
            try
            {
                _ = MySqlAuctionResultMapper.MapAuctionInfo(reader, 1, _ => throw new FormatException("bad date"));
            }
            catch (FormatException exception) when (exception.Message == "bad date")
            {
                converterThrew = true;
            }
            Check(converterThrew, "date converter failures propagate from the pure mapper");
        }

        using (DataTableReader reader = exceptionTable.CreateDataReader())
        {
            Check(reader.Read(), "record exception fixture has a row");
            bool converterThrew = false;
            bool loaderCalled = false;
            try
            {
                _ = MySqlAuctionResultMapper.MapAuctionRecord(
                    reader,
                    1,
                    _ => throw new FormatException("bad date"),
                    _ =>
                    {
                        loaderCalled = true;
                        return new TUserItem();
                    });
            }
            catch (FormatException exception) when (exception.Message == "bad date")
            {
                converterThrew = true;
            }
            Check(converterThrew && !loaderCalled,
                "record date-conversion failure happens before the item loader is invoked");
        }

        using (DataTableReader reader = exceptionTable.CreateDataReader())
        {
            Check(reader.Read(), "loader exception fixture has a row");
            bool loaderThrew = false;
            try
            {
                _ = MySqlAuctionResultMapper.MapAuctionRecord(
                    reader,
                    1,
                    value => ((DateTime)value).ToOADate(),
                    _ => throw new InvalidOperationException("item load failed"));
            }
            catch (InvalidOperationException exception) when (exception.Message == "item load failed")
            {
                loaderThrew = true;
            }
            Check(loaderThrew, "item loader failures propagate after metadata mapping instead of returning a partial record");
        }
    }

    private static DataTable CreateStandardTable()
    {
        var table = new DataTable();
        table.Columns.Add("HumanName", typeof(string));
        table.Columns.Add("AddDateTime", typeof(DateTime));
        table.Columns.Add("AuctionTime", typeof(int));
        table.Columns.Add("TimeLeft", typeof(long));
        table.Columns.Add("StartingPrice", typeof(int));
        table.Columns.Add("SellingPrice", typeof(int));
        table.Columns.Add("CurrencyType", typeof(int));
        table.Columns.Add("LastBidPrice", typeof(int));
        table.Columns.Add("LastBidder", typeof(string));
        table.Columns.Add("TradingStatus", typeof(int));
        table.Columns.Add("IsItemGive", typeof(int));
        return table;
    }

    private static DataTable CreateObjectTable(string[]? names)
    {
        var table = new DataTable();
        if (names is null)
        {
            for (int index = 0; index < 11; index++)
                table.Columns.Add("C" + index.ToString(CultureInfo.InvariantCulture), typeof(object));
            return table;
        }

        foreach (string name in names)
            table.Columns.Add(name, typeof(object));
        return table;
    }

    private static void AddObjectRow(
        DataTable table,
        object humanName,
        object addDateTime,
        object auctionTime,
        object timeLeft,
        object startingPrice,
        object sellingPrice,
        object currencyType,
        object lastBidPrice,
        object lastBidder,
        object tradingStatus,
        object isItemGive)
    {
        DataRow row = table.NewRow();
        object[] values =
        [
            humanName,
            addDateTime,
            auctionTime,
            timeLeft,
            startingPrice,
            sellingPrice,
            currencyType,
            lastBidPrice,
            lastBidder,
            tradingStatus,
            isItemGive
        ];
        for (int index = 0; index < values.Length && index < table.Columns.Count; index++)
            row[index] = values[index];
        table.Rows.Add(row);
    }

    private static string ReadOutputFile(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    private static string Normalize(string source) =>
        string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Slice(string source, string startMarker, string endMarker)
    {
        int start = source.IndexOf(startMarker, StringComparison.Ordinal);
        Check(start >= 0, "missing Delphi anchor: " + startMarker);
        start += startMarker.Length;
        int end = source.IndexOf(endMarker, start, StringComparison.Ordinal);
        Check(end >= start, "missing end anchor after " + startMarker + ": " + endMarker);
        return source[start..end];
    }

    private static void CheckSequence(string text, IEnumerable<string> expected)
    {
        int cursor = 0;
        foreach (string item in expected)
        {
            int found = text.IndexOf(item, cursor, StringComparison.Ordinal);
            Check(found >= cursor, "missing or out-of-order Delphi anchor: " + item);
            cursor = found + item.Length;
        }
    }

    private static int Count(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }

    private static string FormatObject(object value) =>
        value is IFormattable formattable
            ? formattable.ToString(null, CultureInfo.InvariantCulture) ?? value.GetType().Name
            : value.GetType().Name;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }
}

namespace GameOfGeeM2.CSharp.Common
{
    internal static class NamespaceMarker
    {
    }
}
