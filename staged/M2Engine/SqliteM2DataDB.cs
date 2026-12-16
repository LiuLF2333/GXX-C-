// Staged C# port of GameOfGeeM2/M2Engine/SqliteM2DataDB.pas.
//
// This adapter keeps SQL persistence separate from Delphi's packed TUserItem record. The
// host can map the DTO below to the exact wire/save record using the Delphi compiler settings.
// SQL schema creation and the historical schema migration scripts are supplied by the host
// because they are declared in Common/SqliteCreateTableSql.pas and depend on database assets.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.IO;
using System.Linq;

namespace GameOfGeeM2.CSharp.M2Engine;

public sealed class SqliteM2DataHost
{
    /// <summary>ADO.NET provider-neutral factory; e.g. Microsoft.Data.Sqlite connection factory.</summary>
    public required Func<string, DbConnection> ConnectionFactory { get; init; }
    public required string DatabasePath { get; init; }
    /// <summary>Raw M2Data SQLite resource used only when the database file is absent.</summary>
    public byte[]? EmbeddedDatabase { get; init; }
    /// <summary>SQL from SQLITE_CREATE_M2DATA_TABLES in SqliteCreateTableSql.pas.</summary>
    public required string CreateSchemaSql { get; init; }
    public int AuctionCurrencyType { get; init; }
    public int AuctionItemType { get; init; } = 5;
    public string CurrentVersion { get; init; } = "20200916";
    public Func<int, string> GetStandardItemName { get; init; } = _ => string.Empty;
    public Func<string, string> ProcessItemName { get; init; } = value => value;
    public Action<string> Log { get; init; } = _ => { };
    /// <summary>Provider-specific equivalent of SQLite error code 11 used by the Delphi recovery path.</summary>
    public Func<Exception, bool> IsCorruptDatabaseError { get; init; } = _ => false;
    /// <summary>Optional override for the historical migrations. The default implementation below handles all recorded versions through 20200813.</summary>
    public Action<DbConnection, int, string, int>? MigrateSchema { get; init; }
}

public sealed class SqliteM2Item
{
    public int MakeIndex { get; set; }
    public int DbIndex { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Dura { get; set; }
    public int DuraMax { get; set; }
    public uint HeroDressEffect { get; set; }
    public int UpgradeCount { get; set; }
    public bool StartTime { get; set; }
    public int LimitTime { get; set; }
    public int HeroLight { get; set; }
    public int Color { get; set; }
    public bool IsBind { get; set; }
    public int BindOption { get; set; }
    public int Effect { get; set; }
    public int NewLooks { get; set; }
    public int NewShape { get; set; }
    public int FluteCount { get; set; }
    public string PropertyText { get; set; } = string.Empty;
    public int PropertyTextColor { get; set; }
    public int ItemFromType { get; set; }
    public string ItemFromMap { get; set; } = string.Empty;
    public string ItemFromMonster { get; set; } = string.Empty;
    public string ItemFromMaker { get; set; } = string.Empty;
    /// <summary>Delphi TDateTime numeric value (days since 1899-12-30), not Unix time.</summary>
    public double ItemFromDateTime { get; set; }
    public int InsuranceCount { get; set; }
    public int NewExpand3 { get; set; }
    public int NewExpand4 { get; set; }
    public int[] ValueAdd { get; } = new int[14];
    public int[] ElementAdd { get; } = new int[30];
    public int[] AddDataByte { get; } = new int[20];
    public int[] AddDataInt { get; } = new int[10];
    public string[] AddDataText { get; } = new string[2];
    public SqliteM2Flute[] Flutes { get; } = Enumerable.Range(0, 8).Select(_ => new SqliteM2Flute()).ToArray();
    public SqliteM2Progress[] Progress { get; } = Enumerable.Range(0, 2).Select(_ => new SqliteM2Progress()).ToArray();
    public SqliteM2Property[] Properties { get; } = Enumerable.Range(0, 20).Select(_ => new SqliteM2Property()).ToArray();
}

public sealed class SqliteM2Flute { public int GemIndex { get; set; } public int GemCount { get; set; } }
public sealed class SqliteM2Progress
{
    public bool Open { get; set; }
    public int NameColor { get; set; }
    public int Count { get; set; }
    public int ShowType { get; set; }
    public int Max { get; set; }
    public int Value { get; set; }
    public int Level { get; set; }
    public string Name { get; set; } = string.Empty;
}
public sealed class SqliteM2Property
{
    public int Color { get; set; }
    public int BindType { get; set; }
    public int ShowFlag { get; set; }
    public int Percent { get; set; }
    public int HintModule { get; set; }
    public int[] Values { get; } = new int[3];
}

public sealed record SqliteM2ItemRow(int ParentId, int ItemType, int ItemIndex, SqliteM2Item Item);

/// <summary>
/// Generic ADO.NET implementation of the SQLite M2 data adapter. Insert behavior deliberately
/// matches Delphi: plain INSERTs, no upsert, no child-row cleanup and no enclosing item transaction.
/// </summary>
public sealed class SqliteM2DataDB : IDisposable
{
    private const int ItemColumnCount = 30;
    private readonly SqliteM2DataHost host;
    private DbConnection? connection;
    private bool disposed;

    public SqliteM2DataDB(SqliteM2DataHost host) => this.host = host ?? throw new ArgumentNullException(nameof(host));
    public DbConnection? DataBase => connection;

    public void Init()
    {
        ThrowIfDisposed();
        string path = Path.GetFullPath(host.DatabasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        bool databaseWasPresent = File.Exists(path);
        bool seededFromResource = false;
        if (!databaseWasPresent && host.EmbeddedDatabase is { Length: > 0 } embedded)
        {
            File.WriteAllBytes(path, embedded);
            seededFromResource = true;
        }

        connection = host.ConnectionFactory(path) ?? throw new InvalidOperationException("The SQLite connection factory returned null.");
        try
        {
            if (connection.State != ConnectionState.Open) connection.Open();
        }
        catch (Exception e) when (host.IsCorruptDatabaseError(e))
        {
            connection.Dispose(); connection = host.ConnectionFactory(path);
            TryDelete(path + "-shm"); TryDelete(path + "-wal");
            if (connection.State != ConnectionState.Open) connection.Open();
        }

        if ((databaseWasPresent || seededFromResource) && new FileInfo(path).Length > 0)
        {
            TryExecute("PRAGMA cache_size = 32768;");
            TryExecute("PRAGMA mmap_size = 32768;");
            TryExecute("PRAGMA locking_mode = EXCLUSIVE;");
            TryExecute("PRAGMA journal_mode = WAL;");
            RunSchemaMigration();
        }
        else if (!TableExists("Items"))
        {
            using var transaction = connection!.BeginTransaction();
            try
            {
                ExecuteScript(host.CreateSchemaSql, transaction);
                transaction.Commit();
            }
            catch (Exception e)
            {
                try { transaction.Rollback(); } catch { }
                // Delphi reports schema-creation errors and continues initialization.
                // A later statement preparation/backfill can still surface a missing-schema error.
                host.Log(e.Message);
            }
        }
        BackfillNames();
    }

    public void Final() => DisposeConnection();

    public IReadOnlyList<SqliteM2ItemRow> LoadItems(int parentId, int itemType, bool sortByDbIndex = false)
    {
        EnsureOpen();
        string order = sortByDbIndex ? " order by DBIndex" : string.Empty;
        var result = new List<SqliteM2ItemRow>();
        var pending = new List<(int ItemIndex, SqliteM2Item Item)>();
        using var cmd = Command("select ItemIndex,MakeIndex,DBIndex,Name,Dura,DuraMax,HeroM2DressEffect,UpgradeCount,IsStartTime,LimitTime,HeroM2Light,Color,IsBind,BindOption,Effect,NewLooks,NewShape,FluteCount,PropertyText,PropertyTextColor,ItemFrom,ItemFromMap,ItemFromMon,ItemFromMaker,ItemFromDate,InsuranceCount,NewExpand3,NewExpand4 from Items where ParentID = @p0 and ItemType = @p1" + order, parentId, itemType);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            int itemIndex = I(reader, 0);
            var item = ReadItemColumns(reader, 1);
            pending.Add((itemIndex, item));
        }
        reader.Close();
        foreach (var row in pending)
        {
            LoadChildren(row.Item, parentId, itemType, row.ItemIndex, fluteItemType: 0); // preserve source's ItemType=0 quirk for bulk loads
            result.Add(new SqliteM2ItemRow(parentId, itemType, row.ItemIndex, row.Item));
        }
        return result;
    }

    public SqliteM2Item LoadItem(int parentId, int itemType, int itemIndex)
    {
        EnsureOpen();
        var item = new SqliteM2Item();
        using (var cmd = Command("select MakeIndex,DBIndex,Name,Dura,DuraMax,HeroM2DressEffect,UpgradeCount,IsStartTime,LimitTime,HeroM2Light,Color,IsBind,BindOption,Effect,NewLooks,NewShape,FluteCount,PropertyText,PropertyTextColor,ItemFrom,ItemFromMap,ItemFromMon,ItemFromMaker,ItemFromDate,InsuranceCount,NewExpand3,NewExpand4 from Items where ParentID = @p0 and ItemType = @p1 and ItemIndex = @p2", parentId, itemType, itemIndex))
        using (var reader = cmd.ExecuteReader())
            if (reader.Read()) item = ReadItemColumns(reader, 0);
        LoadChildren(item, parentId, itemType, itemIndex, itemType);
        return item;
    }

    public void SaveItem(int parentId, int itemType, int itemIndex, SqliteM2Item item)
    {
        EnsureOpen();
        ArgumentNullException.ThrowIfNull(item);
        Execute("insert into Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name,Dura,DuraMax,HeroM2DressEffect,UpgradeCount,IsStartTime,LimitTime,HeroM2Light,Color,IsBind,BindOption,Effect,NewLooks,NewShape,FluteCount,PropertyText,PropertyTextColor,ItemFrom,ItemFromMap,ItemFromMon,ItemFromMaker,ItemFromDate,InsuranceCount,NewExpand3,NewExpand4) values(" + Params(ItemColumnCount) + ")",
            parentId, itemType, itemIndex, item.MakeIndex, item.DbIndex, item.Name, item.Dura, item.DuraMax, item.HeroDressEffect, item.UpgradeCount, item.StartTime, item.LimitTime, item.HeroLight, item.Color, item.IsBind, item.BindOption, item.Effect, item.NewLooks, item.NewShape, item.FluteCount, item.PropertyText, item.PropertyTextColor, item.ItemFromType, item.ItemFromMap, item.ItemFromMonster, item.ItemFromMaker, item.ItemFromDateTime, item.InsuranceCount, item.NewExpand3, item.NewExpand4);

        for (int i = 0; i < item.ValueAdd.Length; i++) if (item.ValueAdd[i] != 0) InsertIndexed("ItemValueAdd", parentId, itemType, itemIndex, i, item.ValueAdd[i]);
        for (int i = 0; i < item.ElementAdd.Length; i++) if (item.ElementAdd[i] != 0) InsertIndexed("ItemElementAdd", parentId, itemType, itemIndex, i, item.ElementAdd[i]);
        for (int i = 0; i < item.AddDataByte.Length; i++) if (item.AddDataByte[i] != 0) InsertIndexed("ItemAddDataByte", parentId, itemType, itemIndex, i, item.AddDataByte[i]);
        for (int i = 0; i < item.AddDataInt.Length; i++) if (item.AddDataInt[i] != 0) InsertIndexed("ItemAddDataInt", parentId, itemType, itemIndex, i, item.AddDataInt[i]);
        for (int i = 0; i < item.AddDataText.Length; i++) if (!string.IsNullOrEmpty(item.AddDataText[i])) InsertIndexed("ItemAddDataText", parentId, itemType, itemIndex, i, item.AddDataText[i]);
        for (int i = 0; i < item.Flutes.Length; i++)
            if (item.Flutes[i].GemIndex != 0) Execute("insert into ItemFlute(ParentID,ItemType,ItemIndex,ValueIndex,Value,OverlapCount) values(@p0,@p1,@p2,@p3,@p4,@p5)", parentId, itemType, itemIndex, i, item.Flutes[i].GemIndex, item.Flutes[i].GemCount);
        for (int i = 0; i < item.Progress.Length; i++)
        {
            var progress = item.Progress[i];
            if (progress.Open) Execute("insert into ItemProgress(ParentID,ItemType,ItemIndex,ValueIndex,IsOpen,NameColor,Count,ShowType,Max,Value,Level,Name) values(" + Params(12) + ")", parentId, itemType, itemIndex, i, progress.Open, progress.NameColor, progress.Count, progress.ShowType, progress.Max, progress.Value, progress.Level, progress.Name);
        }
        for (int i = 0; i < item.Properties.Length; i++)
        {
            var property = item.Properties[i];
            // Match Delphi's > 0 test. Negative-only custom values are not persisted.
            if (property.Values[0] > 0 || property.Values[1] > 0 || property.Values[2] > 0)
                Execute("insert into ItemProperty(ParentID,ItemType,ItemIndex,ValueIndex,Color,BindType,ShowFlag,IsPercent,HintModule,Value,Value2,Value3) values(" + Params(12) + ")", parentId, itemType, itemIndex, i, property.Color, property.BindType, property.ShowFlag, property.Percent, property.HintModule, property.Values[0], property.Values[1], property.Values[2]);
        }
    }

    private SqliteM2Item ReadItemColumns(DbDataReader r, int start)
    {
        return new SqliteM2Item
        {
            MakeIndex = I(r, start), DbIndex = I(r, start + 1), Name = S(r, start + 2), Dura = I(r, start + 3), DuraMax = I(r, start + 4),
            HeroDressEffect = unchecked((uint)I(r, start + 5)), UpgradeCount = I(r, start + 6), StartTime = B(r, start + 7), LimitTime = I(r, start + 8),
            HeroLight = I(r, start + 9), Color = I(r, start + 10), IsBind = B(r, start + 11), BindOption = I(r, start + 12), Effect = I(r, start + 13),
            NewLooks = I(r, start + 14), NewShape = I(r, start + 15), FluteCount = I(r, start + 16), PropertyText = S(r, start + 17), PropertyTextColor = I(r, start + 18),
            ItemFromType = I(r, start + 19), ItemFromMap = S(r, start + 20), ItemFromMonster = S(r, start + 21), ItemFromMaker = S(r, start + 22),
            ItemFromDateTime = D(r, start + 23), InsuranceCount = I(r, start + 24), NewExpand3 = I(r, start + 25), NewExpand4 = I(r, start + 26)
        };
    }

    private void LoadChildren(SqliteM2Item item, int parentId, int itemType, int itemIndex, int fluteItemType)
    {
        ReadIndexed("ItemValueAdd", parentId, itemType, itemIndex, item.ValueAdd);
        ReadIndexed("ItemElementAdd", parentId, itemType, itemIndex, item.ElementAdd);
        ReadIndexed("ItemAddDataByte", parentId, itemType, itemIndex, item.AddDataByte);
        ReadIndexed("ItemAddDataInt", parentId, itemType, itemIndex, item.AddDataInt);
        ReadTextIndexed("ItemAddDataText", parentId, itemType, itemIndex, item.AddDataText);
        using (var cmd = Command("select ValueIndex,Value,OverlapCount from ItemFlute where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, fluteItemType, itemIndex))
        using (var r = cmd.ExecuteReader()) while (r.Read()) { int n = I(r, 0); if (Valid(n, item.Flutes.Length)) { item.Flutes[n].GemIndex = I(r, 1); item.Flutes[n].GemCount = I(r, 2); if (item.Flutes[n].GemIndex > 0 && item.Flutes[n].GemCount == 0) item.Flutes[n].GemCount = 1; } }
        using (var cmd = Command("select ValueIndex,IsOpen,NameColor,Count,ShowType,Max,Value,Level,Name from ItemProgress where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, itemType, itemIndex))
        using (var r = cmd.ExecuteReader()) while (r.Read()) { int n = I(r, 0); if (Valid(n, item.Progress.Length)) { var p = item.Progress[n]; p.Open = B(r, 1); p.NameColor = I(r, 2); p.Count = I(r, 3); p.ShowType = I(r, 4); p.Max = I(r, 5); p.Value = I(r, 6); p.Level = I(r, 7); p.Name = S(r, 8); } }
        using (var cmd = Command("select ValueIndex,Color,BindType,ShowFlag,IsPercent,HintModule,Value,Value2,Value3 from ItemProperty where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, itemType, itemIndex))
        using (var r = cmd.ExecuteReader()) while (r.Read()) { int n = I(r, 0); if (Valid(n, item.Properties.Length)) { var p = item.Properties[n]; p.Color = I(r, 1); p.BindType = I(r, 2); p.ShowFlag = I(r, 3); p.Percent = I(r, 4); p.HintModule = I(r, 5); p.Values[0] = I(r, 6); p.Values[1] = I(r, 7); p.Values[2] = I(r, 8); } }
    }

    private void ReadIndexed(string table, int parentId, int type, int itemIndex, int[] values)
    {
        using var cmd = Command($"select ValueIndex,Value from {table} where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, type, itemIndex);
        using var r = cmd.ExecuteReader(); while (r.Read()) { int n = I(r, 0); if (Valid(n, values.Length)) values[n] = I(r, 1); }
    }
    private void ReadTextIndexed(string table, int parentId, int type, int itemIndex, string[] values)
    {
        using var cmd = Command($"select ValueIndex,Value from {table} where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, type, itemIndex);
        using var r = cmd.ExecuteReader(); while (r.Read()) { int n = I(r, 0); if (Valid(n, values.Length)) values[n] = S(r, 1); }
    }
    private void InsertIndexed(string table, int parent, int type, int index, int field, object value) => Execute($"insert into {table}(ParentID,ItemType,ItemIndex,ValueIndex,Value) values(@p0,@p1,@p2,@p3,@p4)", parent, type, index, field, value);

    private void BackfillNames()
    {
        var shopRows = ReadNameRows("select ParentID,ItemIndex,DBIndex,Name from Items where ItemType=1");
        using (var tx = connection!.BeginTransaction())
        {
            try
            {
                foreach (var row in shopRows)
                    Execute("update UserShopItem set ItemDBName=@p0,ItemName=@p1 where ShopID=@p2 and ItemID=@p3", tx, host.GetStandardItemName(row.DbIndex), host.ProcessItemName(row.Name), row.ParentId, row.ItemIndex);
                tx.Commit();
            }
            catch (Exception e) { try { tx.Rollback(); } catch { } host.Log(e.Message); }
        }

        var auctionRows = ReadNameRows($"select ParentID,ItemIndex,DBIndex,Name from Items where ItemType={host.AuctionItemType}");
        using (var tx = connection!.BeginTransaction())
        {
            try
            {
                foreach (var row in auctionRows)
                    Execute("update AuctionData set ItemDBName=@p0,ItemName=@p1 where AuctionID=@p2", tx, host.GetStandardItemName(row.DbIndex), host.ProcessItemName(row.Name), row.ParentId);
                tx.Commit();
            }
            catch (Exception e) { try { tx.Rollback(); } catch { } host.Log(e.Message); }
        }
    }
    private IEnumerable<(int ParentId, int ItemIndex, int DbIndex, string Name)> ReadNameRows(string sql)
    {
        var rows = new List<(int, int, int, string)>();
        using var cmd = Command(sql); using var r = cmd.ExecuteReader(); while (r.Read()) rows.Add((I(r, 0), I(r, 1), I(r, 2), S(r, 3)));
        return rows;
    }

    private void RunSchemaMigration()
    {
        int version = 0;
        // Delphi prepares/steps this statement without an exception handler. A malformed
        // existing database (for example, one missing db_constant) aborts initialization;
        // only errors from the later migration transaction are swallowed and logged.
        using (var cmd = Command("select ConstValue from db_constant where ConstName='version'"))
        {
            var value = cmd.ExecuteScalar();
            if (value is not null && value != DBNull.Value)
                int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out version);
        }
        if (version == 0 || version >= int.Parse(host.CurrentVersion, CultureInfo.InvariantCulture)) return;
        using var tx = connection!.BeginTransaction();
        try
        {
            if (host.MigrateSchema is null) MigrateLegacySchema(version, tx);
            else host.MigrateSchema(connection, version, host.CurrentVersion, host.AuctionCurrencyType);
            tx.Commit();
        }
        catch (Exception e) { try { tx.Rollback(); } catch { } host.Log(e.Message); }
    }

    private void MigrateLegacySchema(int version, DbTransaction tx)
    {
        if (version <= 20170701)
        {
            if (version == 20170506)
            {
                EnsureColumn("AuctionData", "ItemColor", "INTEGER DEFAULT 0", tx);
                EnsureColumn("AuctionData", "IsTopmost", "INTEGER DEFAULT 0", tx);
            }
            EnsureColumn("AuctionData", "ItemDBName", "TEXT(60) COLLATE NOCASE", tx);
            EnsureColumn("AuctionData", "ItemName", "TEXT(60) COLLATE NOCASE", tx);
            if (version >= 20170610)
            {
                EnsureColumn("UserShopItem", "ItemDBName", "TEXT(60) COLLATE NOCASE", tx);
                if (version == 20170610) EnsureColumn("UserShopItem", "ItemName", "TEXT(60) COLLATE NOCASE", tx);
            }
            if (version < 20170610) CreateShopTables(tx);
            CreateLegacyIndexes(tx);
            if (version < 20180613) Execute("update AuctionData set CurrencyType=@p0 where CurrencyType=0", tx, host.AuctionCurrencyType);
        }

        if (version <= 20180512) CreateLegacyIndexes(tx);
        if (version >= 20170701 && version <= 20190318) RebuildLegacyMarketTables(tx);
        if (version <= 20200813)
        {
            EnsureColumn("ItemProperty", "Value2", "INTEGER DEFAULT 0", tx);
            EnsureColumn("ItemProperty", "Value3", "INTEGER DEFAULT 0", tx);
            EnsureColumn("ItemFlute", "OverlapCount", "INTEGER DEFAULT 0", tx);
            if (version > 20170506 && version <= 20190606)
            {
                EnsureColumn("Items", "NewExpand3", "INTEGER DEFAULT 0", tx);
                EnsureColumn("Items", "NewExpand4", "INTEGER DEFAULT 0", tx);
            }
            if (version <= 20190928) EnsureColumn("ItemProperty", "HintModule", "INTEGER DEFAULT 0", tx);
            if (version <= 20200813) RecreateAddDataTables(tx);
            Execute("update db_constant set ConstValue=@p0 where ConstName='version'", tx, host.CurrentVersion);
        }
    }

    private void CreateShopTables(DbTransaction tx)
    {
        Execute("create table if not exists StorageEx(StorageID integer primary key autoincrement not null default 0,HumanName text(14) not null collate nocase,constraint uk_HumanName unique(HumanName asc))", tx);
        Execute("create table if not exists UserShop(ShopID integer primary key autoincrement not null,HumanName text(14) collate nocase,ShopName text(14) collate nocase,IsBusiness integer,CreateDate integer default(strftime('%s','now')),CareValue integer default 0,constraint uk_HumanName unique(HumanName asc))", tx);
        Execute("create table if not exists UserShopItem(ShopID integer not null,ItemID integer not null,ItemType integer,CreateDate integer,IsAllowSell integer,MoneyType integer,ItemPrice integer,IsGetMoney integer,BuyerName text(14),ItemDBName text(60) collate nocase,ItemName text(60) collate nocase,primary key(ShopID asc,ItemID asc))", tx);
    }

    private void CreateLegacyIndexes(DbTransaction tx)
    {
        Execute("create index if not exists idx_AuctionDataItemDBName on AuctionData(ItemDBName asc)", tx);
        Execute("create index if not exists idx_AuctionDataItemGroup on AuctionData(ItemGroup asc)", tx);
        Execute("create index if not exists idx_AuctionDataItemName on AuctionData(ItemName asc)", tx);
        Execute("create index if not exists idx_HumanName on UserShop(HumanName asc)", tx);
        Execute("create index if not exists idx_ShopName on UserShop(ShopName asc)", tx);
        Execute("create index if not exists idx_IsBusiness on UserShop(IsBusiness asc)", tx);
        Execute("create index if not exists idx_ItemPrices on UserShopItem(ItemPrice asc)", tx);
        Execute("create index if not exists idx_ItemName on UserShopItem(ItemName asc)", tx);
        Execute("create index if not exists idx_ItemDBName on UserShopItem(ItemDBName asc)", tx);
    }

    private void RebuildLegacyMarketTables(DbTransaction tx)
    {
        // Equivalent to UpdateDB_2: preserve rows while replacing old index/table layouts.
        if (TableExists("AuctionData", tx) && ColumnExists("AuctionData", "ItemDBName", tx) && ColumnExists("AuctionData", "ItemName", tx))
        {
            Execute("drop table if exists _AuctionData_old_20190318", tx);
            Execute("alter table AuctionData rename to _AuctionData_old_20190318", tx);
            Execute("drop index if exists idx_AuctionDataItemDBName", tx); Execute("drop index if exists idx_AuctionDataItemGroup", tx); Execute("drop index if exists idx_AuctionDataItemName", tx);
            Execute("create table AuctionData(AuctionID integer not null,HumanName text(14) not null collate nocase,ItemGroup integer not null default 0,ItemColor integer default 0,AddDateTime integer not null default(strftime('%s','now')),AuctionTime integer not null,StartingPrice integer default 0,SellingPrice integer default 0,CurrencyType integer,LastBidder text(14) collate nocase,LastBidPrice integer,LastBidTime integer,TradingStatus integer not null default 0,IsItemGive integer not null default 0,IsTopmost integer not null default 0,ItemDBName text(60) collate nocase,ItemName text(60) collate nocase,primary key(AuctionID asc))", tx);
            Execute("insert into AuctionData(AuctionID,HumanName,ItemGroup,ItemColor,AddDateTime,AuctionTime,StartingPrice,SellingPrice,CurrencyType,LastBidder,LastBidPrice,LastBidTime,TradingStatus,IsItemGive,IsTopmost,ItemDBName,ItemName) select AuctionID,HumanName,ItemGroup,ItemColor,AddDateTime,AuctionTime,StartingPrice,SellingPrice,CurrencyType,LastBidder,LastBidPrice,LastBidTime,TradingStatus,IsItemGive,IsTopmost,ItemDBName,ItemName from _AuctionData_old_20190318", tx);
            Execute("create index idx_AuctionDataItemDBName on AuctionData(ItemDBName asc)", tx); Execute("create index idx_AuctionDataItemGroup on AuctionData(ItemGroup asc)", tx); Execute("create index idx_AuctionDataItemName on AuctionData(ItemName asc)", tx);
        }
        if (TableExists("UserShopItem", tx) && ColumnExists("UserShopItem", "ItemDBName", tx) && ColumnExists("UserShopItem", "ItemName", tx))
        {
            Execute("drop table if exists _UserShopItem_old_20190318", tx);
            Execute("alter table UserShopItem rename to _UserShopItem_old_20190318", tx);
            Execute("drop index if exists idx_ItemDBName", tx); Execute("drop index if exists idx_ItemName", tx); Execute("drop index if exists idx_ItemPrices", tx);
            Execute("create table UserShopItem(ShopID integer not null,ItemID integer not null,ItemType integer,CreateDate integer,IsAllowSell integer,MoneyType integer,ItemPrice integer,IsGetMoney integer,BuyerName text(14),ItemDBName text(60) collate nocase,ItemName text(60) collate nocase,primary key(ShopID asc,ItemID asc))", tx);
            Execute("insert into UserShopItem(ShopID,ItemID,ItemType,CreateDate,IsAllowSell,MoneyType,ItemPrice,IsGetMoney,BuyerName,ItemDBName,ItemName) select ShopID,ItemID,ItemType,CreateDate,IsAllowSell,MoneyType,ItemPrice,IsGetMoney,BuyerName,ItemDBName,ItemName from _UserShopItem_old_20190318", tx);
            Execute("create index idx_ItemDBName on UserShopItem(ItemDBName asc)", tx); Execute("create index idx_ItemName on UserShopItem(ItemName asc)", tx); Execute("create index idx_ItemPrices on UserShopItem(ItemPrice asc)", tx);
        }
    }

    private void RecreateAddDataTables(DbTransaction tx)
    {
        foreach (string name in new[] { "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText" })
        {
            string valueType = name.EndsWith("Text", StringComparison.Ordinal) ? "TEXT" : "INTEGER";
            Execute($"drop table if exists {name}", tx);
            Execute($"create table {name}(ParentID integer not null,ItemType integer not null,ItemIndex integer not null,ValueIndex integer not null,Value {valueType},primary key(ParentID,ItemType asc,ItemIndex asc,ValueIndex asc))", tx);
        }
    }

    private bool ColumnExists(string table, string column, DbTransaction? tx = null)
    {
        using var cmd = Command($"pragma table_info(\"{table}\")"); if (tx is not null) cmd.Transaction = tx; using var r = cmd.ExecuteReader();
        while (r.Read()) if (string.Equals(S(r, 1), column, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
    private void EnsureColumn(string table, string column, string type, DbTransaction tx)
    {
        if (!TableExists(table, tx) || ColumnExists(table, column, tx)) return;
        Execute($"alter table \"{table}\" add column \"{column}\" {type}", tx);
    }

    private bool TableExists(string name, DbTransaction? tx = null)
    {
        using var cmd = Command("select 1 from sqlite_master where type='table' and name=@p0", name);
        if (tx is not null) cmd.Transaction = tx;
        return cmd.ExecuteScalar() is not null;
    }
    private void ExecuteScript(string script, DbTransaction transaction)
    {
        // SQLite providers differ on multi-statement ExecuteNonQuery support. Split only at semicolons;
        // the canonical schema script contains no semicolon inside literals. Keep every statement
        // in the same transaction, as Delphi wraps first-time schema creation in BeginTransaction.
        foreach (string statement in script.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            if (!statement.StartsWith("--", StringComparison.Ordinal) || statement.Contains('\n'))
                Execute(NormalizeVersionLiteral(statement), transaction);
    }
    private static string NormalizeVersionLiteral(string statement)
        // Delphi's bundled SQLite accepts this historical DQS string-literal form. Some modern
        // providers disable DQS, so express this one source literal portably without changing identifiers.
        => statement.Replace("values (\"version\",", "values ('version',", StringComparison.OrdinalIgnoreCase);
    private void TryExecute(string sql) { try { Execute(sql); } catch { /* SQLite-compatible pragmas may vary by provider. */ } }
    private static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }
    private int Execute(string sql, params object?[] values) { using var cmd = Command(sql, values); return cmd.ExecuteNonQuery(); }
    private int Execute(string sql, DbTransaction transaction, params object?[] values) { using var cmd = Command(sql, values); cmd.Transaction = transaction; return cmd.ExecuteNonQuery(); }
    private DbCommand Command(string sql, params object?[] values)
    {
        EnsureOpen();
        var command = connection!.CreateCommand(); command.CommandText = sql;
        for (int i = 0; i < values.Length; i++) { var p = command.CreateParameter(); p.ParameterName = "@p" + i.ToString(CultureInfo.InvariantCulture); p.Value = values[i] ?? DBNull.Value; command.Parameters.Add(p); }
        return command;
    }
    private static string Params(int n) => string.Join(",", Enumerable.Range(0, n).Select(i => "@p" + i.ToString(CultureInfo.InvariantCulture)));
    private static bool Valid(int value, int length) => (uint)value < (uint)length;
    // Delphi's sqlite3_column_int path returns the low signed 32 bits. Convert.ToInt32 would
    // throw for valid SQLite INTEGER values outside Int32, including DWORD fields such as
    // HeroM2DressEffect; unchecked narrowing preserves the original reader semantics.
    private static int I(DbDataReader r, int i) => r.IsDBNull(i) ? 0 : unchecked((int)Convert.ToInt64(r.GetValue(i), CultureInfo.InvariantCulture));
    private static bool B(DbDataReader r, int i) => I(r, i) != 0;
    private static string S(DbDataReader r, int i) => r.IsDBNull(i) ? string.Empty : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture) ?? string.Empty;
    private static double D(DbDataReader r, int i) => r.IsDBNull(i) ? 0d : Convert.ToDouble(r.GetValue(i), CultureInfo.InvariantCulture);
    private void EnsureOpen() { ThrowIfDisposed(); if (connection is null || connection.State != ConnectionState.Open) throw new InvalidOperationException("M2Data database has not been initialized."); }
    private void ThrowIfDisposed() { if (disposed) throw new ObjectDisposedException(nameof(SqliteM2DataDB)); }
    private void DisposeConnection() { connection?.Dispose(); connection = null; }
    public void Dispose() { if (disposed) return; DisposeConnection(); disposed = true; }
}
