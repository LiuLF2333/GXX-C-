// Staged ADO.NET behavior slice from M2Engine/MySqlAuctionDB.pas.
// This file keeps the query-planning helpers independently compilable and adds
// parameterized mutation, mapping, transaction, and settlement adapters.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Numerics;

namespace GameOfGeeM2.CSharp.M2Engine;

public sealed record MySqlAuctionSearch(
    string ItemName,
    TItemGroup ItemGroup,
    int ItemColors,
    IReadOnlyList<byte> AuctionColors,
    int MoneyType,
    uint MinPrice,
    uint MaxPrice,
    int SortField = 0,
    bool SortAscending = false,
    int TopmostAuctionId = 0,
    int Page = 1,
    int PageSize = 7,
    string? AttentionHumanName = null);

public sealed record MySqlAuctionParameter(string Name, object Value, DbType Type);

public sealed class MySqlAuctionQueryPlan
{
    public MySqlAuctionQueryPlan(string commandText, IReadOnlyList<MySqlAuctionParameter> parameters,
        int pageSize = MySqlAuctionDB.AuctionPageCount)
    {
        if (pageSize <= 0) throw new ArgumentOutOfRangeException(nameof(pageSize));
        CommandText = commandText;
        Parameters = parameters;
        PageSize = pageSize;
    }

    public string CommandText { get; }
    public IReadOnlyList<MySqlAuctionParameter> Parameters { get; }
    public int PageSize { get; }

    public DbCommand CreateCommand(DbConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        DbCommand command = connection.CreateCommand();
        command.CommandText = CommandText;
        MySqlAuctionDB.BindParameters(command, Parameters);
        return command;
    }

    public DbCommand CreateCommand(DbConnection connection, DbTransaction? transaction)
    {
        DbCommand command = CreateCommand(connection);
        command.Transaction = transaction;
        return command;
    }
}

public sealed class MySqlAuctionCommandPlan
{
    public MySqlAuctionCommandPlan(string commandText, IReadOnlyList<MySqlAuctionParameter> parameters)
    {
        ArgumentNullException.ThrowIfNull(commandText);
        ArgumentNullException.ThrowIfNull(parameters);
        CommandText = commandText;
        Parameters = parameters;
    }

    public string CommandText { get; }
    public IReadOnlyList<MySqlAuctionParameter> Parameters { get; }

    public DbCommand CreateCommand(DbConnection connection, DbTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        DbCommand command = connection.CreateCommand();
        command.CommandText = CommandText;
        command.Transaction = transaction;
        MySqlAuctionDB.BindParameters(command, Parameters);
        return command;
    }
}

public class MySqlAuctionInfo
{
    public int AuctionId { get; set; }
    public string HumanName { get; set; } = string.Empty;
    public double AddDateTime { get; set; }
    public int AuctionTime { get; set; }
    public int TimeLeft { get; set; }
    public uint StartingPrice { get; set; }
    public uint SellingPrice { get; set; }
    public int CurrencyType { get; set; }
    public int LastBidPrice { get; set; }
    public string LastBidder { get; set; } = string.Empty;
    public int TradingStatus { get; set; }
    public bool IsItemGive { get; set; }
}

public sealed class MySqlAuctionRecord : MySqlAuctionInfo
{
    public bool IsAttention { get; set; }
    public object? ActionItem { get; set; }
}

public sealed record MySqlAuctionUserItem(
    byte Color = 0,
    int NameFlagValue = 0,
    string Name = "",
    object? Payload = null);

public sealed record MySqlAuctionStdItem(
    byte StdMode = 0,
    ushort Overlap = 0,
    ushort Shape = 0,
    byte Color = 0,
    string DbName = "");

public sealed record MySqlAuctionStandardItemInfo(string Name, bool NeedIdentify);

public enum MySqlAuctionItemTransferLogKind
{
    Sell,
    Buy
}

public sealed record MySqlAuctionItemTransferLog(
    MySqlAuctionItemTransferLogKind Kind,
    string ItemName,
    int MakeIndex,
    string SellerName,
    string BuyerName,
    string PlayerName);

public sealed record MySqlAuctionSettlementScriptContext(
    string ItemName,
    string SellerName,
    string BuyerName,
    int StartingPrice,
    int SellingPrice,
    int FinalPrice,
    int InvalidPrice,
    int CurrencyType,
    bool Sold);

public sealed record MySqlAuctionSettlementCandidate(
    int AuctionId,
    string HumanName,
    int CurrencyType,
    int StartingPrice,
    int SellingPrice,
    string LastBidder,
    int LastBidPrice,
    int DbIndex,
    int MakeIndex);

public sealed record MySqlAuctionSettlementRecord(
    int AuctionId,
    string SellerName,
    string BuyerName,
    int CurrencyType,
    int StartingPrice,
    int SellingPrice,
    int FinalPrice,
    uint TaxRatePercent,
    long SellerTax,
    int SellerProceeds,
    int DbIndex,
    int MakeIndex,
    string ItemName);

public sealed record MySqlAuctionRunResult(
    int ExpiredUnbidCount,
    IReadOnlyList<MySqlAuctionSettlementRecord> Settlements);

/// <summary>
/// A host settlement session stages player balance, log, and NPC-script effects.
/// The database adapter commits the MySQL transaction first, then calls Commit.
/// If a database write or the staged credit fails, it calls Rollback. Hosts must
/// retain enough state to undo every staged effect until Commit is invoked.
/// </summary>
public interface IMySqlAuctionSettlementSession : IDisposable
{
    void CreditSeller(string sellerName, int makeIndex, int currencyType, int amount, string itemName);
    void AddItemTransferLog(MySqlAuctionItemTransferLog entry);
    void RunAuctionScriptIfOnline(string playerName, string scriptLabel,
        MySqlAuctionSettlementScriptContext context);
    void Commit();
    void Rollback();
}

/// <summary>
/// Host boundary for M2 item persistence, configured colors/tax rates, standard
/// item lookup, settlement side effects, and Delphi's MainOutMessage logging.
/// </summary>
public interface IMySqlAuctionDbHost
{
    IReadOnlyList<byte> AuctionItemColors { get; }
    uint GetAuctionTaxRate(int currencyType);
    string ProcessItemName(string name);
    MySqlAuctionStandardItemInfo? FindStandardItem(int dbIndex);
    object? LoadItemFromDb(DbConnection connection, DbTransaction? transaction,
        int auctionId, int itemType, int itemIndex);
    void SaveItemToDb(DbConnection connection, DbTransaction transaction,
        object? userItem, int auctionId, int itemType, int itemIndex);
    IMySqlAuctionSettlementSession BeginSettlement(DbConnection connection, DbTransaction transaction);
    void ReportDatabaseError(string message);
}

/// <summary>
/// MySQL marketplace rules from TMySqlAuctionDB. Query and command builders bind
/// every dynamic value. Only fixed table names and a whitelisted sort expression
/// are interpolated into SQL.
/// </summary>
public static class MySqlAuctionDB
{
    public const int AuctionPageCount = 7;
    public const int AuctionItemType = 5;
    public const string SellerSettlementScript = "@AuctionSellItem";
    public const string BuyerSettlementScript = "@AuctionBuyItem";

    private static readonly string[] ItemDeleteTables =
    {
        "ItemElementAdd",
        "ItemAddDataByte",
        "ItemAddDataInt",
        "ItemAddDataText",
        "ItemFlute",
        "ItemProgress",
        "ItemProperty",
        "ItemValueAdd",
        "Items"
    };

    public static TItemGroup ClassifyItem(byte stdMode, ushort overlap, ushort shape)
    {
        bool specialOverlap = overlap is 2 or 4 or 6;
        if (stdMode is 10 or 11) return TItemGroup.Dress;
        if (stdMode is 5 or 6) return TItemGroup.Weapon;
        if (stdMode is 28 or 30) return TItemGroup.Special;
        if (stdMode is 19 or 20 or 21) return specialOverlap ? TItemGroup.Special : TItemGroup.Necklace;
        if (stdMode is 15 or 78) return stdMode == 15 && specialOverlap ? TItemGroup.Special : TItemGroup.Helmet;
        if (stdMode is 24 or 26) return specialOverlap ? TItemGroup.Special : TItemGroup.ArmRing;
        if (stdMode is 22 or 23) return specialOverlap ? TItemGroup.Special : TItemGroup.Ring;
        if (stdMode is 25 or 51) return TItemGroup.Special;
        if (stdMode is 54 or 64) return TItemGroup.Belt;
        if (stdMode is 52 or 62) return TItemGroup.Boots;
        if (stdMode is 53 or 63 or 7) return TItemGroup.Special;
        if (stdMode is >= 66 and <= 89) return TItemGroup.Fashion;
        if (stdMode is 16 or 65 or 12 or 90 or 4) return TItemGroup.Special;
        if (stdMode is 0 or 1 || (stdMode == 3 && shape == 12)) return TItemGroup.Drug;
        return TItemGroup.Other;
    }

    public static MySqlAuctionQueryPlan BuildListingQuery(MySqlAuctionSearch search)
    {
        Validate(search);
        var filterParameters = new List<MySqlAuctionParameter>();
        var where = BuildFilters(search, filterParameters);

        // SQL occurrence order is critical for providers that bind named parameters
        // positionally: attention in SELECT, excluded id, filters, then LIMIT/OFFSET.
        where.Insert(2, "A.AuctionID <> @topmostAuctionId");
        var parameters = new List<MySqlAuctionParameter>(filterParameters.Count + 5)
        {
            new("@attentionHumanName", search.AttentionHumanName ?? string.Empty, DbType.String),
            new("@topmostAuctionId", search.TopmostAuctionId, DbType.Int32)
        };
        parameters.AddRange(filterParameters);

        string? order = search.SortField switch
        {
            1 => "ifnull(A.LastBidPrice, A.StartingPrice)",
            2 => "A.SellingPrice",
            3 => "TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(A.AddDateTime, interval A.AuctionTime hour))",
            0 => "A.AuctionID",
            _ => null
        };
        string orderBy = order is null ? string.Empty : " order by " + order +
            (search.SortField == 0 || !search.SortAscending ? " desc" : string.Empty);

        Add(parameters, "@limit", search.PageSize, DbType.Int32);
        Add(parameters, "@offset", unchecked((search.Page - 1) * search.PageSize), DbType.Int32);

        string sql = "select A.AuctionID, A.HumanName, A.AddDateTime, A.AuctionTime, " +
            "(TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(A.AddDateTime, interval A.AuctionTime hour))) as TimeLeft, " +
            "A.StartingPrice, A.SellingPrice, A.CurrencyType, A.LastBidPrice, A.LastBidder, A.TradingStatus, A.IsItemGive, " +
            "ifnull((select 1 from AuctionAttention where AuctionID = A.AuctionID and HumanName = @attentionHumanName), 0) as IsAttention " +
            "from AuctionData A where " + string.Join(" and ", where) + orderBy + " limit @limit offset @offset;";
        return new MySqlAuctionQueryPlan(sql, parameters, search.PageSize);
    }

    public static MySqlAuctionQueryPlan BuildCountQuery(MySqlAuctionSearch search)
    {
        Validate(search);
        var parameters = new List<MySqlAuctionParameter>();
        var where = BuildFilters(search, parameters);
        string sql = "select Count(*) from AuctionData where " + string.Join(" and ", where) + ";";
        return new MySqlAuctionQueryPlan(sql, parameters, search.PageSize);
    }

    public static MySqlAuctionCommandPlan BuildExpireUnbidItemsCommand() => new(
        "update AuctionData set TradingStatus = 1 where (length(ifnull(LastBidder, '')) = 0) and " +
        "(ifnull(TradingStatus, 0) = 0) and " +
        "(TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(AddDateTime, interval AuctionTime hour)) <= 0);",
        Array.Empty<MySqlAuctionParameter>());

    public static MySqlAuctionCommandPlan BuildMarkAuctionSucceededCommand(int auctionId) => new(
        "update AuctionData set TradingStatus = 2 where AuctionID = @auctionId;",
        new[] { new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32) });

    public static MySqlAuctionCommandPlan BuildSettlementCandidatesQuery() => new(
        "select A.AuctionID, A.HumanName, A.CurrencyType, A.StartingPrice, A.SellingPrice, " +
        "A.LastBidder, A.LastBidPrice, B.DBIndex, B.MakeIndex " +
        "from AuctionData A, Items B where (A.AuctionID = B.ParentID) and (B.ItemType = @itemType) and " +
        "(length(ifnull(A.LastBidder, '')) > 0) and (ifnull(A.TradingStatus, 0) = 0) and " +
        "(TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(A.AddDateTime, interval A.AuctionTime hour)) <= 0);",
        new[] { new MySqlAuctionParameter("@itemType", AuctionItemType, DbType.Int32) });

    public static MySqlAuctionCommandPlan BuildMyItemsQuery(string humanName, int page,
        int pageSize = AuctionPageCount)
    {
        ValidatePageSize(pageSize);
        var parameters = new List<MySqlAuctionParameter>
        {
            new("@humanName", Text(humanName), DbType.String),
            new("@limit", pageSize, DbType.Int32),
            new("@offset", unchecked((page - 1) * pageSize), DbType.Int32)
        };
        return new MySqlAuctionCommandPlan(
            "select AuctionID, HumanName, AddDateTime, AuctionTime, " +
            "(TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(AddDateTime, interval AuctionTime hour))) as TimeLeft, " +
            "StartingPrice, SellingPrice, CurrencyType, LastBidPrice, LastBidder, TradingStatus, IsItemGive " +
            "from AuctionData where HumanName = @humanName order by auctionid desc limit @limit offset @offset;",
            parameters);
    }

    public static MySqlAuctionCommandPlan BuildMyItemsCountQuery(string humanName) => new(
        "select Count(*) from AuctionData where HumanName = @humanName;",
        new[] { new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String) });

    public static MySqlAuctionCommandPlan BuildMyAttentionQuery(string humanName, int page,
        int pageSize = AuctionPageCount)
    {
        ValidatePageSize(pageSize);
        var parameters = new List<MySqlAuctionParameter>
        {
            new("@humanName", Text(humanName), DbType.String),
            new("@limit", pageSize, DbType.Int32),
            new("@offset", unchecked((page - 1) * pageSize), DbType.Int32)
        };
        return new MySqlAuctionCommandPlan(
            "select AuctionID from AuctionAttention where HumanName = @humanName " +
            "order by Time desc limit @limit offset @offset;",
            parameters);
    }

    public static MySqlAuctionCommandPlan BuildMyAttentionCountQuery(string humanName) => new(
        "select Count(*) from AuctionAttention where HumanName = @humanName;",
        new[] { new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String) });

    public static MySqlAuctionCommandPlan BuildAuctionInfoQuery(int auctionId) => new(
        "select HumanName, AddDateTime, AuctionTime, " +
        "(TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(AddDateTime, interval AuctionTime hour))) as TimeLeft, " +
        "StartingPrice, SellingPrice, CurrencyType, LastBidPrice, LastBidder, TradingStatus, IsItemGive " +
        "from AuctionData where AuctionID = @auctionId;",
        new[] { new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32) });

    public static MySqlAuctionCommandPlan BuildAuctioningCountQuery(string humanName) => new(
        "select Count(*) from AuctionData where HumanName = @humanName and (ifnull(TradingStatus, 0) = 0) and " +
        "(TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(AddDateTime, interval AuctionTime hour)) > 0);",
        new[] { new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String) });

    public static MySqlAuctionCommandPlan BuildSellFailNotRetrievedCountQuery(string humanName) => new(
        "select Count(*) from AuctionData where HumanName = @humanName and IsItemGive = 0 and " +
        "((length(ifnull(LastBidder, '')) = 0) and (ifnull(TradingStatus, 0) = 0) and " +
        "(TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(AddDateTime, interval AuctionTime hour)) <= 0) " +
        "or (ifnull(TradingStatus, 0) = 1));",
        new[] { new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String) });

    public static MySqlAuctionCommandPlan BuildWonNotRetrievedCountQuery(string humanName) => new(
        "select Count(*) from AuctionData where (ifnull(TradingStatus, 0) = 2) and IsItemGive = 0 and " +
        "LastBidder = @humanName;",
        new[] { new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String) });

    public static MySqlAuctionCommandPlan BuildMaxAuctionIdQuery() => new(
        "select ifnull(Max(AuctionID), 0) + 1 from AuctionData;",
        Array.Empty<MySqlAuctionParameter>());

    public static MySqlAuctionCommandPlan BuildInsertAuctionItemCommand(
        int auctionId,
        string humanName,
        int itemGroup,
        int itemColor,
        int auctionTime,
        int startingPrice,
        int sellingPrice,
        int currencyType,
        string itemDbName,
        string itemName) => new(
            "insert into AuctionData(AuctionID, HumanName, ItemGroup, ItemColor, AuctionTime, " +
            "StartingPrice, SellingPrice, CurrencyType, ItemDBName, ItemName) " +
            "values(@auctionId, @humanName, @itemGroup, @itemColor, @auctionTime, " +
            "@startingPrice, @sellingPrice, @currencyType, @itemDbName, @itemName);",
            new[]
            {
                new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32),
                new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String),
                new MySqlAuctionParameter("@itemGroup", itemGroup, DbType.Int32),
                new MySqlAuctionParameter("@itemColor", itemColor, DbType.Int32),
                new MySqlAuctionParameter("@auctionTime", auctionTime, DbType.Int32),
                new MySqlAuctionParameter("@startingPrice", startingPrice, DbType.Int32),
                new MySqlAuctionParameter("@sellingPrice", sellingPrice, DbType.Int32),
                new MySqlAuctionParameter("@currencyType", currencyType, DbType.Int32),
                new MySqlAuctionParameter("@itemDbName", Text(itemDbName), DbType.String),
                new MySqlAuctionParameter("@itemName", Text(itemName), DbType.String)
            });

    public static MySqlAuctionCommandPlan BuildJoinItemBidCommand(
        string humanName,
        int price,
        int auctionId) => new(
            "UPDATE AuctionData set LastBidder = @humanName, LastBidPrice = @price, " +
            "LastBidTime = CURRENT_TIMESTAMP where AuctionID = @auctionId;",
            new[]
            {
                new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String),
                new MySqlAuctionParameter("@price", price, DbType.Int32),
                new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32)
            });

    public static MySqlAuctionCommandPlan BuildBuyItemCommand(
        string humanName,
        int price,
        int auctionId) => new(
            "UPDATE AuctionData set LastBidder = @humanName, LastBidPrice = @price, " +
            "LastBidTime = CURRENT_TIMESTAMP, TradingStatus = 2 where AuctionID = @auctionId;",
            new[]
            {
                new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String),
                new MySqlAuctionParameter("@price", price, DbType.Int32),
                new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32)
            });

    public static MySqlAuctionCommandPlan BuildAttentionExistsQuery(string humanName, int auctionId) => new(
        "SELECT 1 FROM AuctionAttention where HumanName = @humanName and AuctionID = @auctionId;",
        new[]
        {
            new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String),
            new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32)
        });

    public static MySqlAuctionCommandPlan BuildInsertAttentionCommand(string humanName, int auctionId) => new(
        "INSERT INTO AuctionAttention(HumanName, AuctionID) values(@humanName, @auctionId);",
        new[]
        {
            new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String),
            new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32)
        });

    public static MySqlAuctionCommandPlan BuildDeleteAttentionCommand(string humanName, int auctionId) => new(
        "delete from AuctionAttention where HumanName = @humanName and AuctionID = @auctionId;",
        new[]
        {
            new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String),
            new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32)
        });

    public static MySqlAuctionCommandPlan BuildCancelAuctionCommand(string humanName, int auctionId) => new(
        "update AuctionData set TradingStatus = 1 where AuctionID = @auctionId and HumanName = @humanName;",
        new[]
        {
            new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32),
            new MySqlAuctionParameter("@humanName", Text(humanName), DbType.String)
        });

    public static MySqlAuctionCommandPlan BuildRetrieveAuctionCommand(int auctionId) => new(
        "update AuctionData set IsItemGive = 1 where AuctionID = @auctionId;",
        new[] { new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32) });

    public static IReadOnlyList<MySqlAuctionCommandPlan> BuildDeleteAuctionCommands(int auctionId)
    {
        var commands = new List<MySqlAuctionCommandPlan>(ItemDeleteTables.Length + 2);
        foreach (string table in ItemDeleteTables)
        {
            commands.Add(new MySqlAuctionCommandPlan(
                "DELETE FROM " + table +
                " WHERE ParentID = @auctionId and ItemType = @itemType and ItemIndex = @itemIndex;",
                new[]
                {
                    new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32),
                    new MySqlAuctionParameter("@itemType", AuctionItemType, DbType.Int32),
                    new MySqlAuctionParameter("@itemIndex", 0, DbType.Int32)
                }));
        }
        commands.Add(new MySqlAuctionCommandPlan(
            "DELETE FROM AuctionAttention WHERE AuctionID = @auctionId;",
            new[] { new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32) }));
        commands.Add(new MySqlAuctionCommandPlan(
            "DELETE FROM AuctionData WHERE AuctionID = @auctionId;",
            new[] { new MySqlAuctionParameter("@auctionId", auctionId, DbType.Int32) }));
        return commands;
    }

    public static IReadOnlyList<MySqlAuctionCommandPlan> BuildHumanRenameCommands(
        string oldName,
        string newName)
    {
        string newText = Text(newName);
        string oldText = Text(oldName);
        return new[]
        {
            new MySqlAuctionCommandPlan(
                "update AuctionData set HumanName = @newName where HumanName = @oldName;",
                new[]
                {
                    new MySqlAuctionParameter("@newName", newText, DbType.String),
                    new MySqlAuctionParameter("@oldName", oldText, DbType.String)
                }),
            new MySqlAuctionCommandPlan(
                "update AuctionData set LastBidder = @newName where LastBidder = @oldName;",
                new[]
                {
                    new MySqlAuctionParameter("@newName", newText, DbType.String),
                    new MySqlAuctionParameter("@oldName", oldText, DbType.String)
                }),
            new MySqlAuctionCommandPlan(
                "update AuctionAttention set HumanName = @newName where HumanName = @oldName;",
                new[]
                {
                    new MySqlAuctionParameter("@newName", newText, DbType.String),
                    new MySqlAuctionParameter("@oldName", oldText, DbType.String)
                })
        };
    }

    public static MySqlAuctionInfo MapAuctionInfo(
        DbDataReader row,
        int requestedAuctionId,
        Func<object, double>? toDelphiDateTime = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        Func<object, double> converter = toDelphiDateTime ?? DefaultToDelphiDateTime;
        var result = new MySqlAuctionInfo { AuctionId = requestedAuctionId };
        PopulateInfo(result, row, 0, converter);
        return result;
    }

    public static MySqlAuctionRecord MapAuctionRecord(
        DbDataReader row,
        int requestedAuctionId,
        Func<object, double>? toDelphiDateTime = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        return MapRecordFields(row, requestedAuctionId, 0, toDelphiDateTime ?? DefaultToDelphiDateTime);
    }

    public static MySqlAuctionRecord MapMyItemsRow(
        DbDataReader row,
        Func<object, double>? toDelphiDateTime = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        int auctionId = NarrowInt32(row.GetValue(0));
        return MapRecordFields(row, auctionId, 1, toDelphiDateTime ?? DefaultToDelphiDateTime);
    }

    public static MySqlAuctionRecord MapListingRow(
        DbDataReader row,
        Func<object, double>? toDelphiDateTime = null)
    {
        ArgumentNullException.ThrowIfNull(row);
        int auctionId = NarrowInt32(row.GetValue(0));
        MySqlAuctionRecord result = MapRecordFields(row, auctionId, 1,
            toDelphiDateTime ?? DefaultToDelphiDateTime);
        result.IsAttention = ReadBoolean(row, 12);
        return result;
    }

    public static MySqlAuctionSettlementCandidate MapSettlementCandidate(DbDataReader row)
    {
        ArgumentNullException.ThrowIfNull(row);
        return new MySqlAuctionSettlementCandidate(
            ReadInt32(row, 0),
            ReadText(row, 1),
            ReadInt32(row, 2),
            ReadInt32(row, 3),
            ReadInt32(row, 4),
            ReadText(row, 5),
            ReadInt32(row, 6),
            ReadInt32(row, 7),
            ReadInt32(row, 8));
    }

    public static long CalculateSellerTax(int lastBidPrice, uint taxRatePercent)
    {
        // Win32 Delphi evaluates `/` and then `*` in 80-bit Extended with a
        // separate nearest-even rounding after each operation before Round().
        // The LongWord config value is assigned to an Integer local first.
        Binary80Value divided = Binary80Value.FromRational(lastBidPrice, 100);
        return divided.Multiply(unchecked((int)taxRatePercent)).RoundToInt64();
    }

    /// <summary>
    /// Returns the amount passed to IncPlayerGameMoney's Integer parameter:
    /// LastBidPrice - Round((LastBidPrice / 100 * tax)). The Int64 result is
    /// narrowed to 32 bits under M2Server's disabled range checks.
    /// </summary>
    public static int SellerProceeds(int lastBidPrice, uint taxRatePercent)
    {
        long net = (long)lastBidPrice - CalculateSellerTax(lastBidPrice, taxRatePercent);
        return unchecked((int)net);
    }

    /// <summary>
    /// Replicates IncPlayerGameMoney's Int64 sum, upper cap, and unchecked
    /// assignment to LongWord. Negative results therefore wrap to uint.
    /// </summary>
    public static uint AddCurrencyWithCap(uint current, int amount, uint maximum = uint.MaxValue)
    {
        long value = (long)current + amount;
        if (value > maximum) value = maximum;
        return unchecked((uint)value);
    }

    public static uint AddCurrencyWithCap(
        uint current,
        int currencyType,
        int amount,
        uint humanMaxGold)
    {
        if (currencyType is < 0 or > 4) return current;
        uint maximum = currencyType == 2 ? humanMaxGold : uint.MaxValue;
        return AddCurrencyWithCap(current, amount, maximum);
    }

    public static int ExecutePageCount(DbConnection connection, MySqlAuctionQueryPlan countPlan)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(countPlan);
        bool openedHere = connection.State != ConnectionState.Open;
        try
        {
            if (openedHere) connection.Open();
            using DbCommand command = countPlan.CreateCommand(connection);
            object? value = command.ExecuteScalar();
            int count = NarrowInt32(value);
            return CalculatePageCount(count, countPlan.PageSize);
        }
        finally
        {
            if (openedHere && connection.State != ConnectionState.Closed) connection.Close();
        }
    }

    public static int CalculatePageCount(int itemCount, int pageSize)
    {
        if (pageSize <= 0) throw new ArgumentOutOfRangeException(nameof(pageSize));
        return itemCount <= 0 ? 0 : 1 + (itemCount - 1) / pageSize;
    }

    internal static void BindParameters(DbCommand command, IReadOnlyList<MySqlAuctionParameter> parameters)
    {
        foreach (MySqlAuctionParameter item in parameters)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = item.Name;
            parameter.DbType = item.Type;
            parameter.Value = item.Value;
            command.Parameters.Add(parameter);
        }
    }

    internal static int NarrowInt32(object? value)
    {
        if (value is null or DBNull) return 0;
        return value is ulong unsigned64
            ? unchecked((int)unsigned64)
            : unchecked((int)Convert.ToInt64(value, CultureInfo.InvariantCulture));
    }

    private static List<string> BuildFilters(MySqlAuctionSearch search,
        List<MySqlAuctionParameter> parameters)
    {
        // TAuctionDB.QueryAllItems and GetAllItemsPageCount swap a reversed,
        // nonzero range before calling the MySQL subclass.
        uint minPrice = search.MinPrice;
        uint maxPrice = search.MaxPrice;
        if (minPrice != 0 && maxPrice != 0 && minPrice > maxPrice)
            (minPrice, maxPrice) = (maxPrice, minPrice);

        var where = new List<string>
        {
            "(ifnull(TradingStatus, 0) = 0)",
            "(TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(AddDateTime, interval AuctionTime hour)) > 0)"
        };
        if (search.ItemGroup != TItemGroup.All)
        {
            where.Add("ItemGroup = @itemGroup");
            Add(parameters, "@itemGroup", (int)search.ItemGroup, DbType.Int32);
        }

        if (search.ItemColors != 0)
        {
            var selectedColors = new List<byte>();
            for (int bit = 0; bit < 6; bit++)
            {
                if ((search.ItemColors & (1 << bit)) != 0 && bit < search.AuctionColors.Count)
                    selectedColors.Add(search.AuctionColors[bit]);
            }
            if (selectedColors.Count != 0)
            {
                var names = new List<string>(selectedColors.Count);
                for (int i = 0; i < selectedColors.Count; i++)
                {
                    string name = "@color" + i.ToString(CultureInfo.InvariantCulture);
                    names.Add(name);
                    Add(parameters, name, selectedColors[i], DbType.Byte);
                }
                where.Add("ItemColor in (" + string.Join(", ", names) + ")");
            }
        }

        if (search.MoneyType > 0)
        {
            where.Add("CurrencyType = @currencyType");
            Add(parameters, "@currencyType", search.MoneyType - 1, DbType.Int32);
        }
        if (minPrice > 0)
        {
            where.Add("SellingPrice >= @minPrice");
            Add(parameters, "@minPrice", minPrice, DbType.UInt32);
        }
        if (maxPrice > 0)
        {
            where.Add("SellingPrice <= @maxPrice");
            Add(parameters, "@maxPrice", maxPrice, DbType.UInt32);
        }
        if (!string.IsNullOrEmpty(search.ItemName))
        {
            where.Add("((ItemDBName like @itemName) or (ItemName like @itemName))");
            Add(parameters, "@itemName", "%" + search.ItemName + "%", DbType.String);
        }
        return where;
    }

    private static void PopulateInfo(MySqlAuctionInfo result, DbDataReader row, int offset,
        Func<object, double> converter)
    {
        result.HumanName = ReadText(row, offset);
        result.AddDateTime = row.IsDBNull(offset + 1)
            ? 0d
            : converter(row.GetValue(offset + 1));
        result.AuctionTime = ReadInt32(row, offset + 2);
        result.TimeLeft = ReadInt32(row, offset + 3);
        result.StartingPrice = unchecked((uint)ReadInt32(row, offset + 4));
        result.SellingPrice = unchecked((uint)ReadInt32(row, offset + 5));
        result.CurrencyType = ReadInt32(row, offset + 6);
        result.LastBidPrice = ReadInt32(row, offset + 7);
        result.LastBidder = ReadText(row, offset + 8);
        result.TradingStatus = ReadInt32(row, offset + 9);
        result.IsItemGive = ReadBoolean(row, offset + 10);
    }

    private static MySqlAuctionRecord MapRecordFields(DbDataReader row, int requestedAuctionId, int offset,
        Func<object, double> converter)
    {
        var result = new MySqlAuctionRecord
        {
            AuctionId = requestedAuctionId,
            IsAttention = false
        };
        PopulateInfo(result, row, offset, converter);
        return result;
    }

    private static double DefaultToDelphiDateTime(object value)
    {
        if (value is DateTime dateTime) return dateTime.ToOADate();
        if (value is DateTimeOffset offset) return offset.DateTime.ToOADate();
        if (value is double doubleValue) return doubleValue;
        if (value is float floatValue) return floatValue;
        if (value is decimal decimalValue) return (double)decimalValue;
        if (value is sbyte or byte or short or ushort or int or uint or long or ulong)
            return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        throw new InvalidCastException(
            "A hosted date converter is required for provider value type " + value.GetType().FullName + ".");
    }

    private static int ReadInt32(DbDataReader row, int ordinal) =>
        row.IsDBNull(ordinal) ? 0 : NarrowInt32(row.GetValue(ordinal));

    private static bool ReadBoolean(DbDataReader row, int ordinal) =>
        unchecked((byte)ReadInt32(row, ordinal)) != 0;

    private static string ReadText(DbDataReader row, int ordinal) =>
        row.IsDBNull(ordinal)
            ? string.Empty
            : Convert.ToString(row.GetValue(ordinal), CultureInfo.InvariantCulture) ?? string.Empty;

    private static void Validate(MySqlAuctionSearch search)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(search.AuctionColors);
        ValidatePageSize(search.PageSize);
    }

    private static void ValidatePageSize(int pageSize)
    {
        if (pageSize <= 0) throw new ArgumentOutOfRangeException(nameof(pageSize));
    }

    private static string Text(string? value) => value ?? string.Empty;

    private static void Add(List<MySqlAuctionParameter> parameters, string name, object value, DbType type) =>
        parameters.Add(new MySqlAuctionParameter(name, value, type));

    private readonly record struct Binary80Value(bool Negative, ulong Significand, int Exponent)
    {
        public static Binary80Value FromRational(BigInteger numerator, BigInteger denominator)
        {
            if (denominator <= BigInteger.Zero)
                throw new ArgumentOutOfRangeException(nameof(denominator));
            if (numerator.IsZero)
                return new Binary80Value(false, 0, 0);

            bool negative = numerator.Sign < 0;
            BigInteger magnitude = BigInteger.Abs(numerator);
            int binaryExponent = checked((int)(magnitude.GetBitLength() - denominator.GetBitLength()));
            if (CompareRatioToPowerOfTwo(magnitude, denominator, binaryExponent) < 0)
                binaryExponent--;

            int unitExponent = binaryExponent - 63;
            BigInteger scaledNumerator = magnitude;
            BigInteger scaledDenominator = denominator;
            if (unitExponent >= 0)
                scaledDenominator <<= unitExponent;
            else
                scaledNumerator <<= -unitExponent;

            BigInteger significand = RoundPositiveRatioToEven(scaledNumerator, scaledDenominator);
            if (significand == (BigInteger.One << 64))
            {
                significand >>= 1;
                unitExponent++;
            }

            return new Binary80Value(negative, checked((ulong)significand), unitExponent);
        }

        public Binary80Value Multiply(int integer)
        {
            if (Significand == 0 || integer == 0)
                return new Binary80Value(false, 0, 0);

            bool resultNegative = Negative ^ (integer < 0);
            BigInteger numerator = (BigInteger)Significand * BigInteger.Abs(integer);
            BigInteger denominator = BigInteger.One;
            if (Exponent >= 0)
                numerator <<= Exponent;
            else
                denominator <<= -Exponent;

            Binary80Value product = FromRational(numerator, denominator);
            return product with { Negative = resultNegative };
        }

        public long RoundToInt64()
        {
            if (Significand == 0)
                return 0;

            BigInteger magnitude = Significand;
            if (Exponent >= 0)
                magnitude <<= Exponent;
            else
                magnitude = RoundPositiveRatioToEven(magnitude, BigInteger.One << -Exponent);

            BigInteger rounded = Negative ? -magnitude : magnitude;
            if (rounded < long.MinValue || rounded > long.MaxValue)
                throw new OverflowException("Auction tax exceeds Delphi Round's Int64 result range.");
            return (long)rounded;
        }
    }

    private static int CompareRatioToPowerOfTwo(BigInteger numerator, BigInteger denominator, int exponent)
        => exponent >= 0
            ? numerator.CompareTo(denominator << exponent)
            : (numerator << -exponent).CompareTo(denominator);

    private static BigInteger RoundPositiveRatioToEven(BigInteger numerator, BigInteger denominator)
    {
        BigInteger quotient = BigInteger.DivRem(numerator, denominator, out BigInteger remainder);
        int midpointComparison = (remainder * 2).CompareTo(denominator);
        if (midpointComparison > 0 || (midpointComparison == 0 && !quotient.IsEven))
            quotient++;
        return quotient;
    }
}

/// <summary>
/// ADO.NET adapter for TMySqlAuctionDB. Public read and write methods follow the
/// Delphi wrapper's success defaults: caught database failures are reported and
/// return 0/false/empty, while transaction-backed multi-statement operations roll
/// back before reporting failure.
/// </summary>
public sealed class MySqlAuctionDatabase : IDisposable
{
    private readonly Func<DbConnection> _connectionFactory;
    private readonly IMySqlAuctionDbHost _host;
    private readonly Func<object, double> _toDelphiDateTime;
    private bool _disposed;

    public MySqlAuctionDatabase(
        Func<DbConnection> connectionFactory,
        IMySqlAuctionDbHost host,
        Func<object, double>? toDelphiDateTime = null)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _toDelphiDateTime = toDelphiDateTime ?? DefaultToDelphiDateTime;
    }

    public void Dispose() => _disposed = true;

    public IReadOnlyList<MySqlAuctionRecord> QueryAllItems(MySqlAuctionSearch search)
    {
        var items = new List<MySqlAuctionRecord>();
        _ = QueryAllItems(search, items);
        return items;
    }

    public int QueryAllItems(MySqlAuctionSearch search, ICollection<MySqlAuctionRecord> items)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(items);
        MySqlAuctionQueryPlan query = MySqlAuctionDB.BuildListingQuery(search);
        int added = 0;
        try
        {
            using DbConnection connection = OpenConnection();
            var records = new List<MySqlAuctionRecord>();
            using (DbCommand command = query.CreateCommand(connection))
            using (DbDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                    records.Add(MySqlAuctionDB.MapListingRow(reader, _toDelphiDateTime));
            }
            foreach (MySqlAuctionRecord record in records)
            {
                record.ActionItem = _host.LoadItemFromDb(
                    connection, null, record.AuctionId, MySqlAuctionDB.AuctionItemType, 0);
                items.Add(record);
                added++;
            }
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
        }
        return added;
    }

    public IReadOnlyList<MySqlAuctionRecord> QueryMyItems(string humanName, int page)
    {
        var items = new List<MySqlAuctionRecord>();
        _ = QueryMyItems(humanName, page, items);
        return items;
    }

    public int QueryMyItems(string humanName, int page, ICollection<MySqlAuctionRecord> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        MySqlAuctionCommandPlan query = MySqlAuctionDB.BuildMyItemsQuery(humanName, page);
        int added = 0;
        try
        {
            using DbConnection connection = OpenConnection();
            var records = new List<MySqlAuctionRecord>();
            using (DbCommand command = query.CreateCommand(connection))
            using (DbDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                    records.Add(MySqlAuctionDB.MapMyItemsRow(reader, _toDelphiDateTime));
            }
            foreach (MySqlAuctionRecord record in records)
            {
                record.ActionItem = _host.LoadItemFromDb(
                    connection, null, record.AuctionId, MySqlAuctionDB.AuctionItemType, 0);
                items.Add(record);
                added++;
            }
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
        }
        return added;
    }

    public IReadOnlyList<MySqlAuctionRecord> QueryMyAttentionItems(string humanName, int page)
    {
        var items = new List<MySqlAuctionRecord>();
        _ = QueryMyAttentionItems(humanName, page, items);
        return items;
    }

    public int QueryMyAttentionItems(string humanName, int page, ICollection<MySqlAuctionRecord> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        MySqlAuctionCommandPlan attentionQuery = MySqlAuctionDB.BuildMyAttentionQuery(humanName, page);
        int added = 0;
        try
        {
            using DbConnection connection = OpenConnection();
            var auctionIds = new List<int>();
            using (DbCommand attentionCommand = attentionQuery.CreateCommand(connection))
            using (DbDataReader attentionReader = attentionCommand.ExecuteReader())
            {
                while (attentionReader.Read())
                    auctionIds.Add(MySqlAuctionDB.NarrowInt32(attentionReader.GetValue(0)));
            }

            foreach (int auctionId in auctionIds)
            {
                MySqlAuctionRecord record;
                using (DbCommand itemCommand = MySqlAuctionDB.BuildAuctionInfoQuery(auctionId)
                           .CreateCommand(connection))
                using (DbDataReader itemReader = itemCommand.ExecuteReader())
                {
                    record = itemReader.Read()
                        ? MySqlAuctionDB.MapAuctionRecord(itemReader, auctionId, _toDelphiDateTime)
                        : new MySqlAuctionRecord { AuctionId = auctionId, IsAttention = false };
                }
                record.ActionItem = _host.LoadItemFromDb(
                    connection, null, auctionId, MySqlAuctionDB.AuctionItemType, 0);
                items.Add(record);
                added++;
            }
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
        }
        return added;
    }

    public MySqlAuctionInfo? GetAuctionInfo(int auctionId)
    {
        return TryGetAuctionInfo(auctionId, out MySqlAuctionInfo? info) ? info : null;
    }

    public bool TryGetAuctionInfo(int auctionId, out MySqlAuctionInfo? info)
    {
        info = null;
        try
        {
            using DbConnection connection = OpenConnection();
            using DbCommand command = MySqlAuctionDB.BuildAuctionInfoQuery(auctionId)
                .CreateCommand(connection);
            using DbDataReader reader = command.ExecuteReader();
            if (!reader.Read()) return false;
            info = MySqlAuctionDB.MapAuctionInfo(reader, auctionId, _toDelphiDateTime);
            return true;
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
    }

    public MySqlAuctionRecord? GetAuctionRecord(int auctionId)
    {
        return TryGetAuctionRecord(auctionId, out MySqlAuctionRecord? record) ? record : null;
    }

    public bool TryGetAuctionRecord(int auctionId, out MySqlAuctionRecord? record)
    {
        record = null;
        try
        {
            using DbConnection connection = OpenConnection();
            MySqlAuctionRecord mapped;
            using (DbCommand command = MySqlAuctionDB.BuildAuctionInfoQuery(auctionId)
                       .CreateCommand(connection))
            using (DbDataReader reader = command.ExecuteReader())
            {
                if (!reader.Read()) return false;
                mapped = MySqlAuctionDB.MapAuctionRecord(reader, auctionId, _toDelphiDateTime);
            }
            mapped.ActionItem = _host.LoadItemFromDb(
                connection, null, auctionId, MySqlAuctionDB.AuctionItemType, 0);
            record = mapped;
            return true;
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
    }

    public int GetAllItemsPageCount(MySqlAuctionSearch search)
    {
        ArgumentNullException.ThrowIfNull(search);
        return ExecutePageCountSafely(MySqlAuctionDB.BuildCountQuery(search));
    }

    public int GetAllItemsPageCount(
        string itemName,
        TItemGroup itemGroup,
        int itemColors,
        int moneyType,
        uint minPrice,
        uint maxPrice)
    {
        IReadOnlyList<byte> colors = _host.AuctionItemColors ?? Array.Empty<byte>();
        var search = new MySqlAuctionSearch(
            itemName, itemGroup, itemColors, colors, moneyType, minPrice, maxPrice);
        return GetAllItemsPageCount(search);
    }

    public int GetMyItemsPageCount(string humanName) =>
        ExecutePageCountSafely(MySqlAuctionDB.BuildMyItemsCountQuery(humanName));

    public int GetMyAttentionPageCount(string humanName) =>
        ExecutePageCountSafely(MySqlAuctionDB.BuildMyAttentionCountQuery(humanName));

    public int GetMyAuctioningItemsCount(string humanName) =>
        ExecuteCountSafely(MySqlAuctionDB.BuildAuctioningCountQuery(humanName));

    public int GetMySellFailItemsCount(string humanName) =>
        ExecuteCountSafely(MySqlAuctionDB.BuildSellFailNotRetrievedCountQuery(humanName));

    public int GetMyBuyOKItemsCount(string humanName) =>
        ExecuteCountSafely(MySqlAuctionDB.BuildWonNotRetrievedCountQuery(humanName));

    public int AddAuctionItem(
        string humanName,
        int auctionTime,
        int startingPrice,
        int sellingPrice,
        int currencyType,
        MySqlAuctionUserItem userItem,
        MySqlAuctionStdItem stdItem)
    {
        ArgumentNullException.ThrowIfNull(userItem);
        ArgumentNullException.ThrowIfNull(stdItem);
        try
        {
            using DbConnection connection = OpenConnection();
            int auctionId;
            using (DbCommand maxCommand = MySqlAuctionDB.BuildMaxAuctionIdQuery()
                       .CreateCommand(connection))
            {
                object? value = maxCommand.ExecuteScalar();
                // ExecuteScalar returns null when the SELECT has no row, while a
                // selected SQL NULL is DBNull.Value and reads as zero like Delphi.
                auctionId = value is null ? 1 : MySqlAuctionDB.NarrowInt32(value);
            }
            if (auctionId <= 0) return 0;

            TItemGroup itemGroup = MySqlAuctionDB.ClassifyItem(
                stdItem.StdMode, stdItem.Overlap, stdItem.Shape);
            int itemColor = userItem.Color > 0 ? userItem.Color : stdItem.Color;

            using DbTransaction transaction = connection.BeginTransaction();
            try
            {
                string itemName = string.Empty;
                if (userItem.NameFlagValue == 1 && !string.IsNullOrEmpty(userItem.Name))
                    itemName = _host.ProcessItemName(userItem.Name) ?? string.Empty;

                MySqlAuctionCommandPlan insert = MySqlAuctionDB.BuildInsertAuctionItemCommand(
                    auctionId,
                    humanName,
                    (int)itemGroup,
                    itemColor,
                    auctionTime,
                    startingPrice,
                    sellingPrice,
                    currencyType,
                    stdItem.DbName ?? string.Empty,
                    itemName);
                using (DbCommand insertCommand = insert.CreateCommand(connection, transaction))
                    _ = insertCommand.ExecuteNonQuery();

                _host.SaveItemToDb(
                    connection,
                    transaction,
                    userItem.Payload,
                    auctionId,
                    MySqlAuctionDB.AuctionItemType,
                    0);
                transaction.Commit();
                return auctionId;
            }
            catch
            {
                TryRollback(transaction);
                throw;
            }
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return 0;
        }
    }

    public bool CancelAuctionItem(string humanName, int auctionId)
    {
        try
        {
            using DbConnection connection = OpenConnection();
            using DbCommand command = MySqlAuctionDB.BuildCancelAuctionCommand(humanName, auctionId)
                .CreateCommand(connection);
            _ = command.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
    }

    public bool RetrieveAuctionItem(int auctionId)
    {
        try
        {
            using DbConnection connection = OpenConnection();
            using DbCommand command = MySqlAuctionDB.BuildRetrieveAuctionCommand(auctionId)
                .CreateCommand(connection);
            _ = command.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
    }

    public bool DeleteAuctionItem(string humanName, int auctionId)
    {
        _ = humanName; // The Delphi parameter is part of the wrapper signature but unused.
        try
        {
            using DbConnection connection = OpenConnection();
            using DbTransaction transaction = connection.BeginTransaction();
            try
            {
                IReadOnlyList<MySqlAuctionCommandPlan> commands =
                    MySqlAuctionDB.BuildDeleteAuctionCommands(auctionId);
                foreach (MySqlAuctionCommandPlan plan in commands)
                {
                    using DbCommand command = plan.CreateCommand(connection, transaction);
                    _ = command.ExecuteNonQuery();
                }
                transaction.Commit();
                return true;
            }
            catch
            {
                TryRollback(transaction);
                throw;
            }
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
    }

    public bool AddAttentionItem(string humanName, int auctionId)
    {
        try
        {
            using DbConnection connection = OpenConnection();
            using (DbCommand exists = MySqlAuctionDB.BuildAttentionExistsQuery(humanName, auctionId)
                       .CreateCommand(connection))
            {
                object? value = exists.ExecuteScalar();
                if (value is not null) return false;
            }
            using DbCommand insert = MySqlAuctionDB.BuildInsertAttentionCommand(humanName, auctionId)
                .CreateCommand(connection);
            _ = insert.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
    }

    public bool DeleteAttentionItem(string humanName, int auctionId)
    {
        try
        {
            using DbConnection connection = OpenConnection();
            using (DbCommand exists = MySqlAuctionDB.BuildAttentionExistsQuery(humanName, auctionId)
                       .CreateCommand(connection))
            {
                object? value = exists.ExecuteScalar();
                if (value is null) return false;
            }
            using DbCommand delete = MySqlAuctionDB.BuildDeleteAttentionCommand(humanName, auctionId)
                .CreateCommand(connection);
            _ = delete.ExecuteNonQuery();
            return true;
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
    }

    public bool JoinItemBid(string humanName, int auctionId, int price, bool isSell)
    {
        try
        {
            using DbConnection connection = OpenConnection();
            using DbTransaction transaction = connection.BeginTransaction();
            try
            {
                try
                {
                    using DbCommand exists = MySqlAuctionDB.BuildAttentionExistsQuery(humanName, auctionId)
                        .CreateCommand(connection, transaction);
                    object? value = exists.ExecuteScalar();
                    if (value is null)
                    {
                        using DbCommand insert = MySqlAuctionDB.BuildInsertAttentionCommand(humanName, auctionId)
                            .CreateCommand(connection, transaction);
                        _ = insert.ExecuteNonQuery();
                    }
                }
                catch (Exception ex)
                {
                    // DoJoinItemBid ignores AddAttentionItem's false result and still
                    // attempts the bid update; the transaction still protects a failed update.
                    _host.ReportDatabaseError(ex.Message);
                }

                MySqlAuctionCommandPlan update = isSell
                    ? MySqlAuctionDB.BuildBuyItemCommand(humanName, price, auctionId)
                    : MySqlAuctionDB.BuildJoinItemBidCommand(humanName, price, auctionId);
                using (DbCommand updateCommand = update.CreateCommand(connection, transaction))
                    _ = updateCommand.ExecuteNonQuery();

                transaction.Commit();
                return true;
            }
            catch
            {
                TryRollback(transaction);
                throw;
            }
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
    }

    public bool HumanRename(string oldName, string newName)
    {
        try
        {
            using DbConnection connection = OpenConnection();
            using DbTransaction transaction = connection.BeginTransaction();
            try
            {
                IReadOnlyList<MySqlAuctionCommandPlan> commands =
                    MySqlAuctionDB.BuildHumanRenameCommands(oldName, newName);
                foreach (MySqlAuctionCommandPlan plan in commands)
                {
                    using DbCommand command = plan.CreateCommand(connection, transaction);
                    _ = command.ExecuteNonQuery();
                }
                transaction.Commit();
                return true;
            }
            catch
            {
                TryRollback(transaction);
                throw;
            }
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
    }

    public MySqlAuctionRunResult RunSettlement()
    {
        using DbConnection connection = OpenConnection();
        using DbTransaction transaction = connection.BeginTransaction();
        IMySqlAuctionSettlementSession? session = null;
        bool databaseCommitted = false;
        try
        {
            int expired;
            using (DbCommand expire = MySqlAuctionDB.BuildExpireUnbidItemsCommand()
                       .CreateCommand(connection, transaction))
            {
                expired = expire.ExecuteNonQuery();
            }

            var candidates = new List<MySqlAuctionSettlementCandidate>();
            using (DbCommand query = MySqlAuctionDB.BuildSettlementCandidatesQuery()
                       .CreateCommand(connection, transaction))
            using (DbDataReader reader = query.ExecuteReader())
            {
                while (reader.Read())
                    candidates.Add(MySqlAuctionDB.MapSettlementCandidate(reader));
            }

            var settlements = new List<MySqlAuctionSettlementRecord>(candidates.Count);
            if (candidates.Count > 0)
            {
                session = _host.BeginSettlement(connection, transaction)
                    ?? throw new InvalidOperationException("The auction settlement host returned a null session.");
                foreach (MySqlAuctionSettlementCandidate candidate in candidates)
                {
                    uint taxRate = candidate.CurrencyType is >= 0 and <= 4
                        ? _host.GetAuctionTaxRate(candidate.CurrencyType)
                        : 0u;
                    long sellerTax = MySqlAuctionDB.CalculateSellerTax(candidate.LastBidPrice, taxRate);
                    int sellerProceeds = MySqlAuctionDB.SellerProceeds(candidate.LastBidPrice, taxRate);
                    MySqlAuctionStandardItemInfo? standardItem =
                        _host.FindStandardItem(candidate.DbIndex);
                    string itemName = standardItem?.Name ?? string.Empty;

                    if (candidate.CurrencyType is >= 0 and <= 4)
                    {
                        session.CreditSeller(
                            candidate.HumanName,
                            candidate.MakeIndex,
                            candidate.CurrencyType,
                            sellerProceeds,
                            itemName);
                    }

                    try
                    {
                        if (standardItem?.NeedIdentify == true)
                        {
                            session.AddItemTransferLog(new MySqlAuctionItemTransferLog(
                                MySqlAuctionItemTransferLogKind.Sell,
                                itemName,
                                candidate.MakeIndex,
                                candidate.HumanName,
                                candidate.LastBidder,
                                candidate.HumanName));
                            session.AddItemTransferLog(new MySqlAuctionItemTransferLog(
                                MySqlAuctionItemTransferLogKind.Buy,
                                itemName,
                                candidate.MakeIndex,
                                candidate.HumanName,
                                candidate.LastBidder,
                                candidate.LastBidder));
                        }

                        var scriptContext = new MySqlAuctionSettlementScriptContext(
                            itemName,
                            candidate.HumanName,
                            candidate.LastBidder,
                            candidate.StartingPrice,
                            candidate.SellingPrice,
                            candidate.LastBidPrice,
                            0,
                            candidate.CurrencyType,
                            Sold: true);
                        session.RunAuctionScriptIfOnline(
                            candidate.HumanName, MySqlAuctionDB.SellerSettlementScript, scriptContext);
                        session.RunAuctionScriptIfOnline(
                            candidate.LastBidder, MySqlAuctionDB.BuyerSettlementScript, scriptContext);
                    }
                    catch
                    {
                        // DoRun deliberately swallows log and NPC callback exceptions.
                    }

                    using (DbCommand markSold = MySqlAuctionDB
                               .BuildMarkAuctionSucceededCommand(candidate.AuctionId)
                               .CreateCommand(connection, transaction))
                    {
                        _ = markSold.ExecuteNonQuery();
                    }

                    settlements.Add(new MySqlAuctionSettlementRecord(
                        candidate.AuctionId,
                        candidate.HumanName,
                        candidate.LastBidder,
                        candidate.CurrencyType,
                        candidate.StartingPrice,
                        candidate.SellingPrice,
                        candidate.LastBidPrice,
                        taxRate,
                        sellerTax,
                        sellerProceeds,
                        candidate.DbIndex,
                        candidate.MakeIndex,
                        itemName));
                }
            }

            transaction.Commit();
            databaseCommitted = true;
            if (session is not null)
            {
                try
                {
                    session.Commit();
                }
                catch
                {
                    try
                    {
                        session.Rollback();
                    }
                    catch
                    {
                        // Preserve the session commit failure.
                    }
                    throw;
                }
            }
            return new MySqlAuctionRunResult(expired, settlements);
        }
        catch
        {
            if (!databaseCommitted)
            {
                TryRollback(transaction);
                if (session is not null)
                {
                    try
                    {
                        session.Rollback();
                    }
                    catch
                    {
                        // Preserve the original database or session failure.
                    }
                }
            }
            throw;
        }
        finally
        {
            session?.Dispose();
        }
    }

    /// <summary>
    /// Mirrors TAuctionDB.Run: exceptions are logged through MainOutMessage and
    /// the periodic callback itself does not throw.
    /// </summary>
    public void Run()
    {
        try
        {
            _ = RunSettlement();
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
        }
    }

    private int ExecutePageCountSafely(MySqlAuctionQueryPlan plan)
    {
        try
        {
            using DbConnection connection = OpenConnection();
            using DbCommand command = plan.CreateCommand(connection);
            int count = MySqlAuctionDB.NarrowInt32(command.ExecuteScalar());
            return MySqlAuctionDB.CalculatePageCount(count, plan.PageSize);
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return 0;
        }
    }

    private int ExecutePageCountSafely(MySqlAuctionCommandPlan plan)
    {
        try
        {
            using DbConnection connection = OpenConnection();
            using DbCommand command = plan.CreateCommand(connection);
            int count = MySqlAuctionDB.NarrowInt32(command.ExecuteScalar());
            return MySqlAuctionDB.CalculatePageCount(count, MySqlAuctionDB.AuctionPageCount);
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return 0;
        }
    }

    private int ExecuteCountSafely(MySqlAuctionCommandPlan plan)
    {
        try
        {
            using DbConnection connection = OpenConnection();
            using DbCommand command = plan.CreateCommand(connection);
            return MySqlAuctionDB.NarrowInt32(command.ExecuteScalar());
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return 0;
        }
    }

    private DbConnection OpenConnection()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(MySqlAuctionDatabase));
        DbConnection connection = _connectionFactory()
            ?? throw new InvalidOperationException("The auction connection factory returned null.");
        try
        {
            if (connection.State != ConnectionState.Open) connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static double DefaultToDelphiDateTime(object value)
    {
        if (value is DateTime dateTime) return dateTime.ToOADate();
        if (value is DateTimeOffset offset) return offset.DateTime.ToOADate();
        if (value is double doubleValue) return doubleValue;
        if (value is float floatValue) return floatValue;
        if (value is decimal decimalValue) return (double)decimalValue;
        if (value is sbyte or byte or short or ushort or int or uint or long or ulong)
            return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        throw new InvalidCastException(
            "A hosted date converter is required for provider value type " + value.GetType().FullName + ".");
    }

    private static void TryRollback(DbTransaction transaction)
    {
        try
        {
            transaction.Rollback();
        }
        catch
        {
            // Preserve the original command or commit failure.
        }
    }
}
