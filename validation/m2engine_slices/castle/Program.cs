using GameOfGeeM2.CSharp.M2Engine;

var runtime = new FakeRuntime();
var repository = new FakeRepository(runtime.Events);
var castle = new UserCastle("0", new CastleRules(), runtime, repository);
castle.AddAttacker(new FakeGuild("attacker"), runtime.Now.Date);
runtime.Events.Clear();
Check(castle.StartWar(), "today's queued attacker starts a war");
Check(runtime.Events.SequenceEqual(["player-name", "hero-name", "save:", "broadcast"]),
    "war start refreshes both display names before saving and broadcasting");
runtime.Events.Clear();
castle.StopWallConquestWar();
Check(runtime.Events.SequenceEqual(["hero-name", "broadcast"]),
    "war stop refreshes each hero after the player name-color change and then broadcasts");

runtime.TickCount = 61_001;
var livingWall = new FakeDefenseObject(hitPoints: 40, isDead: false, lastStruckTick: 0);
castle.LeftWall.Object = livingWall;
Check(castle.RepairWall(1), "living wall can be repaired after the cooldown");
Check(livingWall.HitPoints == livingWall.MaximumHitPoints && livingWall.RefreshCount == 1,
    "living wall status refreshes after restoring hit points");

var deadWall = new FakeDefenseObject(hitPoints: 0, isDead: true, lastStruckTick: 0);
castle.RightWall.Object = deadWall;
Check(castle.RepairWall(3), "dead wall can be repaired after the cooldown");
Check(!deadWall.IsDead && deadWall.HitPoints == deadWall.MaximumHitPoints && deadWall.RefreshCount == 1,
    "dead wall status refreshes after restoring hit points and clearing death");

var owner = new FakeGuild("owner");
var successor = new FakeGuild("successor");
castle.SetOwner(owner);
runtime.Events.Clear();
Check(castle.Capture(owner), "current owner can be captured again outside a war");
Check(runtime.Events.SequenceEqual(["save:owner", "broadcast", "script:owner:@GetCastle"]),
    "re-capturing the owner does not execute the lost-castle hook");
runtime.Events.Clear();
Check(castle.Capture(successor), "a new guild can capture the castle outside a war");
Check(runtime.Events.SequenceEqual([
        "script:owner:@LostCastle", "save:successor", "broadcast", "script:successor:@GetCastle"]),
    "lost-castle hook runs before ownership persistence and the new-owner hook follows broadcast");

var dateRuntime = new FakeRuntime { Now = new DateTime(99, 1, 2, 12, 34, 56) };
var dateCastle = new UserCastle("date", new CastleRules(), dateRuntime, new FakeRepository(dateRuntime.Events));
Check(dateCastle.AddAttacker(new FakeGuild("first"), new DateTime(99, 1, 2, 23, 45, 0)),
    "an explicit attacker date is accepted");
Check(dateCastle.AddAttacker(new FakeGuild("second"), new DateTime(99, 1, 2, 1, 0, 0)),
    "a second attacker on the same calendar date is accepted");
Check(dateCastle.AddAttacker(new FakeGuild("third"), new DateTime(999, 12, 31, 0, 0, 0)),
    "a later attacker date is accepted");
Check(dateCastle.Attackers[0].AttackDate == new DateTime(99, 1, 2, 23, 45, 0),
    "explicit attacker DateTime values keep their source components");
Check(dateCastle.GetWarDate() == "99年1月2日",
    "GetWarDate formats %d components without zero-padding the year");
string expectedWarList = "99年1月2日" + '\\' + "\"first\"" + "\"second\"" + '\\' +
    "999年12月31日" + '\\' + "\"third\"";
Check(dateCastle.GetAttackWarList() == expectedWarList,
    "GetAttackWarList groups by calendar date and leaves date components unpadded");

dateRuntime.Now = new DateTime(2026, 12, 14, 12, 34, 56, 789);
var offsetCastle = new UserCastle("offset", new CastleRules { StartWarDays = 4 }, dateRuntime,
    new FakeRepository(dateRuntime.Events));
Check(offsetCastle.AddAttacker(new FakeGuild("default-offset")),
    "default attacker scheduling accepts the configured StartWarDays");
Check(offsetCastle.Attackers[0].AttackDate == new DateTime(2026, 12, 17),
    "AddDateTimeOfDay treats positive StartWarDays as one-based and clears the time");
Check(offsetCastle.AddAttacker(new FakeGuild("today"), 0) &&
      offsetCastle.Attackers[1].AttackDate == dateRuntime.Now,
    "a zero day offset keeps the exact current DateTime");
Check(offsetCastle.AddAttacker(new FakeGuild("negative"), -2) &&
      offsetCastle.Attackers[2].AttackDate == dateRuntime.Now,
    "a negative day offset is left unchanged, matching M2Share.AddDateTimeOfDay");
Check(offsetCastle.AddAttacker(new FakeGuild("first-day"), 1) &&
      offsetCastle.Attackers[3].AttackDate == new DateTime(2026, 12, 14),
    "a one day offset resolves to today at midnight");

dateRuntime.Now = new DateTime(2024, 2, 28, 12, 0, 0);
var leapCastle = new UserCastle("leap", new CastleRules(), dateRuntime, new FakeRepository(dateRuntime.Events));
Check(leapCastle.AddAttacker(new FakeGuild("leap-boundary"), 2) &&
      leapCastle.Attackers[0].AttackDate == new DateTime(2024, 3, 1),
    "AddDateTimeOfDay uses the source's non-leap MonthDays table across February");

dateRuntime.Now = new DateTime(2026, 12, 14, 12, 0, 0);
var rolloverCastle = new UserCastle("rollover", new CastleRules(), dateRuntime,
    new FakeRepository(dateRuntime.Events));
rolloverCastle.AddTaxGold(1000);
Check(rolloverCastle.TodayIncome == 50, "daily income is accumulated before the date rollover");
dateRuntime.Now = new DateTime(2026, 12, 15, 20, 0, 0);
Check(rolloverCastle.AddAttacker(new FakeGuild("next-day"), dateRuntime.Now),
    "next-day attacker is queued");
rolloverCastle.Run();
Check(rolloverCastle.TodayIncome == 0 && rolloverCastle.IncomeDate == dateRuntime.Now &&
      rolloverCastle.UnderWar && rolloverCastle.WarDate == dateRuntime.Now,
    "calendar-date rollover resets income and starts a same-day war");
Console.WriteLine("Castle lifecycle checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class FakeGuild(string name) : ICastleGuild
{
    public string Name { get; } = name;
    public bool IsAllyGuild(ICastleGuild? other) => false;
}

sealed class FakeMap(string name) : ICastleMap
{
    public string Name { get; } = name;
}

sealed class FakePlayer : ICastlePlayer
{
    public ICastleGuild? Guild => null;
    public bool IsAdminMode => false;
    public bool IsDead => false;
    public int GuildRankNumber => 1;
    public long Gold { get; set; }
    public long GoldMaximum => long.MaxValue;
    public string HomeMapName => "home";
    public void AddGold(long amount) => Gold += amount;
    public void NotifyGoldChanged() { }
    public void ChangePkStatus(bool enabled) { }
    public void MarkNameColorChanged() { }
    public void MoveToRandomHome(string mapName) { }
}

sealed class FakeDefenseObject(int hitPoints, bool isDead, uint lastStruckTick) : ICastleDefenseObject
{
    public bool IsGhost => false;
    public bool IsDead { get; set; } = isDead;
    public int X => 0;
    public int Y => 0;
    public int HitPoints { get; set; } = hitPoints;
    public int MaximumHitPoints => 100;
    public uint LastStruckTick { get; } = lastStruckTick;
    public bool StoneMode { get; set; }
    public int RefreshCount { get; private set; }
    public void RefreshStatus() => RefreshCount++;
}

sealed class FakeRepository : ICastleRepository
{
    private readonly List<string> _events;
    public FakeRepository(List<string> events) => _events = events;
    public IReadOnlyList<string> LoadCastleMapNames(string castleKey) => Array.Empty<string>();
    public void SaveCastle(string castleKey, CastleRules rules, string ownGuildName,
        DateTime changeDate, DateTime warDate, DateTime incomeDate, int totalGold, int todayIncome,
        IReadOnlyList<string> mapNames, IReadOnlyList<CastleAttacker> attackers) => _events.Add("save:" + ownGuildName);
}

sealed class FakeRuntime : ICastleRuntime
{
    private readonly Dictionary<string, FakeMap> _maps = new(StringComparer.Ordinal)
    {
        ["3"] = new("3"), ["0150"] = new("0150"), ["D701"] = new("D701")
    };
    public DateTime Now { get; set; } = new(2026, 12, 14, 12, 0, 0);
    public uint TickCount { get; set; } = 100;
    public int LocalServerIndex => 0;
    public List<string> Events { get; } = new();
    public int GetMapServerIndex(string mapName) => 0;
    public ICastleMap? FindMap(string mapName) => _maps.GetValueOrDefault(mapName);
    public ICastleGuild? FindGuild(string name) => null;
    public IReadOnlyList<ICastlePlayer> GetPlayersInMap(ICastleMap? map, int x, int y, int radius) => [new FakePlayer()];
    public ICastleDefenseObject? SpawnDefenseObject(string mapName, CastleDefenseSlot slot) => null;
    public void Broadcast(string message) => Events.Add("broadcast");
    public void Log(string message) { }
    public void RefreshName(ICastlePlayer player) => Events.Add("player-name");
    public void RefreshHeroName(ICastlePlayer player) => Events.Add("hero-name");
    public void ExecuteGuildScript(ICastleGuild guild, string label) => Events.Add($"script:{guild.Name}:{label}");
}
