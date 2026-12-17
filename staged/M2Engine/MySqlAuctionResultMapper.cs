using System.Data.Common;
using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Maps the positional result of MySqlAuctionDB's Auction_QueryOneItem statement into the
/// shared auction records. The Delphi unit reads the columns one at a time and obtains the
/// requested ID from its method argument; item loading is a separate M2DataDB operation.
/// </summary>
public static class MySqlAuctionResultMapper
{
    /// <summary>
    /// Maps a row selected by Auction_QueryOneItem, whose column order is
    /// HumanName, AddDateTime, AuctionTime, TimeLeft, StartingPrice, SellingPrice,
    /// CurrencyType, LastBidPrice, LastBidder, TradingStatus, IsItemGive.
    /// The caller owns Query/Fetch and must invoke this only while the reader is positioned
    /// on the first row; this method maps the current row without advancing the reader.
    /// </summary>
    public static TAuctionInfo MapAuctionInfo(
        DbDataReader row,
        int requestedAuctionId,
        Func<object, double> toDelphiDateTime)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(toDelphiDateTime);

        // Keep the same read/assignment order as DoGetAuctionInfo. Date conversion belongs to
        // the host because providers may expose MySQL DATETIME as DateTime, string, or numeric.
        var result = new TAuctionInfo
        {
            AuctionID = requestedAuctionId,
            HumanName = Text(row, 0),
            AddDateTime = DateTimeValue(row, 1, toDelphiDateTime),
            AuctionTime = Int(row, 2),
            TimeLeft = Int(row, 3),
            StartingPrice = Unsigned32(row, 4),
            SellingPrice = Unsigned32(row, 5),
            CurrencyType = Int(row, 6),
            LastBidPrice = Int(row, 7),
            LastBidder = Text(row, 8),
            TradingStatus = Int(row, 9),
            IsItemGive = Boolean(row, 10)
        };
        return result;
    }

    /// <summary>
    /// Maps a row selected by Auction_QueryOneItem into TAuctionRecord, then loads its item
    /// payload with ItemType=AUCTION_ITEM_TYPE and ItemIndex=0 exactly as the Delphi caller.
    /// The result's IsAttention field is explicitly false, matching DoGetAuctionRecord.
    /// As with MapAuctionInfo, the caller must have successfully advanced to the first row.
    /// </summary>
    public static TAuctionRecord MapAuctionRecord(
        DbDataReader row,
        int requestedAuctionId,
        Func<object, double> toDelphiDateTime,
        Func<int, TUserItem> loadAuctionItem)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(toDelphiDateTime);
        ArgumentNullException.ThrowIfNull(loadAuctionItem);

        var result = new TAuctionRecord
        {
            AuctionID = requestedAuctionId,
            HumanName = Text(row, 0),
            AddDateTime = DateTimeValue(row, 1, toDelphiDateTime),
            AuctionTime = Int(row, 2),
            TimeLeft = Int(row, 3),
            StartingPrice = Unsigned32(row, 4),
            SellingPrice = Unsigned32(row, 5),
            CurrencyType = Int(row, 6),
            LastBidPrice = Int(row, 7),
            LastBidder = Text(row, 8),
            TradingStatus = Int(row, 9),
            IsItemGive = Boolean(row, 10),
            IsAttention = false
        };

        result.ActionItem = loadAuctionItem(requestedAuctionId);
        return result;
    }

    private static int Int(DbDataReader row, int ordinal)
    {
        if (row.IsDBNull(ordinal)) return 0;

        object value = row.GetValue(ordinal);
        // Delphi's OrderGetColumnValueInt dereferences the low 32 bits of the bound
        // buffer. Convert.ToInt64 throws for unsigned 64-bit values above Int64.MaxValue,
        // while the source PInteger/bt_UInt64 path retains the low 32-bit bit pattern.
        return value is ulong unsigned64
            ? unchecked((int)unsigned64)
            : unchecked((int)Convert.ToInt64(value, CultureInfo.InvariantCulture));
    }

    private static uint Unsigned32(DbDataReader row, int ordinal) =>
        unchecked((uint)Int(row, ordinal));

    // IsItemGive is an INTEGER column bound as bt_Int, but Delphi's GetColumnValueBool
    // dereferences PBoolean (one byte). Therefore only the least-significant byte is tested.
    private static bool Boolean(DbDataReader row, int ordinal) => unchecked((byte)Int(row, ordinal)) != 0;

    private static string Text(DbDataReader row, int ordinal) =>
        row.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToString(row.GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty;

    private static double DateTimeValue(DbDataReader row, int ordinal, Func<object, double> converter) =>
        row.IsDBNull(ordinal) ? 0d : converter(row.GetValue(ordinal));
}
