// Behavior slice port of GameOfGeeM2/M2Engine/SqliteAuctionDB.pas.
// The original class is a large TM2DataDB subclass tied to game globals and Delphi
// statement objects. This file ports the independently testable auction query,
// item-category, expiry and settlement rules; item payload persistence and online
// player/script integration remain host boundaries.
using System.Data.Common;
using System.Numerics;

namespace GameOfGeeM2.CSharp.M2Engine;

public enum AuctionItemGroup
{
    All = 0, Weapon, Dress, Helmet, Necklace, ArmRing, Ring, Belt, Boots, Fashion, Drug, Special, Other
}

public sealed record AuctionItemDescriptor(int StdMode, int Shape, int Overlap);

public static class AuctionItemClassifier
{
    /// <summary>Maps Grobal2.TStdItem fields to the legacy TItemGroup ordinal.</summary>
    public static AuctionItemGroup Classify(AuctionItemDescriptor item)
    {
        ArgumentNullException.ThrowIfNull(item);
        int mode = item.StdMode;
        int overlap = item.Overlap;
        bool isSpecialOverlap = overlap is 2 or 4 or 6;

        if (mode is 10 or 11) return AuctionItemGroup.Dress;
        if (mode is 5 or 6) return AuctionItemGroup.Weapon;
        if (mode is 28 or 30) return AuctionItemGroup.Special;
        if (mode is 19 or 20 or 21) return isSpecialOverlap ? AuctionItemGroup.Special : AuctionItemGroup.Necklace;
        if (mode is 15 or 78) return mode == 15 && isSpecialOverlap ? AuctionItemGroup.Special : AuctionItemGroup.Helmet;
        if (mode is 24 or 26) return isSpecialOverlap ? AuctionItemGroup.Special : AuctionItemGroup.ArmRing;
        if (mode is 22 or 23) return isSpecialOverlap ? AuctionItemGroup.Special : AuctionItemGroup.Ring;
        if (mode is 25 or 51 or 53 or 63 or 7 or 16 or 65 or 12 or 90 or 4) return AuctionItemGroup.Special;
        if (mode is 54 or 64) return AuctionItemGroup.Belt;
        if (mode is 52 or 62) return AuctionItemGroup.Boots;
        if (mode is >= 66 and <= 89) return AuctionItemGroup.Fashion;
        if (mode is 0 or 1 || mode == 3 && item.Shape == 12) return AuctionItemGroup.Drug;
        return AuctionItemGroup.Other;
    }
}

/// <summary>Filters accepted by the legacy public listing query.</summary>
public sealed record AuctionSearchOptions
{
    public string ItemName { get; init; } = string.Empty;
    public AuctionItemGroup ItemGroup { get; init; } = AuctionItemGroup.All;
    public string HumanName { get; init; } = string.Empty;
    public int Page { get; init; } = 1;
    public int ExcludedAuctionId { get; init; }
    /// <summary>Six low bits select the corresponding configured item colors.</summary>
    public int ItemColorMask { get; init; }
    public IReadOnlyList<int> ConfiguredColors { get; init; } = new[] { 0, 1, 2, 3, 4, 5 };
    /// <summary>0: newest, 1: current bid, 2: buyout price, 3: time remaining.</summary>
    public int SortField { get; init; }
    public bool SortAscending { get; init; }
    /// <summary>Legacy UI value; 0 means any currency, otherwise selected value minus one.</summary>
    public int MoneyType { get; init; }
    public uint MinPrice { get; init; }
    public uint MaxPrice { get; init; }
    public int PageSize { get; init; } = 7;
}

public readonly record struct AuctionSqlParameter(string Name, object Value);
public sealed record AuctionSqlQuery(string CommandText, IReadOnlyList<AuctionSqlParameter> Parameters);

/// <summary>The three values stored in AuctionData.TradingStatus.</summary>
public static class AuctionTradingStatus
{
    public const int Active = 0;
    public const int ClosedWithoutSale = 1;
    public const int Sold = 2;
}

public sealed record AuctionAddItemRequest(
    string HumanName,
    int AuctionTime,
    int StartingPrice,
    int SellingPrice,
    int CurrencyType,
    AuctionItemDescriptor ItemDescriptor,
    string ItemDbName,
    byte StandardItemColor,
    byte UserItemColor = 0,
    bool UseCustomName = false,
    string CustomItemName = "");

/// <summary>
/// Persists the full UserItem/Items payload for an auction. Implementations must
/// use the supplied connection and transaction so the listing header, Items row,
/// and the eight child item tables commit or roll back together.
/// </summary>
public interface IAuctionItemPersistence<in TItem>
{
    Task SaveAsync(
        DbConnection connection,
        DbTransaction transaction,
        int auctionId,
        int itemType,
        int itemIndex,
        TItem item,
        CancellationToken cancellationToken);
}

public enum AuctionRetrievalRole
{
    Seller,
    Buyer
}

public sealed record AuctionStandardItemInfo(string Name, bool NeedIdentify);

public enum AuctionItemTransferLogKind
{
    Sell,
    Buy
}

public sealed record AuctionItemTransferLog(
    AuctionItemTransferLogKind Kind,
    string ItemName,
    int MakeIndex,
    string SellerName,
    string BuyerName,
    string PlayerName);

public sealed record AuctionSettlementScriptContext(
    string ItemName,
    string SellerName,
    string BuyerName,
    uint StartingPrice,
    uint SellingPrice,
    int FinalPrice,
    int InvalidPrice,
    int CurrencyType,
    bool Sold);

public sealed record AuctionSettlementCandidate(
    int AuctionId,
    string HumanName,
    int CurrencyType,
    uint StartingPrice,
    uint SellingPrice,
    string LastBidder,
    int LastBidPrice,
    int DbIndex,
    int MakeIndex);

public sealed record AuctionSettlementRecord(
    int AuctionId,
    string SellerName,
    string BuyerName,
    int CurrencyType,
    uint StartingPrice,
    uint SellingPrice,
    int FinalPrice,
    int TaxRatePercent,
    long SellerProceeds,
    int DbIndex,
    int MakeIndex,
    string ItemName);

public sealed record AuctionRunResult(
    int ExpiredUnbidCount,
    IReadOnlyList<AuctionSettlementRecord> Settlements);

/// <summary>
/// Transactional adapter for external player balances, currency/item logs, and
/// NPC script callbacks. A session may stage effects or write through the supplied
/// SQLite transaction. Until Commit it must retain enough state to undo all
/// CreditSeller/log/script work when Rollback is called. Commit runs only after
/// the SQLite transaction has committed. Because SQLite and external player/log
/// systems are separate write domains, Commit should be idempotent or backed by a
/// durable outbox; if Commit fails, SQLite stays committed and Rollback is only
/// a best-effort compensation.
/// </summary>
public interface ISqliteAuctionSettlementSession : IDisposable
{
    void CreditSeller(string sellerName, int makeIndex, int currencyType, int amount, string itemName);
    void AddItemTransferLog(AuctionItemTransferLog entry);
    void RunAuctionScriptIfOnline(string playerName, string scriptLabel, AuctionSettlementScriptContext context);
    void Commit();
    void Rollback();
}

public interface ISqliteAuctionSettlementHost
{
    int GetTaxRatePercent(int currencyType);
    AuctionStandardItemInfo? FindStandardItem(int dbIndex);
    ISqliteAuctionSettlementSession BeginSettlement(DbConnection connection, DbTransaction transaction);
}

public sealed record AuctionListing(
    int AuctionId,
    string HumanName,
    long AddUnixTime,
    int AuctionHours,
    long TimeLeftSeconds,
    uint StartingPrice,
    uint SellingPrice,
    int CurrencyType,
    int LastBidPrice,
    string LastBidder,
    int TradingStatus,
    bool IsItemGive,
    bool IsAttention);

/// <summary>
/// Builds and executes the SQLite listing queries from TSqliteAuctionDB. All dynamic
/// values use parameters; only validated enum/order expressions are interpolated.
/// </summary>
public static class SqliteAuctionDB
{
    public const int AuctionItemType = 5;
    public const int DefaultPageSize = 7;
    public const string SellerSettlementScript = "@AuctionSellItem";
    public const string BuyerSettlementScript = "@AuctionBuyItem";

    public static AuctionSqlQuery BuildMaxAuctionIdQuery() => new(
        "SELECT ifnull(Max(AuctionID), 0) + 1 FROM AuctionData;",
        Array.Empty<AuctionSqlParameter>());

    public static AuctionSqlQuery BuildInsertAuctionItemQuery(
        int auctionId,
        string humanName,
        AuctionItemGroup itemGroup,
        int itemColor,
        int auctionTime,
        int startingPrice,
        int sellingPrice,
        int currencyType,
        string itemDbName,
        string itemName) => new(
            "INSERT INTO AuctionData(AuctionID, HumanName, ItemGroup, ItemColor, AuctionTime, " +
            "StartingPrice, SellingPrice, CurrencyType, ItemDBName, ItemName) " +
            "VALUES(@auctionId, @humanName, @itemGroup, @itemColor, @auctionTime, " +
            "@startingPrice, @sellingPrice, @currencyType, @itemDbName, @itemName);",
            new AuctionSqlParameter[]
            {
                new("@auctionId", auctionId),
                new("@humanName", humanName),
                new("@itemGroup", (int)itemGroup),
                new("@itemColor", itemColor),
                new("@auctionTime", auctionTime),
                new("@startingPrice", startingPrice),
                new("@sellingPrice", sellingPrice),
                new("@currencyType", currencyType),
                new("@itemDbName", itemDbName),
                new("@itemName", itemName)
            });

    public static AuctionSqlQuery BuildExpireUnbidItemsQuery(long nowUnixSeconds) => new(
        "UPDATE AuctionData SET TradingStatus = 1 WHERE length(ifnull(LastBidder, '')) = 0 " +
        "AND ifnull(TradingStatus, 0) = 0 " +
        "AND ((AddDateTime + AuctionTime * 3600) - @now) <= 0;",
        new[] { new AuctionSqlParameter("@now", nowUnixSeconds) });

    public static AuctionSqlQuery BuildSettlementCandidatesQuery(long nowUnixSeconds) => new(
        "SELECT A.AuctionID, A.HumanName, A.CurrencyType, A.StartingPrice, A.SellingPrice, " +
        "A.LastBidder, A.LastBidPrice, B.DBIndex, B.MakeIndex " +
        "FROM AuctionData A, Items B " +
        "WHERE (A.AuctionID = B.ParentID) AND (B.ItemType = @itemType) AND (B.ItemIndex = 0) " +
        "AND (length(ifnull(A.LastBidder, '')) > 0) AND (ifnull(A.TradingStatus, 0) = 0) " +
        "AND ((A.AddDateTime + A.AuctionTime * 3600) - @now) <= 0 " +
        "ORDER BY A.AuctionID ASC, B.ItemIndex ASC;",
        new AuctionSqlParameter[]
        {
            new("@itemType", AuctionItemType),
            new("@now", nowUnixSeconds)
        });

    public static AuctionSqlQuery BuildMarkAuctionSoldQuery(int auctionId) => new(
        "UPDATE AuctionData SET TradingStatus = 2 WHERE AuctionID = @auctionId AND ifnull(TradingStatus, 0) = 0;",
        new[] { new AuctionSqlParameter("@auctionId", auctionId) });

    public static AuctionSqlQuery BuildInsertAttentionItemQuery(string humanName, int auctionId) => new(
        "INSERT INTO AuctionAttention(HumanName, AuctionID) VALUES(@humanName, @auctionId);",
        new AuctionSqlParameter[]
        {
            new("@humanName", humanName),
            new("@auctionId", auctionId)
        });

    public static AuctionSqlQuery BuildGuardedBidQuery(
        string humanName,
        int price,
        int auctionId,
        long nowUnixSeconds,
        bool buyNow)
    {
        string finalStatus = buyNow ? ", TradingStatus = 2" : string.Empty;
        string priceClause = buyNow
            ? "@price = SellingPrice"
            : "@price >= StartingPrice AND @price > ifnull(LastBidPrice, 0) AND @price < SellingPrice";
        return new(
            "UPDATE AuctionData SET LastBidder = @humanName, LastBidPrice = @price, LastBidTime = @now" +
            finalStatus + " WHERE AuctionID = @auctionId AND ifnull(TradingStatus, 0) = 0 " +
            "AND ifnull(IsItemGive, 0) = 0 AND HumanName <> @humanName " +
            "AND ((AddDateTime + AuctionTime * 3600) - @now) > 0 AND " + priceClause + ";",
            new AuctionSqlParameter[]
            {
                new("@humanName", humanName),
                new("@price", price),
                new("@now", nowUnixSeconds),
                new("@auctionId", auctionId)
            });
    }

    public static AuctionSqlQuery BuildCancelActiveAuctionQuery(
        string humanName,
        int auctionId,
        long nowUnixSeconds) => new(
            "UPDATE AuctionData SET TradingStatus = 1 WHERE AuctionID = @auctionId " +
            "AND HumanName = @humanName AND ifnull(TradingStatus, 0) = 0 " +
            "AND length(ifnull(LastBidder, '')) = 0 AND ifnull(IsItemGive, 0) = 0 " +
            "AND ((AddDateTime + AuctionTime * 3600) - @now) > 0;",
            new AuctionSqlParameter[]
            {
                new("@auctionId", auctionId),
                new("@humanName", humanName),
                new("@now", nowUnixSeconds)
            });

    public static AuctionSqlQuery BuildRetrieveAuctionItemQuery(
        AuctionRetrievalRole role,
        string humanName,
        int auctionId,
        long nowUnixSeconds)
    {
        if (role == AuctionRetrievalRole.Seller)
        {
            return new(
                "UPDATE AuctionData SET IsItemGive = 1 WHERE AuctionID = @auctionId " +
                "AND HumanName = @humanName AND ifnull(IsItemGive, 0) = 0 " +
                "AND length(ifnull(LastBidder, '')) = 0 " +
                "AND (ifnull(TradingStatus, 0) = 1 OR (ifnull(TradingStatus, 0) = 0 " +
                "AND ((AddDateTime + AuctionTime * 3600) - @now) <= 0));",
                new AuctionSqlParameter[]
                {
                    new("@auctionId", auctionId),
                    new("@humanName", humanName),
                    new("@now", nowUnixSeconds)
                });
        }

        if (role == AuctionRetrievalRole.Buyer)
        {
            return new(
                "UPDATE AuctionData SET IsItemGive = 1 WHERE AuctionID = @auctionId " +
                "AND LastBidder = @humanName AND ifnull(TradingStatus, 0) = 2 " +
                "AND ifnull(IsItemGive, 0) = 0;",
                new AuctionSqlParameter[]
                {
                    new("@auctionId", auctionId),
                    new("@humanName", humanName)
                });
        }

        throw new ArgumentOutOfRangeException(nameof(role));
    }

    public static AuctionSqlQuery BuildDeleteAuctionItemPreflightQuery(string humanName, int auctionId) => new(
        "SELECT 1 FROM AuctionData WHERE AuctionID = @auctionId AND HumanName = @humanName " +
        "AND ifnull(IsItemGive, 0) = 1 LIMIT 1;",
        new AuctionSqlParameter[]
        {
            new("@auctionId", auctionId),
            new("@humanName", humanName)
        });

    public static IReadOnlyList<AuctionSqlQuery> BuildDeleteAuctionItemQueries(int auctionId)
    {
        string[] itemTables =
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
        var queries = new List<AuctionSqlQuery>(itemTables.Length + 2);
        foreach (string table in itemTables)
        {
            queries.Add(new(
                "DELETE FROM " + table + " WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex;",
                new AuctionSqlParameter[]
                {
                    new("@parentId", auctionId),
                    new("@itemType", AuctionItemType),
                    new("@itemIndex", 0)
                }));
        }
        queries.Add(new(
            "DELETE FROM AuctionAttention WHERE AuctionID = @auctionId;",
            new[] { new AuctionSqlParameter("@auctionId", auctionId) }));
        queries.Add(new(
            "DELETE FROM AuctionData WHERE AuctionID = @auctionId;",
            new[] { new AuctionSqlParameter("@auctionId", auctionId) }));
        return queries;
    }

    public static AuctionSqlQuery BuildAuctionOwnerRenameQuery(string oldName, string newName) => new(
        "UPDATE AuctionData SET HumanName = @newName WHERE HumanName = @oldName;",
        new AuctionSqlParameter[]
        {
            new("@newName", newName),
            new("@oldName", oldName)
        });

    public static AuctionSqlQuery BuildAuctionLastBidderRenameQuery(string oldName, string newName) => new(
        "UPDATE AuctionData SET LastBidder = @newName WHERE LastBidder = @oldName;",
        new AuctionSqlParameter[]
        {
            new("@newName", newName),
            new("@oldName", oldName)
        });

    public static AuctionSqlQuery BuildAuctionAttentionRenameQuery(string oldName, string newName) => new(
        "UPDATE AuctionAttention SET HumanName = @newName WHERE HumanName = @oldName;",
        new AuctionSqlParameter[]
        {
            new("@newName", newName),
            new("@oldName", oldName)
        });

    public static AuctionSqlQuery BuildActiveListingsQuery(AuctionSearchOptions options)
    {
        Validate(options);
        var parameters = new List<AuctionSqlParameter>
        {
            new("@human", options.HumanName),
            new("@excludedAuctionId", options.ExcludedAuctionId)
        };
        var where = BuildActiveWhere(options, parameters);
        string sql = "SELECT A.AuctionID, A.HumanName, A.AddDateTime, A.AuctionTime, " +
            "((A.AddDateTime + A.AuctionTime * 3600) - CAST(strftime('%s','now') AS INTEGER)) AS TimeLeft, " +
            "A.StartingPrice, A.SellingPrice, A.CurrencyType, A.LastBidPrice, A.LastBidder, " +
            "A.TradingStatus, A.IsItemGive, " +
            "ifnull((SELECT 1 FROM AuctionAttention WHERE AuctionID = A.AuctionID AND HumanName = @human), 0) AS IsAttention " +
            "FROM AuctionData A WHERE " + where + " ORDER BY " + GetOrderBy(options.SortField, options.SortAscending) +
            " LIMIT @limit OFFSET @offset;";
        parameters.Add(new("@limit", options.PageSize));
        parameters.Add(new("@offset", checked((options.Page - 1) * options.PageSize)));
        return new(sql, parameters);
    }

    public static AuctionSqlQuery BuildActiveCountQuery(AuctionSearchOptions options)
    {
        Validate(options);
        var parameters = new List<AuctionSqlParameter>();
        string where = BuildActiveWhere(options, parameters, includeExcludedId: false);
        return new("SELECT COUNT(*) FROM AuctionData A WHERE " + where + ";", parameters);
    }

    public static AuctionSqlQuery BuildMyListingsQuery(string humanName, int page, int pageSize = DefaultPageSize)
    {
        ValidatePaging(page, pageSize);
        return new(
            "SELECT AuctionID, HumanName, AddDateTime, AuctionTime, " +
            "((AddDateTime + AuctionTime * 3600) - CAST(strftime('%s','now') AS INTEGER)) AS TimeLeft, " +
            "StartingPrice, SellingPrice, CurrencyType, LastBidPrice, LastBidder, TradingStatus, IsItemGive " +
            "FROM AuctionData WHERE HumanName = @human ORDER BY AuctionID DESC LIMIT @limit OFFSET @offset;",
            new AuctionSqlParameter[]
            {
                new("@human", humanName), new("@limit", pageSize), new("@offset", checked((page - 1) * pageSize))
            });
    }

    public static AuctionSqlQuery BuildMyListingsCountQuery(string humanName) => new(
        "SELECT COUNT(*) FROM AuctionData WHERE HumanName = @human;",
        new[] { new AuctionSqlParameter("@human", humanName) });

    public static AuctionSqlQuery BuildMyAttentionQuery(string humanName, int page, int pageSize = DefaultPageSize)
    {
        ValidatePaging(page, pageSize);
        return new(
            "SELECT AuctionID FROM AuctionAttention WHERE HumanName = @human ORDER BY Time DESC LIMIT @limit OFFSET @offset;",
            new AuctionSqlParameter[]
            {
                new("@human", humanName), new("@limit", pageSize), new("@offset", checked((page - 1) * pageSize))
            });
    }

    public static AuctionSqlQuery BuildMyAttentionCountQuery(string humanName) => new(
        "SELECT COUNT(*) FROM AuctionAttention WHERE HumanName = @human;",
        new[] { new AuctionSqlParameter("@human", humanName) });

    public static AuctionSqlQuery BuildAuctionInfoQuery(int auctionId) => new(
        "SELECT HumanName, AddDateTime, AuctionTime, " +
        "((AddDateTime + AuctionTime * 3600) - CAST(strftime('%s','now') AS INTEGER)) AS TimeLeft, " +
        "StartingPrice, SellingPrice, CurrencyType, LastBidPrice, LastBidder, TradingStatus, IsItemGive " +
        "FROM AuctionData WHERE AuctionID = @auctionId;",
        new[] { new AuctionSqlParameter("@auctionId", auctionId) });

    public static AuctionSqlQuery BuildAuctioningCountQuery(string humanName) => new(
        "SELECT COUNT(*) FROM AuctionData WHERE HumanName = @human AND ifnull(TradingStatus, 0) = 0 " +
        "AND (AddDateTime + AuctionTime * 3600) - CAST(strftime('%s','now') AS INTEGER) > 0;",
        new[] { new AuctionSqlParameter("@human", humanName) });

    public static AuctionSqlQuery BuildSellFailNotRetrievedCountQuery(string humanName) => new(
        "SELECT COUNT(*) FROM AuctionData WHERE HumanName = @human AND IsItemGive = 0 AND " +
        "(((length(ifnull(LastBidder, '')) = 0) AND ifnull(TradingStatus, 0) = 0 AND " +
        "(AddDateTime + AuctionTime * 3600) - CAST(strftime('%s','now') AS INTEGER) <= 0) OR ifnull(TradingStatus, 0) = 1);",
        new[] { new AuctionSqlParameter("@human", humanName) });

    public static AuctionSqlQuery BuildWonNotRetrievedCountQuery(string humanName) => new(
        "SELECT COUNT(*) FROM AuctionData WHERE ifnull(TradingStatus, 0) = 2 AND IsItemGive = 0 AND LastBidder = @human;",
        new[] { new AuctionSqlParameter("@human", humanName) });

    public static AuctionSqlQuery BuildAttentionExistsQuery(string humanName, int auctionId) => new(
        "SELECT 1 FROM AuctionAttention WHERE HumanName = @human AND AuctionID = @auctionId LIMIT 1;",
        new AuctionSqlParameter[] { new("@human", humanName), new("@auctionId", auctionId) });

    public static AuctionSqlQuery BuildAddAttentionQuery(string humanName, int auctionId) => new(
        "INSERT INTO AuctionAttention(HumanName, AuctionID) SELECT @human, @auctionId " +
        "WHERE NOT EXISTS (SELECT 1 FROM AuctionAttention WHERE HumanName = @human AND AuctionID = @auctionId);",
        new AuctionSqlParameter[] { new("@human", humanName), new("@auctionId", auctionId) });

    public static AuctionSqlQuery BuildDeleteAttentionQuery(string humanName, int auctionId) => new(
        "DELETE FROM AuctionAttention WHERE HumanName = @human AND AuctionID = @auctionId;",
        new AuctionSqlParameter[] { new("@human", humanName), new("@auctionId", auctionId) });

    public static AuctionSqlQuery BuildBidQuery(string humanName, int price, int auctionId, bool buyNow) => new(
        "INSERT INTO AuctionAttention(HumanName, AuctionID) SELECT @human, @auctionId " +
        "WHERE NOT EXISTS (SELECT 1 FROM AuctionAttention WHERE HumanName = @human AND AuctionID = @auctionId);" +
        (buyNow
            ? "UPDATE AuctionData SET LastBidder = @human, LastBidPrice = @price, LastBidTime = CAST(strftime('%s','now') AS INTEGER), TradingStatus = 2 WHERE AuctionID = @auctionId;"
            : "UPDATE AuctionData SET LastBidder = @human, LastBidPrice = @price, LastBidTime = CAST(strftime('%s','now') AS INTEGER) WHERE AuctionID = @auctionId;"),
        new AuctionSqlParameter[]
        {
            new("@human", humanName), new("@price", price), new("@auctionId", auctionId)
        });

    public static AuctionSqlQuery BuildCancelAuctionQuery(string humanName, int auctionId) => new(
        "UPDATE AuctionData SET TradingStatus = 1 WHERE AuctionID = @auctionId AND HumanName = @human;",
        new AuctionSqlParameter[] { new("@auctionId", auctionId), new("@human", humanName) });

    public static AuctionSqlQuery BuildMarkRetrievedQuery(int auctionId) => new(
        "UPDATE AuctionData SET IsItemGive = 1 WHERE AuctionID = @auctionId;",
        new[] { new AuctionSqlParameter("@auctionId", auctionId) });

    public static async Task<int> AddAuctionItemAsync<TItem>(
        DbConnection connection,
        AuctionAddItemRequest request,
        TItem item,
        IAuctionItemPersistence<TItem> persistence,
        Func<string, string> processItemName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.ItemDescriptor);
        ArgumentNullException.ThrowIfNull(request.ItemDbName);
        ArgumentNullException.ThrowIfNull(persistence);
        ArgumentNullException.ThrowIfNull(processItemName);
        ValidateRequiredName(request.HumanName, nameof(request));
        if (request.AuctionTime <= 0) throw new ArgumentOutOfRangeException(nameof(request), "AuctionTime must be positive.");
        if (request.StartingPrice < 0) throw new ArgumentOutOfRangeException(nameof(request), "StartingPrice cannot be negative.");
        if (request.SellingPrice < 0) throw new ArgumentOutOfRangeException(nameof(request), "SellingPrice cannot be negative.");
        if (request.CurrencyType < 0) throw new ArgumentOutOfRangeException(nameof(request), "CurrencyType cannot be negative.");
        EnsureOpen(connection);

        string itemName = string.Empty;
        if (request.UseCustomName && !string.IsNullOrEmpty(request.CustomItemName))
        {
            itemName = processItemName(request.CustomItemName)
                ?? throw new InvalidOperationException("processItemName returned null.");
        }

        AuctionItemGroup itemGroup = AuctionItemClassifier.Classify(request.ItemDescriptor);
        int itemColor = request.UserItemColor > 0 ? request.UserItemColor : request.StandardItemColor;

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            long nextId = await ExecuteScalarInt64Async(
                connection, transaction, BuildMaxAuctionIdQuery(), cancellationToken).ConfigureAwait(false);
            if (nextId <= 0 || nextId > int.MaxValue)
                throw new InvalidOperationException("AuctionID allocator returned an out-of-range value.");
            int auctionId = (int)nextId;

            int inserted = await ExecuteNonQueryAsync(
                connection,
                transaction,
                BuildInsertAuctionItemQuery(
                    auctionId,
                    request.HumanName,
                    itemGroup,
                    itemColor,
                    request.AuctionTime,
                    request.StartingPrice,
                    request.SellingPrice,
                    request.CurrencyType,
                    request.ItemDbName,
                    itemName),
                cancellationToken).ConfigureAwait(false);
            if (inserted != 1)
                throw new InvalidOperationException("Inserting the auction header did not affect one row.");

            await persistence.SaveAsync(
                connection,
                transaction,
                auctionId,
                AuctionItemType,
                0,
                item,
                cancellationToken).ConfigureAwait(false);

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return auctionId;
        }
        catch
        {
            await SafeRollbackAsync(transaction).ConfigureAwait(false);
            throw;
        }
    }

    public static async Task<bool> CancelAuctionItemAsync(
        DbConnection connection,
        string humanName,
        int auctionId,
        CancellationToken cancellationToken = default)
    {
        ValidateOperationArguments(connection, humanName, auctionId);
        long now = await ReadDatabaseUnixTimeAsync(connection, null, cancellationToken).ConfigureAwait(false);
        int affected = await ExecuteNonQueryAsync(
            connection,
            null,
            BuildCancelActiveAuctionQuery(humanName, auctionId, now),
            cancellationToken).ConfigureAwait(false);
        return affected == 1;
    }

    public static async Task<bool> RetrieveAuctionItemAsync(
        DbConnection connection,
        AuctionRetrievalRole role,
        string humanName,
        int auctionId,
        CancellationToken cancellationToken = default)
    {
        ValidateOperationArguments(connection, humanName, auctionId);
        long now = await ReadDatabaseUnixTimeAsync(connection, null, cancellationToken).ConfigureAwait(false);
        int affected = await ExecuteNonQueryAsync(
            connection,
            null,
            BuildRetrieveAuctionItemQuery(role, humanName, auctionId, now),
            cancellationToken).ConfigureAwait(false);
        return affected == 1;
    }

    public static async Task<bool> DeleteAuctionItemAsync(
        DbConnection connection,
        string humanName,
        int auctionId,
        CancellationToken cancellationToken = default)
    {
        ValidateOperationArguments(connection, humanName, auctionId);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            object? preflight = await ExecuteScalarAsync(
                connection,
                transaction,
                BuildDeleteAuctionItemPreflightQuery(humanName, auctionId),
                cancellationToken).ConfigureAwait(false);
            if (preflight is null or DBNull)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return false;
            }

            IReadOnlyList<AuctionSqlQuery> queries = BuildDeleteAuctionItemQueries(auctionId);
            for (int i = 0; i < queries.Count; i++)
            {
                int affected = await ExecuteNonQueryAsync(
                    connection, transaction, queries[i], cancellationToken).ConfigureAwait(false);
                if (i == queries.Count - 1 && affected != 1)
                    throw new InvalidOperationException("Deleting the auction header did not affect one row.");
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            await SafeRollbackAsync(transaction).ConfigureAwait(false);
            throw;
        }
    }

    public static async Task<bool> AddAttentionItemAsync(
        DbConnection connection,
        string humanName,
        int auctionId,
        CancellationToken cancellationToken = default)
    {
        ValidateOperationArguments(connection, humanName, auctionId);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await AttentionExistsAsync(connection, transaction, humanName, auctionId, cancellationToken).ConfigureAwait(false))
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return false;
            }

            int inserted = await ExecuteNonQueryAsync(
                connection,
                transaction,
                BuildInsertAttentionItemQuery(humanName, auctionId),
                cancellationToken).ConfigureAwait(false);
            if (inserted != 1)
                throw new InvalidOperationException("Inserting attention did not affect one row.");
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            await SafeRollbackAsync(transaction).ConfigureAwait(false);
            throw;
        }
    }

    public static async Task<bool> DeleteAttentionItemAsync(
        DbConnection connection,
        string humanName,
        int auctionId,
        CancellationToken cancellationToken = default)
    {
        ValidateOperationArguments(connection, humanName, auctionId);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!await AttentionExistsAsync(connection, transaction, humanName, auctionId, cancellationToken).ConfigureAwait(false))
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return false;
            }

            int deleted = await ExecuteNonQueryAsync(
                connection,
                transaction,
                BuildDeleteAttentionQuery(humanName, auctionId),
                cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return deleted == 1;
        }
        catch
        {
            await SafeRollbackAsync(transaction).ConfigureAwait(false);
            throw;
        }
    }

    public static async Task<bool> JoinItemBidAsync(
        DbConnection connection,
        string humanName,
        int auctionId,
        int price,
        bool buyNow,
        CancellationToken cancellationToken = default)
    {
        ValidateOperationArguments(connection, humanName, auctionId);
        if (price < 0) throw new ArgumentOutOfRangeException(nameof(price));

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            long now = await ReadDatabaseUnixTimeAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
            if (!await AttentionExistsAsync(connection, transaction, humanName, auctionId, cancellationToken).ConfigureAwait(false))
            {
                int insertedAttention = await ExecuteNonQueryAsync(
                    connection,
                    transaction,
                    BuildInsertAttentionItemQuery(humanName, auctionId),
                    cancellationToken).ConfigureAwait(false);
                if (insertedAttention != 1)
                    throw new InvalidOperationException("Inserting bid attention did not affect one row.");
            }

            int updated = await ExecuteNonQueryAsync(
                connection,
                transaction,
                BuildGuardedBidQuery(humanName, price, auctionId, now, buyNow),
                cancellationToken).ConfigureAwait(false);
            if (updated != 1)
            {
                await SafeRollbackAsync(transaction).ConfigureAwait(false);
                return false;
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            await SafeRollbackAsync(transaction).ConfigureAwait(false);
            throw;
        }
    }

    public static async Task<bool> RenameHumanAsync(
        DbConnection connection,
        string oldName,
        string newName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ValidateRequiredName(oldName, nameof(oldName));
        ValidateRequiredName(newName, nameof(newName));
        EnsureOpen(connection);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await ExecuteNonQueryAsync(
                connection, transaction, BuildAuctionOwnerRenameQuery(oldName, newName), cancellationToken).ConfigureAwait(false);
            await ExecuteNonQueryAsync(
                connection, transaction, BuildAuctionLastBidderRenameQuery(oldName, newName), cancellationToken).ConfigureAwait(false);
            await ExecuteNonQueryAsync(
                connection, transaction, BuildAuctionAttentionRenameQuery(oldName, newName), cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            await SafeRollbackAsync(transaction).ConfigureAwait(false);
            throw;
        }
    }

    public static Task<AuctionRunResult> DoRunAsync(
        DbConnection connection,
        ISqliteAuctionSettlementHost host,
        CancellationToken cancellationToken = default) =>
        RunSettlementAsync(connection, host, fixedNowUnixSeconds: null, cancellationToken);

    /// <summary>
    /// Runs settlement against an explicit database-time snapshot. Hosts should
    /// normally prefer DoRunAsync; this overload provides deterministic time-boundary
    /// handling for replay and validation.
    /// </summary>
    public static Task<AuctionRunResult> DoRunAtAsync(
        DbConnection connection,
        ISqliteAuctionSettlementHost host,
        long unixTimeSeconds,
        CancellationToken cancellationToken = default) =>
        RunSettlementAsync(connection, host, unixTimeSeconds, cancellationToken);

    /// <summary>Returns the page count using the same seven-row default as the Delphi unit.</summary>
    public static async Task<int> GetActivePageCountAsync(
        DbConnection connection,
        AuctionSearchOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var query = BuildActiveCountQuery(options);
        await using var command = CreateCommand(connection, query);
        object? value = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
        long count = value is null or DBNull ? 0 : Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
        int pageSize = options.PageSize > 0 ? options.PageSize : DefaultPageSize;
        return checked((int)((count + pageSize - 1) / pageSize));
    }

    public static async Task<IReadOnlyList<AuctionListing>> QueryActiveListingsAsync(
        DbConnection connection,
        AuctionSearchOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var query = BuildActiveListingsQuery(options);
        await using var command = CreateCommand(connection, query);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var results = new List<AuctionListing>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            results.Add(new AuctionListing(
                GetInt32(reader, 0), GetText(reader, 1), GetInt64(reader, 2), GetInt32(reader, 3), GetInt64(reader, 4),
                GetUInt32(reader, 5), GetUInt32(reader, 6), GetInt32(reader, 7), GetInt32(reader, 8), GetText(reader, 9),
                GetInt32(reader, 10), GetInt32(reader, 11) != 0, GetInt32(reader, 12) != 0));
        }
        return results;
    }

    /// <summary>Builds the legacy expiration sweep: expired, unbid active items become status 1.</summary>
    public static string ExpireUnbidItemsSql =>
        "UPDATE AuctionData SET TradingStatus = 1 WHERE length(ifnull(LastBidder, '')) = 0 " +
        "AND ifnull(TradingStatus, 0) = 0 " +
        "AND ((AddDateTime + AuctionTime * 3600) - CAST(strftime('%s','now') AS INTEGER)) <= 0;";

    /// <summary>Legacy rate calculation uses Delphi Round (banker's rounding).</summary>
    public static long SellerProceeds(int lastBidPrice, int taxRatePercent)
    {
        if (taxRatePercent < 0) throw new ArgumentOutOfRangeException(nameof(taxRatePercent));
        long tax = RoundWin32ExtendedRate(lastBidPrice, taxRatePercent);
        return lastBidPrice - tax;
    }

    // M2Server is a Win32 Delphi program. `LastBidPrice / 100 * rate` is evaluated
    // as two separately rounded 80-bit Extended operations before Round converts
    // to Int64. Using a C# double can cross an exact half-way value (59/100*50 is
    // 29.499999999999996 in Win32 Extended, while binary64 produces 29.5).
    private static long RoundWin32ExtendedRate(int value, int rate)
    {
        Binary80Value divided = Binary80Value.FromRational(value, 100);
        return divided.Multiply(rate).RoundToInt64();
    }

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

            BigInteger numerator = (BigInteger)Significand * BigInteger.Abs((long)integer);
            BigInteger denominator = BigInteger.One;
            if (Exponent >= 0)
                numerator <<= Exponent;
            else
                denominator <<= -Exponent;

            Binary80Value product = FromRational(numerator, denominator);
            return product with { Negative = Negative ^ (integer < 0) };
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

    /// <summary>Replicates the in-memory currency caps used when settling a live character.</summary>
    public static uint AddCurrencyWithCap(uint current, long amount, uint maximum = uint.MaxValue)
    {
        long value = (long)current + amount;
        if (value > maximum) value = maximum;
        // M2Server is built with Delphi range checking disabled (M2Server.cfg -$R-).
        // Assigning a negative Int64 to a LongWord therefore keeps the low 32 bits,
        // rather than clamping the result to zero.
        return unchecked((uint)value);
    }

    private static string BuildActiveWhere(
        AuctionSearchOptions options,
        List<AuctionSqlParameter> parameters,
        bool includeExcludedId = true)
    {
        // TAuctionDB.QueryAllItems/GetAllItemsPageCount normalize a bounded range
        // before entering this SQLite subclass: when both endpoints are nonzero and
        // reversed, Delphi swaps them instead of returning an empty result.
        uint minPrice = options.MinPrice;
        uint maxPrice = options.MaxPrice;
        if (minPrice != 0 && maxPrice != 0 && minPrice > maxPrice)
            (minPrice, maxPrice) = (maxPrice, minPrice);

        var conditions = new List<string>
        {
            "ifnull(A.TradingStatus, 0) = 0",
            "(A.AddDateTime + A.AuctionTime * 3600) - CAST(strftime('%s','now') AS INTEGER) > 0"
        };
        if (includeExcludedId)
        {
            conditions.Add("A.AuctionID <> @excludedAuctionId");
        }
        if (options.ItemGroup != AuctionItemGroup.All)
        {
            conditions.Add("A.ItemGroup = @itemGroup");
            parameters.Add(new("@itemGroup", (int)options.ItemGroup));
        }
        if (options.ItemColorMask != 0)
        {
            var colorNames = new List<string>();
            for (int i = 0; i < 6 && i < options.ConfiguredColors.Count; i++)
            {
                if ((options.ItemColorMask & (1 << i)) == 0) continue;
                string parameter = "@color" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                colorNames.Add(parameter);
                parameters.Add(new(parameter, options.ConfiguredColors[i]));
            }
            if (colorNames.Count > 0) conditions.Add("A.ItemColor IN (" + string.Join(", ", colorNames) + ")");
        }
        if (options.MoneyType > 0)
        {
            conditions.Add("A.CurrencyType = @currencyType");
            parameters.Add(new("@currencyType", options.MoneyType - 1));
        }
        if (minPrice > 0)
        {
            conditions.Add("A.SellingPrice >= @minPrice");
            parameters.Add(new("@minPrice", minPrice));
        }
        if (maxPrice > 0)
        {
            conditions.Add("A.SellingPrice <= @maxPrice");
            parameters.Add(new("@maxPrice", maxPrice));
        }
        if (!string.IsNullOrEmpty(options.ItemName))
        {
            conditions.Add("(A.ItemDBName LIKE @itemName OR A.ItemName LIKE @itemName)");
            parameters.Add(new("@itemName", "%" + options.ItemName + "%"));
        }
        return string.Join(" AND ", conditions);
    }

    private static string GetOrderBy(int field, bool ascending)
    {
        string direction = ascending ? " ASC" : " DESC";
        return field switch
        {
            0 => "A.AuctionID DESC",
            1 => "ifnull(A.LastBidPrice, A.StartingPrice)" + direction,
            2 => "A.SellingPrice" + direction,
            3 => "(A.AddDateTime + A.AuctionTime * 3600) - CAST(strftime('%s','now') AS INTEGER)" + direction,
            _ => throw new ArgumentOutOfRangeException(nameof(field), "Sort field must be in the Delphi range 0..3.")
        };
    }

    private static void Validate(AuctionSearchOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ValidatePaging(options.Page, options.PageSize);
        if ((int)options.ItemGroup is < 0 or > 12) throw new ArgumentOutOfRangeException(nameof(options.ItemGroup));
        if (options.ConfiguredColors is null) throw new ArgumentNullException(nameof(options.ConfiguredColors));
        if (options.SortField is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(options.SortField));
    }

    private static void ValidatePaging(int page, int pageSize)
    {
        if (page < 1) throw new ArgumentOutOfRangeException(nameof(page));
        if (pageSize < 1) throw new ArgumentOutOfRangeException(nameof(pageSize));
        _ = checked((page - 1) * pageSize);
    }

    private static async Task<AuctionRunResult> RunSettlementAsync(
        DbConnection connection,
        ISqliteAuctionSettlementHost host,
        long? fixedNowUnixSeconds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(host);
        EnsureOpen(connection);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        ISqliteAuctionSettlementSession? session = null;
        bool committed = false;
        try
        {
            long now = fixedNowUnixSeconds
                ?? await ReadDatabaseUnixTimeAsync(connection, transaction, cancellationToken).ConfigureAwait(false);
            int expired = await ExecuteNonQueryAsync(
                connection,
                transaction,
                BuildExpireUnbidItemsQuery(now),
                cancellationToken).ConfigureAwait(false);

            IReadOnlyList<AuctionSettlementCandidate> candidates =
                await ReadSettlementCandidatesAsync(connection, transaction, now, cancellationToken).ConfigureAwait(false);
            var settlements = new List<AuctionSettlementRecord>(candidates.Count);

            if (candidates.Count > 0)
            {
                session = host.BeginSettlement(connection, transaction)
                    ?? throw new InvalidOperationException("The settlement host returned a null session.");

                foreach (AuctionSettlementCandidate candidate in candidates)
                {
                    if (candidate.LastBidPrice < 0)
                        throw new InvalidOperationException(
                            "Auction " + candidate.AuctionId.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                            " has a negative LastBidPrice.");

                    int taxRate = host.GetTaxRatePercent(candidate.CurrencyType);
                    if (taxRate is < 0 or > 100)
                        throw new InvalidOperationException(
                            "Auction tax rate must be between 0 and 100 for currency " +
                            candidate.CurrencyType.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".");

                    long proceeds = SellerProceeds(candidate.LastBidPrice, taxRate);
                    int creditAmount = checked((int)proceeds);
                    AuctionStandardItemInfo? standardItem = host.FindStandardItem(candidate.DbIndex);
                    string itemName = standardItem?.Name ?? string.Empty;

                    session.CreditSeller(
                        candidate.HumanName,
                        candidate.MakeIndex,
                        candidate.CurrencyType,
                        creditAmount,
                        itemName);

                    if (standardItem?.NeedIdentify == true)
                    {
                        session.AddItemTransferLog(new AuctionItemTransferLog(
                            AuctionItemTransferLogKind.Sell,
                            itemName,
                            candidate.MakeIndex,
                            candidate.HumanName,
                            candidate.LastBidder,
                            candidate.HumanName));
                        session.AddItemTransferLog(new AuctionItemTransferLog(
                            AuctionItemTransferLogKind.Buy,
                            itemName,
                            candidate.MakeIndex,
                            candidate.HumanName,
                            candidate.LastBidder,
                            candidate.LastBidder));
                    }

                    var scriptContext = new AuctionSettlementScriptContext(
                        itemName,
                        candidate.HumanName,
                        candidate.LastBidder,
                        candidate.StartingPrice,
                        candidate.SellingPrice,
                        candidate.LastBidPrice,
                        0,
                        candidate.CurrencyType,
                        Sold: true);
                    session.RunAuctionScriptIfOnline(candidate.HumanName, SellerSettlementScript, scriptContext);
                    session.RunAuctionScriptIfOnline(candidate.LastBidder, BuyerSettlementScript, scriptContext);

                    int updated = await ExecuteNonQueryAsync(
                        connection,
                        transaction,
                        BuildMarkAuctionSoldQuery(candidate.AuctionId),
                        cancellationToken).ConfigureAwait(false);
                    if (updated != 1)
                        throw new InvalidOperationException(
                            "Marking auction " + candidate.AuctionId.ToString(System.Globalization.CultureInfo.InvariantCulture) +
                            " as sold did not affect one row.");

                    settlements.Add(new AuctionSettlementRecord(
                        candidate.AuctionId,
                        candidate.HumanName,
                        candidate.LastBidder,
                        candidate.CurrencyType,
                        candidate.StartingPrice,
                        candidate.SellingPrice,
                        candidate.LastBidPrice,
                        taxRate,
                        proceeds,
                        candidate.DbIndex,
                        candidate.MakeIndex,
                        itemName));
                }
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            committed = true;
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
                        // Preserve the host commit failure; the SQLite state is already durable.
                    }
                    throw;
                }
            }
            return new AuctionRunResult(expired, settlements.ToArray());
        }
        catch
        {
            if (!committed)
            {
                await SafeRollbackAsync(transaction).ConfigureAwait(false);
                try
                {
                    session?.Rollback();
                }
                catch
                {
                    // Preserve the original failure; host rollback must remain best effort here.
                }
            }
            throw;
        }
        finally
        {
            session?.Dispose();
        }
    }

    private static async Task<IReadOnlyList<AuctionSettlementCandidate>> ReadSettlementCandidatesAsync(
        DbConnection connection,
        DbTransaction transaction,
        long nowUnixSeconds,
        CancellationToken cancellationToken)
    {
        await using DbCommand command = CreateCommand(
            connection, transaction, BuildSettlementCandidatesQuery(nowUnixSeconds));
        await using DbDataReader reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var candidates = new List<AuctionSettlementCandidate>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            candidates.Add(new AuctionSettlementCandidate(
                GetInt32(reader, 0),
                GetText(reader, 1),
                GetInt32(reader, 2),
                GetUInt32(reader, 3),
                GetUInt32(reader, 4),
                GetText(reader, 5),
                GetInt32(reader, 6),
                GetInt32(reader, 7),
                GetInt32(reader, 8)));
        }
        return candidates;
    }

    private static async Task<bool> AttentionExistsAsync(
        DbConnection connection,
        DbTransaction transaction,
        string humanName,
        int auctionId,
        CancellationToken cancellationToken)
    {
        object? value = await ExecuteScalarAsync(
            connection,
            transaction,
            BuildAttentionExistsQuery(humanName, auctionId),
            cancellationToken).ConfigureAwait(false);
        return value is not null and not DBNull;
    }

    private static async Task<long> ReadDatabaseUnixTimeAsync(
        DbConnection connection,
        DbTransaction? transaction,
        CancellationToken cancellationToken)
    {
        const string sql = "SELECT CAST(strftime('%s','now') AS INTEGER);";
        object? value = await ExecuteScalarAsync(
            connection,
            transaction,
            new AuctionSqlQuery(sql, Array.Empty<AuctionSqlParameter>()),
            cancellationToken).ConfigureAwait(false);
        if (value is null or DBNull)
            throw new InvalidOperationException("SQLite did not return the current Unix time.");
        return Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void ValidateOperationArguments(DbConnection connection, string humanName, int auctionId)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ValidateRequiredName(humanName, nameof(humanName));
        if (auctionId <= 0) throw new ArgumentOutOfRangeException(nameof(auctionId));
        EnsureOpen(connection);
    }

    private static void ValidateRequiredName(string value, string parameterName)
    {
        if (string.IsNullOrEmpty(value))
            throw new ArgumentException("Auction player name cannot be null or empty.", parameterName);
    }

    private static void EnsureOpen(DbConnection connection)
    {
        if (connection.State != System.Data.ConnectionState.Open)
            throw new InvalidOperationException("The auction database connection must be open.");
    }

    private static async Task<int> ExecuteNonQueryAsync(
        DbConnection connection,
        DbTransaction? transaction,
        AuctionSqlQuery query,
        CancellationToken cancellationToken)
    {
        await using DbCommand command = CreateCommand(connection, transaction, query);
        return await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<object?> ExecuteScalarAsync(
        DbConnection connection,
        DbTransaction? transaction,
        AuctionSqlQuery query,
        CancellationToken cancellationToken)
    {
        await using DbCommand command = CreateCommand(connection, transaction, query);
        return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<long> ExecuteScalarInt64Async(
        DbConnection connection,
        DbTransaction transaction,
        AuctionSqlQuery query,
        CancellationToken cancellationToken)
    {
        object? value = await ExecuteScalarAsync(connection, transaction, query, cancellationToken).ConfigureAwait(false);
        return value is null or DBNull
            ? 0
            : Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task SafeRollbackAsync(DbTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync().ConfigureAwait(false);
        }
        catch
        {
            // Preserve the operation failure and tolerate providers that already rolled back.
        }
    }

    private static DbCommand CreateCommand(
        DbConnection connection,
        DbTransaction? transaction,
        AuctionSqlQuery query)
    {
        DbCommand command = connection.CreateCommand();
        command.CommandText = query.CommandText;
        if (transaction is not null)
            command.Transaction = transaction;
        foreach (var entry in query.Parameters)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = entry.Name;
            parameter.Value = entry.Value;
            command.Parameters.Add(parameter);
        }
        return command;
    }

    private static DbCommand CreateCommand(DbConnection connection, AuctionSqlQuery query) =>
        CreateCommand(connection, null, query);

    private static int GetInt32(DbDataReader reader, int ordinal) => reader.IsDBNull(ordinal)
        ? 0 : Convert.ToInt32(reader.GetValue(ordinal), System.Globalization.CultureInfo.InvariantCulture);
    private static long GetInt64(DbDataReader reader, int ordinal) => reader.IsDBNull(ordinal)
        ? 0 : Convert.ToInt64(reader.GetValue(ordinal), System.Globalization.CultureInfo.InvariantCulture);
    private static uint GetUInt32(DbDataReader reader, int ordinal)
    {
        long value = GetInt64(reader, ordinal);
        return value <= 0 ? 0u : value >= uint.MaxValue ? uint.MaxValue : (uint)value;
    }
    private static string GetText(DbDataReader reader, int ordinal) => reader.IsDBNull(ordinal)
        ? string.Empty : Convert.ToString(reader.GetValue(ordinal), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
}
