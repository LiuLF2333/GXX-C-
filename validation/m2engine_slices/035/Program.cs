using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var parsed = HumanMonsterItemLoader.ParseRule(" 3/7 \t\"神器\" 99 trailing");
Check(parsed.Numerator == 3 && parsed.Denominator == 7, "probability fields split across slash/space/tab");
Check(parsed.ItemName == "神器", "quoted item name extraction");
Check(parsed.RemainingText == "99 trailing", "unused tail remains available and is ignored by loader");

var malformed = HumanMonsterItemLoader.ParseRule("bad/+x/Item");
Check(malformed.Numerator == -1 && malformed.Denominator == -1 && malformed.ItemName == "Item", "invalid integer defaults match Str_ToInt");
var unterminated = HumanMonsterItemLoader.ParseRule("1/1/\"NoClose");
Check(unterminated.ItemName.Length == 0, "unclosed quoted name is discarded");

var files = new Files();
files.Available = true;
files.Lines = [
    "; ignored comment",
    " ; not a comment because Delphi checks before trimming",
    "0/4/zero",
    "5/0/zero-denominator",
    "2/3/ordinary",
    "2/3/\"神器\" extra-columns",
    "1/1/金币",
    "3/3/missing-standard",
    "3/3/copy-fails",
    "3/3/no-upgrade",
    "3/3/upgrade-and-identify"
];
var engine = new ItemEngine();
engine.RandomResults = [0, 1, 0, 1, 0, 0, 0, 0, 1, 0, 0];
var diagnostics = new Diagnostics();
var loader = new HumanMonsterItemLoader(files, engine, diagnostics);
int count = loader.LoadMonItems("monster.txt");
Check(count == 4, "only successful item copies are counted");
Check(engine.Added.Select(item => item.Name).SequenceEqual(new[] { "ordinary", "神器", "no-upgrade", "upgrade-and-identify" }), "file order and skip rules");
var expectedActions = new[] {
    "random:3", "std:ordinary", "copy:ordinary", "random:2", "new:ordinary:5", "add:ordinary",
    "random:3", "std:神器", "copy:神器", "random:2", "unknown:神器", "new:神器:5", "add:神器",
    "random:1", "random:3", "std:missing-standard", "random:3", "std:copy-fails", "copy:copy-fails",
    "random:3", "std:no-upgrade", "copy:no-upgrade", "random:2", "new:no-upgrade:5", "add:no-upgrade",
    "random:3", "std:upgrade-and-identify", "copy:upgrade-and-identify", "random:2", "upgrade:upgrade-and-identify",
    "unknown:upgrade-and-identify", "new:upgrade-and-identify:5", "add:upgrade-and-identify"
};
if (!engine.Actions.SequenceEqual(expectedActions))
    throw new InvalidOperationException("random/copy/upgrade/mystery/new-ability/add call order\nExpected: " + string.Join(",", expectedActions) + "\nActual: " + string.Join(",", engine.Actions));
Check(diagnostics.Messages.Count == 0, "normal loads do not report errors");

var missingFiles = new Files { Available = false };
var emptyEngine = new ItemEngine();
var emptyDiagnostics = new Diagnostics();
Check(new HumanMonsterItemLoader(missingFiles, emptyEngine, emptyDiagnostics).LoadMonItems("missing") == 0, "missing file returns zero");
Check(missingFiles.ReadCount == 0 && emptyEngine.Actions.Count == 0, "missing file avoids item callbacks");

var partialFiles = new Files { Available = true, Lines = ["1/1/first", "1/1/throw"] };
var partialEngine = new ItemEngine { ThrowOnLookup = "throw" };
partialEngine.RandomResults = [0, 0];
var partialDiagnostics = new Diagnostics();
var partialLoader = new HumanMonsterItemLoader(partialFiles, partialEngine, partialDiagnostics);
int partialCount = partialLoader.LoadMonItems("partial");
Check(partialCount == 1 && partialEngine.Added.Select(item => item.Name).SequenceEqual(new[] { "first" }), "exception preserves prior added item and count");
Check(partialDiagnostics.Messages.SequenceEqual(new[] { "[Exception] THumMon:LoadMonitems" }), "exception marker");

var readFailure = new Files { Available = true, ThrowOnRead = true };
var readFailureDiagnostics = new Diagnostics();
int failedReadResult = new HumanMonsterItemLoader(readFailure, new ItemEngine(), readFailureDiagnostics).LoadMonItems("io-error");
Check(failedReadResult == 0 && readFailureDiagnostics.Messages.Single() == "[Exception] THumMon:LoadMonitems", "file-load exception returns zero and logs marker");

Console.WriteLine("THumMon.LoadMonitems slice checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Files : IHumanMonsterItemFileSource
{
    public bool Available { get; set; }
    public bool ThrowOnRead { get; set; }
    public int ReadCount { get; private set; }
    public IReadOnlyList<string> Lines { get; set; } = Array.Empty<string>();
    public bool Exists(string fileName) => Available;
    public IReadOnlyList<string> ReadAllLines(string fileName)
    {
        ReadCount++;
        if (ThrowOnRead) throw new IOException("read failure");
        return Lines;
    }
}

sealed class ItemEngine : IHumanMonsterItemTypeLoader
{
    private readonly Queue<int> _random = new();
    public string GoldItemName => "金币";
    public int ItemAddValueRate => 2;
    public int ItemNewAddValueRate => 5;
    public string? ThrowOnLookup { get; set; }
    public List<string> Actions { get; } = new();
    public List<FakeUserItem> Added { get; } = new();
    public int NextRandom(int exclusiveUpperBound)
    {
        Actions.Add($"random:{exclusiveUpperBound}");
        if (_random.Count == 0) throw new InvalidOperationException("Unexpected random call");
        int result = _random.Dequeue();
        if (exclusiveUpperBound > 0 && (result < 0 || result >= exclusiveUpperBound)) throw new InvalidOperationException("Bad fixture random");
        return result;
    }
    public int[] RandomResults { set { _random.Clear(); foreach (int randomValue in value) _random.Enqueue(randomValue); } }
    public HumanMonsterStandardItem? FindStandardItem(string itemName)
    {
        Actions.Add($"std:{itemName}");
        if (itemName == ThrowOnLookup) throw new InvalidOperationException("lookup failure");
        return itemName switch
        {
            "ordinary" => new HumanMonsterStandardItem(1, 0),
            "神器" => new HumanMonsterStandardItem(15, 130),
            "金币" => new HumanMonsterStandardItem(1, 0),
            "copy-fails" => new HumanMonsterStandardItem(1, 0),
            "no-upgrade" => new HumanMonsterStandardItem(1, 0),
            "upgrade-and-identify" => new HumanMonsterStandardItem(19, 131),
            "first" => new HumanMonsterStandardItem(1, 0),
            "throw" => new HumanMonsterStandardItem(1, 0),
            _ => null
        };
    }
    public bool TryCopyUserItemFromName(string itemName, HumanMonsterStandardItem standardItem, out object? userItem)
    {
        Actions.Add($"copy:{itemName}");
        if (itemName == "copy-fails") { userItem = null; return false; }
        userItem = new FakeUserItem(itemName);
        return true;
    }
    public void RandomUpgradeItem(object userItem) => Actions.Add($"upgrade:{((FakeUserItem)userItem).Name}");
    public void GetUnknownItemValue(object userItem) => Actions.Add($"unknown:{((FakeUserItem)userItem).Name}");
    public void RandomItemNewAbility(int rate, object userItem) => Actions.Add($"new:{((FakeUserItem)userItem).Name}:{rate}");
    public void AddButchItem(object userItem)
    {
        var item = (FakeUserItem)userItem;
        Actions.Add($"add:{item.Name}");
        Added.Add(item);
    }
}

sealed record FakeUserItem(string Name);

sealed class Diagnostics : IHumanMonsterItemLoadDiagnostics
{
    public List<string> Messages { get; } = new();
    public void WriteMessage(string message) => Messages.Add(message);
}
