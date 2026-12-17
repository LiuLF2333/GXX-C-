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
using System.Runtime.InteropServices;
using System.Text;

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
    /// <summary>Windows ANSI encoding used by the source TUserItem ShortString fields.</summary>
    public Encoding LegacyShortStringEncoding { get; init; } = SqliteM2ShortString.DefaultEncoding;
}

internal static class SqliteM2ShortString
{
    internal static Encoding DefaultEncoding { get; } = CreateDefaultEncoding();

    internal static string Truncate(string? value, Encoding encoding, int maximumBytes)
    {
        string text = value ?? string.Empty;
        byte[] bytes = encoding.GetBytes(text);
        // Delphi ShortString capacity is measured in ANSI bytes. Decoding the retained prefix
        // also applies the configured replacement fallback to unrepresentable Unicode and split characters.
        return encoding.GetString(bytes, 0, Math.Min(bytes.Length, maximumBytes));
    }

    private static Encoding CreateDefaultEncoding()
    {
        if (OperatingSystem.IsWindows())
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            try
            {
                return Encoding.GetEncoding(checked((int)GetACP()),
                    EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
            }
            catch (Exception error) when (error is ArgumentException or NotSupportedException) { }
        }
        return Encoding.Default;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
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
    public string[] AddDataText { get; } = Enumerable.Repeat(string.Empty, 2).ToArray();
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
    private readonly object sync = new();
    private readonly SqliteM2DataHost host;
    private DbConnection? connection;
    private bool disposed;

    public SqliteM2DataDB(SqliteM2DataHost host) => this.host = host ?? throw new ArgumentNullException(nameof(host));
    public DbConnection? DataBase { get { lock (sync) return connection; } }

    public void Init()
    {
        lock (sync)
        {
            ThrowIfDisposed();
            if (connection is not null)
                throw new InvalidOperationException("M2Data database is already initialized. Call Final() before reinitializing.");

            string path = Path.GetFullPath(host.DatabasePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            bool databaseExists = File.Exists(path);
            if (!databaseExists && host.EmbeddedDatabase is { } embedded)
            {
                File.WriteAllBytes(path, embedded);
                databaseExists = true;
            }

            connection = host.ConnectionFactory(path) ?? throw new InvalidOperationException("The SQLite connection factory returned null.");
            try
            {
                if (connection.State != ConnectionState.Open) connection.Open();
            }
            catch (Exception e) when (host.IsCorruptDatabaseError(e))
            {
                connection.Dispose();
                connection = host.ConnectionFactory(path) ?? throw new InvalidOperationException("The SQLite connection factory returned null.");
                TryDelete(path + "-shm"); TryDelete(path + "-wal");
                if (connection.State != ConnectionState.Open) connection.Open();
            }

            if (databaseExists)
            {
                // Delphi treats every pre-existing path as an initialized database, even when
                // the file is zero bytes, and runs PRAGMAs, DoUpdate, and name backfill.
                Execute("PRAGMA cache_size = 32768;");
                Execute("PRAGMA mmap_size = 32768;");
                Execute("PRAGMA locking_mode = EXCLUSIVE;");
                Execute("PRAGMA journal_mode = WAL;");
                RunSchemaMigration();
                BackfillNames();
            }
            else
            {
                using (var transaction = connection!.BeginTransaction())
                {
                    try
                    {
                        ExecuteScript(host.CreateSchemaSql, transaction);
                        transaction.Commit();
                    }
                    catch (Exception e)
                    {
                        // Delphi calls FDB.RollBack directly inside except; a rollback
                        // failure therefore propagates and skips the original log.
                        transaction.Rollback();
                        // Delphi logs schema-creation errors and continues to statement preparation
                        // outside the transaction handler. A missing first statement target must
                        // still make Init fail after every DDL change has been rolled back.
                        host.Log(e.Message);
                    }
                }

                // The first delayed Delphi Prepare is FStatementInsertItems. Probe its target so
                // an invalid or empty new schema fails initialization without running backfill.
                using var probe = Command("select ParentID,ItemType,ItemIndex from Items limit 0");
                using var reader = probe.ExecuteReader();
                while (reader.Read()) { }
            }
        }
    }

    public void Final() { lock (sync) DisposeConnection(); }

    public IReadOnlyList<SqliteM2ItemRow> LoadItems(int parentId, int itemType, bool sortByDbIndex = false)
    {
        lock (sync)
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
    }

    public SqliteM2Item LoadItem(int parentId, int itemType, int itemIndex)
    {
        lock (sync)
        {
            EnsureOpen();
            var item = new SqliteM2Item();
            using (var cmd = Command("select MakeIndex,DBIndex,Name,Dura,DuraMax,HeroM2DressEffect,UpgradeCount,IsStartTime,LimitTime,HeroM2Light,Color,IsBind,BindOption,Effect,NewLooks,NewShape,FluteCount,PropertyText,PropertyTextColor,ItemFrom,ItemFromMap,ItemFromMon,ItemFromMaker,ItemFromDate,InsuranceCount,NewExpand3,NewExpand4 from Items where ParentID = @p0 and ItemType = @p1 and ItemIndex = @p2", parentId, itemType, itemIndex))
            using (var reader = cmd.ExecuteReader())
                if (reader.Read()) item = ReadItemColumns(reader, 0);
            LoadChildren(item, parentId, itemType, itemIndex, itemType);
            return item;
        }
    }

    public void SaveItem(int parentId, int itemType, int itemIndex, SqliteM2Item item)
    {
        lock (sync)
        {
            EnsureOpen();
            ArgumentNullException.ThrowIfNull(item);
            Execute("insert into Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name,Dura,DuraMax,HeroM2DressEffect,UpgradeCount,IsStartTime,LimitTime,HeroM2Light,Color,IsBind,BindOption,Effect,NewLooks,NewShape,FluteCount,PropertyText,PropertyTextColor,ItemFrom,ItemFromMap,ItemFromMon,ItemFromMaker,ItemFromDate,InsuranceCount,NewExpand3,NewExpand4) values(" + Params(ItemColumnCount) + ")",
                parentId, itemType, itemIndex, item.MakeIndex, NarrowWord(item.DbIndex), ShortString(item.Name, 60), NarrowWord(item.Dura), NarrowWord(item.DuraMax), unchecked((int)item.HeroDressEffect), NarrowByte(item.UpgradeCount), item.StartTime, item.LimitTime, NarrowByte(item.HeroLight), NarrowByte(item.Color), item.IsBind, NarrowByte(item.BindOption), NarrowWord(item.Effect), NarrowWord(item.NewLooks), NarrowWord(item.NewShape), NarrowByte(item.FluteCount), ShortString(item.PropertyText, 128), NarrowByte(item.PropertyTextColor), NarrowByte(item.ItemFromType), ShortString(item.ItemFromMap, 30), ShortString(item.ItemFromMonster, 40), ShortString(item.ItemFromMaker, 14), item.ItemFromDateTime, NarrowWord(item.InsuranceCount), NarrowWord(item.NewExpand3), NarrowWord(item.NewExpand4));

            for (int i = 0; i < item.ValueAdd.Length; i++) if (item.ValueAdd[i] != 0) InsertIndexed("ItemValueAdd", parentId, itemType, itemIndex, i, item.ValueAdd[i]);
            for (int i = 0; i < item.ElementAdd.Length; i++) { int value = NarrowWord(item.ElementAdd[i]); if (value != 0) InsertIndexed("ItemElementAdd", parentId, itemType, itemIndex, i, value); }
            for (int i = 0; i < item.AddDataByte.Length; i++) { int value = NarrowByte(item.AddDataByte[i]); if (value != 0) InsertIndexed("ItemAddDataByte", parentId, itemType, itemIndex, i, value); }
            for (int i = 0; i < item.AddDataInt.Length; i++) if (item.AddDataInt[i] != 0) InsertIndexed("ItemAddDataInt", parentId, itemType, itemIndex, i, item.AddDataInt[i]);
            for (int i = 0; i < item.AddDataText.Length; i++)
            {
                string value = ShortString(item.AddDataText[i], 20);
                if (value.Length > 0) InsertIndexed("ItemAddDataText", parentId, itemType, itemIndex, i, value);
            }
            for (int i = 0; i < item.Flutes.Length; i++)
            {
                int gemIndex = NarrowWord(item.Flutes[i].GemIndex);
                if (gemIndex != 0) Execute("insert into ItemFlute(ParentID,ItemType,ItemIndex,ValueIndex,Value,OverlapCount) values(@p0,@p1,@p2,@p3,@p4,@p5)", parentId, itemType, itemIndex, i, gemIndex, NarrowWord(item.Flutes[i].GemCount));
            }
            for (int i = 0; i < item.Progress.Length; i++)
            {
                var progress = item.Progress[i];
                if (progress.Open) Execute("insert into ItemProgress(ParentID,ItemType,ItemIndex,ValueIndex,IsOpen,NameColor,Count,ShowType,Max,Value,Level,Name) values(" + Params(12) + ")", parentId, itemType, itemIndex, i, progress.Open, NarrowByte(progress.NameColor), NarrowByte(progress.Count), NarrowByte(progress.ShowType), NarrowWord(progress.Max), NarrowWord(progress.Value), NarrowWord(progress.Level), ShortString(progress.Name, 31));
            }
            for (int i = 0; i < item.Properties.Length; i++)
            {
                var property = item.Properties[i];
                // Match Delphi's > 0 test. Negative-only custom values are not persisted.
                if (property.Values[0] > 0 || property.Values[1] > 0 || property.Values[2] > 0)
                    Execute("insert into ItemProperty(ParentID,ItemType,ItemIndex,ValueIndex,Color,BindType,ShowFlag,IsPercent,HintModule,Value,Value2,Value3) values(" + Params(12) + ")", parentId, itemType, itemIndex, i, NarrowByte(property.Color), NarrowByte(property.BindType), NarrowByte(property.ShowFlag), NarrowByte(property.Percent), NarrowByte(property.HintModule), property.Values[0], property.Values[1], property.Values[2]);
            }
        }
    }

    private SqliteM2Item ReadItemColumns(DbDataReader r, int start)
    {
        return new SqliteM2Item
        {
            MakeIndex = I(r, start), DbIndex = NarrowWord(I(r, start + 1)), Name = ShortString(S(r, start + 2), 60), Dura = NarrowWord(I(r, start + 3)), DuraMax = NarrowWord(I(r, start + 4)),
            HeroDressEffect = unchecked((uint)I(r, start + 5)), UpgradeCount = NarrowByte(I(r, start + 6)), StartTime = B(r, start + 7), LimitTime = I(r, start + 8),
            HeroLight = NarrowByte(I(r, start + 9)), Color = NarrowByte(I(r, start + 10)), IsBind = B(r, start + 11), BindOption = NarrowByte(I(r, start + 12)), Effect = NarrowWord(I(r, start + 13)),
            NewLooks = NarrowWord(I(r, start + 14)), NewShape = NarrowWord(I(r, start + 15)), FluteCount = NarrowByte(I(r, start + 16)), PropertyText = ShortString(S(r, start + 17), 128), PropertyTextColor = NarrowByte(I(r, start + 18)),
            ItemFromType = NarrowByte(I(r, start + 19)), ItemFromMap = ShortString(S(r, start + 20), 30), ItemFromMonster = ShortString(S(r, start + 21), 40), ItemFromMaker = ShortString(S(r, start + 22), 14),
            ItemFromDateTime = D(r, start + 23), InsuranceCount = NarrowWord(I(r, start + 24)), NewExpand3 = NarrowWord(I(r, start + 25)), NewExpand4 = NarrowWord(I(r, start + 26))
        };
    }

    private void LoadChildren(SqliteM2Item item, int parentId, int itemType, int itemIndex, int fluteItemType)
    {
        ReadIndexed("ItemValueAdd", parentId, itemType, itemIndex, item.ValueAdd);
        ReadIndexed("ItemElementAdd", parentId, itemType, itemIndex, item.ElementAdd, NarrowWord);
        ReadIndexed("ItemAddDataByte", parentId, itemType, itemIndex, item.AddDataByte, NarrowByte);
        ReadIndexed("ItemAddDataInt", parentId, itemType, itemIndex, item.AddDataInt);
        ReadTextIndexed("ItemAddDataText", parentId, itemType, itemIndex, item.AddDataText, 20);
        using (var cmd = Command("select ValueIndex,Value,OverlapCount from ItemFlute where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, fluteItemType, itemIndex))
        using (var r = cmd.ExecuteReader()) while (r.Read())
        {
            int n = I(r, 0);
            if (!Valid(n, item.Flutes.Length)) continue;
            item.Flutes[n].GemIndex = NarrowWord(I(r, 1));
            item.Flutes[n].GemCount = NarrowWord(I(r, 2));
            if (item.Flutes[n].GemIndex > 0 && item.Flutes[n].GemCount == 0) item.Flutes[n].GemCount = 1;
        }
        using (var cmd = Command("select ValueIndex,IsOpen,NameColor,Count,ShowType,Max,Value,Level,Name from ItemProgress where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, itemType, itemIndex))
        using (var r = cmd.ExecuteReader()) while (r.Read())
        {
            int n = I(r, 0);
            if (!Valid(n, item.Progress.Length)) continue;
            var p = item.Progress[n];
            p.Open = B(r, 1); p.NameColor = NarrowByte(I(r, 2)); p.Count = NarrowByte(I(r, 3)); p.ShowType = NarrowByte(I(r, 4));
            p.Max = NarrowWord(I(r, 5)); p.Value = NarrowWord(I(r, 6)); p.Level = NarrowWord(I(r, 7)); p.Name = ShortString(S(r, 8), 31);
        }
        using (var cmd = Command("select ValueIndex,Color,BindType,ShowFlag,IsPercent,HintModule,Value,Value2,Value3 from ItemProperty where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, itemType, itemIndex))
        using (var r = cmd.ExecuteReader()) while (r.Read())
        {
            int n = I(r, 0);
            if (!Valid(n, item.Properties.Length)) continue;
            var p = item.Properties[n];
            p.Color = NarrowByte(I(r, 1)); p.BindType = NarrowByte(I(r, 2)); p.ShowFlag = NarrowByte(I(r, 3)); p.Percent = NarrowByte(I(r, 4));
            p.HintModule = NarrowByte(I(r, 5)); p.Values[0] = I(r, 6); p.Values[1] = I(r, 7); p.Values[2] = I(r, 8);
        }
    }

    private void ReadIndexed(string table, int parentId, int type, int itemIndex, int[] values, Func<int, int>? narrow = null)
    {
        using var cmd = Command($"select ValueIndex,Value from {table} where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, type, itemIndex);
        using var r = cmd.ExecuteReader(); while (r.Read()) { int n = I(r, 0); if (Valid(n, values.Length)) { int value = I(r, 1); values[n] = narrow is null ? value : narrow(value); } }
    }
    private void ReadTextIndexed(string table, int parentId, int type, int itemIndex, string[] values, int maximumBytes)
    {
        using var cmd = Command($"select ValueIndex,Value from {table} where ParentID=@p0 and ItemType=@p1 and ItemIndex=@p2", parentId, type, itemIndex);
        using var r = cmd.ExecuteReader(); while (r.Read()) { int n = I(r, 0); if (Valid(n, values.Length)) values[n] = ShortString(S(r, 1), maximumBytes); }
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
            catch (Exception e) { tx.Rollback(); host.Log(e.Message); }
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
            catch (Exception e) { tx.Rollback(); host.Log(e.Message); }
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
        using (var reader = cmd.ExecuteReader())
            if (reader.Read()) version = I(reader, 0);

        int currentVersion = int.Parse(host.CurrentVersion, CultureInfo.InvariantCulture);
        if (version >= currentVersion || !HasMigrationBranch(version)) return;
        using var tx = connection!.BeginTransaction();
        try
        {
            if (host.MigrateSchema is null) MigrateLegacySchema(version, tx);
            else host.MigrateSchema(connection!, version, host.CurrentVersion, host.AuctionCurrencyType);
            tx.Commit();
        }
        catch (Exception e) { tx.Rollback(); host.Log(e.Message); }
    }

    private static bool HasMigrationBranch(int version) =>
        version is 20170506 or 20170603 or 20170610 or 20170701 or 20180512 or 20180613 or 20180615 ||
        version <= 20200813;

    private void MigrateLegacySchema(int version, DbTransaction tx)
    {
        if (version == 20170506)
        {
            Execute("ALTER TABLE AuctionData ADD COLUMN \"ItemColor\" INTEGER DEFAULT 0", tx);
            Execute("ALTER TABLE AuctionData ADD COLUMN \"IsTopmost\" INTEGER DEFAULT 0", tx);
            AddAuctionNameColumns(tx);
            CreateAuctionDataIndexes(tx);
            CreateShopTables(tx);
            CreateShopIndexes(tx);
            BackfillAuctionCurrency(tx);
            UpdateSchemaVersion(tx);
            RunUpdateSteps(tx, 1, 3, 5, 6);
        }
        else if (version == 20170603)
        {
            CreateShopTables(tx);
            CreateShopIndexes(tx);
            AddAuctionNameColumns(tx);
            CreateAuctionDataIndexes(tx);
            BackfillAuctionCurrency(tx);
            UpdateSchemaVersion(tx);
            RunUpdateSteps(tx, 1, 3, 4, 5, 6);
        }
        else if (version == 20170610)
        {
            Execute("ALTER TABLE UserShopItem ADD COLUMN \"ItemDBName\" TEXT(60) COLLATE NOCASE", tx);
            Execute("ALTER TABLE UserShopItem ADD COLUMN \"ItemName\" TEXT(60) COLLATE NOCASE", tx);
            CreateShopIndexes(tx);
            AddAuctionNameColumns(tx);
            CreateAuctionDataIndexes(tx);
            BackfillAuctionCurrency(tx);
            UpdateSchemaVersion(tx);
            RunUpdateSteps(tx, 1, 3, 4, 5, 6);
        }
        else if (version == 20170701)
        {
            Execute("ALTER TABLE UserShopItem ADD COLUMN \"ItemDBName\" TEXT(60) COLLATE NOCASE", tx);
            CreateShopIndexes(tx);
            AddAuctionNameColumns(tx);
            CreateAuctionDataIndexes(tx);
            BackfillAuctionCurrency(tx);
            UpdateSchemaVersion(tx);
            RunUpdateSteps(tx, 1, 2, 3, 4, 5, 6);
        }
        else if (version == 20180512)
        {
            CreateShopIndexes(tx);
            AddAuctionNameColumns(tx);
            CreateAuctionDataIndexes(tx);
            BackfillAuctionCurrency(tx);
            UpdateSchemaVersion(tx);
            RunUpdateSteps(tx, 1, 2, 3, 4, 5, 6);
        }
        else if (version == 20180613)
        {
            AddAuctionNameColumns(tx);
            CreateAuctionDataIndexes(tx);
            UpdateSchemaVersion(tx);
            RunUpdateSteps(tx, 1, 2, 3, 4, 5, 6);
        }
        else if (version == 20180615)
        {
            RunUpdateSteps(tx, 1, 2, 3, 4, 5, 6);
        }
        else if (version <= 20190318)
        {
            RunUpdateSteps(tx, 2, 3, 4, 5, 6);
        }
        else if (version <= 20190606)
        {
            RunUpdateSteps(tx, 4, 5, 6);
        }
        else if (version <= 20190928)
        {
            RunUpdateSteps(tx, 5, 6);
        }
        else if (version <= 20200813)
        {
            RunUpdateSteps(tx, 6);
        }
    }

    private void RunUpdateSteps(DbTransaction tx, params int[] steps)
    {
        foreach (int step in steps)
        {
            switch (step)
            {
                case 1: UpdateDB_1(tx); break;
                case 2: UpdateDB_2(tx); break;
                case 3: UpdateDB_3(tx); break;
                case 4: UpdateDB_4(tx); break;
                case 5: UpdateDB_5(tx); break;
                case 6: UpdateDB_6(tx); break;
                default: throw new ArgumentOutOfRangeException(nameof(steps), step, "Unknown M2Data migration step.");
            }
        }
    }

    private void UpdateDB_1(DbTransaction tx)
    {
        Execute("ALTER TABLE ItemProperty ADD COLUMN \"Value2\" INTEGER DEFAULT 0", tx);
        Execute("ALTER TABLE ItemProperty ADD COLUMN \"Value3\" INTEGER DEFAULT 0", tx);
        UpdateSchemaVersion(tx);
    }

    private void UpdateDB_2(DbTransaction tx)
    {
        Execute("drop table if EXISTS \"_AuctionData_old_20190318\"", tx);
        Execute("ALTER TABLE \"AuctionData\" RENAME TO \"_AuctionData_old_20190318\"", tx);
        Execute("DROP INDEX \"idx_AuctionDataItemDBName\"", tx);
        Execute("DROP INDEX \"idx_AuctionDataItemGroup\"", tx);
        Execute("DROP INDEX \"idx_AuctionDataItemName\"", tx);
        Execute("CREATE TABLE \"AuctionData\" (\"AuctionID\" INTEGER NOT NULL,\"HumanName\" TEXT (14) NOT NULL COLLATE NOCASE,\"ItemGroup\" INTEGER NOT NULL DEFAULT 0,\"ItemColor\" INTEGER DEFAULT 0,\"AddDateTime\" INTEGER NOT NULL DEFAULT (strftime('%s', 'now')),\"AuctionTime\" INTEGER NOT NULL,\"StartingPrice\" INTEGER DEFAULT 0,\"SellingPrice\" INTEGER DEFAULT 0,\"CurrencyType\" INTEGER,\"LastBidder\" TEXT (14) COLLATE NOCASE,\"LastBidPrice\" INTEGER,\"LastBidTime\" INTEGER,\"TradingStatus\" INTEGER NOT NULL DEFAULT 0,\"IsItemGive\" INTEGER NOT NULL DEFAULT 0,\"IsTopmost\" INTEGER NOT NULL DEFAULT 0,\"ItemDBName\" TEXT (60) COLLATE NOCASE,\"ItemName\" TEXT (60) COLLATE NOCASE,PRIMARY KEY (\"AuctionID\" ASC))", tx);
        Execute("INSERT INTO \"AuctionData\" (\"AuctionID\",\"HumanName\",\"ItemGroup\",\"ItemColor\",\"AddDateTime\",\"AuctionTime\",\"StartingPrice\",\"SellingPrice\",\"CurrencyType\",\"LastBidder\",\"LastBidPrice\",\"LastBidTime\",\"TradingStatus\",\"IsItemGive\",\"IsTopmost\",\"ItemDBName\",\"ItemName\") SELECT \"AuctionID\",\"HumanName\",\"ItemGroup\",\"ItemColor\",\"AddDateTime\",\"AuctionTime\",\"StartingPrice\",\"SellingPrice\",\"CurrencyType\",\"LastBidder\",\"LastBidPrice\",\"LastBidTime\",\"TradingStatus\",\"IsItemGive\",\"IsTopmost\",\"ItemDBName\",\"ItemName\" FROM \"_AuctionData_old_20190318\"", tx);
        Execute("CREATE INDEX \"idx_AuctionDataItemDBName\" ON \"AuctionData\" (\"ItemDBName\" ASC)", tx);
        Execute("CREATE INDEX \"idx_AuctionDataItemGroup\" ON \"AuctionData\" (\"ItemGroup\" ASC)", tx);
        Execute("CREATE INDEX \"idx_AuctionDataItemName\" ON \"AuctionData\" (\"ItemName\" ASC)", tx);

        Execute("drop table if EXISTS \"_UserShopItem_old_20190318\"", tx);
        Execute("ALTER TABLE \"UserShopItem\" RENAME TO \"_UserShopItem_old_20190318\"", tx);
        Execute("DROP INDEX \"idx_ItemDBName\"", tx);
        Execute("DROP INDEX \"idx_ItemName\"", tx);
        Execute("DROP INDEX \"idx_ItemPrices\"", tx);
        Execute("CREATE TABLE \"UserShopItem\" (\"ShopID\" INTEGER NOT NULL,\"ItemID\" INTEGER NOT NULL,\"ItemType\" INTEGER,\"CreateDate\" INTEGER,\"IsAllowSell\" INTEGER,\"MoneyType\" INTEGER,\"ItemPrice\" INTEGER,\"IsGetMoney\" INTEGER,\"BuyerName\" TEXT(14),\"ItemDBName\" TEXT(60) COLLATE NOCASE,\"ItemName\" TEXT(60) COLLATE NOCASE,PRIMARY KEY (\"ShopID\" ASC, \"ItemID\" ASC))", tx);
        Execute("INSERT INTO \"UserShopItem\" (\"ShopID\",\"ItemID\",\"ItemType\",\"CreateDate\",\"IsAllowSell\",\"MoneyType\",\"ItemPrice\",\"IsGetMoney\",\"BuyerName\",\"ItemDBName\",\"ItemName\") SELECT \"ShopID\",\"ItemID\",\"ItemType\",\"CreateDate\",\"IsAllowSell\",\"MoneyType\",\"ItemPrice\",\"IsGetMoney\",\"BuyerName\",\"ItemDBName\",\"ItemName\" FROM \"_UserShopItem_old_20190318\"", tx);
        Execute("CREATE INDEX \"idx_ItemDBName\" ON \"UserShopItem\" (\"ItemDBName\" ASC)", tx);
        Execute("CREATE INDEX \"idx_ItemName\" ON \"UserShopItem\" (\"ItemName\" ASC)", tx);
        Execute("CREATE INDEX \"idx_ItemPrices\" ON \"UserShopItem\" (\"ItemPrice\" ASC)", tx);
        UpdateSchemaVersion(tx);
    }

    private void UpdateDB_3(DbTransaction tx)
    {
        Execute("ALTER TABLE ItemFlute ADD COLUMN \"OverlapCount\" INTEGER DEFAULT 0", tx);
        UpdateSchemaVersion(tx);
    }

    private void UpdateDB_4(DbTransaction tx)
    {
        Execute("ALTER TABLE Items ADD COLUMN \"NewExpand3\" INTEGER DEFAULT 0", tx);
        Execute("ALTER TABLE Items ADD COLUMN \"NewExpand4\" INTEGER DEFAULT 0", tx);
        UpdateSchemaVersion(tx);
    }

    private void UpdateDB_5(DbTransaction tx)
    {
        Execute("ALTER TABLE ItemProperty ADD COLUMN \"HintModule\" INTEGER DEFAULT 0", tx);
        UpdateSchemaVersion(tx);
    }

    private void UpdateDB_6(DbTransaction tx)
    {
        Execute("DROP TABLE IF EXISTS \"ItemAddDataByte\"", tx);
        Execute("CREATE TABLE \"ItemAddDataByte\" (\"ParentID\" INTEGER NOT NULL,\"ItemType\" INTEGER NOT NULL,\"ItemIndex\" INTEGER NOT NULL,\"ValueIndex\" INTEGER NOT NULL,\"Value\" INTEGER,PRIMARY KEY (\"ParentID\", \"ItemType\" ASC, \"ItemIndex\" ASC, \"ValueIndex\" ASC))", tx);
        Execute("DROP TABLE IF EXISTS \"ItemAddDataInt\"", tx);
        Execute("CREATE TABLE \"ItemAddDataInt\" (\"ParentID\" INTEGER NOT NULL,\"ItemType\" INTEGER NOT NULL,\"ItemIndex\" INTEGER NOT NULL,\"ValueIndex\" INTEGER NOT NULL,\"Value\" INTEGER,PRIMARY KEY (\"ParentID\", \"ItemType\" ASC, \"ItemIndex\" ASC, \"ValueIndex\" ASC))", tx);
        Execute("DROP TABLE IF EXISTS \"ItemAddDataText\"", tx);
        Execute("CREATE TABLE \"ItemAddDataText\" (\"ParentID\" INTEGER NOT NULL,\"ItemType\" INTEGER NOT NULL,\"ItemIndex\" INTEGER NOT NULL,\"ValueIndex\" INTEGER NOT NULL,\"Value\" TEXT,PRIMARY KEY (\"ParentID\", \"ItemType\" ASC, \"ItemIndex\" ASC, \"ValueIndex\" ASC))", tx);
        UpdateSchemaVersion(tx);
    }

    private void AddAuctionNameColumns(DbTransaction tx)
    {
        Execute("ALTER TABLE AuctionData ADD COLUMN \"ItemDBName\" TEXT(60) COLLATE NOCASE", tx);
        Execute("ALTER TABLE AuctionData ADD COLUMN \"ItemName\" TEXT(60) COLLATE NOCASE", tx);
    }

    private void BackfillAuctionCurrency(DbTransaction tx)
    {
        Execute("UPDATE AuctionData set CurrencyType = @p0 where CurrencyType = 0", tx, host.AuctionCurrencyType);
    }

    private void UpdateSchemaVersion(DbTransaction tx)
    {
        Execute("UPDATE db_constant set ConstValue = @p0 where ConstName = 'version'", tx, host.CurrentVersion);
    }

    private void CreateShopTables(DbTransaction tx)
    {
        Execute("CREATE TABLE \"StorageEx\" (\"StorageID\" INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL DEFAULT 0,\"HumanName\" TEXT(14) NOT NULL COLLATE NOCASE,CONSTRAINT \"uk_HumanName\" UNIQUE (\"HumanName\" ASC))", tx);
        Execute("CREATE TABLE \"UserShop\" (\"ShopID\" INTEGER PRIMARY KEY AUTOINCREMENT NOT NULL,\"HumanName\" TEXT(14) COLLATE NOCASE,\"ShopName\" TEXT(14) COLLATE NOCASE,\"IsBusiness\" INTEGER,\"CreateDate\" INTEGER DEFAULT (strftime('%s', 'now')),\"CareValue\" INTEGER DEFAULT 0,CONSTRAINT \"uk_HumanName\" UNIQUE (\"HumanName\" ASC))", tx);
        Execute("CREATE TABLE \"UserShopItem\" (\"ShopID\" INTEGER NOT NULL,\"ItemID\" INTEGER NOT NULL,\"ItemType\" INTEGER,\"CreateDate\" INTEGER,\"IsAllowSell\" INTEGER,\"MoneyType\" INTEGER,\"ItemPrice\" INTEGER,\"IsGetMoney\" INTEGER,\"BuyerName\" TEXT(14),\"ItemDBName\" TEXT(60) COLLATE NOCASE,\"ItemName\" TEXT(60) COLLATE NOCASE,PRIMARY KEY (\"ShopID\" ASC, \"ItemID\" ASC))", tx);
    }

    private void CreateShopIndexes(DbTransaction tx)
    {
        Execute("CREATE INDEX if not exists \"idx_HumanName\" ON \"UserShop\" (\"HumanName\" ASC)", tx);
        Execute("CREATE INDEX if not exists \"idx_ShopName\" ON \"UserShop\" (\"ShopName\" ASC)", tx);
        Execute("CREATE INDEX if not exists \"idx_IsBusiness\" ON \"UserShop\" (\"IsBusiness\" ASC)", tx);
        Execute("CREATE INDEX if not exists \"idx_ItemPrices\" ON \"UserShopItem\" (\"ItemPrice\" ASC)", tx);
        Execute("CREATE INDEX if not exists \"idx_ItemName\" ON \"UserShopItem\" (\"ItemName\" ASC)", tx);
        Execute("CREATE INDEX if not exists \"idx_ItemDBName\" ON \"UserShopItem\" (\"ItemDBName\" ASC)", tx);
    }

    private void CreateAuctionDataIndexes(DbTransaction tx)
    {
        Execute("CREATE INDEX if not exists \"idx_AuctionDataItemGroup\" ON \"AuctionData\" (\"ItemGroup\" ASC)", tx);
        Execute("CREATE INDEX if not exists \"idx_AuctionDataItemName\" ON \"AuctionData\" (\"ItemName\" ASC)", tx);
        Execute("CREATE INDEX if not exists \"idx_AuctionDataItemDBName\" ON \"AuctionData\" (\"ItemDBName\" ASC)", tx);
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
    private string ShortString(string? value, int maximumBytes) =>
        SqliteM2ShortString.Truncate(value, host.LegacyShortStringEncoding, maximumBytes);
    // The DTO keeps Delphi Byte/Word fields as Int32; narrow at the persistence boundary so a
    // host-side assignment has the same wrapping as assignment into packed TUserItem fields.
    private static int NarrowByte(int value) => unchecked((byte)value);
    private static int NarrowWord(int value) => unchecked((ushort)value);
    // Delphi's sqlite3_column_int path returns the low signed 32 bits. Convert.ToInt32 would
    // throw for valid SQLite INTEGER values outside Int32, including DWORD fields such as
    // HeroM2DressEffect; unchecked narrowing preserves the original reader semantics.
    private static int I(DbDataReader r, int i)
    {
        if (r.IsDBNull(i)) return 0;
        object value = r.GetValue(i);
        return value switch
        {
            long number => unchecked((int)number),
            int number => number,
            short number => number,
            sbyte number => number,
            byte number => number,
            ushort number => number,
            uint number => unchecked((int)number),
            ulong number => unchecked((int)number),
            double number => unchecked((int)TruncateSqliteInteger(number)),
            float number => unchecked((int)TruncateSqliteInteger(number)),
            decimal number => unchecked((int)(long)decimal.Truncate(number)),
            string text => ParseSqliteInteger(text),
            byte[] bytes => ParseSqliteInteger(Encoding.Latin1.GetString(bytes)),
            _ => unchecked((int)Convert.ToInt64(value, CultureInfo.InvariantCulture))
        };
    }
    private static bool B(DbDataReader r, int i) => I(r, i) != 0;
    private static string S(DbDataReader r, int i)
    {
        if (r.IsDBNull(i)) return string.Empty;
        object value = r.GetValue(i);
        string text = value is byte[] bytes
            ? Encoding.Latin1.GetString(bytes)
            : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        // TSQLStatement.GetColumnValueText/OrderGetColumnValueText construct an
        // AnsiString from PAnsiChar(sqlite3_column_text(...)), so embedded NUL ends the value.
        int terminator = text.IndexOf('\0');
        return terminator < 0 ? text : text[..terminator];
    }
    private static double D(DbDataReader r, int i)
    {
        if (r.IsDBNull(i)) return 0d;
        object value = r.GetValue(i);
        return value switch
        {
            double number => number,
            float number => number,
            long number => number,
            int number => number,
            short number => number,
            decimal number => (double)number,
            string text => ParseSqliteDouble(text),
            byte[] bytes => ParseSqliteDouble(Encoding.Latin1.GetString(bytes)),
            _ => Convert.ToDouble(value, CultureInfo.InvariantCulture)
        };
    }
    private static long TruncateSqliteInteger(double value)
    {
        if (double.IsNaN(value)) return 0;
        if (value >= 9223372036854775808d) return long.MaxValue;
        if (value <= -9223372036854775808d) return long.MinValue;
        return (long)Math.Truncate(value);
    }
    private static int ParseSqliteInteger(string text)
    {
        // sqlite3_column_int on TEXT uses sqlite3Atoi64, which stops at the first
        // decimal point or exponent marker. It does not evaluate floating-point text.
        int end = SqliteIntegerPrefixLength(text);
        if (end == 0) return 0;
        ReadOnlySpan<char> prefix = text.AsSpan(0, end);

        int index = 0;
        while (index < prefix.Length && IsSqliteWhitespace(prefix[index])) index++;
        bool negative = false;
        if (index < prefix.Length && (prefix[index] == '+' || prefix[index] == '-'))
        {
            negative = prefix[index] == '-';
            index++;
        }

        ulong magnitude = 0;
        bool overflow = false;
        for (; index < prefix.Length; index++)
        {
            int digit = prefix[index] - '0';
            if (magnitude > (ulong.MaxValue - (ulong)digit) / 10UL)
            {
                overflow = true;
                break;
            }
            magnitude = magnitude * 10UL + (ulong)digit;
        }
        if (overflow)
            return negative ? unchecked((int)long.MinValue) : unchecked((int)long.MaxValue);
        if (negative)
        {
            if (magnitude >= 9223372036854775808UL) return unchecked((int)long.MinValue);
            return unchecked((int)(-(long)magnitude));
        }
        if (magnitude > (ulong)long.MaxValue) return unchecked((int)long.MaxValue);
        return unchecked((int)(long)magnitude);
    }
    private static int SqliteIntegerPrefixLength(string text)
    {
        int index = 0;
        while (index < text.Length && IsSqliteWhitespace(text[index])) index++;
        if (index < text.Length && (text[index] == '+' || text[index] == '-')) index++;
        int firstDigit = index;
        while (index < text.Length && char.IsAsciiDigit(text[index])) index++;
        return index > firstDigit ? index : 0;
    }
    private static double ParseSqliteDouble(string text)
    {
        int end = SqliteNumericPrefixLength(text);
        return end > 0 && double.TryParse(text.AsSpan(0, end), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value
            : 0d;
    }
    private static int SqliteNumericPrefixLength(string text)
    {
        int index = 0;
        while (index < text.Length && IsSqliteWhitespace(text[index])) index++;
        if (index < text.Length && (text[index] == '+' || text[index] == '-')) index++;
        int digits = 0;
        while (index < text.Length && char.IsAsciiDigit(text[index]))
        {
            index++;
            digits++;
        }
        if (index < text.Length && text[index] == '.')
        {
            index++;
            while (index < text.Length && char.IsAsciiDigit(text[index]))
            {
                index++;
                digits++;
            }
        }
        if (digits == 0) return 0;
        if (index < text.Length && (text[index] == 'e' || text[index] == 'E'))
        {
            int exponent = index + 1;
            if (exponent < text.Length && (text[exponent] == '+' || text[exponent] == '-')) exponent++;
            int exponentDigits = exponent;
            while (exponent < text.Length && char.IsAsciiDigit(text[exponent])) exponent++;
            if (exponent > exponentDigits) index = exponent;
        }
        return index;
    }
    private static bool IsSqliteWhitespace(char value) => value is ' ' or '\t' or '\n' or '\f' or '\r' or '\v';
    private void EnsureOpen() { ThrowIfDisposed(); if (connection is null || connection.State != ConnectionState.Open) throw new InvalidOperationException("M2Data database has not been initialized."); }
    private void ThrowIfDisposed() { if (disposed) throw new ObjectDisposedException(nameof(SqliteM2DataDB)); }
    private void DisposeConnection() { var current = connection; connection = null; current?.Dispose(); }
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) return;
            disposed = true;
            DisposeConnection();
        }
    }
}
