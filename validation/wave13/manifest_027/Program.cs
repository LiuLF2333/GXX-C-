using System.Data;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

ApplicationConfiguration.Initialize();

CheckBdeConversion();
CheckCertificateSettings();
CheckHeroDatabase();
CheckHeroDatabaseConfiguration();
CheckLoginServerForm();
Console.WriteLine("Wave13 manifest 027 GameCenter coverage passed.");

static void CheckBdeConversion()
{
    BdeToSqliteConverter.AccessModeLatched = false;
    var host = new BdeHost();
    var result = BdeToSqliteConverter.Convert("source", "target.db", host, host.Busy.Add);
    Check(result == BdeConversionResult.Completed, "BDE converter completes");
    Check(host.Events.SequenceEqual(["sqlite:target.db:False:utf8", "sql:PRAGMA synchronous = OFF;",
        "access:source\\HeroDB.MDB", "table:StdItems", "sql:DROP TABLE IF EXISTS \"StdItems\";" + Environment.NewLine + "CREATE TABLE \"StdItems\" ( \"Name\" TEXT(12),\"Count\" INTEGER,\"Damage\" INTEGER);",
        "statement:insert_record", "clear", "table:Magic", "table:Monster"]),
        "BDE Access tables and SQLite statements preserve source order: " + string.Join(" | ", host.Events));
    Check(host.Busy.SequenceEqual([true, false]), "BDE busy controls are restored");
    Check(host.Database.Statement.Sql == "insert into StdItems(Name,Count,Damage) values(?,?,?);",
        "BDE insert statement preserves source field names and order");
    Check(host.Database.Statement.Bound.SequenceEqual(["text:Alpha", "int:3", "int64:2", "text:Beta", "int:4", "int64:-2"]),
        "BDE strings, integers, and rounded floats bind as source types");

    var invalidHost = new BdeHost();
    Check(BdeToSqliteConverter.Convert("source", "", invalidHost) == BdeConversionResult.DestinationRequired &&
          invalidHost.Events.SequenceEqual(["message:目标数据库不能为空", "focus-destination"]),
        "BDE destination validation reports and focuses the destination");

    using var form = new TFrmBDEToSqlite(new BdeHost());
    Check(form.Text == "数据库转换" && form.ClientSize == new System.Drawing.Size(495, 103), "BDE dialog DFM geometry and caption");
    Check(form.SourceDirectory == @"D:\MirServer\Mud2\DB\" &&
          form.DestinationFile == @"D:\MirServer\Mud2\DB\GxxM2.db" && !form.ResortChecked,
        "BDE dialog designer defaults");

    var clickHost = new BdeHost();
    using var clickForm = new TFrmBDEToSqlite(clickHost) { SourceDirectory = "source", DestinationFile = "target.db" };
    clickHost.OnMessage = message =>
    {
        if (message == "数据库转换完成")
            Check(clickForm.DialogResult == DialogResult.OK, "BDE modal result is assigned before the completion message");
    };
    InvokePrivate(clickForm, "ConvertClick");
    Check(clickHost.Events[^1] == "message:数据库转换完成", "BDE conversion button displays its completion message after setting the modal result");
}

static void CheckCertificateSettings()
{
    Check(CertificateServerValidation.IsLegacyIpv4("001.002.003.004") &&
          !CertificateServerValidation.IsLegacyIpv4("127.0.0.256"), "certificate address octet bounds");
    var entered = new CertificateServerEndpoints("127.0.0.1", 65535, "10.0.0.1", 0, "invalid M2 address", -1);
    Check(CertificateServerValidation.TryValidateSourceBehavior(entered, out _),
        "source validates RunGate and DB only, leaving M2 values unvalidated");
    Check(Wave9_014_CertServerAddressTrimPolicy.TrimDelphi(" \t127.0.0.1\r\n") == "127.0.0.1" &&
          Wave9_014_CertServerAddressTrimPolicy.TrimDelphi("\u00a0127.0.0.1\u00a0").StartsWith('\u00a0'),
        "certificate inputs use Delphi Trim code-unit range");

    var host = new CertificateHost();
    using var form = new GCertServerSetForm(host);
    form.RunGateAddressEditor.Text = " \t127.0.0.1\r\n";
    form.RunGatePortEditor.Text = "65535";
    form.DbServerAddressEditor.Text = "10.0.0.1";
    form.DbServerPortEditor.Text = "0";
    form.M2ServerAddressEditor.Text = "invalid M2 address";
    form.M2ServerPortEditor.Text = "bad";
    InvokePrivate(form, "Commit");
    Check(host.Written is { RunGateAddress: "127.0.0.1", DbServerAddress: "10.0.0.1", M2ServerAddress: "invalid M2 address", M2ServerPort: -1 },
        "certificate form trims validated values and commits unvalidated M2 values");
}

static void CheckHeroDatabase()
{
    var oldCulture = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        var session = new HeroSession(["ı", "I"], ["I"], ["ı"]);
        var queries = new HeroQueryFactory();
        using var db = new THeroDB(session, queries);
        Check(db.HeroDBExist("I") && !db.HeroDBExist("i") && db.TableExist("I", "ı") && db.FieldExist("I", "I", "I"),
            "HeroDB alias, table, and field searches follow Delphi TStringList current-culture comparison");
        Check(session.LastTableAlias == "ı", "HeroDB loads metadata from the first culture-equivalent alias");
        Check(!db.CreateField("I", "Hero", "Note", "", 40) &&
              queries.LastCommands.SequenceEqual(["Alter Table Hero Add Note VarChar(40)"]),
            "HeroDB string-field overload preserves BDE SQL and false-without-default result");
        Check(db.CreateField("I", "Hero", "Level", 4, (byte)3) &&
              queries.LastCommands.SequenceEqual(["Alter Table Hero Add Level Integer", "Update Hero Set Level=4"]),
            "HeroDB integer-field overload selects Integer and updates the default value");
        Check(!db.ModifyField("I", "Hero", "Name", (byte)30) &&
              queries.LastCommands.SequenceEqual(["ALTER TABLE  Hero ADD column Name1 Char(30)", "update Hero set Name1 = Name"]),
            "HeroDB ModifyField retains source SQL and returns false");
    }
    finally { CultureInfo.CurrentCulture = oldCulture; }
}

static void CheckHeroDatabaseConfiguration()
{
    var host = new HeroConfigHost();
    using var form = new TFrmHeroDB(host);
    Check(form.Text == "HeroDB自动配置" && form.ClientSize == new System.Drawing.Size(511, 330) &&
          form.HeroDatabaseNameText == "HeroDB", "HeroDB config DFM caption, size, and default alias");
    Check(form.CheckHeroDB() && form.DatabaseTabVisible && form.MainLog.SequenceEqual(["HeroDB配置错误！"]),
        "HeroDB config reports absent alias and exposes configuration tab");
    host.AliasPresent = true;
    host.Tables.UnionWith(["StdItems", "Monster", "Magic"]);
    Check(form.CheckHeroDB() && form.StdItemsTabVisible &&
          form.MissingStdItemsFields.SequenceEqual(["Color", "OverLap", "HP", "MP", "Light", "Horse", "Element",
              "Expand1", "Expand2", "Expand3", "Expand4", "Expand5", .. Enumerable.Range(1, 24).Select(i => $"Element{i}"),
              "InsuranceCurrency", "InsuranceGold"]),
        "HeroDB config reports missing StdItems fields in the Delphi repair order before later tables");
}

static void CheckLoginServerForm()
{
    var host = new LoginHost();
    using var form = new LoginServerConfigForm(host);
    string[] captions = ["服务器名称", "路由标识", "登录网关内IP", "登录网关外IP", "角色网关", "端口"];
    int[] widths = [102, 62, 93, 86, 91, 42];
    Check(form.Text == "登录服务器高级设置" && form.ClientSize == new System.Drawing.Size(545, 288) &&
          form.RouteGrid.Columns.Count == 6 && form.RouteGrid.Rows.Count == 4,
        "LoginServer DFM geometry and route grid dimensions");
    for (int i = 0; i < captions.Length; i++)
        Check(form.RouteGrid.Columns[i].HeaderText == captions[i] && form.RouteGrid.Columns[i].Width == widths[i],
            $"LoginServer route column {i} caption and width");
    Check(form.Open() == DialogResult.OK && ReferenceEquals(host.LastForm, form) && host.Calls == 1,
        "LoginServer Open delegates exactly one modal call");
}

static void InvokePrivate(object target, string methodName) =>
    target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, null);

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class BdeHost : IBdeToSqliteHost
{
    public List<string> Events { get; } = [];
    public List<bool> Busy { get; } = [];
    public BdeDb Database { get; } = new();
    public Action<string>? OnMessage { get; set; }
    public bool DirectoryExists(string path) => path == "source";
    public bool FileExists(string path) => path.EndsWith("HeroDB.MDB", StringComparison.OrdinalIgnoreCase);
    public string? ChooseSourceDirectory(string currentPath, string title) => null;
    public string? ChooseDestinationFile(string currentPath, string filter, string title) => null;
    public IBdeMigrationDatabase OpenSqlite(string fileName, bool mustExist, string characterEncoding)
    { Events.Add($"sqlite:{fileName}:{mustExist}:{characterEncoding}"); Database.Events = Events; return Database; }
    public IAccessMigrationSource OpenAccessSource(string fileName)
    { Events.Add("access:" + fileName); return new AccessSource(Events); }
    public IParadoxMigrationSource OpenParadoxSource() => throw new InvalidOperationException("Unexpected Paradox branch");
    public void ShowMessage(string message) { Events.Add("message:" + message); OnMessage?.Invoke(message); }
    public void FocusSource() => Events.Add("focus-source");
    public void FocusDestination() => Events.Add("focus-destination");
}

sealed class AccessSource(List<string> events) : IAccessMigrationSource
{
    public IBdeMigrationDataSet OpenTable(string tableName)
    {
        events.Add("table:" + tableName);
        return tableName == "StdItems"
            ? new BdeDataSet([new("Name", BdeFieldKind.String, 12, "TStringField"), new("Count", BdeFieldKind.Integer, 0, "TIntegerField"), new("Damage", BdeFieldKind.Float, 0, "TFloatField")],
                [["Alpha", 3, 1.5], ["Beta", 4, -1.5]])
            : new BdeDataSet([], []);
    }
    public void Dispose() { }
}

sealed class BdeDataSet(IReadOnlyList<BdeField> fields, object?[][] rows) : IBdeMigrationDataSet
{
    private int _row;
    public IReadOnlyList<BdeField> Fields => fields;
    public bool Eof => _row >= rows.Length;
    public string AsString(int fieldIndex) => Convert.ToString(rows[_row][fieldIndex], CultureInfo.InvariantCulture)!;
    public int AsInteger(int fieldIndex) => Convert.ToInt32(rows[_row][fieldIndex], CultureInfo.InvariantCulture);
    public double AsFloat(int fieldIndex) => Convert.ToDouble(rows[_row][fieldIndex], CultureInfo.InvariantCulture);
    public void First() => _row = 0;
    public void Next() => _row++;
    public void Dispose() { }
}

sealed class BdeDb : IBdeMigrationDatabase
{
    public List<string> Events { get; set; } = [];
    public BdeStatement Statement { get; } = new();
    public void Execute(string sql) { Events.Add("sql:" + sql); }
    public IBdeMigrationStatement AddStatement(string name) { Events.Add("statement:" + name); return Statement; }
    public void ClearStatements() => Events.Add("clear");
    public void Dispose() { }
}

sealed class BdeStatement : IBdeMigrationStatement
{
    public string Sql { get; set; } = "";
    public List<string> Bound { get; } = [];
    public void Prepare() { }
    public void Reset() { }
    public void BindText(string value) => Bound.Add("text:" + value);
    public void BindInt(int value) => Bound.Add("int:" + value);
    public void BindInt64(long value) => Bound.Add("int64:" + value);
    public void Step() { }
}

sealed class CertificateHost : ICertificateServerSettingsHost
{
    public CertificateServerEndpoints? Written { get; private set; }
    public CertificateServerEndpoints ReadEndpoints() => new("127.0.0.1", 1234, "10.0.0.1", 2345, "10.0.0.2", 3456);
    public void WriteEndpoints(CertificateServerEndpoints endpoints) => Written = endpoints;
}

sealed class HeroSession(IReadOnlyList<string> aliases, IReadOnlyList<string> tables, IReadOnlyList<string> fields) : IHeroDbSession
{
    public string? LastTableAlias { get; private set; }
    public void Close() { }
    public void InitializeComApartment() { }
    public void UninitializeComApartment() { }
    public IReadOnlyList<string> GetAliasNames() => aliases;
    public IReadOnlyList<string> GetTableNames(string aliasName, string pattern, bool includeSystemTables, bool includeViews)
    { LastTableAlias = aliasName; return tables; }
    public IReadOnlyList<string> GetFieldNames(string aliasName, string tableName) => fields;
    public void DeleteAlias(string name) { }
    public void AddStandardAlias(string name, string path, string driverName) { }
    public void SaveConfigFile() { }
    public void Dispose() { }
}

sealed class HeroQueryFactory : IHeroDbQueryFactory
{
    public List<string> LastCommands { get; private set; } = [];
    public IHeroDbQuery Create(string aliasName)
    {
        LastCommands = [];
        return new Query(LastCommands);
    }
    private sealed class Query(List<string> commands) : IHeroDbQuery
    {
        public void Execute(string sql) => commands.Add(sql);
        public void Dispose() { }
    }
}

sealed class HeroConfigHost : IHeroDbConfigHost
{
    public bool AliasPresent { get; set; }
    public HashSet<string> Tables { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string HeroDatabaseName { get; set; } = "HeroDB";
    public string GameDirectory => @"D:\MirServer\";
    public bool HeroDatabaseOk { get; set; }
    public bool AliasExists(string aliasName) => AliasPresent;
    public bool TableExists(string aliasName, string tableName) => Tables.Contains(tableName);
    public bool FieldExists(string aliasName, string tableName, string fieldName) => false;
    public void SaveAlias(string aliasName, string directory) { }
    public bool CreateIntegerField(string aliasName, string tableName, string fieldName, int defaultValue, byte length) => true;
    public bool FileExists(string path) => true;
    public void WriteIniString(string section, string key, string value) { }
    public string? ChooseDirectory(IWin32Window owner, string caption, string initialDirectory) => null;
    public void ShowInformation(IWin32Window owner, string message, string caption) { }
}

sealed class LoginHost : ILoginServerConfigHost
{
    public Form? LastForm { get; private set; }
    public int Calls { get; private set; }
    public DialogResult ShowModal(Form form) { LastForm = form; Calls++; return DialogResult.OK; }
}
