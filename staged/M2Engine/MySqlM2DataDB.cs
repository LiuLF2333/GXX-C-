// Staged ADO.NET port of the MySQL M2 item store in MySqlM2DataDB.pas.
// Connection/provider setup and the Delphi game record conversion remain host boundaries.
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

public sealed class MySqlM2DataHost
{
    public required Func<DbConnection> ConnectionFactory { get; init; }
    /// <summary>Provider hook for the Delphi FDB.CharacterSetName = "utf8" setup.</summary>
    public Action<DbConnection>? ConfigureConnection { get; init; }
    public Action<string>? Log { get; init; }
    /// <summary>Delphi GetTickCount seam used by the ten-minute idle-connection keepalive.</summary>
    public Func<uint> TickCount { get; init; } = static () => unchecked((uint)Environment.TickCount);
    /// <summary>Windows ANSI encoding used by the source TUserItem ShortString fields.</summary>
    public Encoding LegacyShortStringEncoding { get; init; } = MySqlM2ShortString.DefaultEncoding;
    public string CurrentVersion { get; init; } = MySqlM2SchemaMigrator.CurrentVersion;
}

internal static class MySqlM2ShortString
{
    internal static Encoding DefaultEncoding { get; } = CreateDefaultEncoding();

    internal static string Truncate(string? value, Encoding encoding, int maximumBytes)
    {
        string text = value ?? string.Empty;
        byte[] bytes = encoding.GetBytes(text);
        // Delphi ShortString capacity counts ANSI bytes. Decode with replacement
        // after every conversion, both to canonicalize unrepresentable Unicode and
        // to handle a capacity cut through a multibyte character.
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

public sealed class MySqlM2Item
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
    /// <summary>Delphi TDateTime value: days from 1899-12-30.</summary>
    public double ItemFromDateTime { get; set; }
    public int InsuranceCount { get; set; }
    public int NewExpand3 { get; set; }
    public int NewExpand4 { get; set; }
    public int[] ValueAdd { get; } = new int[14];
    public int[] ElementAdd { get; } = new int[30];
    public int[] AddDataByte { get; } = new int[20];
    public int[] AddDataInt { get; } = new int[10];
    public string[] AddDataText { get; } = Enumerable.Repeat(string.Empty, 2).ToArray();
    public MySqlM2Flute[] Flutes { get; } = Enumerable.Range(0, 8).Select(_ => new MySqlM2Flute()).ToArray();
    public MySqlM2Progress[] Progress { get; } = Enumerable.Range(0, 2).Select(_ => new MySqlM2Progress()).ToArray();
    public MySqlM2Property[] Properties { get; } = Enumerable.Range(0, 20).Select(_ => new MySqlM2Property()).ToArray();
}

public sealed class MySqlM2Flute { public int GemIndex { get; set; } public int GemCount { get; set; } }
public sealed class MySqlM2Progress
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
public sealed class MySqlM2Property
{
    public int Color { get; set; }
    public int BindType { get; set; }
    public int ShowFlag { get; set; }
    public int Percent { get; set; }
    public int HintModule { get; set; }
    public int[] Values { get; } = new int[3];
}
public sealed record MySqlM2ItemRow(int ParentId, int ItemType, int ItemIndex, MySqlM2Item Item);
public sealed record MySqlM2MigrationStepResult(int Step, bool Committed, string? Error);
public sealed record MySqlM2MigrationReport(int OriginalVersion, IReadOnlyList<MySqlM2MigrationStepResult> Steps)
{
    public bool Succeeded => Steps.All(step => step.Committed);
}

/// <summary>
/// Exact legacy MySQL schema-version dispatcher. The source only upgrades five exact old
/// version values; unknown/current versions deliberately do nothing. Every numbered step has
/// its own transaction, and a failed step is rolled back and swallowed before the next step.
/// Failure to start or roll back a transaction escapes, matching Delphi's try/except placement.
/// </summary>
public static class MySqlM2SchemaMigrator
{
    public const string CurrentVersion = "20200916";
    private static readonly int[][] VersionSteps =
    {
        new[] { 1, 2, 3, 4, 5 },
        new[] { 2, 3, 4, 5 },
        new[] { 3, 4, 5 },
        new[] { 4, 5 },
        new[] { 5 }
    };
    private static readonly int[] KnownVersions = { 20180615, 20190314, 20190606, 20190929, 20200813 };

    public static IReadOnlyList<int> Plan(int databaseVersion)
    {
        int index = Array.IndexOf(KnownVersions, databaseVersion);
        return index < 0 ? Array.Empty<int>() : VersionSteps[index];
    }

    public static int ReadVersion(DbConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        using var command = connection.CreateCommand();
        command.CommandText = "select ConstValue from db_constant where ConstName = @p0";
        AddParameter(command, "@p0", "m2data_version");
        object? value = command.ExecuteScalar();
        if (value is null || value is DBNull) return 0;
        return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int version) ? version : 0;
    }

    public static MySqlM2MigrationReport Upgrade(DbConnection connection, string currentVersion = CurrentVersion,
        Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (connection.State != ConnectionState.Open) connection.Open();
        int oldVersion = ReadVersion(connection);
        var results = new List<MySqlM2MigrationStepResult>();
        foreach (int step in Plan(oldVersion))
        {
            // Delphi calls StartTransaction before entering the step's try block.
            DbTransaction transaction = connection.BeginTransaction();
            try
            {
                foreach (string sql in StepSql(step)) Execute(connection, transaction, sql);
                using (var command = connection.CreateCommand())
                {
                    command.Transaction = transaction;
                    command.CommandText = "REPLACE INTO db_constant(ConstName, ConstValue) values (@p0, @p1)";
                    AddParameter(command, "@p0", "m2data_version");
                    AddParameter(command, "@p1", currentVersion);
                    command.ExecuteNonQuery();
                }
                transaction.Commit();
                results.Add(new(step, true, null));
            }
            catch (Exception error)
            {
                // Delphi's except block calls RollBack without a nested handler.
                transaction.Rollback();
                log?.Invoke(error.Message);
                results.Add(new(step, false, error.Message));
            }
            finally { transaction.Dispose(); }
        }
        return new(oldVersion, results);
    }

    public static IReadOnlyList<string> StepSql(int step) => step switch
    {
        1 => new[]
        {
            "ALTER TABLE ItemProperty ADD COLUMN `Value2` INTEGER DEFAULT 0",
            "ALTER TABLE ItemProperty ADD COLUMN `Value3` INTEGER DEFAULT 0"
        },
        2 => new[] { "ALTER TABLE ItemFlute ADD COLUMN `OverlapCount` INTEGER DEFAULT 0" },
        3 => new[]
        {
            "ALTER TABLE Items ADD COLUMN `NewExpand3` INTEGER DEFAULT 0",
            "ALTER TABLE Items ADD COLUMN `NewExpand4` INTEGER DEFAULT 0"
        },
        4 => new[] { "ALTER TABLE ItemProperty ADD COLUMN `HintModule` INTEGER DEFAULT 0" },
        5 => new[]
        {
            "DROP TABLE IF EXISTS `ItemAddDataByte`",
            CreateIndexedTable("ItemAddDataByte", "INTEGER"),
            "DROP TABLE IF EXISTS `ItemAddDataInt`",
            CreateIndexedTable("ItemAddDataInt", "INTEGER"),
            "DROP TABLE IF EXISTS `ItemAddDataText`",
            CreateIndexedTable("ItemAddDataText", "VARCHAR(30)")
        },
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "Unknown MySQL M2 data migration step.")
    };

    private static string CreateIndexedTable(string table, string valueType) =>
        $"CREATE TABLE `{table}` (`ParentID` INTEGER NOT NULL, `ItemType` INTEGER NOT NULL, `ItemIndex` INTEGER NOT NULL, `ValueIndex` INTEGER NOT NULL, `Value` {valueType}, PRIMARY KEY (`ParentID`, `ItemType`, `ItemIndex`, `ValueIndex`))";

    private static void Execute(DbConnection connection, DbTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    internal static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}

/// <summary>ADO.NET adapter for the common Items and indexed child tables.</summary>
public sealed class MySqlM2DataDB : IDisposable
{
    public const uint KeepAliveIntervalMilliseconds = 10u * 60 * 1000;
    private const string ItemColumns = "MakeIndex,DBIndex,Name,Dura,DuraMax,HeroM2DressEffect,UpgradeCount,IsStartTime,LimitTime,HeroM2Light,Color,IsBind,BindOption,Effect,NewLooks,NewShape,FluteCount,PropertyText,PropertyTextColor,ItemFrom,ItemFromMap,ItemFromMon,ItemFromMaker,ItemFromDate,InsuranceCount,NewExpand3,NewExpand4";
    private readonly object sync = new();
    private readonly MySqlM2DataHost host;
    private DbConnection? connection;
    private bool disposed;
    private uint lastRequestTick;

    public MySqlM2DataDB(MySqlM2DataHost host) => this.host = host ?? throw new ArgumentNullException(nameof(host));
    public DbConnection? DataBase { get { lock (sync) return connection; } }
    public MySqlM2MigrationReport? MigrationReport { get; private set; }

    public void Initialize()
    {
        lock (sync)
        {
            ThrowIfDisposed();
            if (connection is not null)
                throw new InvalidOperationException("M2Data database is already initialized. Call Final() before reinitializing.");
            MigrationReport = null;
            try
            {
                connection = host.ConnectionFactory() ?? throw new InvalidOperationException("The MySQL connection factory returned null.");
                if (connection.State != ConnectionState.Open) connection.Open();
                host.ConfigureConnection?.Invoke(connection); // Delphi sets CharacterSetName to utf8 here.
                MigrationReport = MySqlM2SchemaMigrator.Upgrade(connection, host.CurrentVersion, host.Log);
                lastRequestTick = host.TickCount();
            }
            catch
            {
                try { DisposeConnection(); } catch { }
                throw;
            }
        }
    }

    /// <summary>
    /// Mirrors TMySqlM2DataDB.Run: ping an open MySQL connection after ten idle minutes.
    /// Unsigned subtraction deliberately preserves Delphi LongWord tick-wrap behavior.
    /// Returns true only when the ping ran successfully.
    /// </summary>
    public bool Run()
    {
        lock (sync)
        {
            if (connection is null || connection.State != ConnectionState.Open) return false;
            uint now = host.TickCount();
            if (!KeepAliveIsDue(now, lastRequestTick)) return false;
            using var command = connection.CreateCommand();
            command.CommandText = "select 1";
            _ = command.ExecuteScalar();
            lastRequestTick = host.TickCount();
            return true;
        }
    }

    public static bool KeepAliveIsDue(uint now, uint lastRequest) =>
        unchecked(now - lastRequest) >= KeepAliveIntervalMilliseconds;

    public IReadOnlyList<MySqlM2ItemRow> LoadItems(int parentId, int itemType, bool sortByDbIndex = false)
    {
        lock (sync)
        {
            EnsureOpen();
            string order = sortByDbIndex ? " ORDER BY DBIndex" : string.Empty;
            var pending = new List<(int ItemIndex, MySqlM2Item Item)>();
            using (var command = Command($"SELECT ItemIndex,{ItemColumns} FROM Items WHERE ParentID=@p0 AND ItemType=@p1{order}", parentId, itemType))
            using (var reader = OpenReader(command))
                while (reader.Read()) pending.Add((I(reader, 0), ReadItem(reader, 1)));

            var result = new List<MySqlM2ItemRow>(pending.Count);
            foreach (var row in pending)
            {
                // Preserve source behavior: bulk loading binds ItemType=0 for ItemFlute rows.
                LoadChildren(row.Item, parentId, itemType, row.ItemIndex, fluteType: 0);
                result.Add(new(parentId, itemType, row.ItemIndex, row.Item));
            }
            return result;
        }
    }

    public MySqlM2Item LoadItem(int parentId, int itemType, int itemIndex)
    {
        lock (sync)
        {
            EnsureOpen();
            var item = new MySqlM2Item();
            using (var command = Command($"SELECT {ItemColumns} FROM Items WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2", parentId, itemType, itemIndex))
            using (var reader = OpenReader(command))
                if (reader.Read()) item = ReadItem(reader, 0);
            LoadChildren(item, parentId, itemType, itemIndex, itemType);
            return item;
        }
    }

    /// <summary>
    /// Inserts the base row and nonzero indexed records without a surrounding transaction or
    /// child-row cleanup, as in Delphi DoSaveItemToDB. A failed later insert may leave earlier rows.
    /// </summary>
    public void SaveItem(int parentId, int itemType, int itemIndex, MySqlM2Item item)
    {
        lock (sync)
        {
            EnsureOpen();
            ArgumentNullException.ThrowIfNull(item);
            Execute($"INSERT INTO Items(ParentID,ItemType,ItemIndex,{ItemColumns}) VALUES({Params(30)})",
                parentId, itemType, itemIndex, item.MakeIndex, NarrowWord(item.DbIndex), ShortString(item.Name, 60), NarrowWord(item.Dura), NarrowWord(item.DuraMax),
                // Delphi passes dwHeroM2DressEffect to OrderBindParamInt (signed MYSQL_TYPE_LONG).
                unchecked((int)item.HeroDressEffect), NarrowByte(item.UpgradeCount), item.StartTime, item.LimitTime, NarrowByte(item.HeroLight), NarrowByte(item.Color),
                item.IsBind, NarrowByte(item.BindOption), NarrowWord(item.Effect), NarrowWord(item.NewLooks), NarrowWord(item.NewShape), NarrowByte(item.FluteCount),
                ShortString(item.PropertyText, 128), NarrowByte(item.PropertyTextColor), NarrowByte(item.ItemFromType), ShortString(item.ItemFromMap, 30), ShortString(item.ItemFromMonster, 40),
                ShortString(item.ItemFromMaker, 14), item.ItemFromDateTime, NarrowWord(item.InsuranceCount), NarrowWord(item.NewExpand3), NarrowWord(item.NewExpand4));

            for (int i = 0; i < item.ValueAdd.Length; i++) if (item.ValueAdd[i] != 0) InsertIndexed("ItemValueAdd", parentId, itemType, itemIndex, i, item.ValueAdd[i]);
            for (int i = 0; i < item.ElementAdd.Length; i++) if (NarrowWord(item.ElementAdd[i]) != 0) InsertIndexed("ItemElementAdd", parentId, itemType, itemIndex, i, NarrowWord(item.ElementAdd[i]));
            for (int i = 0; i < item.AddDataByte.Length; i++) if (NarrowByte(item.AddDataByte[i]) != 0) InsertIndexed("ItemAddDataByte", parentId, itemType, itemIndex, i, NarrowByte(item.AddDataByte[i]));
            for (int i = 0; i < item.AddDataInt.Length; i++) if (item.AddDataInt[i] != 0) InsertIndexed("ItemAddDataInt", parentId, itemType, itemIndex, i, item.AddDataInt[i]);
            for (int i = 0; i < item.AddDataText.Length; i++)
            {
                string value = ShortString(item.AddDataText[i], 20);
                if (value.Length > 0) InsertIndexed("ItemAddDataText", parentId, itemType, itemIndex, i, value);
            }
            for (int i = 0; i < item.Flutes.Length; i++)
                if (NarrowWord(item.Flutes[i].GemIndex) != 0) Execute("INSERT INTO ItemFlute(ParentID,ItemType,ItemIndex,ValueIndex,Value,OverlapCount) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)", parentId, itemType, itemIndex, i, NarrowWord(item.Flutes[i].GemIndex), NarrowWord(item.Flutes[i].GemCount));
            for (int i = 0; i < item.Progress.Length; i++)
            {
                var progress = item.Progress[i];
                if (progress.Open) Execute("INSERT INTO ItemProgress(ParentID,ItemType,ItemIndex,ValueIndex,IsOpen,NameColor,Count,ShowType,Max,Value,Level,Name) VALUES(" + Params(12) + ")",
                    parentId, itemType, itemIndex, i, progress.Open, NarrowByte(progress.NameColor), NarrowByte(progress.Count), NarrowByte(progress.ShowType), NarrowWord(progress.Max), NarrowWord(progress.Value), NarrowWord(progress.Level), ShortString(progress.Name, 31));
            }
            for (int i = 0; i < item.Properties.Length; i++)
            {
                var property = item.Properties[i];
                // Delphi persists a custom-property row only if at least one value is strictly positive.
                if (property.Values[0] > 0 || property.Values[1] > 0 || property.Values[2] > 0)
                    Execute("INSERT INTO ItemProperty(ParentID,ItemType,ItemIndex,ValueIndex,Color,BindType,ShowFlag,IsPercent,HintModule,Value,Value2,Value3) VALUES(" + Params(12) + ")",
                        parentId, itemType, itemIndex, i, NarrowByte(property.Color), NarrowByte(property.BindType), NarrowByte(property.ShowFlag), NarrowByte(property.Percent),
                        NarrowByte(property.HintModule), property.Values[0], property.Values[1], property.Values[2]);
            }
        }
    }

    public void Final() { lock (sync) DisposeConnection(); }
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) return;
            disposed = true;
            DisposeConnection();
        }
    }

    private void LoadChildren(MySqlM2Item item, int parent, int type, int index, int fluteType)
    {
        ReadIndexed("ItemValueAdd", parent, type, index, item.ValueAdd);
        ReadIndexed("ItemElementAdd", parent, type, index, item.ElementAdd, NarrowWord);
        ReadIndexed("ItemAddDataByte", parent, type, index, item.AddDataByte, NarrowByte);
        ReadIndexed("ItemAddDataInt", parent, type, index, item.AddDataInt);
        ReadTextIndexed("ItemAddDataText", parent, type, index, item.AddDataText, 20);
        using (var command = Command("SELECT ValueIndex,Value,OverlapCount FROM ItemFlute WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2", parent, fluteType, index))
        using (var reader = OpenReader(command)) while (reader.Read())
        {
            int n = I(reader, 0); if (!Valid(n, item.Flutes.Length)) continue;
            item.Flutes[n].GemIndex = NarrowWord(I(reader, 1)); item.Flutes[n].GemCount = NarrowWord(I(reader, 2));
            if (item.Flutes[n].GemIndex > 0 && item.Flutes[n].GemCount == 0) item.Flutes[n].GemCount = 1;
        }
        using (var command = Command("SELECT ValueIndex,IsOpen,NameColor,Count,ShowType,Max,Value,Level,Name FROM ItemProgress WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2", parent, type, index))
        using (var reader = OpenReader(command)) while (reader.Read())
        {
            int n = I(reader, 0); if (!Valid(n, item.Progress.Length)) continue;
            var p = item.Progress[n]; p.Open = B(reader, 1); p.NameColor = NarrowByte(I(reader, 2)); p.Count = NarrowByte(I(reader, 3)); p.ShowType = NarrowByte(I(reader, 4));
            p.Max = NarrowWord(I(reader, 5)); p.Value = NarrowWord(I(reader, 6)); p.Level = NarrowWord(I(reader, 7)); p.Name = ShortString(S(reader, 8), 31);
        }
        using (var command = Command("SELECT ValueIndex,Color,BindType,ShowFlag,IsPercent,HintModule,Value,Value2,Value3 FROM ItemProperty WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2", parent, type, index))
        using (var reader = OpenReader(command)) while (reader.Read())
        {
            int n = I(reader, 0); if (!Valid(n, item.Properties.Length)) continue;
            var p = item.Properties[n]; p.Color = NarrowByte(I(reader, 1)); p.BindType = NarrowByte(I(reader, 2)); p.ShowFlag = NarrowByte(I(reader, 3)); p.Percent = NarrowByte(I(reader, 4));
            p.HintModule = NarrowByte(I(reader, 5)); p.Values[0] = I(reader, 6); p.Values[1] = I(reader, 7); p.Values[2] = I(reader, 8);
        }
    }

    private void ReadIndexed(string table, int parent, int type, int index, int[] values, Func<int, int>? narrow = null)
    {
        using var command = Command($"SELECT ValueIndex,Value FROM `{table}` WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2", parent, type, index);
        using var reader = OpenReader(command); while (reader.Read()) { int n = I(reader, 0); if (Valid(n, values.Length)) { int value = I(reader, 1); values[n] = narrow is null ? value : narrow(value); } }
    }
    private void ReadTextIndexed(string table, int parent, int type, int index, string[] values, int maximumBytes)
    {
        using var command = Command($"SELECT ValueIndex,Value FROM `{table}` WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2", parent, type, index);
        using var reader = OpenReader(command); while (reader.Read()) { int n = I(reader, 0); if (Valid(n, values.Length)) values[n] = ShortString(S(reader, 1), maximumBytes); }
    }
    private void InsertIndexed(string table, int parent, int type, int itemIndex, int valueIndex, object value) =>
        Execute($"INSERT INTO `{table}`(ParentID,ItemType,ItemIndex,ValueIndex,Value) VALUES(@p0,@p1,@p2,@p3,@p4)", parent, type, itemIndex, valueIndex, value);

    private MySqlM2Item ReadItem(DbDataReader r, int start) => new()
    {
        MakeIndex = I(r, start), DbIndex = NarrowWord(I(r, start + 1)), Name = ShortString(S(r, start + 2), 60), Dura = NarrowWord(I(r, start + 3)), DuraMax = NarrowWord(I(r, start + 4)),
        HeroDressEffect = unchecked((uint)I(r, start + 5)), UpgradeCount = NarrowByte(I(r, start + 6)), StartTime = B(r, start + 7), LimitTime = I(r, start + 8),
        HeroLight = NarrowByte(I(r, start + 9)), Color = NarrowByte(I(r, start + 10)), IsBind = B(r, start + 11), BindOption = NarrowByte(I(r, start + 12)), Effect = NarrowWord(I(r, start + 13)),
        NewLooks = NarrowWord(I(r, start + 14)), NewShape = NarrowWord(I(r, start + 15)), FluteCount = NarrowByte(I(r, start + 16)), PropertyText = ShortString(S(r, start + 17), 128), PropertyTextColor = NarrowByte(I(r, start + 18)),
        ItemFromType = NarrowByte(I(r, start + 19)), ItemFromMap = ShortString(S(r, start + 20), 30), ItemFromMonster = ShortString(S(r, start + 21), 40), ItemFromMaker = ShortString(S(r, start + 22), 14),
        ItemFromDateTime = D(r, start + 23), InsuranceCount = NarrowWord(I(r, start + 24)), NewExpand3 = NarrowWord(I(r, start + 25)), NewExpand4 = NarrowWord(I(r, start + 26))
    };

    private int Execute(string sql, params object?[] values)
    {
        using var command = Command(sql, values);
        int affectedRows = command.ExecuteNonQuery();
        // Delphi OnRequest fires after a successful Step/Exec, not before execution.
        lastRequestTick = host.TickCount();
        return affectedRows;
    }
    private DbDataReader OpenReader(DbCommand command)
    {
        var reader = command.ExecuteReader();
        lastRequestTick = host.TickCount();
        return reader;
    }
    private DbCommand Command(string sql, params object?[] values)
    {
        EnsureOpen();
        var command = connection!.CreateCommand(); command.CommandText = sql;
        for (int i = 0; i < values.Length; i++) MySqlM2SchemaMigrator.AddParameter(command, "@p" + i.ToString(CultureInfo.InvariantCulture), values[i] ?? DBNull.Value);
        return command;
    }
    private static string Params(int count) => string.Join(",", Enumerable.Range(0, count).Select(i => "@p" + i.ToString(CultureInfo.InvariantCulture)));
    private static bool Valid(int index, int length) => (uint)index < (uint)length;
    private string ShortString(string? value, int maximumBytes) =>
        MySqlM2ShortString.Truncate(value, host.LegacyShortStringEncoding, maximumBytes);
    // The public storage DTO keeps Delphi Byte/Word fields as Int32 values; preserve their low bits
    // at the database boundary, matching assignment into the packed Pascal TUserItem records.
    private static int NarrowByte(int value) => unchecked((byte)value);
    private static int NarrowWord(int value) => unchecked((ushort)value);
    // Some MySQL providers expose unsigned 32-bit Delphi DWORD columns as Int64.
    private static int I(DbDataReader reader, int index) => reader.IsDBNull(index) ? 0 : unchecked((int)Convert.ToInt64(reader.GetValue(index), CultureInfo.InvariantCulture));
    private static bool B(DbDataReader reader, int index) => I(reader, index) != 0;
    private static string S(DbDataReader reader, int index) => reader.IsDBNull(index) ? string.Empty : Convert.ToString(reader.GetValue(index), CultureInfo.InvariantCulture) ?? string.Empty;
    private static double D(DbDataReader reader, int index) => reader.IsDBNull(index) ? 0d : Convert.ToDouble(reader.GetValue(index), CultureInfo.InvariantCulture);
    private void EnsureOpen() { ThrowIfDisposed(); if (connection is null || connection.State != ConnectionState.Open) throw new InvalidOperationException("M2Data database has not been initialized."); }
    private void ThrowIfDisposed() { if (disposed) throw new ObjectDisposedException(nameof(MySqlM2DataDB)); }
    private void DisposeConnection()
    {
        var current = connection;
        connection = null;
        current?.Dispose();
    }
}
