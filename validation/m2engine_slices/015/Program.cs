using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

InheritedResolutionRunsFirstAndShortCircuitsCastlePolicy();
RecognizedCastleVariablesReplaceExpectedPlaceholder();
UnknownVariableBehaviorDependsOnCastleBranch();
DoorStateUsesDeathThenOpenThenClosedOrder();
PositionReplacementUsesOneBasedPositionAndTokenLength();
Console.WriteLine("Castle official dialogue policy checks passed.");

static void InheritedResolutionRunsFirstAndShortCircuitsCastlePolicy()
{
    var player = new FakePlayer { InheritedResult = true, InheritedMessage = "from parent" };
    var host = new FakeCastleHost { HasCastle = false };
    string message = "before";
    bool breakParse = true;
    bool handled = CastleOfficialDialoguePolicy.TryGetVariableText(player, host,
        ref message, "$CASTLEGOLD", ref breakParse, 4);
    Check(handled && message == "from parent", "inherited result and output win");
    Check(player.Calls == 1 && player.LastVariable == "$CASTLEGOLD" && player.LastPosition == 4,
        "inherited handler receives exact inputs");
    Check(host.Reads.Count == 0, "castle is not consulted after inherited handler succeeds");
    Check(breakParse, "castle override does not alter break-parse flag");
}

static void RecognizedCastleVariablesReplaceExpectedPlaceholder()
{
    var player = new FakePlayer();
    var host = new FakeCastleHost
    {
        HasCastle = true,
        TotalGold = 123456,
        TodayIncome = -7,
        RepairDoorGold = 2000,
        RepairWallGold = 500,
        GuardFee = 300000,
        ArcherFee = 320000,
        Door = new FakeDoor { IsDead = false, IsOpen = true }
    };
    var cases = new (string Variable, string Template, string Expected, string Read)[ ]
    {
        ("$castlegold", "Gold=<$CASTLEGOLD>", "Gold=123456", "TotalGold"),
        ("$TODAYINCOME", "Income=<$TODAYINCOME>", "Income=-7", "TodayIncome"),
        ("$REPAIRDOORGOLD", "<$REPAIRDOORGOLD>", "2000", "RepairDoorGold"),
        ("$REPAIRWALLGOLD", "<$REPAIRWALLGOLD>", "500", "RepairWallGold"),
        ("$GUARDFEE", "<$GUARDFEE>", "300000", "GuardFee"),
        ("$ARCHERFEE", "<$ARCHERFEE>", "320000", "ArcherFee"),
        ("$GUARDRULE", "rule=<$GUARDRULE>", "rule=无效", "")
    };

    foreach (var item in cases)
    {
        host.Reads.Clear();
        string message = item.Template;
        bool breakParse = false;
        Check(CastleOfficialDialoguePolicy.TryGetVariableText(player, host,
            ref message, item.Variable, ref breakParse), $"recognized variable {item.Variable}");
        Check(message == item.Expected, $"replacement text for {item.Variable}");
        if (item.Read.Length != 0)
            Check(host.Reads.SequenceEqual(new[] { item.Read }), $"only selected branch reads {item.Read}");
        else
            Check(host.Reads.Count == 0, "guard-rule token reads no castle value");
        Check(!breakParse, "recognized castle branch preserves break flag");
    }

    string doorMessage = "Door=<$CASTLEDOORSTATE>";
    bool doorBreak = false;
    Check(CastleOfficialDialoguePolicy.TryGetVariableText(player, host,
        ref doorMessage, "$CASTLEDOORSTATE", ref doorBreak), "door variable recognized");
    Check(doorMessage == "Door=开启" && host.Reads.SequenceEqual(new[] { "MainDoor", "Door.IsDead", "Door.IsOpen" }),
        "door branch reads the door after gold branches and checks death before open");
}

static void UnknownVariableBehaviorDependsOnCastleBranch()
{
    var player = new FakePlayer();
    var host = new FakeCastleHost { HasCastle = false };
    string message = "Keep this";
    bool breakParse = false;
    Check(CastleOfficialDialoguePolicy.TryGetVariableText(player, host,
        ref message, "$NOT_A_CASTLE_VARIABLE", ref breakParse),
        "nil-castle path reports handled before variable switch");
    Check(message == "????" && host.Reads.Count == 0, "nil-castle path replaces all text and reads no values");

    host.HasCastle = true;
    message = "Keep this";
    Check(!CastleOfficialDialoguePolicy.TryGetVariableText(player, host,
        ref message, "$NOT_A_CASTLE_VARIABLE", ref breakParse), "unknown variable with castle is unhandled");
    Check(message == "Keep this" && host.Reads.Count == 0, "unknown token leaves message unchanged and reads no castle values");

    player.InheritedResult = true;
    player.InheritedMessage = "parent unknown";
    host.HasCastle = false;
    message = "before";
    Check(CastleOfficialDialoguePolicy.TryGetVariableText(player, host,
        ref message, "$NOT_A_CASTLE_VARIABLE", ref breakParse) && message == "parent unknown",
        "inherited unknown resolution still precedes no-castle fallback");
}

static void DoorStateUsesDeathThenOpenThenClosedOrder()
{
    var player = new FakePlayer();
    var host = new FakeCastleHost { HasCastle = true };
    foreach ((bool IsDead, bool IsOpen, string Expected) item in new[]
    {
        (true, true, "损坏"), (true, false, "损坏"), (false, true, "开启"), (false, false, "关闭")
    })
    {
        host.Door = new FakeDoor { IsDead = item.IsDead, IsOpen = item.IsOpen };
        string message = "<$CASTLEDOORSTATE>";
        bool breakParse = false;
        Check(CastleOfficialDialoguePolicy.TryGetVariableText(player, host,
            ref message, "$CASTLEDOORSTATE", ref breakParse) && message == item.Expected,
            $"door state ({item.IsDead}, {item.IsOpen}) maps to '{item.Expected}'");
    }
}

static void PositionReplacementUsesOneBasedPositionAndTokenLength()
{
    Check(CastleOfficialDialoguePolicy.ReplaceTokenAtPositionOrFirstOccurrence(
        "<$CASTLEGOLD>|<$CASTLEGOLD>", "<$CASTLEGOLD>", "9", 0) == "9|<$CASTLEGOLD>",
        "nonpositive position replaces only first case-sensitive occurrence");
    Check(CastleOfficialDialoguePolicy.ReplaceTokenAtPositionOrFirstOccurrence(
        "abc0123456789012xyz", "<$CASTLEGOLD>", "R", 4) == "abcRxyz",
        "positive position replaces token-length region at 1-based position");
    Check(CastleOfficialDialoguePolicy.ReplaceTokenAtPositionOrFirstOccurrence(
        "abcdefghijklmnopqr", "<$CASTLEGOLD>", "R", 4) == "abcRqr",
        "positive position does not search for token text");
    Check(CastleOfficialDialoguePolicy.ReplaceTokenAtPositionOrFirstOccurrence(
        "<$castlegold>", "<$CASTLEGOLD>", "9", 0) == "<$castlegold>",
        "fallback search is case-sensitive");
    Check(CastleOfficialDialoguePolicy.ReplaceTokenAtPositionOrFirstOccurrence(
        "unchanged", "<$CASTLEGOLD>", "9", 0) == "unchanged",
        "missing token leaves message unchanged");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakePlayer : ICastleOfficialDialoguePlayer
{
    public bool InheritedResult;
    public string InheritedMessage = "";
    public int Calls;
    public string LastVariable = "";
    public int LastPosition;
    public bool TryGetInheritedVariable(string variable, ref string message, ref bool breakParse, int position)
    {
        Calls++;
        LastVariable = variable;
        LastPosition = position;
        if (InheritedResult) message = InheritedMessage;
        return InheritedResult;
    }
}

sealed class FakeDoor : ICastleOfficialMainDoor
{
    public bool IsDead { get; init; }
    public bool IsOpen { get; init; }
}

sealed class FakeCastleHost : ICastleOfficialDialogueHost
{
    private bool _hasCastle;
    public bool HasCastle { get => _hasCastle; set => _hasCastle = value; }
    public int TotalGold { get; set; }
    public int TodayIncome { get; set; }
    public ICastleOfficialMainDoor Door { get; set; } = new FakeDoor();
    public ICastleOfficialMainDoor MainDoor { get { Reads.Add("MainDoor"); return new TracedDoor(Door, Reads); } }
    public int RepairDoorGold { get; set; }
    public int RepairWallGold { get; set; }
    public int GuardFee { get; set; }
    public int ArcherFee { get; set; }
    public List<string> Reads { get; } = [];
    public int _totalGold { get => TotalGold; }
    int ICastleOfficialDialogueHost.TotalGold { get { Reads.Add("TotalGold"); return _totalGold; } }
    int ICastleOfficialDialogueHost.TodayIncome { get { Reads.Add("TodayIncome"); return TodayIncome; } }
    int ICastleOfficialDialogueHost.RepairDoorGold { get { Reads.Add("RepairDoorGold"); return RepairDoorGold; } }
    int ICastleOfficialDialogueHost.RepairWallGold { get { Reads.Add("RepairWallGold"); return RepairWallGold; } }
    int ICastleOfficialDialogueHost.GuardFee { get { Reads.Add("GuardFee"); return GuardFee; } }
    int ICastleOfficialDialogueHost.ArcherFee { get { Reads.Add("ArcherFee"); return ArcherFee; } }
}

sealed class TracedDoor(ICastleOfficialMainDoor inner, List<string> reads) : ICastleOfficialMainDoor
{
    public bool IsDead { get { reads.Add("Door.IsDead"); return inner.IsDead; } }
    public bool IsOpen { get { reads.Add("Door.IsOpen"); return inner.IsOpen; } }
}
