using System.Data.Common;
using GameOfGeeM2.CSharp.LoginSrv;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string sourcePath = Path.Combine(AppContext.BaseDirectory, "SqliteAccountDB.pas");
string portPath = Path.Combine(AppContext.BaseDirectory, "SqliteAccountDB.cs.txt");
string delphi = File.ReadAllText(sourcePath);
string csharp = File.ReadAllText(portPath);
Check(delphi.Contains("unit SqliteAccountDB;", StringComparison.Ordinal), "validator includes the production Delphi source");
Check(csharp.Contains("C# port of GameOfGeeM2/LoginSrv/SqliteAccountDB.pas", StringComparison.Ordinal),
    "production C# source identifies its Delphi counterpart");
Check(csharp.Contains("ALTER TABLE Account ADD COLUMN UID TEXT(70)", StringComparison.Ordinal) &&
      csharp.Contains("ALTER TABLE Account ADD COLUMN CID TEXT(30)", StringComparison.Ordinal),
    "production path keeps the data-preserving schema repair");

string directory = Path.Combine(Path.GetTempPath(), "wave9-090-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
string freshPath = Path.Combine(directory, "fresh.db");
string legacyPath = Path.Combine(directory, "legacy.db");
Func<string, DbConnection> factory = path => new SqliteConnection(new SqliteConnectionStringBuilder
{
    DataSource = path,
    Pooling = false
}.ToString());

try
{
    ValidateFreshDatabase(freshPath, factory);
    ValidateLegacySchemaRepair(legacyPath, factory);
    Console.WriteLine("Wave9/090 SQLite account database and raw status checks passed.");
}
finally
{
    Directory.Delete(directory, recursive: true);
}

static void ValidateFreshDatabase(string fileName, Func<string, DbConnection> factory)
{
    using var store = new SqliteAccountDB(fileName, factory);
    store.Init();
    Check(Convert.ToInt32(Scalar(factory, fileName,
            "SELECT ConstValue FROM db_constant WHERE ConstName='version'")) == 20220219,
        "fresh schema stores the Delphi version value");
    string[] expectedColumns =
    [
        "Account", "Password", "UserName", "Disable", "IDCard", "BirthDay", "Questions1", "Answers1",
        "Questions2", "Answers2", "Phone", "MobilePhone", "Mail", "L2Password", "CreateDate", "LoginDate",
        "LoginMac", "LoginIP", "LastActionTick", "ErrorCount", "Memo", "UID", "CID"
    ];
    Check(ReadAccountColumns(factory, fileName).SequenceEqual(expectedColumns, StringComparer.OrdinalIgnoreCase),
        "fresh Account schema retains Delphi column order and UID/CID fields");

    var account = new AccountInfo
    {
        AccountName = "MixedCase",
        Password = "pw",
        UserName = "user",
        IDCard = "card",
        BirthDay = "20000102",
        Questions1 = "q1",
        Answers1 = "a1",
        Questions2 = "q2",
        Answers2 = "a2",
        Phone = "phone",
        MobilePhone = "13800138000",
        Mail = "user@example.test",
        L2Password = "second",
        Memo = "memo",
        UID = "uid-1",
        CID = "cid-1"
    };
    Check(store.AddAccount(account), "insert reports success");
    Check(store.CheckAccountExists("mixedcase"), "account key remains case-insensitive");
    Check(store.GetAccount("MIXEDCASE", out AccountInfo loaded), "account lookup uses the case-insensitive key");
    Check(loaded.AccountName == account.AccountName && loaded.Password == account.Password &&
          loaded.UserName == account.UserName && loaded.MobilePhone == account.MobilePhone,
        "account lookup maps selected columns in the Delphi order");
    Check(store.GetAccountByPhone(account.MobilePhone, out AccountInfo byPhone) &&
          byPhone.AccountName == account.AccountName,
        "phone lookup uses MobilePhone");
    Check(store.GetAccountByQuick(account.UID, account.CID, out AccountInfo byQuick) &&
          byQuick.AccountName == account.AccountName && byQuick.UID == account.UID && byQuick.CID == account.CID,
        "quick lookup maps UID and CID after the common fields");
    Check(store.FindAccount("mixed").Count == 1, "prefix lookup appends the SQL wildcard");

    loaded.L2Password = "part-second";
    loaded.LoginDate = 20241231;
    loaded.LoginMac = "aa-bb";
    loaded.LoginIP = 0x01020304;
    loaded.LastActionTick = 123456;
    loaded.ErrorCount = 4;
    Check(store.UpdateAccount(loaded, AccountUpdateField.PartField), "part-field update succeeds");
    Check(store.GetAccount("MixedCase", out AccountInfo afterPart) && afterPart.Password == "pw" &&
          afterPart.L2Password == "part-second" && afterPart.LoginDate == 20241231 &&
          afterPart.LastActionTick == 123456 && afterPart.ErrorCount == 4,
        "part-field update changes only session and lock fields");

    afterPart.Password = "new-password";
    afterPart.UserName = "new-user";
    afterPart.Memo = "new-memo";
    Check(store.UpdateAccount(afterPart, AccountUpdateField.AllField), "all-field update succeeds");
    Check(store.GetAccount("MixedCase", out AccountInfo afterAll) && afterAll.Password == "new-password" &&
          afterAll.UserName == "new-user" && afterAll.Memo == "new-memo" &&
          afterAll.LoginDate == 20241231 && afterAll.ErrorCount == 4,
        "all-field update changes profile fields and preserves session fields");
    Check(store.UnlockAccount("MixedCase") && store.GetAccount("MixedCase", out AccountInfo unlocked) &&
          unlocked.LastActionTick == 0 && unlocked.ErrorCount == 0,
        "unlock resets the action tick and error count");

    Execute(factory, fileName, "UPDATE Account SET Disable=7 WHERE Account='MixedCase'");
    IReadOnlyList<AccountStatus> statuses = store.GetAllAccount();
    Check(statuses.Count == 1 && statuses[0].IsDisabled && statuses[0].DisableValue == 7,
        "SQLite status preserves the raw Disable integer and retains the bool view");

    using var facade = new AccountDatabase<AccountInfo>(fileName, new SqliteAccountDatabaseBackend(store));
    facade.Init();
    var namesAndStatuses = new AccountNameStatusList();
    facade.GetAllAccount(namesAndStatuses);
    Check(namesAndStatuses.Count == 1 && namesAndStatuses[0].AccountName == "MixedCase" &&
          namesAndStatuses[0].DisableValue == 7,
        "TStrings adapter preserves the raw Disable value");
    Check(facade.EnabledAccounts(namesAndStatuses, enabled: false) &&
          Convert.ToInt32(Scalar(factory, fileName, "SELECT Disable FROM Account WHERE Account='MixedCase'")) == 1,
        "disable operation maps false to one");
    Check(facade.EnabledAccounts(namesAndStatuses, enabled: true) &&
          Convert.ToInt32(Scalar(factory, fileName, "SELECT Disable FROM Account WHERE Account='MixedCase'")) == 0,
        "enable operation maps true to zero");

    Execute(factory, fileName,
        "CREATE TRIGGER reject_disable BEFORE UPDATE OF Disable ON Account " +
        "BEGIN SELECT RAISE(ABORT, 'forced failure'); END");
    Check(!facade.EnabledAccounts(namesAndStatuses, enabled: false) &&
          Convert.ToInt32(Scalar(factory, fileName, "SELECT Disable FROM Account WHERE Account='MixedCase'")) == 0,
        "failed account-status transaction rolls back");
    Execute(factory, fileName, "DROP TRIGGER reject_disable");
}

static void ValidateLegacySchemaRepair(string fileName, Func<string, DbConnection> factory)
{
    using (DbConnection setup = factory(fileName))
    {
        setup.Open();
        using DbCommand command = setup.CreateCommand();
        command.CommandText = """
            CREATE TABLE Account (
                Account TEXT(10) NOT NULL COLLATE NOCASE PRIMARY KEY,
                Disable INTEGER DEFAULT 0, Password TEXT(10) NOT NULL, UserName TEXT(20) NOT NULL,
                IDCard TEXT(18), BirthDay TEXT(10), Questions1 TEXT(20), Answers1 TEXT(12),
                Questions2 TEXT(20), Answers2 TEXT(12), Phone TEXT(14), MobilePhone TEXT(13),
                Mail TEXT(40), L2Password TEXT(20), CreateDate INTEGER, LoginDate INTEGER,
                LoginMac TEXT(32), LoginIP INTEGER, LastActionTick INTEGER, ErrorCount INTEGER, Memo TEXT(20));
            CREATE TABLE db_constant(ConstName TEXT(30) PRIMARY KEY COLLATE NOCASE, ConstValue INTEGER);
            INSERT INTO db_constant VALUES('version', 20220219);
            INSERT INTO Account(Account, Password, UserName, MobilePhone, Memo)
                VALUES('LegacyUser', 'legacy-pw', 'legacy-name', 'legacy-phone', 'preserve-me');
            """;
        command.ExecuteNonQuery();
    }

    using var store = new SqliteAccountDB(fileName, factory);
    store.Init();
    Check(ReadAccountColumns(factory, fileName).Contains("UID", StringComparer.OrdinalIgnoreCase) &&
          ReadAccountColumns(factory, fileName).Contains("CID", StringComparer.OrdinalIgnoreCase),
        "legacy schema gets only the missing quick-login columns");
    Check(store.GetAccount("LegacyUser", out AccountInfo legacy) && legacy.Password == "legacy-pw" &&
          legacy.UserName == "legacy-name" && legacy.MobilePhone == "legacy-phone" && legacy.Memo == "preserve-me",
        "legacy row survives column repair intact");
    Check(store.GetAccountByQuick("", "", out _) == false,
        "new quick-login columns default to empty and do not invent matches");
}

static IReadOnlyList<string> ReadAccountColumns(Func<string, DbConnection> factory, string fileName)
{
    using DbConnection connection = factory(fileName);
    connection.Open();
    using DbCommand command = connection.CreateCommand();
    command.CommandText = "PRAGMA table_info('Account')";
    using DbDataReader reader = command.ExecuteReader();
    var columns = new List<string>();
    while (reader.Read()) columns.Add(Convert.ToString(reader.GetValue(1)) ?? string.Empty);
    return columns;
}

static object? Scalar(Func<string, DbConnection> factory, string fileName, string sql)
{
    using DbConnection connection = factory(fileName);
    connection.Open();
    using DbCommand command = connection.CreateCommand();
    command.CommandText = sql;
    return command.ExecuteScalar();
}

static void Execute(Func<string, DbConnection> factory, string fileName, string sql)
{
    using DbConnection connection = factory(fileName);
    connection.Open();
    using DbCommand command = connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}
