// Staged behavior slice from M2Engine/MySqlAuctionDB.pas.
// This file ports the shared auction item classification and the MySQL marketplace
// filtering/paging rules. Database commands use ADO.NET DbConnection so the host can
// supply MySqlConnector, MySql.Data, or a test provider without coupling this unit.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;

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
    public MySqlAuctionQueryPlan(string commandText, IReadOnlyList<MySqlAuctionParameter> parameters, int pageSize = MySqlAuctionDB.AuctionPageCount)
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
        var command = connection.CreateCommand();
        command.CommandText = CommandText;
        foreach (var item in Parameters)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = item.Name;
            parameter.DbType = item.Type;
            parameter.Value = item.Value;
            command.Parameters.Add(parameter);
        }
        return command;
    }
}

/// <summary>
/// MySQL marketplace query rules from TMySqlAuctionDB. The host owns the connection
/// and passes its DbConnection into ExecutePageCount; this layer owns filtering,
/// parameter binding, and Delphi-compatible page calculation.
/// </summary>
public static class MySqlAuctionDB
{
    public const int AuctionPageCount = 7;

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
        var parameters = new List<MySqlAuctionParameter>();
        var where = BuildFilters(search, parameters);
        Add(parameters, "@topmostAuctionId", search.TopmostAuctionId, DbType.Int32);
        where.Add("A.AuctionID <> @topmostAuctionId");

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

        // The attention lookup appears in SELECT before the WHERE placeholders in the
        // source statement, so add its parameter first to preserve positional order.
        parameters.Insert(0, new MySqlAuctionParameter("@attentionHumanName", search.AttentionHumanName ?? string.Empty, DbType.String));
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

    public static int ExecutePageCount(DbConnection connection, MySqlAuctionQueryPlan countPlan)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(countPlan);
        bool openedHere = connection.State != ConnectionState.Open;
        try
        {
            if (openedHere) connection.Open();
            using var command = countPlan.CreateCommand(connection);
            object? value = command.ExecuteScalar();
            int count = value is null or DBNull ? 0 : Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture);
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

    private static List<string> BuildFilters(MySqlAuctionSearch search, List<MySqlAuctionParameter> parameters)
    {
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
                if ((search.ItemColors & (1 << bit)) != 0 && bit < search.AuctionColors.Count)
                    selectedColors.Add(search.AuctionColors[bit]);
            if (selectedColors.Count != 0)
            {
                var names = new List<string>(selectedColors.Count);
                for (int i = 0; i < selectedColors.Count; i++)
                {
                    string name = "@color" + i;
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
        if (search.MinPrice > 0)
        {
            where.Add("SellingPrice >= @minPrice");
            Add(parameters, "@minPrice", search.MinPrice, DbType.UInt32);
        }
        if (search.MaxPrice > 0)
        {
            where.Add("SellingPrice <= @maxPrice");
            Add(parameters, "@maxPrice", search.MaxPrice, DbType.UInt32);
        }
        if (!string.IsNullOrEmpty(search.ItemName))
        {
            where.Add("((ItemDBName like @itemName) or (ItemName like @itemName))");
            Add(parameters, "@itemName", "%" + search.ItemName + "%", DbType.String);
        }
        return where;
    }

    private static void Validate(MySqlAuctionSearch search)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(search.AuctionColors);
        if (search.PageSize <= 0) throw new ArgumentOutOfRangeException(nameof(search.PageSize));
    }

    private static void Add(List<MySqlAuctionParameter> parameters, string name, object value, DbType type) =>
        parameters.Add(new MySqlAuctionParameter(name, value, type));
}
