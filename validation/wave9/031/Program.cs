using System.Globalization;
using GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var originalCulture = CultureInfo.CurrentCulture;
try
{
    var turkish = CultureInfo.GetCultureInfo("tr-TR");
    CultureInfo.CurrentCulture = turkish;

    string[] aliases = ["ı", "I", "ı"];
    Check(turkish.CompareInfo.Compare("ı", "I", CompareOptions.IgnoreCase) == 0 &&
          Wave9_031_HeroDbAliasIndexPolicy.IndexOf(aliases, "I", turkish.CompareInfo) == 0,
        "Delphi unsorted TStringList lookup uses Turkish locale-aware CompareText and returns the first match");
    Check(turkish.CompareInfo.Compare("i", "I", CompareOptions.IgnoreCase) != 0 &&
          StringComparer.OrdinalIgnoreCase.Equals("i", "I") &&
          Wave9_031_HeroDbAliasIndexPolicy.IndexOf(new[] { "i", "I" }, "I", turkish.CompareInfo) == 1,
        "Turkish collation keeps dotted lowercase i distinct from uppercase I, unlike ordinal casing");
    Check(Wave9_031_HeroDbAliasIndexPolicy.IndexOf(aliases, "missing", turkish.CompareInfo) == -1,
        "missing alias returns -1");

    var session = new FakeSession(["ı", "I"], ["I"], ["ı"]);
    using var db = new THeroDB(session, new FakeQueryFactory());
    Check(db.HeroDBExist("I"),
        "production alias lookup follows current-culture Delphi TStringList comparison");
    Check(!db.HeroDBExist("i"),
        "production alias lookup distinguishes Turkish dotted i from uppercase I");
    Check(db.TableExist("I", "ı"),
        "production table lookup follows current-culture Delphi TStringList comparison");
    Check(db.FieldExist("I", "I", "I"),
        "production field lookup follows current-culture Delphi TStringList comparison");
    Check(session.LastTableAlias == "ı",
        "lookup returns the first matching TStringList entry before loading its tables");
}
finally
{
    CultureInfo.CurrentCulture = originalCulture;
}

Console.WriteLine("Wave9/031 HeroDB TStringList alias-index checks passed.");

sealed class FakeSession(
    IReadOnlyList<string> aliases,
    IReadOnlyList<string> tables,
    IReadOnlyList<string> fields) : IHeroDbSession
{
    public string? LastTableAlias { get; private set; }
    public void Close() { }
    public void InitializeComApartment() { }
    public void UninitializeComApartment() { }
    public IReadOnlyList<string> GetAliasNames() => aliases;
    public IReadOnlyList<string> GetTableNames(string aliasName, string pattern, bool includeSystemTables, bool includeViews)
    {
        LastTableAlias = aliasName;
        return tables;
    }
    public IReadOnlyList<string> GetFieldNames(string aliasName, string tableName) => fields;
    public void DeleteAlias(string name) { }
    public void AddStandardAlias(string name, string path, string driverName) { }
    public void SaveConfigFile() { }
    public void Dispose() { }
}

sealed class FakeQueryFactory : IHeroDbQueryFactory
{
    public IHeroDbQuery Create(string aliasName) => throw new NotSupportedException();
}
