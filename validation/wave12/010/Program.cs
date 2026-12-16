using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

TestShopMappingAndInitialization();
TestSellItemQueryAndMapping();
TestSellItemCountFilterParity();
TestMakeIndexMapping();
TestAddItemTransaction();
TestDeleteItemTransaction();
Console.WriteLine("MySqlUserShopDB Wave12/010 checks passed.");

static void TestShopMappingAndInitialization()
{
    var database = new FakeDatabase();
    database.NonQuery = _ => 1;
    database.Reader = command => command.CommandText.Contains("FROM UserShop A WHERE A.HumanName", StringComparison.Ordinal)
        ? Table(
            ["ShopID", "HumanName", "ShopName", "IsBusiness", "CreateDate", "CareValue", "Sell", "Sold", "Storage"],
            [17, "master", "stall", true, new DateTime(2024, 2, 3, 4, 5, 6), 11, 5, 4, 3])
        : Table(["Value"], []);

    using var shopDb = new MySqlUserShopDB(database.Connect, new TestHost(), 71);
    bool rejectedBeforeInitialize = false;
    try { _ = shopDb.GetShopInfo("master"); }
    catch (InvalidOperationException) { rejectedBeforeInitialize = true; }
    Check(rejectedBeforeInitialize, "public calls require initialization");

    shopDb.Initialize();
    Check(database.Commands.Count == 1 && database.Commands[0].CommandText == "UPDATE UserShop SET IsBusiness = 0",
        "default initialization closes shops");
    UserShopRecord? shop = shopDb.GetShopInfo("master");
    Check(shop is { ShopId: 17, MasterName: "master", ShopName: "stall", IsBusiness: true,
        CreateDate: var created, CareValue: 11, SellItemCount: 5, SoldItemCount: 4, StorageItemCount: 3 } &&
        created == new DateTime(2024, 2, 3, 4, 5, 6), "shop projection maps to source fields in order");
    RecordedCommand query = database.Commands[^1];
    Check(query.CommandText.Contains("A.ShopID,A.HumanName,A.ShopName,A.IsBusiness,A.CreateDate,A.CareValue", StringComparison.Ordinal) &&
        query.Parameters.SequenceEqual(["master"]), "shop lookup binds the HumanName predicate");
}

static void TestSellItemQueryAndMapping()
{
    const string hostile = "%' OR 1=1 --_";
    var database = new FakeDatabase();
    database.Reader = _ => Table(
        ["ShopID", "ItemID", "MoneyType", "ItemType", "IsAllowSell", "ItemPrice", "CreateDate", "IsGetMoney", "BuyerName", "ShopName", "HumanName"],
        [8, 19, 2, 3, 2, 450, new DateTime(2025, 6, 7), false, "", "shop", "owner"]);
    var host = new TestHost { OfflineCloseMyShop = true, LoadedItem = new object() };
    using var shopDb = new MySqlUserShopDB(database.Connect, host, 71);
    shopDb.Initialize(closeAllShops: false);

    IReadOnlyList<UserShopItemRecord> items = shopDb.GetSellItems(true, -4, "owner", hostile,
        itemType: 3, moneyType: 2, minPrice: 100, maxPrice: 900, sortType: 1);
    Check(items.Count == 1, "selling item row returned");
    UserShopItemRecord item = items[0];
    Check(item.ShopId == 8 && item.ItemId == 19 && item.MoneyType == 2 && item.ItemType == 3 &&
        item.AllowSell == 2 && item.Price == 450 && item.BuyerName == "" && item.ShopName == "shop" &&
        item.MasterName == "owner" && ReferenceEquals(item.UserItem, host.LoadedItem),
        "item result maps all projected columns and loads opaque item payload");
    // The fake records generated SQL and returns canned rows independent of LIMIT/OFFSET.
    // Assert the source's signed parameter directly; a real MySQL provider handles the
    // negative offset as a statement error, while SQLite behavior is tested separately.
    RecordedCommand query = database.Commands[^1];
    Check(query.CommandText.Contains("(A.IsAllowSell>=1 AND A.IsAllowSell<=2)", StringComparison.Ordinal) &&
        query.CommandText.Contains("B.IsBusiness=1", StringComparison.Ordinal) &&
        query.CommandText.Contains("ORDER BY A.ItemPrice DESC LIMIT 5 OFFSET -4", StringComparison.Ordinal),
        "my-shop selling query applies source status, offline-shop and sort rules while passing its signed offset through");
    Check(!query.CommandText.Contains(hostile, StringComparison.Ordinal) &&
        query.Parameters.SequenceEqual([3, 2, 100, 900, $"%{hostile}%", "owner"]),
        "item filters remain bound parameters in source order");
    Check(host.LoadCalls is [{ ShopId: 8, ItemType: 71, ItemId: 19 }],
        "loaded item uses the configured user-shop item type");
}

static void TestMakeIndexMapping()
{
    var database = new FakeDatabase();
    database.Reader = _ => Table(
        ["ShopID", "ItemID", "MoneyType", "ItemType", "IsAllowSell", "ItemPrice", "CreateDate", "IsGetMoney", "BuyerName", "ShopName", "HumanName", "MakeIndex", "DBIndex", "IsBind", "BindOption", "Dura"],
        [21, 22, 3, 4, 1, 555, new DateTime(2023, 8, 9), true, "buyer", "shop", "owner", 123456, 789, true, 6, 321]);
    using var shopDb = new MySqlUserShopDB(database.Connect, new TestHost { OfflineCloseMyShop = true }, 71);
    shopDb.Initialize(closeAllShops: false);

    bool found = shopDb.GetHumanItemWithMakeIndex(false, "owner", ShopItemType.Selling, 123456, out var result);
    Check(found && result is not null, "make-index lookup returns a row");
    Check(result is { ShopId: 21, ItemId: 22, MoneyType: 3, ItemType: 4, AllowSell: 1, Price: 555,
        GetMoney: true, BuyerName: "buyer", ShopName: "shop", MasterName: "owner", MakeIndex: 123456,
        ItemIndex: 789, IsBind: true, BindOption: 6, Durability: 321 },
        "make-index lookup maps the standard item metadata columns");
    RecordedCommand query = database.Commands[^1];
    Check(query.Parameters.SequenceEqual([1, 1, 1, 1, "owner", 123456]) &&
        query.CommandText.Contains("C.MakeIndex=@p5", StringComparison.Ordinal),
        "make-index filters preserve business, owner, and make-index argument order");
}

static void TestSellItemCountFilterParity()
{
    var database = new FakeDatabase { Scalar = _ => 6 };
    using var shopDb = new MySqlUserShopDB(database.Connect, new TestHost(), 71);
    shopDb.Initialize(closeAllShops: false);

    Check(shopDb.GetSellItemsCount(myShop: false) == 6, "unfiltered selling count is returned");
    RecordedCommand defaultCount = database.Commands[^1];
    Check(defaultCount.CommandText.Contains("(A.IsAllowSell>=1 AND A.IsAllowSell<=2)", StringComparison.Ordinal) &&
        defaultCount.CommandText.Contains("A.ItemType>=@p0", StringComparison.Ordinal) &&
        defaultCount.CommandText.Contains("A.ItemType<=@p1", StringComparison.Ordinal) &&
        defaultCount.CommandText.Contains("A.MoneyType>=@p2", StringComparison.Ordinal) &&
        defaultCount.CommandText.Contains("A.MoneyType<=@p3", StringComparison.Ordinal) &&
        defaultCount.CommandText.Contains("A.ItemPrice>=@p4", StringComparison.Ordinal) &&
        defaultCount.CommandText.Contains("A.ItemPrice<=@p5", StringComparison.Ordinal) &&
        defaultCount.Parameters.Select(Convert.ToInt32).SequenceEqual([0, 255, 0, 6, 0, int.MaxValue]),
        "no-keyword selling count matches source status and prepared range defaults");

    _ = shopDb.GetSellItemsCount(myShop: false, keyword: "blade");
    RecordedCommand keywordCount = database.Commands[^1];
    Check(keywordCount.CommandText.Contains("A.IsAllowSell=1", StringComparison.Ordinal) &&
        !keywordCount.CommandText.Contains("A.ItemType>=", StringComparison.Ordinal) &&
        !keywordCount.CommandText.Contains("A.MoneyType>=", StringComparison.Ordinal) &&
        !keywordCount.CommandText.Contains("A.ItemPrice>=", StringComparison.Ordinal) &&
        keywordCount.Parameters.SequenceEqual(["%blade%"]),
        "keyword selling count follows the source dynamic-SQL branch without prepared defaults");

    _ = shopDb.GetSellItems(myShop: false, startIndex: 0);
    RecordedCommand itemPage = database.Commands[^1];
    Check(itemPage.CommandText.Contains("A.IsAllowSell=1", StringComparison.Ordinal) &&
        itemPage.Parameters.Select(Convert.ToInt32).SequenceEqual([0, 255, 0, 6, 0, int.MaxValue]),
        "no-keyword selling page retains the source non-shop status and fallback ranges");
}

static void TestAddItemTransaction()
{
    var database = new FakeDatabase { Scalar = _ => 42, NonQuery = _ => 1 };
    var host = new TestHost { CustomName = "custom", ProcessedName = "processed" };
    using var shopDb = new MySqlUserShopDB(database.Connect, host, 71);
    shopDb.Initialize(closeAllShops: false);
    var record = new UserShopItemRecord
    {
        ItemType = 2, CreateDate = new DateTime(2022, 1, 2), AllowSell = 1,
        MoneyType = 3, Price = 900, GetMoney = true, BuyerName = "buyer", UserItem = new object()
    };

    Check(shopDb.AddItem(8, record, "standard-db-name"), "add item reports inserted row");
    Check(record.ShopId == 8 && record.ItemId == 42, "new item receives the MAX(ItemID)+1 query result");
    RecordedCommand insert = database.Commands.Single(command => command.CommandText.StartsWith("INSERT INTO UserShopItem", StringComparison.Ordinal));
    Check(insert.Parameters.SequenceEqual([8, 42, (byte)2, record.CreateDate, (byte)1, (byte)3, 900, true,
        "buyer", "standard-db-name", "processed"]), "insert maps item fields and processed custom name");
    Check(insert.Transaction is not null && host.SaveCalls.Count == 1 &&
        ReferenceEquals(insert.Transaction, host.SaveCalls[0].Transaction) &&
        ReferenceEquals(insert.Connection, host.SaveCalls[0].Connection) &&
        host.SaveCalls[0] is { ShopId: 8, ItemType: 71, ItemId: 42 },
        "item payload persistence shares the metadata transaction and configured item type");
    Check(database.Transactions.Single().Committed && !database.Transactions.Single().RolledBack,
        "add item commits once save succeeds");
}

static void TestDeleteItemTransaction()
{
    var database = new FakeDatabase { NonQuery = _ => 1 };
    using var shopDb = new MySqlUserShopDB(database.Connect, new TestHost(), 71);
    shopDb.Initialize(closeAllShops: false);
    Check(shopDb.DeleteItem(8, 43), "delete item completes");

    RecordedCommand[] deletes = database.Commands
        .Where(command => command.CommandText.StartsWith("DELETE FROM ", StringComparison.Ordinal)).ToArray();
    string[] itemTables = ["ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
        "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd", "Items"];
    Check(deletes.Length == 10 && itemTables.All(table =>
        deletes.Any(command => command.CommandText.StartsWith($"DELETE FROM {table} ", StringComparison.Ordinal))),
        "delete removes the nine M2 item payload tables and the shop item row");
    Check(deletes.All(command => command.Transaction is not null &&
        command.Parameters.SequenceEqual(command.CommandText.Contains("UserShopItem", StringComparison.Ordinal)
            ? [8, 43] : [71, 8, 43])), "delete predicates carry item type, shop, and item IDs");
    Check(database.Transactions.Single() is { Committed: true, RolledBack: false } &&
        deletes.Select(command => command.Transaction).Distinct().Count() == 1,
        "all delete statements share a committed transaction");
}

static DataTable Table(string[] names, params object?[][] rows)
{
    var table = new DataTable();
    foreach (string name in names) table.Columns.Add(name, typeof(object));
    foreach (object?[] row in rows)
    {
        var dataRow = table.NewRow();
        for (int index = 0; index < row.Length; index++) dataRow[index] = row[index] ?? DBNull.Value;
        table.Rows.Add(dataRow);
    }
    return table;
}

sealed class TestHost : IUserShopDbHost
{
    public bool OfflineCloseMyShop { get; init; }
    public bool SellItemExpiryEnabled { get; init; }
    public int SellItemExpiryMinutes { get; init; }
    public int MaxStorageItemCount { get; init; }
    public object? LoadedItem { get; init; }
    public string? CustomName { get; init; }
    public string ProcessedName { get; init; } = "";
    public List<(int ShopId, int ItemType, int ItemId)> LoadCalls { get; } = [];
    public List<(DbConnection Connection, DbTransaction Transaction, int ShopId, int ItemType, int ItemId)> SaveCalls { get; } = [];
    public List<string> Errors { get; } = [];

    public bool IsNoStorageBindOption(byte bindOption) => false;
    public bool IsItemStorageForbidden(ushort itemIndex) => false;
    public bool IsValidStandardItem(ushort itemIndex) => true;
    public bool NeedsIdentification(ushort itemIndex) => false;
    public string? GetCustomItemName(object? userItem) => CustomName;
    public string GetStandardItemName(ushort itemIndex) => $"item-{itemIndex}";
    public object? LoadItemFromDb(DbConnection connection, DbTransaction? transaction, int shopId, int itemType, int itemId)
    {
        LoadCalls.Add((shopId, itemType, itemId));
        return LoadedItem;
    }
    public void SaveItemToDb(DbConnection connection, DbTransaction transaction, object? userItem, int shopId, int itemType, int itemId) =>
        SaveCalls.Add((connection, transaction, shopId, itemType, itemId));
    public (bool IsBind, byte BindOption)? GetItemBind(DbConnection connection, int shopId, int itemType, int itemId) => null;
    public void LogExpiredItemMoved(string itemName, int makeIndex, string masterName) { }
    public string ProcessItemName(string name) => ProcessedName;
    public void ReportDatabaseError(string message) => Errors.Add(message);
}

sealed class FakeDatabase
{
    public List<RecordedCommand> Commands { get; } = [];
    public List<FakeTransaction> Transactions { get; } = [];
    public Func<RecordedCommand, int> NonQuery { get; set; } = _ => 0;
    public Func<RecordedCommand, object?> Scalar { get; set; } = _ => null;
    public Func<RecordedCommand, DataTable> Reader { get; set; } = _ => new DataTable();

    public DbConnection Connect() => new FakeConnection(this);
    public int Execute(RecordedCommand command) { Commands.Add(command); return NonQuery(command); }
    public object? GetScalar(RecordedCommand command) { Commands.Add(command); return Scalar(command); }
    public DbDataReader Read(RecordedCommand command) { Commands.Add(command); return Reader(command).CreateDataReader(); }
}

sealed record RecordedCommand(string CommandText, object?[] Parameters, FakeConnection Connection, FakeTransaction? Transaction);

sealed class FakeConnection(FakeDatabase database) : DbConnection
{
    private ConnectionState _state = ConnectionState.Closed;
    [AllowNull]
    public override string ConnectionString { get; set; } = "fake";
    public override string Database => "fake";
    public override string DataSource => "fake";
    public override string ServerVersion => "1";
    public override ConnectionState State => _state;
    public override void ChangeDatabase(string databaseName) { }
    public override void Close() => _state = ConnectionState.Closed;
    public override void Open() => _state = ConnectionState.Open;
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        var transaction = new FakeTransaction(this, isolationLevel);
        database.Transactions.Add(transaction);
        return transaction;
    }
    protected override DbCommand CreateDbCommand() => new FakeCommand(database, this);
}

sealed class FakeTransaction(FakeConnection connection, IsolationLevel isolationLevel) : DbTransaction
{
    public bool Committed { get; private set; }
    public bool RolledBack { get; private set; }
    public override IsolationLevel IsolationLevel => isolationLevel;
    protected override DbConnection DbConnection => connection;
    public override void Commit() => Committed = true;
    public override void Rollback() => RolledBack = true;
}

sealed class FakeCommand(FakeDatabase database, FakeConnection connection) : DbCommand
{
    private readonly FakeParameterCollection _parameters = new();
    private FakeTransaction? _transaction;
    [AllowNull]
    public override string CommandText { get; set; } = "";
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; }
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    [AllowNull]
    protected override DbConnection DbConnection { get => connection; set => throw new NotSupportedException(); }
    protected override DbParameterCollection DbParameterCollection => _parameters;
    protected override DbTransaction? DbTransaction { get => _transaction; set => _transaction = (FakeTransaction?)value; }
    public override void Cancel() { }
    public override int ExecuteNonQuery() => database.Execute(Snapshot());
    public override object? ExecuteScalar() => database.GetScalar(Snapshot());
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new FakeParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => database.Read(Snapshot());
    private RecordedCommand Snapshot() => new(CommandText,
        _parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray(), connection, _transaction);
}

sealed class FakeParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    [AllowNull]
    public override string ParameterName { get; set; } = "";
    [AllowNull]
    public override string SourceColumn { get; set; } = "";
    public override object? Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override void ResetDbType() { }
}

sealed class FakeParameterCollection : DbParameterCollection
{
    private readonly List<DbParameter> _items = [];
    public override int Count => _items.Count;
    public override object SyncRoot => ((ICollection)_items).SyncRoot;
    public override int Add(object value) { _items.Add((DbParameter)value); return _items.Count - 1; }
    public override void AddRange(Array values) { foreach (object? value in values) Add(value!); }
    public override void Clear() => _items.Clear();
    public override bool Contains(object value) => _items.Contains((DbParameter)value);
    public override bool Contains(string value) => IndexOf(value) >= 0;
    public override void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
    public override IEnumerator GetEnumerator() => _items.GetEnumerator();
    public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
    public override int IndexOf(string parameterName) => _items.FindIndex(parameter => parameter.ParameterName == parameterName);
    public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
    public override void Remove(object value) => _items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => _items.RemoveAt(index);
    public override void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));
    protected override DbParameter GetParameter(int index) => _items[index];
    protected override DbParameter GetParameter(string parameterName) => _items[IndexOf(parameterName)];
    protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value)
    {
        int index = IndexOf(parameterName);
        if (index < 0) _items.Add(value); else _items[index] = value;
    }
}
