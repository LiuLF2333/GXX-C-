using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding shortEncoding = Encoding.GetEncoding(932, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);

CheckSourceAnchors();
CheckDtoDefaults();
CheckMigrationPlanningAndReadVersion();
CheckMigrationTransactionsAndFailureBoundaries();
CheckPersistenceBindingAndPartialFailure(shortEncoding);
CheckLoadingNullsBoundsAndFluteQuirk(shortEncoding);
CheckKeepAliveAndRequestFailureBoundaries(shortEncoding);
CheckConcurrencySerialization(shortEncoding);
CheckLifecycleBoundaries();

Console.WriteLine("Wave 39/027 MySqlM2DataDB SQL, transaction, NULL, failure, and concurrency checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static TException Throws<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException error)
    {
        return error;
    }

    throw new InvalidOperationException("FAILED: " + message);
}

static string Section(string text, string startMarker, string endMarker)
{
    int start = text.IndexOf(startMarker, StringComparison.Ordinal);
    if (start < 0) return string.Empty;
    int end = text.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
    return end > start ? text[start..end] : string.Empty;
}

static bool AppearsBefore(string text, string first, string second)
{
    int firstIndex = text.IndexOf(first, StringComparison.Ordinal);
    int secondIndex = text.IndexOf(second, StringComparison.Ordinal);
    return firstIndex >= 0 && secondIndex > firstIndex;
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

static DataTable EmptyTable() => new();

static void CheckValues(object?[] actual, object?[] expected, string message)
{
    Check(actual.Length == expected.Length, $"{message}: expected {expected.Length} values, found {actual.Length}");
    for (int index = 0; index < expected.Length; index++)
    {
        Check(Equals(actual[index], expected[index]),
            $"{message}: parameter {index} expected {FormatValue(expected[index])}, found {FormatValue(actual[index])}");
    }
}

static string FormatValue(object? value) => value switch
{
    null => "<null>",
    string text => $"\"{text}\"",
    _ => $"{value} ({value.GetType().Name})"
};

static FakeDatabase CreateCurrentDatabase()
{
    var database = new FakeDatabase();
    database.Scalar = command => command.CommandText.Contains("db_constant", StringComparison.Ordinal)
        ? MySqlM2SchemaMigrator.CurrentVersion
        : 1;
    return database;
}

static MySqlM2DataDB CreateCurrentStore(FakeDatabase database, Encoding? encoding = null,
    Func<uint>? tickCount = null, Action<DbConnection>? configure = null, Action<string>? log = null)
{
    return new MySqlM2DataDB(new MySqlM2DataHost
    {
        ConnectionFactory = database.Connect,
        LegacyShortStringEncoding = encoding ?? new UTF8Encoding(false),
        TickCount = tickCount ?? (() => 0),
        ConfigureConnection = configure,
        Log = log
    });
}

static RecordedCommand[] InsertsFor(FakeDatabase database, string table) =>
    database.Commands.Where(command =>
        command.Kind == "NonQuery" &&
        command.CommandText.StartsWith("INSERT INTO ", StringComparison.Ordinal) &&
        command.CommandText.Contains(table, StringComparison.Ordinal)).ToArray();

static void CheckSourceAnchors()
{
    string sourceRoot = Path.Combine(AppContext.BaseDirectory, "Sources");
    string mysql = File.ReadAllText(Path.Combine(sourceRoot, "MySqlM2DataDB.pas")).Replace("\r\n", "\n");
    string grobal = File.ReadAllText(Path.Combine(sourceRoot, "Grobal2.pas")).Replace("\r\n", "\n");
    string create = File.ReadAllText(Path.Combine(sourceRoot, "MySqlCreateTableSql.pas")).Replace("\r\n", "\n");
    string wrapper = File.ReadAllText(Path.Combine(sourceRoot, "MySqlDataBase.pas")).Replace("\r\n", "\n");

    Check(mysql.Contains("DB_Version = 20180615", StringComparison.Ordinal) &&
          mysql.Contains("DB_Version = 20200813", StringComparison.Ordinal) &&
          create.Contains("MYSQL_M2DBVERSION = '20200916';", StringComparison.Ordinal),
        "source anchors define the five legacy versions and current 20200916 schema");

    string bindInt = Section(wrapper,
        "function TMySqlStatement.BindParamInt(const Index, Value: Integer): Boolean;",
        "function TMySqlStatement.BindParamUInt(const Index: Integer; const Value: DWORD): Boolean;");
    Check(mysql.Contains("OrderBindParamInt(UserItem.dwHeroM2DressEffect)", StringComparison.Ordinal) &&
          create.Contains("`HeroM2DressEffect`  INTEGER,", StringComparison.Ordinal) &&
          bindInt.Contains("BufType^ := MYSQL_TYPE_LONG;", StringComparison.Ordinal) &&
          bindInt.Contains("IsUnsigned^ := 0;", StringComparison.Ordinal),
        "Delphi binds LongWord HeroM2DressEffect through signed MYSQL_TYPE_LONG into an INTEGER column");

    string updateStep1 = Section(mysql,
        "procedure TMySqlM2DataDB.UpdaeDB_1;",
        "procedure TMySqlM2DataDB.UpdaeDB_2;");
    Check(updateStep1.Contains("FDB.StartTransaction;\n  try", StringComparison.Ordinal) &&
          updateStep1.Contains("except\n    FDB.RollBack;\n  end;", StringComparison.Ordinal),
        "Delphi starts migration transactions before try and does not catch rollback errors");

    string saveItem = Section(mysql,
        "procedure TMySqlM2DataDB.DoSaveItemToDB(",
        "function TMySqlM2DataDB.GetDataBase");
    Check(saveItem.Length > 0 &&
          !saveItem.Contains("StartTransaction", StringComparison.Ordinal) &&
          !saveItem.Contains("RollBack", StringComparison.Ordinal) &&
          !saveItem.Contains("DELETE FROM", StringComparison.OrdinalIgnoreCase),
        "Delphi item insertion has no enclosing transaction, rollback, or child-row cleanup");

    string exec = Section(wrapper,
        "procedure TMySQLDataBase.Exec(const ACmd: string);",
        "procedure TMySQLDataBase.Query(const ACmd: string);");
    Check(AppearsBefore(exec, "Check(iRes);", "DoRequest;"),
        "Delphi Exec notifies OnRequest only after a successful mysql_query");

    string query = Section(wrapper,
        "function TMySqlStatement.Query: Boolean;",
        "function TMySqlStatement.BindFieldBool");
    Check(AppearsBefore(query, "mysql_stmt_execute", "FOwnerDB.DoRequest;"),
        "Delphi statement Query notifies OnRequest only after successful execution");

    string statementStep = Section(wrapper,
        "function TMySqlStatement.Step: Boolean;",
        "function TMySqlStatement.GetAffectedRows");
    Check(AppearsBefore(statementStep, "mysql_stmt_execute", "FOwnerDB.DoRequest;"),
        "Delphi statement Step notifies OnRequest only after successful execution");

    Check(grobal.Contains("sAddDataText: array [0 .. USER_ITEM_ADD_DATA_TEXT_COUNT - 1] of string[20]", StringComparison.Ordinal) &&
          grobal.Contains("USER_ITEM_ADD_DATA_TEXT_COUNT = 2;", StringComparison.Ordinal) &&
          grobal.Contains("TFluteInfo = packed record", StringComparison.Ordinal) &&
          grobal.Contains("GemIndex: Word;", StringComparison.Ordinal) &&
          grobal.Contains("GemCount: Word;", StringComparison.Ordinal),
        "Delphi TUserItem has two empty-initialized string[20] add-data fields and Word flute fields");

    Check(mysql.Contains("FStatementGetItemFlute.OrderBindParamInt(0);", StringComparison.Ordinal) &&
          mysql.Contains("FStatementGetItemFlute.OrderBindParamInt(ItemType);", StringComparison.Ordinal),
        "Delphi bulk flute loads bind zero while single loads bind the requested item type");
}

static void CheckDtoDefaults()
{
    var item = new MySqlM2Item();
    Check(item.Name.Length == 0 && item.PropertyText.Length == 0 &&
          item.ItemFromMap.Length == 0 && item.ItemFromMonster.Length == 0 && item.ItemFromMaker.Length == 0,
        "new item base strings default to non-null empty strings");
    Check(item.AddDataText.Length == 2 && item.AddDataText.All(value => value is not null && value.Length == 0),
        "TUserItem string[20] add-data slots default to non-null empty strings");
    Check(item.ValueAdd.Length == 14 && item.ElementAdd.Length == 30 && item.AddDataByte.Length == 20 &&
          item.AddDataInt.Length == 10 && item.Flutes.Length == 8 && item.Progress.Length == 2 &&
          item.Properties.Length == 20 && item.Properties.All(property => property.Values.Length == 3),
        "DTO fixed array counts match Grobal2 constants");
    Check(new MySqlM2Progress().Name.Length == 0, "new progress label defaults to non-null empty string");
}

static void CheckMigrationPlanningAndReadVersion()
{
    int[] versions = [20180615, 20190314, 20190606, 20190929, 20200813];
    string[] expectedPlans = ["1,2,3,4,5", "2,3,4,5", "3,4,5", "4,5", "5"];
    for (int index = 0; index < versions.Length; index++)
    {
        Check(string.Join(',', MySqlM2SchemaMigrator.Plan(versions[index])) == expectedPlans[index],
            $"source migration plan for {versions[index]}");
    }
    Check(MySqlM2SchemaMigrator.Plan(0).Count == 0 &&
          MySqlM2SchemaMigrator.Plan(20200916).Count == 0 &&
          MySqlM2SchemaMigrator.Plan(20200917).Count == 0,
        "unknown, current, and future schema versions trigger no migrations");

    Check(MySqlM2SchemaMigrator.StepSql(1).Count == 2 &&
          MySqlM2SchemaMigrator.StepSql(1)[0].Contains("`Value2` INTEGER DEFAULT 0", StringComparison.Ordinal) &&
          MySqlM2SchemaMigrator.StepSql(1)[1].Contains("`Value3` INTEGER DEFAULT 0", StringComparison.Ordinal),
        "step 1 adds ItemProperty Value2 and Value3");
    Check(MySqlM2SchemaMigrator.StepSql(2).SequenceEqual(["ALTER TABLE ItemFlute ADD COLUMN `OverlapCount` INTEGER DEFAULT 0"]),
        "step 2 adds ItemFlute OverlapCount");
    Check(MySqlM2SchemaMigrator.StepSql(3).Count == 2 &&
          MySqlM2SchemaMigrator.StepSql(3)[0].Contains("`NewExpand3` INTEGER DEFAULT 0", StringComparison.Ordinal) &&
          MySqlM2SchemaMigrator.StepSql(3)[1].Contains("`NewExpand4` INTEGER DEFAULT 0", StringComparison.Ordinal),
        "step 3 adds Items NewExpand3 and NewExpand4");
    Check(MySqlM2SchemaMigrator.StepSql(4).SequenceEqual(["ALTER TABLE ItemProperty ADD COLUMN `HintModule` INTEGER DEFAULT 0"]),
        "step 4 adds ItemProperty HintModule");
    IReadOnlyList<string> step5 = MySqlM2SchemaMigrator.StepSql(5);
    Check(step5.Count == 6 &&
          step5[0] == "DROP TABLE IF EXISTS `ItemAddDataByte`" &&
          step5[1].StartsWith("CREATE TABLE `ItemAddDataByte`", StringComparison.Ordinal) &&
          step5[1].Contains("`Value` INTEGER", StringComparison.Ordinal) &&
          step5[1].Contains("PRIMARY KEY (`ParentID`, `ItemType`, `ItemIndex`, `ValueIndex`)", StringComparison.Ordinal) &&
          step5[2] == "DROP TABLE IF EXISTS `ItemAddDataInt`" &&
          step5[3].StartsWith("CREATE TABLE `ItemAddDataInt`", StringComparison.Ordinal) &&
          step5[4] == "DROP TABLE IF EXISTS `ItemAddDataText`" &&
          step5[5].StartsWith("CREATE TABLE `ItemAddDataText`", StringComparison.Ordinal) &&
          step5[5].Contains("`Value` VARCHAR(30)", StringComparison.Ordinal),
        "step 5 drops and recreates all three AddData tables with the source VARCHAR(30) text column");
    Throws<ArgumentOutOfRangeException>(() => MySqlM2SchemaMigrator.StepSql(0), "unknown migration step rejected");
    Throws<ArgumentOutOfRangeException>(() => MySqlM2SchemaMigrator.StepSql(6), "future migration step rejected");

    var database = new FakeDatabase();
    var connection = new FakeConnection(database);
    connection.Open();

    database.Scalar = _ => null;
    Check(MySqlM2SchemaMigrator.ReadVersion(connection) == 0, "NULL schema version becomes zero");
    Check(database.Commands[^1].CommandText == "select ConstValue from db_constant where ConstName = @p0" &&
          database.Commands[^1].ParameterNames.SequenceEqual(["@p0"]) &&
          Equals(database.Commands[^1].Parameters[0], "m2data_version"),
        "schema version read is parameterized");

    database.Scalar = _ => DBNull.Value;
    Check(MySqlM2SchemaMigrator.ReadVersion(connection) == 0, "DBNull schema version becomes zero");
    database.Scalar = _ => "20200916";
    Check(MySqlM2SchemaMigrator.ReadVersion(connection) == 20200916, "numeric string schema version is parsed");
    database.Scalar = _ => "not-a-version";
    Check(MySqlM2SchemaMigrator.ReadVersion(connection) == 0, "malformed schema version becomes zero");
}

static void CheckMigrationTransactionsAndFailureBoundaries()
{
    var successDb = new FakeDatabase { Scalar = _ => 20180615 };
    var successConnection = new FakeConnection(successDb);
    MySqlM2MigrationReport report = MySqlM2SchemaMigrator.Upgrade(successConnection);
    Check(successConnection.OpenCalls == 1, "Upgrade opens a closed connection");
    Check(report.OriginalVersion == 20180615 && report.Succeeded &&
          report.Steps.Select(step => step.Step).SequenceEqual([1, 2, 3, 4, 5]) &&
          report.Steps.All(step => step.Committed && step.Error is null),
        "full migration reports all five steps committed");
    Check(successDb.Transactions.Count == 5 &&
          successDb.Transactions.All(transaction => transaction.Committed && !transaction.RolledBack && transaction.Disposed),
        "each migration step owns, commits, and disposes a separate transaction");

    int[] expectedCommandCounts = [3, 2, 3, 2, 7];
    for (int index = 0; index < successDb.Transactions.Count; index++)
    {
        FakeTransaction transaction = successDb.Transactions[index];
        RecordedCommand[] commands = successDb.Commands
            .Where(command => command.Kind == "NonQuery" && ReferenceEquals(command.Transaction, transaction))
            .ToArray();
        Check(commands.Length == expectedCommandCounts[index],
            $"migration step {index + 1} runs its statements plus version update in one transaction");
        Check(commands[^1].CommandText == "REPLACE INTO db_constant(ConstName, ConstValue) values (@p0, @p1)" &&
              commands[^1].ParameterNames.SequenceEqual(["@p0", "@p1"]) &&
              Equals(commands[^1].Parameters[0], "m2data_version") &&
              Equals(commands[^1].Parameters[1], MySqlM2SchemaMigrator.CurrentVersion),
            $"migration step {index + 1} updates the version inside its transaction");
    }
    Check(successDb.Commands[0].Kind == "Scalar" && successDb.Commands[0].Transaction is null,
        "version lookup runs outside migration transactions");
    Check(successDb.Commands.Where(command => command.Kind == "NonQuery").All(command => command.Transaction is not null),
        "all migration DDL and version replacements carry a transaction");

    var currentDb = new FakeDatabase { Scalar = _ => 20200916 };
    var currentConnection = new FakeConnection(currentDb);
    MySqlM2MigrationReport currentReport = MySqlM2SchemaMigrator.Upgrade(currentConnection);
    Check(currentDb.Transactions.Count == 0 && currentDb.Commands.Count == 1 &&
          currentReport.OriginalVersion == 20200916 && currentReport.Steps.Count == 0 && currentReport.Succeeded,
        "current schema performs no migration work");

    var failingDb = new FakeDatabase { Scalar = _ => 20190314 };
    failingDb.NonQuery = command => command.CommandText.Contains("ALTER TABLE ItemFlute", StringComparison.Ordinal)
        ? throw new InvalidOperationException("synthetic alter failure")
        : 1;
    var logs = new List<string>();
    MySqlM2MigrationReport failingReport = MySqlM2SchemaMigrator.Upgrade(new FakeConnection(failingDb), log: logs.Add);
    Check(failingReport.OriginalVersion == 20190314 &&
          failingReport.Steps.Count == 4 &&
          !failingReport.Steps[0].Committed &&
          failingReport.Steps[0].Error == "synthetic alter failure" &&
          failingReport.Steps.Skip(1).All(step => step.Committed) &&
          logs.SequenceEqual(["synthetic alter failure"]),
        "a failed step is rolled back, logged, and followed by later independent steps");
    Check(failingDb.Transactions.Count == 4 &&
          failingDb.Transactions[0].RolledBack && !failingDb.Transactions[0].Committed &&
          failingDb.Transactions.Skip(1).All(transaction => transaction.Committed && !transaction.RolledBack),
        "failed step rolls back while later steps commit independently");

    var commitDb = new FakeDatabase { Scalar = _ => 20190929 };
    int commitTransactionNumber = 0;
    commitDb.TransactionCreated = transaction =>
    {
        commitTransactionNumber++;
        if (commitTransactionNumber == 1) transaction.CommitError = new InvalidOperationException("synthetic commit failure");
    };
    MySqlM2MigrationReport commitReport = MySqlM2SchemaMigrator.Upgrade(new FakeConnection(commitDb));
    Check(commitReport.Steps.Select(step => step.Step).SequenceEqual([4, 5]) &&
          !commitReport.Steps[0].Committed &&
          commitReport.Steps[0].Error == "synthetic commit failure" &&
          commitReport.Steps[1].Committed &&
          commitDb.Transactions[0].RolledBack && commitDb.Transactions[1].Committed,
        "commit failure is rolled back and swallowed like a statement failure");

    var beginDb = new FakeDatabase { Scalar = _ => 20180615 };
    beginDb.BeginTransactionError = _ => new InvalidOperationException("synthetic begin failure");
    InvalidOperationException beginError = Throws<InvalidOperationException>(
        () => MySqlM2SchemaMigrator.Upgrade(new FakeConnection(beginDb)),
        "BeginTransaction failure must escape Upgrade");
    Check(beginError.Message == "synthetic begin failure" &&
          beginDb.Transactions.Count == 0 &&
          beginDb.Commands.Count == 1,
        "transaction begin failure aborts before migration commands or later steps");

    var rollbackDb = new FakeDatabase { Scalar = _ => 20190929 };
    rollbackDb.NonQuery = _ => throw new InvalidOperationException("synthetic ddl failure");
    int rollbackTransactionNumber = 0;
    rollbackDb.TransactionCreated = transaction =>
    {
        rollbackTransactionNumber++;
        if (rollbackTransactionNumber == 1) transaction.RollbackError = new InvalidOperationException("synthetic rollback failure");
    };
    InvalidOperationException rollbackError = Throws<InvalidOperationException>(
        () => MySqlM2SchemaMigrator.Upgrade(new FakeConnection(rollbackDb)),
        "Rollback failure must escape Upgrade");
    Check(rollbackError.Message == "synthetic rollback failure" &&
          rollbackDb.Transactions.Count == 1 &&
          rollbackDb.Transactions[0].Disposed &&
          rollbackDb.Commands.Count == 2,
        "rollback failure aborts later migration steps and still disposes the transaction");
}

static void CheckPersistenceBindingAndPartialFailure(Encoding encoding)
{
    FakeDatabase database = CreateCurrentDatabase();
    using var store = CreateCurrentStore(database, encoding);
    store.Initialize();
    Check(database.Connections.Count == 1 && database.Connections[0].OpenCalls == 1,
        "Initialize opens exactly the factory-provided connection");
    Check(store.MigrationReport is { OriginalVersion: 20200916, Succeeded: true } &&
          store.MigrationReport.Steps.Count == 0,
        "current database initializes without migration");
    database.Commands.Clear();

    var item = new MySqlM2Item
    {
        MakeIndex = 10001,
        DbIndex = 65_537,
        Name = new string('N', 61),
        Dura = 70_000,
        DuraMax = -1,
        HeroDressEffect = 0xF0000001u,
        UpgradeCount = 261,
        StartTime = true,
        LimitTime = -5,
        HeroLight = 257,
        Color = -1,
        IsBind = true,
        BindOption = 258,
        Effect = -1,
        NewLooks = 65_536,
        NewShape = 65_537,
        FluteCount = 260,
        PropertyText = new string('P', 129),
        PropertyTextColor = 258,
        ItemFromType = 258,
        ItemFromMap = new string('M', 31),
        ItemFromMonster = new string('O', 41),
        ItemFromMaker = new string('K', 15),
        ItemFromDateTime = 45292.5,
        InsuranceCount = -1,
        NewExpand3 = 65_536,
        NewExpand4 = 65_537
    };
    item.ValueAdd[0] = -7;
    item.ValueAdd[13] = int.MaxValue;
    item.ElementAdd[0] = -1;
    item.ElementAdd[1] = 65_536;
    item.ElementAdd[29] = 5;
    item.AddDataByte[0] = -1;
    item.AddDataByte[1] = 256;
    item.AddDataByte[19] = 9;
    item.AddDataInt[0] = -3;
    item.AddDataInt[9] = int.MinValue;
    item.AddDataText[0] = new string('T', 21);
    item.Flutes[0].GemIndex = 65_537;
    item.Flutes[0].GemCount = -1;
    item.Flutes[1].GemIndex = 65_536;
    item.Flutes[1].GemCount = 1;
    item.Flutes[2].GemIndex = 555;
    item.Flutes[2].GemCount = 0;
    item.Progress[0].Open = true;
    item.Progress[0].NameColor = 257;
    item.Progress[0].Count = -1;
    item.Progress[0].ShowType = 258;
    item.Progress[0].Max = -1;
    item.Progress[0].Value = 65_536;
    item.Progress[0].Level = 65_537;
    item.Progress[0].Name = new string('G', 32);
    item.Progress[1].Open = false;
    item.Progress[1].Name = "omitted";
    item.Properties[0].Values[0] = -5;
    item.Properties[19].Color = 257;
    item.Properties[19].BindType = -1;
    item.Properties[19].ShowFlag = 256;
    item.Properties[19].Percent = 258;
    item.Properties[19].HintModule = 511;
    item.Properties[19].Values[0] = -1;
    item.Properties[19].Values[1] = 2;
    item.Properties[19].Values[2] = int.MaxValue;

    Check(item.AddDataText[1].Length == 0, "untouched second add-data text slot stays empty");
    store.SaveItem(7, 3, 44, item);

    RecordedCommand[] baseInserts = InsertsFor(database, "Items");
    Check(baseInserts.Length == 1, "SaveItem inserts one Items base row");
    RecordedCommand baseInsert = baseInserts[0];
    string expectedBaseInsert =
        "INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name,Dura,DuraMax,HeroM2DressEffect,UpgradeCount,IsStartTime,LimitTime,HeroM2Light,Color,IsBind,BindOption,Effect,NewLooks,NewShape,FluteCount,PropertyText,PropertyTextColor,ItemFrom,ItemFromMap,ItemFromMon,ItemFromMaker,ItemFromDate,InsuranceCount,NewExpand3,NewExpand4) VALUES(" +
        string.Join(",", Enumerable.Range(0, 30).Select(index => "@p" + index)) + ")";
    Check(baseInsert.CommandText == expectedBaseInsert &&
          baseInsert.ParameterNames.SequenceEqual(Enumerable.Range(0, 30).Select(index => "@p" + index)),
        "base insert has the source 30 columns and ordered @p0..@p29 parameters");
    CheckValues(baseInsert.Parameters,
        [
            7, 3, 44, 10001, 1, new string('N', 60), 4464, 65_535,
            unchecked((int)0xF0000001u), 5, true, -5, 1, 255, true, 2, 65_535, 0, 1, 4,
            new string('P', 128), 2, 2, new string('M', 30), new string('O', 40), new string('K', 14),
            45292.5, 65_535, 0, 1
        ],
        "base insert narrows packed Delphi fields and truncates ShortStrings");
    Check(baseInsert.Parameters[8] is int,
        "HeroDressEffect is bound as signed Int32 to match Delphi OrderBindParamInt");
    Check(database.Commands.All(command => command.Transaction is null),
        "SaveItem issues no explicit transaction, matching Delphi DoSaveItemToDB");
    Check(database.Commands.All(command =>
            !command.CommandText.Contains("DELETE", StringComparison.OrdinalIgnoreCase) &&
            !command.CommandText.Contains("UPDATE", StringComparison.OrdinalIgnoreCase) &&
            !command.CommandText.Contains("REPLACE", StringComparison.OrdinalIgnoreCase)),
        "SaveItem neither cleans child rows nor upserts the base row");

    RecordedCommand[] valueRows = InsertsFor(database, "ItemValueAdd");
    Check(valueRows.Length == 2, "only nonzero ValueAdd slots are inserted");
    CheckValues(valueRows[0].Parameters, [7, 3, 44, 0, -7], "first ValueAdd row");
    CheckValues(valueRows[1].Parameters, [7, 3, 44, 13, int.MaxValue], "second ValueAdd row");

    RecordedCommand[] elementRows = InsertsFor(database, "ItemElementAdd");
    Check(elementRows.Length == 2, "ElementAdd narrows to Word before the zero gate and insert");
    CheckValues(elementRows[0].Parameters, [7, 3, 44, 0, 65_535], "ElementAdd -1 narrows to 65535");
    CheckValues(elementRows[1].Parameters, [7, 3, 44, 29, 5], "ElementAdd valid value row");

    RecordedCommand[] byteRows = InsertsFor(database, "ItemAddDataByte");
    Check(byteRows.Length == 2, "AddDataByte narrows to Byte before the zero gate and insert");
    CheckValues(byteRows[0].Parameters, [7, 3, 44, 0, 255], "AddDataByte -1 narrows to 255");
    CheckValues(byteRows[1].Parameters, [7, 3, 44, 19, 9], "AddDataByte valid value row");

    RecordedCommand[] intRows = InsertsFor(database, "ItemAddDataInt");
    Check(intRows.Length == 2, "non-zero signed AddDataInt slots are inserted");
    CheckValues(intRows[0].Parameters, [7, 3, 44, 0, -3], "first AddDataInt row");
    CheckValues(intRows[1].Parameters, [7, 3, 44, 9, int.MinValue], "second AddDataInt row");

    RecordedCommand[] textRows = InsertsFor(database, "ItemAddDataText");
    Check(textRows.Length == 1, "empty AddDataText slots are omitted");
    CheckValues(textRows[0].Parameters, [7, 3, 44, 0, new string('T', 20)], "AddDataText is truncated to string[20]");

    RecordedCommand[] fluteRows = InsertsFor(database, "ItemFlute");
    Check(fluteRows.Length == 2, "flutes are inserted only when the narrowed GemIndex is nonzero");
    CheckValues(fluteRows[0].Parameters, [7, 3, 44, 0, 1, 65_535], "flute Word narrowing and OverlapCount");
    CheckValues(fluteRows[1].Parameters, [7, 3, 44, 2, 555, 0], "flute with explicit zero count is preserved");

    RecordedCommand[] progressRows = InsertsFor(database, "ItemProgress");
    Check(progressRows.Length == 1, "only open progress records are inserted");
    Check(progressRows[0].ParameterNames.SequenceEqual(Enumerable.Range(0, 12).Select(index => "@p" + index)),
        "progress insert has 12 ordered parameters");
    CheckValues(progressRows[0].Parameters,
        [7, 3, 44, 0, true, 1, 255, 2, 65_535, 0, 1, new string('G', 31)],
        "progress inserts narrowed Byte/Word fields and string[31] label");

    RecordedCommand[] propertyRows = InsertsFor(database, "ItemProperty");
    Check(propertyRows.Length == 1, "custom properties require at least one strictly positive value");
    Check(propertyRows[0].ParameterNames.SequenceEqual(Enumerable.Range(0, 12).Select(index => "@p" + index)),
        "property insert has 12 ordered parameters");
    CheckValues(propertyRows[0].Parameters,
        [7, 3, 44, 19, 1, 255, 0, 2, 255, -1, 2, int.MaxValue],
        "property inserts narrowed Byte metadata and signed Int32 values");
    Check(database.Commands.Count == 14, "full SaveItem sends exactly base plus indexed commands");

    FakeDatabase failureDb = CreateCurrentDatabase();
    using var failureStore = CreateCurrentStore(failureDb, encoding);
    failureStore.Initialize();
    failureDb.Commands.Clear();
    failureDb.NonQuery = command => command.CommandText.Contains("ItemAddDataInt", StringComparison.Ordinal)
        ? throw new IOException("synthetic child insert failure")
        : 1;
    var partial = new MySqlM2Item();
    partial.ValueAdd[0] = 1;
    partial.ElementAdd[0] = 1;
    partial.AddDataByte[0] = 1;
    partial.AddDataInt[0] = 1;
    partial.AddDataText[0] = "later";
    partial.Flutes[0].GemIndex = 1;
    partial.Progress[0].Open = true;
    partial.Properties[0].Values[0] = 1;
    IOException partialError = Throws<IOException>(() => failureStore.SaveItem(1, 0, 0, partial),
        "child insert failure propagates from SaveItem");
    Check(partialError.Message == "synthetic child insert failure" &&
          failureDb.Commands.Count == 5 &&
          failureDb.Commands[0].CommandText.StartsWith("INSERT INTO Items(", StringComparison.Ordinal) &&
          failureDb.Commands[1].CommandText.Contains("ItemValueAdd", StringComparison.Ordinal) &&
          failureDb.Commands[2].CommandText.Contains("ItemElementAdd", StringComparison.Ordinal) &&
          failureDb.Commands[3].CommandText.Contains("ItemAddDataByte", StringComparison.Ordinal) &&
          failureDb.Commands[4].CommandText.Contains("ItemAddDataInt", StringComparison.Ordinal) &&
          failureDb.Commands.All(command => command.Transaction is null) &&
          failureDb.Transactions.Count == 0 &&
          !failureDb.Commands.Any(command => command.CommandText.Contains("ItemAddDataText", StringComparison.Ordinal)),
        "partial SaveItem failure leaves earlier inserts executed with no rollback or later child commands");

    FakeDatabase nullTextDb = CreateCurrentDatabase();
    using var nullTextStore = CreateCurrentStore(nullTextDb, encoding);
    nullTextStore.Initialize();
    nullTextDb.Commands.Clear();
    var nullTextItem = new MySqlM2Item();
    nullTextItem.AddDataText[0] = null!;
    nullTextItem.AddDataText[1] = string.Empty;
    nullTextStore.SaveItem(1, 0, 0, nullTextItem);
    Check(nullTextDb.Commands.Count == 1 && InsertsFor(nullTextDb, "ItemAddDataText").Length == 0,
        "null or empty AddDataText values are treated as Delphi empty ShortStrings and omitted");
}

static void CheckLoadingNullsBoundsAndFluteQuirk(Encoding encoding)
{
    FakeDatabase database = CreateCurrentDatabase();
    using var store = CreateCurrentStore(database, encoding);
    store.Initialize();
    database.Commands.Clear();

    string[] baseColumns =
    [
        "ItemIndex", "MakeIndex", "DBIndex", "Name", "Dura", "DuraMax", "HeroM2DressEffect",
        "UpgradeCount", "IsStartTime", "LimitTime", "HeroM2Light", "Color", "IsBind", "BindOption",
        "Effect", "NewLooks", "NewShape", "FluteCount", "PropertyText", "PropertyTextColor", "ItemFrom",
        "ItemFromMap", "ItemFromMon", "ItemFromMaker", "ItemFromDate", "InsuranceCount", "NewExpand3", "NewExpand4"
    ];
    database.Reader = command =>
    {
        string sql = command.CommandText;
        if (sql.StartsWith("SELECT ItemIndex,", StringComparison.Ordinal))
        {
            return Table(baseColumns,
                [
                    44, 10001, 65_537, new string('N', 80), 70_000, null, 0xF0000001L, null,
                    1, null, 257, -1, 0, 258, 65_537, null, -1, 260,
                    new string('P', 140), 258, null, new string('M', 40), new string('O', 50), new string('K', 20),
                    45292.5, 70_000, 65_536, 65_537
                ]).CreateDataReader();
        }
        if (sql.Contains("ItemValueAdd", StringComparison.Ordinal))
        {
            return Table(["ValueIndex", "Value"], [0, -7], [13, int.MaxValue], [-1, 99], [14, 99]).CreateDataReader();
        }
        if (sql.Contains("ItemElementAdd", StringComparison.Ordinal))
        {
            return Table(["ValueIndex", "Value"], [0, -1], [29, 65_537]).CreateDataReader();
        }
        if (sql.Contains("ItemAddDataByte", StringComparison.Ordinal))
        {
            return Table(["ValueIndex", "Value"], [0, 258], [19, -1]).CreateDataReader();
        }
        if (sql.Contains("ItemAddDataInt", StringComparison.Ordinal))
        {
            return Table(["ValueIndex", "Value"], [0, -3], [9, int.MinValue]).CreateDataReader();
        }
        if (sql.Contains("ItemAddDataText", StringComparison.Ordinal))
        {
            return Table(["ValueIndex", "Value"],
                [0, new string('T', 25)], [1, null], [-1, "outside"], [2, "outside"]).CreateDataReader();
        }
        if (sql.Contains("ItemFlute", StringComparison.Ordinal))
        {
            return Table(["ValueIndex", "Value", "OverlapCount"],
                [0, 900, null], [2, 0, 5], [7, 65_537, -1], [8, 1, 1]).CreateDataReader();
        }
        if (sql.Contains("ItemProgress", StringComparison.Ordinal))
        {
            return Table(["ValueIndex", "IsOpen", "NameColor", "Count", "ShowType", "Max", "Value", "Level", "Name"],
                [0, 1, 257, -1, 258, -1, 65_536, 65_537, new string('G', 40)],
                [1, null, null, null, null, null, null, null, null],
                [2, 1, 0, 0, 0, 0, 0, 0, "outside"]).CreateDataReader();
        }
        if (sql.Contains("ItemProperty", StringComparison.Ordinal))
        {
            return Table(["ValueIndex", "Color", "BindType", "ShowFlag", "IsPercent", "HintModule", "Value", "Value2", "Value3"],
                [19, 257, -1, 256, 258, 511, -1, 2, int.MaxValue],
                [0, 0, 0, 0, 0, 0, 0, 0, 0],
                [-1, 1, 1, 1, 1, 1, 1, 1, 1]).CreateDataReader();
        }
        return EmptyTable().CreateDataReader();
    };

    IReadOnlyList<MySqlM2ItemRow> rows = store.LoadItems(7, 3, sortByDbIndex: true);
    Check(rows.Count == 1 && rows[0] is { ParentId: 7, ItemType: 3, ItemIndex: 44 },
        "bulk load returns the base row identity");
    MySqlM2Item loaded = rows[0].Item;
    Check(loaded.MakeIndex == 10001 && loaded.DbIndex == 1 && loaded.Name == new string('N', 60) &&
          loaded.Dura == 4464 && loaded.DuraMax == 0 && loaded.HeroDressEffect == 0xF0000001u &&
          loaded.UpgradeCount == 0 && loaded.StartTime && loaded.LimitTime == 0 &&
          loaded.HeroLight == 1 && loaded.Color == 255 && !loaded.IsBind && loaded.BindOption == 2 &&
          loaded.Effect == 1 && loaded.NewLooks == 0 && loaded.NewShape == 65_535 && loaded.FluteCount == 4,
        "base row maps columns in order, narrows packed fields, and preserves the DWORD high bit");
    Check(loaded.PropertyText == new string('P', 128) && loaded.PropertyTextColor == 2 &&
          loaded.ItemFromType == 0 && loaded.ItemFromMap == new string('M', 30) &&
          loaded.ItemFromMonster == new string('O', 40) && loaded.ItemFromMaker == new string('K', 14) &&
          loaded.ItemFromDateTime == 45292.5 && loaded.InsuranceCount == 4464 &&
          loaded.NewExpand3 == 0 && loaded.NewExpand4 == 1,
        "base string, NULL, DateTime, and expansion columns map correctly");

    Check(loaded.ValueAdd[0] == -7 && loaded.ValueAdd[13] == int.MaxValue && loaded.ValueAdd[1] == 0,
        "ValueAdd rows map by bounds-checked index");
    Check(loaded.ElementAdd[0] == 65_535 && loaded.ElementAdd[29] == 1 && loaded.ElementAdd[1] == 0,
        "ElementAdd rows narrow to Word and ignore out-of-range indexes");
    Check(loaded.AddDataByte[0] == 2 && loaded.AddDataByte[19] == 255 && loaded.AddDataByte[1] == 0,
        "AddDataByte rows narrow to Byte and ignore out-of-range indexes");
    Check(loaded.AddDataInt[0] == -3 && loaded.AddDataInt[9] == int.MinValue && loaded.AddDataInt[1] == 0,
        "AddDataInt rows preserve signed Int32 values");
    Check(loaded.AddDataText[0] == new string('T', 20) && loaded.AddDataText[1].Length == 0,
        "AddDataText maps string[20], converts NULL to empty, and ignores out-of-range indexes");
    Check(loaded.Flutes[0].GemIndex == 900 && loaded.Flutes[0].GemCount == 1 &&
          loaded.Flutes[2].GemIndex == 0 && loaded.Flutes[2].GemCount == 5 &&
          loaded.Flutes[7].GemIndex == 1 && loaded.Flutes[7].GemCount == 65_535 &&
          loaded.Flutes[1].GemIndex == 0,
        "flutes normalize missing count to one, preserve explicit counts, and ignore out-of-range indexes");
    Check(loaded.Progress[0].Open && loaded.Progress[0].NameColor == 1 && loaded.Progress[0].Count == 255 &&
          loaded.Progress[0].ShowType == 2 && loaded.Progress[0].Max == 65_535 &&
          loaded.Progress[0].Value == 0 && loaded.Progress[0].Level == 1 &&
          loaded.Progress[0].Name == new string('G', 31) &&
          !loaded.Progress[1].Open && loaded.Progress[1].Name.Length == 0,
        "progress rows map booleans, narrowed numbers, NULLs, and bounded labels");
    Check(loaded.Properties[19].Color == 1 && loaded.Properties[19].BindType == 255 &&
          loaded.Properties[19].ShowFlag == 0 && loaded.Properties[19].Percent == 2 &&
          loaded.Properties[19].HintModule == 255 &&
          loaded.Properties[19].Values.SequenceEqual([-1, 2, int.MaxValue]) &&
          loaded.Properties[0].Values.All(value => value == 0),
        "property rows map narrowed metadata and all three Int32 values");

    Check(database.Commands.Count == 9, "bulk load uses one base query plus eight child queries");
    RecordedCommand bulkBase = database.Commands[0];
    Check(bulkBase.CommandText.StartsWith("SELECT ItemIndex,MakeIndex,DBIndex,Name,", StringComparison.Ordinal) &&
          bulkBase.CommandText.EndsWith("ORDER BY DBIndex", StringComparison.Ordinal) &&
          bulkBase.ParameterNames.SequenceEqual(["@p0", "@p1"]) &&
          bulkBase.Parameters.SequenceEqual<object?>([7, 3]),
        "bulk base query preserves source column order, predicates, parameters, and DBIndex sorting");
    string[] childTables = ["ItemValueAdd", "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt",
        "ItemAddDataText", "ItemFlute", "ItemProgress", "ItemProperty"];
    for (int index = 0; index < childTables.Length; index++)
    {
        RecordedCommand child = database.Commands[index + 1];
        Check(child.CommandText.Contains(childTables[index], StringComparison.Ordinal) &&
              child.CommandText.Contains("ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2", StringComparison.Ordinal) &&
              child.ParameterNames.SequenceEqual(["@p0", "@p1", "@p2"]) &&
              child.Transaction is null,
            $"bulk child query {index + 1} targets {childTables[index]} with the source predicate order");
    }
    CheckValues(database.Commands[6].Parameters, [7, 0, 44],
        "bulk ItemFlute query preserves Delphi's hard-coded ItemType=0 quirk");
    for (int index = 1; index < 6; index++)
        CheckValues(database.Commands[index].Parameters, [7, 3, 44], $"bulk child query parameter set {index}");
    for (int index = 7; index < 9; index++)
        CheckValues(database.Commands[index].Parameters, [7, 3, 44], $"bulk child query parameter set {index}");

    database.Commands.Clear();
    database.Reader = _ => EmptyTable().CreateDataReader();
    MySqlM2Item missing = store.LoadItem(7, 3, 999);
    Check(database.Commands.Count == 9 &&
          database.Commands[0].CommandText ==
          "SELECT MakeIndex,DBIndex,Name,Dura,DuraMax,HeroM2DressEffect,UpgradeCount,IsStartTime,LimitTime,HeroM2Light,Color,IsBind,BindOption,Effect,NewLooks,NewShape,FluteCount,PropertyText,PropertyTextColor,ItemFrom,ItemFromMap,ItemFromMon,ItemFromMaker,ItemFromDate,InsuranceCount,NewExpand3,NewExpand4 FROM Items WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2",
        "single load keeps the source base query and still runs all child queries");
    string[] expectedChildSql =
    [
        "SELECT ValueIndex,Value FROM `ItemValueAdd` WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2",
        "SELECT ValueIndex,Value FROM `ItemElementAdd` WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2",
        "SELECT ValueIndex,Value FROM `ItemAddDataByte` WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2",
        "SELECT ValueIndex,Value FROM `ItemAddDataInt` WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2",
        "SELECT ValueIndex,Value FROM `ItemAddDataText` WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2",
        "SELECT ValueIndex,Value,OverlapCount FROM ItemFlute WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2",
        "SELECT ValueIndex,IsOpen,NameColor,Count,ShowType,Max,Value,Level,Name FROM ItemProgress WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2",
        "SELECT ValueIndex,Color,BindType,ShowFlag,IsPercent,HintModule,Value,Value2,Value3 FROM ItemProperty WHERE ParentID=@p0 AND ItemType=@p1 AND ItemIndex=@p2"
    ];
    Check(database.Commands.Skip(1).Select(command => command.CommandText).SequenceEqual(expectedChildSql),
        "all eight child SELECT column lists, table names, and predicate order match Delphi");
    Check(missing.Name.Length == 0 && missing.PropertyText.Length == 0 &&
          missing.ItemFromMap.Length == 0 && missing.ItemFromMonster.Length == 0 && missing.ItemFromMaker.Length == 0 &&
          missing.AddDataText.Length == 2 && missing.AddDataText.All(value => value is not null && value.Length == 0) &&
          missing.ItemFromDateTime == 0 && missing.HeroDressEffect == 0 &&
          missing.ValueAdd.All(value => value == 0) && missing.Properties.All(property => property.Values.All(value => value == 0)),
        "missing base row returns zeroed DTO with non-null empty strings");
    CheckValues(database.Commands[0].Parameters, [7, 3, 999], "single base query parameters");
    CheckValues(database.Commands[6].Parameters, [7, 3, 999],
        "single ItemFlute query binds the requested ItemType, unlike bulk load");

    database.Commands.Clear();
    database.Reader = command =>
    {
        if (command.CommandText.StartsWith("SELECT MakeIndex,", StringComparison.Ordinal))
            return Table(baseColumns[1..], new object?[27]).CreateDataReader();
        return EmptyTable().CreateDataReader();
    };
    MySqlM2Item nullBase = store.LoadItem(7, 3, 45);
    Check(nullBase.MakeIndex == 0 && nullBase.DbIndex == 0 && nullBase.Name.Length == 0 &&
          nullBase.Dura == 0 && nullBase.DuraMax == 0 && nullBase.HeroDressEffect == 0 &&
          nullBase.UpgradeCount == 0 && !nullBase.StartTime && nullBase.LimitTime == 0 &&
          nullBase.HeroLight == 0 && nullBase.Color == 0 && !nullBase.IsBind && nullBase.BindOption == 0 &&
          nullBase.Effect == 0 && nullBase.NewLooks == 0 && nullBase.NewShape == 0 && nullBase.FluteCount == 0 &&
          nullBase.PropertyText.Length == 0 && nullBase.PropertyTextColor == 0 && nullBase.ItemFromType == 0 &&
          nullBase.ItemFromMap.Length == 0 && nullBase.ItemFromMonster.Length == 0 && nullBase.ItemFromMaker.Length == 0 &&
          nullBase.ItemFromDateTime == 0 && nullBase.InsuranceCount == 0 && nullBase.NewExpand3 == 0 && nullBase.NewExpand4 == 0 &&
          nullBase.AddDataText.All(value => value is not null && value.Length == 0),
        "NULL base row columns convert to Delphi zero, false, 0.0, and empty strings");
    CheckValues(database.Commands[0].Parameters, [7, 3, 45], "NULL base row query parameters");

    database.Commands.Clear();
    _ = store.LoadItems(7, 3, sortByDbIndex: false);
    Check(!database.Commands[0].CommandText.Contains("ORDER BY", StringComparison.OrdinalIgnoreCase),
        "default bulk load omits ORDER BY DBIndex");
}

static void CheckKeepAliveAndRequestFailureBoundaries(Encoding encoding)
{
    Check(!MySqlM2DataDB.KeepAliveIsDue(599_999, 0) &&
          MySqlM2DataDB.KeepAliveIsDue(600_000, 0),
        "keepalive becomes due at exactly ten minutes");
    Check(!MySqlM2DataDB.KeepAliveIsDue(99, uint.MaxValue - 599_899) &&
          MySqlM2DataDB.KeepAliveIsDue(100, uint.MaxValue - 599_899),
        "keepalive elapsed time uses wrapping Delphi DWORD subtraction");

    uint tick = 1000;
    FakeDatabase database = CreateCurrentDatabase();
    using var store = CreateCurrentStore(database, encoding, () => tick);
    store.Initialize();
    database.Commands.Clear();

    tick = 1000 + MySqlM2DataDB.KeepAliveIntervalMilliseconds - 1;
    Check(!store.Run() && database.Commands.Count == 0,
        "Run does not probe before the idle interval");
    tick = 1000 + MySqlM2DataDB.KeepAliveIntervalMilliseconds;
    Check(store.Run(), "Run pings once the idle interval elapses");
    RecordedCommand ping = database.Commands.Single();
    Check(ping.Kind == "Scalar" && ping.CommandText == "select 1" &&
          ping.Parameters.Length == 0 && ping.Transaction is null,
        "keepalive executes the source select 1 probe");
    Check(!store.Run() && database.Commands.Count == 1,
        "successful keepalive refreshes the request tick");

    database.Scalar = _ => throw new InvalidOperationException("synthetic ping failure");
    tick += MySqlM2DataDB.KeepAliveIntervalMilliseconds;
    InvalidOperationException pingError = Throws<InvalidOperationException>(() => store.Run(),
        "keepalive failure propagates");
    Check(pingError.Message == "synthetic ping failure" && database.Commands.Count == 2,
        "failed keepalive is attempted once and reports the provider error");
    tick += 1;
    Throws<InvalidOperationException>(() => store.Run(),
        "failed keepalive does not refresh the request tick");

    database.Scalar = _ => 1;
    database.Reader = _ => throw new IOException("synthetic read failure");
    IOException readError = Throws<IOException>(() => store.LoadItem(7, 3, 44),
        "failed reader execution propagates");
    Check(readError.Message == "synthetic read failure", "reader failure message is preserved");
    database.Reader = null;
    Check(store.Run(),
        "failed reader execution does not refresh the request tick before execution");

    tick += MySqlM2DataDB.KeepAliveIntervalMilliseconds;
    database.NonQuery = _ => throw new IOException("synthetic write failure");
    IOException writeError = Throws<IOException>(() => store.SaveItem(7, 3, 44, new MySqlM2Item()),
        "failed non-query execution propagates");
    Check(writeError.Message == "synthetic write failure", "non-query failure message is preserved");
    database.NonQuery = _ => 1;
    Check(store.Run(),
        "failed non-query execution does not refresh the request tick before execution");

    tick += MySqlM2DataDB.KeepAliveIntervalMilliseconds;
    database.Reader = _ => EmptyTable().CreateDataReader();
    _ = store.LoadItem(7, 3, 44);
    Check(!store.Run(), "successful reader refreshes the request tick");

    tick += MySqlM2DataDB.KeepAliveIntervalMilliseconds;
    database.NonQuery = _ => 1;
    store.SaveItem(7, 3, 44, new MySqlM2Item());
    Check(!store.Run(), "successful non-query refreshes the request tick");
}

static void CheckConcurrencySerialization(Encoding encoding)
{
    FakeDatabase database = CreateCurrentDatabase();
    using var store = CreateCurrentStore(database, encoding);
    store.Initialize();
    database.Commands.Clear();

    int activeCommands = 0;
    int maximumActiveCommands = 0;
    database.Reader = _ =>
    {
        int current = Interlocked.Increment(ref activeCommands);
        int observed = Volatile.Read(ref maximumActiveCommands);
        while (current > observed)
        {
            int previous = Interlocked.CompareExchange(ref maximumActiveCommands, current, observed);
            if (previous == observed) break;
            observed = previous;
        }
        try
        {
            Thread.Sleep(10);
            return EmptyTable().CreateDataReader();
        }
        finally
        {
            Interlocked.Decrement(ref activeCommands);
        }
    };

    using var barrier = new Barrier(4);
    Task[] tasks = Enumerable.Range(0, 4).Select(index => Task.Run(() =>
    {
        barrier.SignalAndWait();
        _ = store.LoadItem(7, 3, index);
    })).ToArray();
    Check(Task.WaitAll(tasks, TimeSpan.FromSeconds(15)), "concurrent load tasks finish");
    Check(Volatile.Read(ref activeCommands) == 0 && Volatile.Read(ref maximumActiveCommands) == 1,
        "shared DbConnection commands are serialized across concurrent public operations");
}

static void CheckLifecycleBoundaries()
{
    var openDatabase = new FakeDatabase();
    var openConnection = new FakeConnection(openDatabase) { OpenError = new IOException("synthetic open failure") };
    using var openStore = new MySqlM2DataDB(new MySqlM2DataHost { ConnectionFactory = () => openConnection });
    IOException openError = Throws<IOException>(() => openStore.Initialize(), "open failure propagates");
    Check(openError.Message == "synthetic open failure" &&
          openConnection.IsDisposed &&
          openStore.DataBase is null &&
          openStore.MigrationReport is null,
        "failed open disposes and clears the failed connection");

    var configureDatabase = CreateCurrentDatabase();
    var configureConnection = new FakeConnection(configureDatabase);
    using var configureStore = new MySqlM2DataDB(new MySqlM2DataHost
    {
        ConnectionFactory = () => configureConnection,
        ConfigureConnection = _ => throw new IOException("synthetic configure failure")
    });
    IOException configureError = Throws<IOException>(() => configureStore.Initialize(), "configure failure propagates");
    Check(configureError.Message == "synthetic configure failure" &&
          configureConnection.IsDisposed &&
          configureStore.DataBase is null,
        "failed configuration disposes the opened connection");

    var migrationDatabase = new FakeDatabase
    {
        Scalar = _ => 20180615,
        BeginTransactionError = _ => new IOException("synthetic migration begin failure")
    };
    using var migrationStore = CreateCurrentStore(migrationDatabase);
    IOException migrationError = Throws<IOException>(() => migrationStore.Initialize(), "migration failure propagates");
    Check(migrationError.Message == "synthetic migration begin failure" &&
          migrationDatabase.Connections.Count == 1 &&
          migrationDatabase.Connections[0].IsDisposed &&
          migrationStore.DataBase is null &&
          migrationStore.MigrationReport is null,
        "failed migration disposes the connection and does not publish a migration report");

    FakeDatabase lifecycleDatabase = CreateCurrentDatabase();
    using var store = CreateCurrentStore(lifecycleDatabase);
    store.Initialize();
    FakeConnection firstConnection = (FakeConnection)(store.DataBase ??
        throw new InvalidOperationException("FAILED: first initialization did not publish a connection"));
    Check(lifecycleDatabase.Connections.Count == 1,
        "first initialization creates one live connection");
    InvalidOperationException duplicateError = Throws<InvalidOperationException>(() => store.Initialize(),
        "duplicate Initialize is rejected");
    Check(duplicateError.Message.Contains("already initialized", StringComparison.Ordinal) &&
          ReferenceEquals(firstConnection, store.DataBase) &&
          !firstConnection.IsDisposed,
        "duplicate Initialize neither leaks nor replaces the live connection");

    store.Final();
    Check(store.DataBase is null && firstConnection.IsDisposed,
        "Final disposes and clears the active connection");
    store.Initialize();
    FakeConnection secondConnection = (FakeConnection)(store.DataBase ??
        throw new InvalidOperationException("FAILED: reinitialization did not publish a connection"));
    Check(!ReferenceEquals(firstConnection, secondConnection) &&
          lifecycleDatabase.Connections.Count == 2,
        "store can be initialized again after Final");

    store.Dispose();
    Check(secondConnection.IsDisposed && store.DataBase is null,
        "Dispose releases and clears the active connection");
    Throws<ObjectDisposedException>(() => store.Initialize(), "disposed store rejects Initialize");
    Throws<ObjectDisposedException>(() => store.LoadItem(1, 0, 0), "disposed store rejects reads");
    Throws<ObjectDisposedException>(() => store.SaveItem(1, 0, 0, new MySqlM2Item()), "disposed store rejects writes");
    Check(!store.Run(), "disposed store does not run keepalive");
    store.Dispose();
    store.Final();
}

sealed record RecordedCommand(string Kind, string CommandText, string[] ParameterNames, object?[] Parameters,
    FakeConnection Connection, FakeTransaction? Transaction);

sealed class FakeDatabase
{
    public List<RecordedCommand> Commands { get; } = [];
    public List<FakeTransaction> Transactions { get; } = [];
    public List<FakeConnection> Connections { get; } = [];
    public Func<RecordedCommand, int>? NonQuery { get; set; }
    public Func<RecordedCommand, object?>? Scalar { get; set; }
    public Func<RecordedCommand, DbDataReader>? Reader { get; set; }
    public Func<int, Exception?>? BeginTransactionError { get; set; }
    public Action<FakeTransaction>? TransactionCreated { get; set; }

    public DbConnection Connect()
    {
        var connection = new FakeConnection(this);
        Connections.Add(connection);
        return connection;
    }

    public int ExecuteNonQuery(RecordedCommand command)
    {
        Commands.Add(command);
        return NonQuery is null ? 1 : NonQuery(command);
    }

    public object? ExecuteScalar(RecordedCommand command)
    {
        Commands.Add(command);
        return Scalar?.Invoke(command);
    }

    public DbDataReader ExecuteReader(RecordedCommand command)
    {
        Commands.Add(command);
        return Reader is null ? new DataTable().CreateDataReader() : Reader(command);
    }
}

sealed class FakeConnection(FakeDatabase database) : DbConnection
{
    private ConnectionState state = ConnectionState.Closed;

    [AllowNull]
    public override string ConnectionString { get; set; } = "fake";
    public override string Database => "fake";
    public override string DataSource => "fake";
    public override string ServerVersion => "1";
    public override ConnectionState State => state;
    public int OpenCalls { get; private set; }
    public bool IsDisposed { get; private set; }
    public Exception? OpenError { get; init; }

    public override void ChangeDatabase(string databaseName) { }
    public override void Close() => state = ConnectionState.Closed;

    public override void Open()
    {
        OpenCalls++;
        if (OpenError is not null) throw OpenError;
        state = ConnectionState.Open;
    }

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        state = ConnectionState.Closed;
        base.Dispose(disposing);
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        Exception? error = database.BeginTransactionError?.Invoke(database.Transactions.Count + 1);
        if (error is not null) throw error;
        var transaction = new FakeTransaction(this, isolationLevel);
        database.TransactionCreated?.Invoke(transaction);
        database.Transactions.Add(transaction);
        return transaction;
    }

    protected override DbCommand CreateDbCommand() => new FakeCommand(database, this);
}

sealed class FakeTransaction(FakeConnection connection, IsolationLevel isolationLevel) : DbTransaction
{
    public bool Committed { get; private set; }
    public bool RolledBack { get; private set; }
    public bool Disposed { get; private set; }
    public Exception? CommitError { get; set; }
    public Exception? RollbackError { get; set; }
    public override IsolationLevel IsolationLevel => isolationLevel;
    protected override DbConnection DbConnection => connection;

    public override void Commit()
    {
        if (CommitError is not null) throw CommitError;
        Committed = true;
    }

    public override void Rollback()
    {
        if (RollbackError is not null) throw RollbackError;
        RolledBack = true;
    }

    protected override void Dispose(bool disposing)
    {
        Disposed = true;
        base.Dispose(disposing);
    }
}

sealed class FakeCommand(FakeDatabase database, FakeConnection connection) : DbCommand
{
    private readonly FakeParameterCollection parameters = new();
    private FakeTransaction? transaction;

    [AllowNull]
    public override string CommandText { get; set; } = string.Empty;
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; }
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }

    [AllowNull]
    protected override DbConnection DbConnection { get => connection; set => throw new NotSupportedException(); }
    protected override DbParameterCollection DbParameterCollection => parameters;
    protected override DbTransaction? DbTransaction { get => transaction; set => transaction = (FakeTransaction?)value; }

    public override void Cancel() { }
    public override int ExecuteNonQuery() => database.ExecuteNonQuery(Snapshot("NonQuery"));
    public override object? ExecuteScalar() => database.ExecuteScalar(Snapshot("Scalar"));
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new FakeParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => database.ExecuteReader(Snapshot("Reader"));

    private RecordedCommand Snapshot(string kind) => new(kind, CommandText, parameters.Names(), parameters.Values(),
        connection, transaction);
}

sealed class FakeParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    [AllowNull]
    public override string ParameterName { get; set; } = string.Empty;
    [AllowNull]
    public override string SourceColumn { get; set; } = string.Empty;
    public override object? Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override void ResetDbType() { }
}

sealed class FakeParameterCollection : DbParameterCollection
{
    private readonly List<DbParameter> items = [];
    public override int Count => items.Count;
    public override object SyncRoot => ((ICollection)items).SyncRoot;
    public override int Add(object value)
    {
        items.Add((DbParameter)value);
        return items.Count - 1;
    }
    public override void AddRange(Array values) { foreach (object? value in values) Add(value!); }
    public override void Clear() => items.Clear();
    public override bool Contains(object value) => items.Contains((DbParameter)value);
    public override bool Contains(string value) => IndexOf(value) >= 0;
    public override void CopyTo(Array array, int index) => ((ICollection)items).CopyTo(array, index);
    public override IEnumerator GetEnumerator() => items.GetEnumerator();
    public override int IndexOf(object value) => items.IndexOf((DbParameter)value);
    public override int IndexOf(string parameterName) => items.FindIndex(parameter => parameter.ParameterName == parameterName);
    public override void Insert(int index, object value) => items.Insert(index, (DbParameter)value);
    public override void Remove(object value) => items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => items.RemoveAt(index);
    public override void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));
    protected override DbParameter GetParameter(int index) => items[index];
    protected override DbParameter GetParameter(string parameterName) => items[IndexOf(parameterName)];
    protected override void SetParameter(int index, DbParameter value) => items[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value)
    {
        int index = IndexOf(parameterName);
        if (index < 0) items.Add(value); else items[index] = value;
    }

    public string[] Names() => items.Select(parameter => parameter.ParameterName).ToArray();
    public object?[] Values() => items.Select(parameter => parameter.Value).ToArray();
}
