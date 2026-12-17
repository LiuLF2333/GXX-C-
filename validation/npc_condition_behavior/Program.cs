using GameOfGeeM2.CSharp.M2Engine;
using System.Text;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
    Console.WriteLine("PASS " + message);
}

var root = Path.Combine(Path.GetTempPath(), "npc-condition-behavior-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var relative = Path.Combine(root, "contains.txt");
    File.WriteAllText(relative, "  Dragon Slayer  \n", Encoding.UTF8);
    NpcConditionCmd.EnvironmentDirectory = root + Path.DirectorySeparatorChar;
    NpcConditionCmd.TextFileEncoding = Encoding.UTF8;
    NpcConditionCmd.CloseTextFileObjects();

    Check(NpcConditionCmd.CheckAnsiContainsTextList("dragon", "contains.txt"),
        "contains-text helper prefixes EnvironmentDirectory and compares case-insensitively");
    Check(!NpcConditionCmd.CheckAnsiContainsTextList("dragon", relative),
        "contains-text helper keeps Delphi's configured-directory resolution for absolute-looking input");
    Check(NpcConditionCmd.CheckStringList("Dragon Slayer", relative, absolutePath: true, caseSensitive: false),
        "explicit absolute-list mode reads the supplied full path directly");

    var cached = Path.Combine(root, "cached.txt");
    File.WriteAllText(cached, "before\n", Encoding.UTF8);
    Check(NpcConditionCmd.CheckCacheStringList("before", cached, absolutePath: true, caseSensitive: false),
        "cached list helper loads the initial contents");
    File.WriteAllText(cached, "after\n", Encoding.UTF8);
    Check(NpcConditionCmd.CheckCacheStringList("before", cached, absolutePath: true, caseSensitive: false) &&
          !NpcConditionCmd.CheckCacheStringList("after", cached, absolutePath: true, caseSensitive: false),
        "cached list helper retains the loaded snapshot until cache close");
    NpcConditionCmd.CloseTextFileObjects();
    Check(NpcConditionCmd.CheckCacheStringList("after", cached, absolutePath: true, caseSensitive: false),
        "closing cached text objects causes changed files to reload");

    var objectWithFlags = new QuestConditionObject { Race = ObjectRace.Player };
    foreach (var index in new[] { 1, 2, 3 }) objectWithFlags.QuestFlags[index] = 1;
    var range = new TQuestConditionInfo { Param1 = 0, Param2 = 1, StringParam1 = "3-1, , 1" };
    Check(NpcConditionCmd.ConditionOfCheck(null, objectWithFlags, null, range),
        "quest-flag expressions accept descending ranges, empty separators, and whitespace");

    var errors = 0;
    var npc = new TNormNpc { ConditionErrorHandler = (_, _) => errors++ };
    var pathological = new TQuestConditionInfo { Param1 = 0, Param2 = 1, StringParam1 = "1-2147483647" };
    Check(!NpcConditionCmd.ConditionOfCheck(npc, objectWithFlags, null, pathological) && errors == 1,
        "pathological full-int ranges fail with a script error instead of expanding unboundedly");
    var emptyExpression = new TQuestConditionInfo { Param1 = 0, Param2 = 1, StringParam1 = "," };
    Check(!NpcConditionCmd.ConditionOfCheck(npc, objectWithFlags, null, emptyExpression) && errors == 1,
        "an expression containing no flag indexes returns false without reporting a script error");

    var player = new QuestConditionPlayer { Permission = 6, Gender = 0, Job = 0, Level = 20 };
    Check(NpcConditionCmd.ConditionOfGender(null, player, null,
            new TQuestConditionInfo { StringParam1 = "MAN" }) &&
          NpcConditionCmd.ConditionOfCheckJob(null, player, null,
            new TQuestConditionInfo { StringParam1 = "warrior" }) &&
          NpcConditionCmd.ConditionOfIsAdmin(null, null, player, new TQuestConditionInfo()),
        "basic gender, job, and permission conditions use the Delphi-compatible values");

    var itemCalls = 0;
    var itemOptions = new List<(bool IncludeStorage, bool IncludeBind)>();
    player.ItemChecker = (_, includeStorage, includeBind) =>
    {
        itemCalls++;
        itemOptions.Add((includeStorage, includeBind));
        return new QuestItemTotals(2, 5000, 2000);
    };
    var itemInfo = new TQuestConditionInfo { StringParam1 = "Potion", Param2 = 2, Param3 = 0, Param4 = 1 };
    Check(NpcConditionCmd.ConditionOfCheckItem(null, player, null, itemInfo) && itemCalls == 1 &&
          itemOptions[0] == (true, true),
        "item condition normalizes and enforces requested count");
    Check(NpcConditionCmd.ConditionOfCheckDurability(null, player, null,
            new TQuestConditionInfo { StringParam1 = "Potion", Param2 = 2 }) &&
          NpcConditionCmd.ConditionOfCheckDurabilityAverage(null, player, null,
            new TQuestConditionInfo { StringParam1 = "Potion", Param2 = 2 }) &&
          itemOptions.Skip(1).All(option => option == (false, false)),
        "durability conditions use Delphi banker's rounding semantics");
}
finally
{
    NpcConditionCmd.CloseTextFileObjects();
    Directory.Delete(root, recursive: true);
}
