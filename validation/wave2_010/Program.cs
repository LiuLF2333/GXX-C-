using GameOfGeeM2.CSharp.GameCenter;

var host = new FakeHeroDbHost();
using var dialog = new TFrmHeroDB(host);

Assert(dialog.HeroDatabaseNameText == "HeroDB", "DFM initializes the alias edit to HeroDB.");
Assert(dialog.CheckHeroDB(), "Missing alias should be reported.");
Assert(dialog.DatabaseTabVisible, "Missing alias should reveal the first tab.");
Assert(dialog.MainLog.FirstOrDefault() == "HeroDB配置错误！", "Missing alias error message.");

host.AddValidAlias();
Assert(dialog.CheckHeroDB(), "Missing schema fields should be reported.");
Assert(!dialog.DatabaseTabVisible && dialog.StdItemsTabVisible, "StdItems repairs precede Monster and Magic checks.");
Assert(dialog.MissingStdItemsFields.SequenceEqual(FakeHeroDbHost.ExpectedStdFields), "StdItems missing field order.");
Assert(dialog.MissingMonsterFields.Count == 0 && dialog.MissingMagicFields.Count == 0,
    "Later tables are not checked while StdItems is incomplete.");

dialog.CreateStdItemsMissingFields();
Assert(host.CreateCalls.Count == 38, "StdItems repair attempts all 38 source fields.");
Assert(host.CreateCalls[0] == ("StdItems", "Color", 255, (byte)2), "Color default and SmallInt length.");
Assert(host.CreateCalls[1] == ("StdItems", "OverLap", 0, (byte)2), "OverLap default and SmallInt length.");
Assert(host.CreateCalls[2] == ("StdItems", "HP", 0, (byte)4), "HP default and Integer length.");
Assert(host.CreateCalls[12] == ("StdItems", "InsuranceCurrency", 0, (byte)4), "Insurance field ordering.");
Assert(host.CreateCalls[14] == ("StdItems", "Element1", 0, (byte)2), "Element1 follows insurance fields during repair.");
Assert(dialog.StdItemsLog.Count == 0,
    "The subsequent schema recheck clears the action log, matching the Delphi call order.");

host.AddFields("StdItems", FakeHeroDbHost.ExpectedStdFields);
Assert(dialog.CheckHeroDB(), "Monster/Magic missing fields should be found after StdItems is complete.");
Assert(dialog.MonsterTabVisible && dialog.MissingMonsterFields.SequenceEqual(FakeHeroDbHost.ExpectedMonsterFields),
    "Monster fields and order.");
Assert(dialog.MagicTabVisible && dialog.MissingMagicFields.Count == 33, "All 15 magic pairs and three trailing fields.");
Assert(dialog.MissingMagicFields.Take(4).SequenceEqual(["NeedL1", "L1Train", "NeedL2", "L2Train"]),
    "Magic field interleave order.");
Assert(dialog.MissingMagicFields.TakeLast(3).SequenceEqual(["MaxTrainLv", "CanUpgrade", "MaxUpgradeLv"]),
    "Trailing magic field order.");

var callsBeforeMonster = host.CreateCalls.Count;
dialog.CreateMonsterMissingFields();
Assert(host.CreateCalls.Skip(callsBeforeMonster).SequenceEqual(FakeHeroDbHost.ExpectedMonsterFields
    .Select(field => ("Monster", field, 0, (byte)4))), "Monster fields use integer zero defaults.");

var magicFields = dialog.MissingMagicFields.ToArray();
var callsBeforeMagic = host.CreateCalls.Count;
dialog.CreateMagicMissingFields();
var magicCalls = host.CreateCalls.Skip(callsBeforeMagic).ToArray();
Assert(magicCalls.Length == 33, "Magic action attempts each currently missing field.");
Assert(magicCalls[0] == ("Magic", "NeedL1", 20, (byte)4), "NeedL fields default to 20.");
Assert(magicCalls[1] == ("Magic", "L1Train", 200, (byte)4), "L fields fall through to the 200 default.");
Assert(magicCalls[^3] == ("Magic", "MaxTrainLv", 3, (byte)4), "MaxTrainLv follows the source's M-prefix default of 3.");
Assert(magicCalls[^2] == ("Magic", "CanUpgrade", 0, (byte)4) &&
       magicCalls[^1] == ("Magic", "MaxUpgradeLv", 0, (byte)4), "Upgrade flags default to zero.");
Assert(!dialog.CheckHeroDB(), "Complete schema should pass.");
Assert(!dialog.DatabaseTabVisible && !dialog.StdItemsTabVisible && !dialog.MonsterTabVisible && !dialog.MagicTabVisible,
    "Complete schema hides all repair tabs.");

dialog.HeroDatabaseNameText = "  HeroDB2  ";
dialog.HeroDatabasePathText = @"C:\Server\DB\";
host.Files.UnionWith([@"C:\Server\DB\StdItems.DB", @"C:\Server\DB\Monster.DB", @"C:\Server\DB\Magic.DB"]);
Assert(dialog.SaveHeroDBConfig(), "Valid database directory should save.");
Assert(host.HeroDatabaseName == "HeroDB2", "Name is trimmed and written to global config.");
Assert(host.SavedAlias == ("HeroDB2", @"C:\Server\DB"), "Trailing backslash is removed once before saving.");
Assert(host.IniWrites.SequenceEqual([("GameConf", "HeroDBName", "HeroDB2")]), "Hero DB alias INI key.");
Assert(host.HeroDatabaseOk, "Global OK state is set after schema validation succeeds.");
Assert(host.Notices.Count == 2 && host.Notices.All(n => n == ("数据库更新成功！！！", "提示信息")),
    "Field repair and saving each notify on complete schema.");

Console.WriteLine("Wave2_010 HeroDB configuration checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static Button FindButton(Control parent, string text)
{
    foreach (Control control in parent.Controls)
    {
        if (control is Button button && button.Text == text) return button;
        try { return FindButton(control, text); }
        catch (InvalidOperationException) { }
    }
    throw new InvalidOperationException($"Button not found: {text}");
}

sealed class FakeHeroDbHost : IHeroDbConfigHost
{
    public static string[] ExpectedStdFields =>
    [
        "Color", "OverLap", "HP", "MP", "Light", "Horse", "Element",
        "Expand1", "Expand2", "Expand3", "Expand4", "Expand5",
        .. Enumerable.Range(1, 24).Select(i => $"Element{i}"),
        "InsuranceCurrency", "InsuranceGold"
    ];

    public static string[] ExpectedMonsterFields => ["AttackState", "ExploreItem", "AttackSource", "DisableSimpleActor"];
    private readonly HashSet<string> _tables = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _fields = new(StringComparer.OrdinalIgnoreCase);
    private bool _aliasExists;
    public string HeroDatabaseName { get; set; } = "HeroDB";
    public string GameDirectory => @"D:\MirServer\";
    public bool HeroDatabaseOk { get; set; }
    public HashSet<string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public (string Name, string Path)? SavedAlias { get; private set; }
    public List<(string Section, string Key, string Value)> IniWrites { get; } = [];
    public List<(string Message, string Caption)> Notices { get; } = [];
    public List<(string Table, string Field, int DefaultValue, byte Length)> CreateCalls { get; } = [];

    public bool AliasExists(string aliasName) => _aliasExists &&
        (aliasName == HeroDatabaseName || SavedAlias?.Name == aliasName);
    public bool TableExists(string aliasName, string tableName) => _tables.Contains(tableName);
    public bool FieldExists(string aliasName, string tableName, string fieldName) => _fields.Contains($"{tableName}.{fieldName}");
    public void SaveAlias(string aliasName, string directory)
    {
        SavedAlias = (aliasName, directory);
        AddValidAlias();
    }
    public bool CreateIntegerField(string aliasName, string tableName, string fieldName, int defaultValue, byte length)
    {
        CreateCalls.Add((tableName, fieldName, defaultValue, length));
        _fields.Add($"{tableName}.{fieldName}");
        return true;
    }
    public bool FileExists(string path) => Files.Contains(path);
    public void WriteIniString(string section, string key, string value) => IniWrites.Add((section, key, value));
    public string? ChooseDirectory(IWin32Window owner, string caption, string initialDirectory) => null;
    public void ShowInformation(IWin32Window owner, string message, string caption) => Notices.Add((message, caption));

    public void AddValidAlias()
    {
        _aliasExists = true;
        _tables.UnionWith(["StdItems", "Monster", "Magic"]);
    }

    public void AddFields(string table, IEnumerable<string> fields)
    {
        foreach (var field in fields) _fields.Add($"{table}.{field}");
    }
}
