using GameOfGeeM2.CSharp.GameCenter;

var catalog = new FakeSession();
var factory = new FakeQueryFactory();
var db = new THeroDB(catalog, factory);
Check(catalog.Initialized == 1 && db.HeroDBExist("herodb"), "COM init and case-insensitive cached alias lookup");
Check(db.TableExist("HERODB", "hero") && catalog.TableCalls == 1, "table lookup and one-time lazy cache");
Check(db.FieldExist("HeroDB", "HERO", "LEVEL") && catalog.FieldCalls == 1, "field lookup and case-insensitive TStringList semantics");
Check(!db.TableExist("missing", "Hero") && catalog.TableCalls == 1, "missing alias does not query table metadata");

db.DeleteAlias("HeroDB");
Check(catalog.Deleted.SequenceEqual(new[] { "HeroDB" }) && catalog.Saves == 1 && db.HeroDBExist("HeroDB"), "delete alias saves but preserves cached alias list");

Check(!db.CreateField("HeroDB", "Hero", "Note", "", 40), "string field without default reports false after alter");
Check(factory.Queries[^1].Commands.SequenceEqual(new[] { "Alter Table Hero Add Note VarChar(40)" }), "string alter SQL");
Check(db.CreateField("HeroDB", "Hero", "Note", "'text'", 40), "string field with default succeeds");
Check(factory.Queries[^1].Commands.SequenceEqual(new[] { "Alter Table Hero Add Note VarChar(40)", "Update Hero Set Note='text'" }), "string alter/update SQL order and quoting passthrough");
factory.FailNextAt = 2;
Check(!db.CreateField("HeroDB", "Hero", "Note", "x", 40), "string default failure is swallowed");
Check(db.CreateField("HeroDB", "Hero", "Level", 4, (byte)3), "integer field success");
Check(factory.Queries[^1].Commands.SequenceEqual(new[] { "Alter Table Hero Add Level Integer", "Update Hero Set Level=4" }), "integer SQL");
Check(db.CreateField("HeroDB", "Hero", "Small", -1, (byte)2), "smallint field success");
Check(factory.Queries[^1].Commands[0] == "Alter Table Hero Add Small SmallInt", "smallint selected for byte-length <= 2");

Check(!db.ModifyField("HeroDB", "Hero", "OldName", (byte)30), "modify field always returns false");
Check(factory.Queries[^1].Commands.SequenceEqual(new[] { "ALTER TABLE  Hero ADD column Name1 Char(30)", "update Hero set Name1 = OldName" }), "modify SQL retained");
factory.FailNextAt = 1;
try { db.ModifyField("HeroDB", "Hero", "Name", (byte)20); throw new Exception("expected ModifyField exception"); }
catch (InvalidOperationException) { }

catalog.Aliases = new[] { "NewAlias" };
db.SaveHeroDBConfigFile("NewAlias", "D:\\HeroData");
Check(catalog.Deleted[^1] == "NewAlias" && catalog.Added[^1] == ("NewAlias", "D:\\HeroData", "Paradox") && catalog.Saves == 2, "save alias config order and Paradox driver");
Check(db.HeroDBExist("NewAlias") && !db.HeroDBExist("HeroDB"), "save config reloads cached aliases");
db.Clear();
Check(catalog.AliasReads == 3 && db.HeroDBExist("NewAlias"), "Clear reloads aliases");
db.Dispose();
Check(catalog.Uninitialized == 1 && catalog.Closed == 1 && catalog.Disposed == 1, "session and COM cleanup");

Console.WriteLine("wave2_011 hero database cache, alias, SQL, error, and lifecycle checks passed");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"check failed: {message}");
}

sealed class FakeSession : IHeroDbSession
{
    public IReadOnlyList<string> Aliases { get; set; } = new[] { "HeroDB" };
    public int Initialized, Uninitialized, AliasReads, TableCalls, FieldCalls, Saves;
    public int Closed, Disposed;
    public List<string> Deleted { get; } = new();
    public List<(string Name, string Path, string Driver)> Added { get; } = new();
    public void InitializeComApartment() => Initialized++;
    public void UninitializeComApartment() => Uninitialized++;
    public void Close() => Closed++;
    public void Dispose() => Disposed++;
    public IReadOnlyList<string> GetAliasNames() { AliasReads++; return Aliases.ToArray(); }
    public IReadOnlyList<string> GetTableNames(string aliasName, string pattern, bool includeSystemTables, bool includeViews)
    {
        ProgramCheck.Check(aliasName == "HeroDB" && pattern == "" && !includeSystemTables && !includeViews, "BDE table metadata arguments");
        TableCalls++;
        return new[] { "Hero" };
    }
    public IReadOnlyList<string> GetFieldNames(string aliasName, string tableName)
    {
        ProgramCheck.Check(aliasName == "HeroDB" && tableName == "HERO", "legacy caller arguments forwarded to field metadata");
        FieldCalls++;
        return new[] { "Name", "Level" };
    }
    public void DeleteAlias(string name) => Deleted.Add(name);
    public void AddStandardAlias(string name, string path, string driverName) => Added.Add((name, path, driverName));
    public void SaveConfigFile() => Saves++;
}

sealed class FakeQueryFactory : IHeroDbQueryFactory
{
    public List<FakeQuery> Queries { get; } = new();
    public int? FailNextAt { get; set; }
    public IHeroDbQuery Create(string aliasName)
    {
        ProgramCheck.Check(aliasName == "HeroDB", "database alias passed to query");
        var query = new FakeQuery(FailNextAt);
        Queries.Add(query);
        FailNextAt = null;
        return query;
    }
}

sealed class FakeQuery(int? failAt) : IHeroDbQuery
{
    public List<string> Commands { get; } = new();
    public void Execute(string sql)
    {
        Commands.Add(sql);
        if (failAt == Commands.Count) throw new InvalidOperationException("synthetic SQL failure");
    }
    public void Dispose() { }
}

static class ProgramCheck
{
    public static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"check failed: {message}");
    }
}
